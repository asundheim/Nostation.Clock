using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Nostation.Clock;

internal static partial class Native
{
    internal const uint PresentDevices = 0x02;
    internal const uint DeviceInterfaces = 0x10;
    internal const uint GenericRead = 0x80000000;
    internal const uint GenericWrite = 0x40000000;
    internal const uint ShareRead = 0x01;
    internal const uint ShareWrite = 0x02;
    internal const uint OpenExisting = 3;
    internal const uint OverlappedIo = 0x40000000;
    internal const int NoMoreItems = 259;
    internal const int IoPending = 997;
    internal const uint WaitSignaled = 0;
    internal const uint WaitTimeout = 258;
    internal const int HidStatusSuccess = 0x00110000;
    internal const uint ConfigurationSuccess = 0;
    internal const uint DeviceInterfaceFilter = 0;
    internal const uint InterfaceArrival = 0;
    internal const uint InterfaceRemoval = 1;
    internal const uint CallbackNotification = 2;
    internal const uint ResumeSuspend = 7;
    internal const uint ResumeAutomatic = 18;
    internal const nint SuppressCompletionPort = 1;
    internal static readonly nint InvalidHandle = -1;
    internal const int InterfaceDetailSize64 = 8;
    internal const int InterfaceDetailSize32 = 6;
    internal const int InterfaceDetailPathOffset = sizeof(uint);
    internal const int NotificationPathOffset = 24;
    internal const int HidReservedCount = 17;
    internal const int NotificationUnionPadding = 384;

    [StructLayout(LayoutKind.Sequential)]
    internal struct DeviceInterfaceData
    {
        internal uint Size;
        internal Guid ClassGuid;
        internal uint Flags;
        internal nuint Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct HidAttributes
    {
        internal uint Size;
        internal ushort VendorId;
        internal ushort ProductId;
        internal ushort Version;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Overlapped
    {
        internal nuint Internal;
        internal nuint InternalHigh;
        internal uint Offset;
        internal uint OffsetHigh;
        internal nint Event;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SystemTime
    {
        internal ushort Year;
        internal ushort Month;
        internal ushort DayOfWeek;
        internal ushort Day;
        internal ushort Hour;
        internal ushort Minute;
        internal ushort Second;
        internal ushort Milliseconds;
    }

    [LibraryImport("kernel32.dll")]
    private static partial void GetLocalTime(out SystemTime time);

    internal static DateTime LocalTime()
    {
        GetLocalTime(out SystemTime time);
        return new DateTime(time.Year, time.Month, time.Day, time.Hour, time.Minute, time.Second,
            time.Milliseconds);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal unsafe struct PowerSubscription
    {
        internal delegate* unmanaged[Stdcall]<nint, uint, nint, uint> Callback;
        internal nint Context;
    }

    [LibraryImport("powrprof.dll")]
    internal static partial uint PowerRegisterSuspendResumeNotification(uint flags,
        in PowerSubscription subscription, out nint notification);

    [LibraryImport("powrprof.dll")]
    internal static partial uint PowerUnregisterSuspendResumeNotification(nint notification);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static unsafe partial bool ReadFile(SafeFileHandle handle, byte* buffer, uint length,
        out uint transferred, Overlapped* overlapped);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static unsafe partial bool WriteFile(SafeFileHandle handle, byte* buffer, uint length,
        out uint transferred, Overlapped* overlapped);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static unsafe partial bool GetOverlappedResult(SafeFileHandle handle, Overlapped* overlapped,
        out uint transferred, [MarshalAs(UnmanagedType.Bool)] bool wait);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static unsafe partial bool CancelIoEx(SafeFileHandle handle, Overlapped* overlapped);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateEventW", SetLastError = true)]
    internal static partial nint CreateEvent(nint attributes, [MarshalAs(UnmanagedType.Bool)] bool manualReset,
        [MarshalAs(UnmanagedType.Bool)] bool initialState, nint name);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool ResetEvent(nint handle);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial uint WaitForSingleObject(nint handle, uint milliseconds);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool CloseHandle(nint handle);

    [StructLayout(LayoutKind.Sequential)]
    internal unsafe struct HidCaps
    {
        internal ushort Usage;
        internal ushort UsagePage;
        internal ushort InputReportByteLength;
        internal ushort OutputReportByteLength;
        internal ushort FeatureReportByteLength;
        internal fixed ushort Reserved[HidReservedCount];
        internal ushort NumberLinkCollectionNodes;
        internal ushort NumberInputButtonCaps;
        internal ushort NumberInputValueCaps;
        internal ushort NumberInputDataIndices;
        internal ushort NumberOutputButtonCaps;
        internal ushort NumberOutputValueCaps;
        internal ushort NumberOutputDataIndices;
        internal ushort NumberFeatureButtonCaps;
        internal ushort NumberFeatureValueCaps;
        internal ushort NumberFeatureDataIndices;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal unsafe struct NotificationFilter
    {
        internal uint Size;
        internal uint Flags;
        internal uint FilterType;
        internal uint Reserved;
        internal Guid InterfaceGuid;
        internal fixed byte Padding[NotificationUnionPadding];
    }

    [LibraryImport("cfgmgr32.dll")]
    internal static unsafe partial uint CM_Register_Notification(in NotificationFilter filter, nint context,
        delegate* unmanaged[Stdcall]<nint, nint, uint, nint, uint, uint> callback, out nint notification);

    [LibraryImport("cfgmgr32.dll")]
    internal static partial uint CM_Unregister_Notification(nint notification);

    [LibraryImport("hid.dll")]
    internal static partial void HidD_GetHidGuid(out Guid guid);

    [LibraryImport("setupapi.dll", EntryPoint = "SetupDiGetClassDevsW", SetLastError = true)]
    internal static partial nint SetupDiGetClassDevs(in Guid guid, nint enumerator, nint parent, uint flags);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetupDiEnumDeviceInterfaces(nint devices, nint device, in Guid guid,
        uint index, ref DeviceInterfaceData data);

    [LibraryImport("setupapi.dll", EntryPoint = "SetupDiGetDeviceInterfaceDetailW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetupDiGetDeviceInterfaceDetail(nint devices, in DeviceInterfaceData data,
        nint detail, uint size, out uint required, nint deviceInfo);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetupDiDestroyDeviceInfoList(nint devices);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", StringMarshalling = StringMarshalling.Utf16,
        SetLastError = true)]
    internal static partial SafeFileHandle CreateFile(string path, uint access, uint share, nint security,
        uint disposition, uint flags, nint template);

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true)]
    internal static unsafe partial SafeFileHandle CreateFile(char* path, uint access, uint share, nint security,
        uint disposition, uint flags, nint template);

    [LibraryImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool HidD_GetAttributes(SafeFileHandle handle, ref HidAttributes attributes);

    [LibraryImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool HidD_GetPreparsedData(SafeFileHandle handle, out nint data);

    [LibraryImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool HidD_FreePreparsedData(nint data);

    [LibraryImport("hid.dll")]
    internal static partial int HidP_GetCaps(nint data, out HidCaps caps);

    [LibraryImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool HidD_GetProductString(SafeFileHandle handle, nint buffer, uint length);

}
