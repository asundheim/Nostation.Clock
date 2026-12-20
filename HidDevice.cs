using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Nostation.Clock;

internal unsafe struct HidDevice
{
    private const int ProductStringBufferBytes = 256;
    private const int PathCapacity = 1024;

    private fixed char m_path[PathCapacity];
    private int m_inputLength;
    private int m_outputLength;

    internal static int Find(Span<HidDevice> result)
    {
        result.Clear();
        int count = 0;
        if (result.IsEmpty)
        {
            return count;
        }

        Span<char> productName = stackalloc char[ProductStringBufferBytes / sizeof(char)];

        Native.HidD_GetHidGuid(out Guid guid);
        nint devices = Native.SetupDiGetClassDevs(in guid, 0, 0, Native.PresentDevices | Native.DeviceInterfaces);
        if (devices == Native.InvalidHandle)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        try
        {
            for (uint index = 0; count < result.Length; index++)
            {
                Native.DeviceInterfaceData data = new Native.DeviceInterfaceData
                {
                    Size = (uint)Marshal.SizeOf<Native.DeviceInterfaceData>()
                };
                if (!Native.SetupDiEnumDeviceInterfaces(devices, 0, in guid, index, ref data))
                {
                    int error = Marshal.GetLastPInvokeError();
                    if (error == Native.NoMoreItems)
                    {
                        break;
                    }

                    throw new Win32Exception(error);
                }

                Native.SetupDiGetDeviceInterfaceDetail(devices, in data, 0, 0, out uint required, 0);
                if (required <= Native.InterfaceDetailPathOffset)
                {
                    continue;
                }

                nint detail = Marshal.AllocHGlobal(checked((int)required));
                try
                {
                    Marshal.WriteInt32(detail, IntPtr.Size == sizeof(long) ? Native.InterfaceDetailSize64 : Native.InterfaceDetailSize32);
                    if (!Native.SetupDiGetDeviceInterfaceDetail(devices, in data, detail, required, out _, 0))
                    {
                        continue;
                    }

                    char* pathPointer = (char*)(detail + Native.InterfaceDetailPathOffset);
                    ReadOnlySpan<char> pathBuffer = new ReadOnlySpan<char>(pathPointer, checked(((int)required - Native.InterfaceDetailPathOffset) / sizeof(char)));
                    int pathLength = pathBuffer.IndexOf('\0');
                    if (pathLength < 0 || pathLength >= PathCapacity)
                    {
                        continue;
                    }

                    ReadOnlySpan<char> path = pathBuffer[..pathLength];
                    if (!path.Contains(ClockProtocol.DevicePathIdentity, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    using SafeFileHandle handle = Native.CreateFile(
                        pathPointer,
                        access: 0,
                        share: Native.ShareRead | Native.ShareWrite,
                        security: 0,
                        disposition: Native.OpenExisting,
                        flags: 0,
                        template: 0);
                    Native.HidAttributes attributes = new Native.HidAttributes
                    {
                        Size = (uint)Marshal.SizeOf<Native.HidAttributes>()
                    };
                    if (handle.IsInvalid || !Native.HidD_GetAttributes(handle, ref attributes) ||
                        attributes.VendorId != ClockProtocol.VendorId ||
                        attributes.ProductId != ClockProtocol.ProductId)
                    {
                        continue;
                    }

                    productName.Clear();
                    fixed (char* namePointer = productName)
                    {
                        if (!Native.HidD_GetProductString(handle, (nint)namePointer, ProductStringBufferBytes))
                        {
                            continue;
                        }
                    }

                    int productNameLength = productName.IndexOf('\0');
                    if (productNameLength < 0 || !productName[..productNameLength].Contains(ClockProtocol.ProductName, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (!Native.HidD_GetPreparsedData(handle, out nint preparsed))
                    {
                        continue;
                    }

                    try
                    {
                        if (Native.HidP_GetCaps(preparsed, out Native.HidCaps caps) == Native.HidStatusSuccess &&
                            caps is
                            {
                                UsagePage: ClockProtocol.UsagePage,
                                Usage: ClockProtocol.Usage,
                                InputReportByteLength: >= ClockProtocol.MinimumReportLength and <= ClockProtocol.MaximumReportLength,
                                OutputReportByteLength: >= ClockProtocol.MinimumReportLength and <= ClockProtocol.MaximumReportLength
                            })
                        {
                            ref HidDevice device = ref result[count];
                            fixed (char* destination = device.m_path)
                            {
                                path.CopyTo(new Span<char>(destination, PathCapacity));
                            }
                            device.m_inputLength = caps.InputReportByteLength;
                            device.m_outputLength = caps.OutputReportByteLength;
                            count++;
                        }
                    }
                    finally
                    {
                        Native.HidD_FreePreparsedData(preparsed);
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(detail);
                }
            }
        }
        finally
        {
            Native.SetupDiDestroyDeviceInfoList(devices);
        }

        return count;
    }

    internal void Synchronize()
    {
        SafeFileHandle handle;
        fixed (char* pointer = m_path)
        {
            handle = Native.CreateFile(
                pointer,
                access: Native.GenericRead | Native.GenericWrite,
                share: Native.ShareRead | Native.ShareWrite,
                security: 0,
                disposition: Native.OpenExisting,
                flags: Native.OverlappedIo,
                template: 0);
        }

        using (handle)
        {
            if (handle.IsInvalid)
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            Span<byte> report = stackalloc byte[m_outputLength];
            ClockProtocol.Command(ClockProtocol.GetDisplayMode, report);

            Exchange(handle, report);

            ClockProtocol.DateTimeReport(Native.LocalTime(), report);

            Exchange(handle, report);
        }
    }

    private void Exchange(SafeFileHandle handle, Span<byte> command)
    {
        nint completion = Native.CreateEvent(0, true, false, 0);
        if (completion == 0)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        try
        {
            long started = Stopwatch.GetTimestamp();
            if (Transfer(handle, command, true, ClockProtocol.TimeoutMilliseconds, completion) != command.Length)
            {
                throw new IOException("The device accepted an incomplete report.");
            }

            Span<byte> response = stackalloc byte[m_inputLength];
            while (true)
            {
                int remaining = ClockProtocol.TimeoutMilliseconds - (int)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                int count = Transfer(handle, response, false, remaining, completion);
                if (count == 0)
                {
                    throw new IOException("The device disconnected.");
                }

                if (!ClockProtocol.IsResponse(response[..count], command[ClockProtocol.CommandOffset]))
                {
                    continue;
                }

                ClockProtocol.ValidateResponse(response[..count], command[ClockProtocol.CommandOffset]);
                return;
            }
        }
        finally
        {
            Native.CloseHandle(completion);
        }
    }

    internal static unsafe int Transfer(SafeFileHandle handle, Span<byte> buffer, bool write,
        int timeoutMilliseconds, nint completion)
    {
        if (timeoutMilliseconds <= 0)
        {
            throw new IOException("The device did not respond within two seconds.");
        }

        if (!Native.ResetEvent(completion))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        Native.Overlapped overlapped = new Native.Overlapped { Event = completion | Native.SuppressCompletionPort };
        fixed (byte* pointer = buffer)
        {
            uint transferred;
            bool completed = write
                ? Native.WriteFile(handle, pointer, (uint)buffer.Length, out transferred, &overlapped)
                : Native.ReadFile(handle, pointer, (uint)buffer.Length, out transferred, &overlapped);
            if (completed)
            {
                return checked((int)transferred);
            }

            int error = Marshal.GetLastPInvokeError();
            if (error != Native.IoPending)
            {
                throw new Win32Exception(error);
            }

            uint wait = Native.WaitForSingleObject(completion, (uint)timeoutMilliseconds);
            if (wait != Native.WaitSignaled)
            {
                error = Marshal.GetLastPInvokeError();
                // Complete cancellation before the stack buffer and OVERLAPPED leave scope.
                Native.CancelIoEx(handle, &overlapped);
                Native.GetOverlappedResult(handle, &overlapped, out _, true);
                if (wait == Native.WaitTimeout)
                {
                    throw new IOException("The device did not respond within two seconds.");
                }

                throw new Win32Exception(error);
            }
            if (!Native.GetOverlappedResult(handle, &overlapped, out transferred, false))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            return checked((int)transferred);
        }
    }
}
