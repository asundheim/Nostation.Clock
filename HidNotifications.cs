using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Nostation.Clock;

internal sealed class HidNotifications : IDisposable
{
    private int m_generation;
    private readonly nint m_notification;
    private readonly nint m_powerNotification;
    private readonly GCHandle m_target;

    internal int Generation => Volatile.Read(ref m_generation);
    internal AutoResetEvent Changed { get; } = new(false);

    internal unsafe HidNotifications()
    {
        Native.HidD_GetHidGuid(out Guid guid);
        Native.NotificationFilter filter = new Native.NotificationFilter
        {
            Size = (uint)sizeof(Native.NotificationFilter),
            FilterType = Native.DeviceInterfaceFilter,
            InterfaceGuid = guid
        };

        m_target = GCHandle.Alloc(this);
        nint context = GCHandle.ToIntPtr(m_target);
        try
        {
            uint result = Native.CM_Register_Notification(in filter, context, &OnNotification, out m_notification);
            if (result != Native.ConfigurationSuccess)
            {
                throw new IOException($"Cannot register USB connection notifications (0x{result:X}).");
            }

            Native.PowerSubscription subscription = new Native.PowerSubscription
            {
                Callback = &OnPowerNotification,
                Context = context
            };
            result = Native.PowerRegisterSuspendResumeNotification(Native.CallbackNotification, in subscription, out m_powerNotification);
            if (result != Native.ConfigurationSuccess)
            {
                throw new IOException($"Cannot register resume notifications (0x{result:X}).");
            }
        }
        catch
        {
            if (m_notification != 0)
            {
                Native.CM_Unregister_Notification(m_notification);
            }

            m_target.Free();
            Changed.Dispose();
            throw;
        }
    }

    internal static bool IsTargetNotification(ReadOnlySpan<byte> data) =>
        data.Length >= Native.NotificationPathOffset + sizeof(char) &&
        MemoryMarshal.Read<uint>(data) == Native.DeviceInterfaceFilter &&
        MemoryMarshal.Cast<byte, char>(data[Native.NotificationPathOffset..(data.Length - data.Length % sizeof(char))])
            .Contains(ClockProtocol.DevicePathIdentity, StringComparison.OrdinalIgnoreCase);

    private void SignalChange()
    {
        Interlocked.Increment(ref m_generation);
        Changed.Set();
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static unsafe uint OnNotification(nint notification, nint context, uint action, nint data, uint size)
    {
        if (action is Native.InterfaceArrival or Native.InterfaceRemoval && data != 0 && size <= int.MaxValue &&
            IsTargetNotification(new ReadOnlySpan<byte>((void*)data, (int)size)))
        {
            ((HidNotifications)GCHandle.FromIntPtr(context).Target!).SignalChange();
        }

        return 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint OnPowerNotification(nint context, uint type, nint setting)
    {
        if (type is Native.ResumeSuspend or Native.ResumeAutomatic)
        {
            ((HidNotifications)GCHandle.FromIntPtr(context).Target!).SignalChange();
        }

        return 0;
    }

    public void Dispose()
    {
        Native.PowerUnregisterSuspendResumeNotification(m_powerNotification);
        Native.CM_Unregister_Notification(m_notification);

        m_target.Free();
        Changed.Dispose();
    }
}
