using System.Diagnostics;
using System.Security.Principal;
using Microsoft.Win32;

namespace Nostation.Clock;

internal static class Program
{
    private const string AppName = "Nostation.Clock";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private const string UninstallCommand = "--uninstall";
    private const string WatchCommand = "--watch";

    private const string StopSignal = "stop";
    private const string WatcherMutex = "watcher";

    private const string LocalObjectPrefix = @"Local\";

    private const int StopPollMilliseconds = 100;
    private const int IdleWaitMilliseconds = 60_000;
    private const int RetryWaitMilliseconds = 3_000;
    private const int ResumeGraceMilliseconds = 15_000;
    private const int ClockChangeThresholdSeconds = 5;
    private const int DeviceCapacity = 10;
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan SyncInterval = TimeSpan.FromMinutes(30);

    private static string ObjectName(string kind)
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        return $"{LocalObjectPrefix}{AppName}.{identity.User?.Value}.{kind}";
    }

    private static int Main(string[] args)
    {
        try
        {
            if (args.Length == 1 && args[0] == UninstallCommand)
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
                key?.DeleteValue(AppName, throwOnMissingValue: false);
                Stop();

                return 0;
            }
            if (args.Length == 0)
            {
                string executable = Environment.ProcessPath ?? throw new IOException();
                using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey);
                key.SetValue(AppName, "\"" + executable + "\" " + WatchCommand);
            }
            else if (args.Length != 1 || args[0] != WatchCommand)
            {
                return 1;
            }

            Watch();
            return 0;
        }
        catch
        {
            return 1;
        }
    }

    private static void Stop()
    {
        if (!EventWaitHandle.TryOpenExisting(ObjectName(StopSignal), out EventWaitHandle? signal))
        {
            return;
        }

        using (signal)
        {
            signal.Set();
        }

        Stopwatch timer = Stopwatch.StartNew();
        while (EventWaitHandle.TryOpenExisting(ObjectName(StopSignal), out signal))
        {
            signal.Dispose();
            if (timer.Elapsed >= StopTimeout)
            {
                throw new IOException();
            }

            Thread.Sleep(StopPollMilliseconds);
        }
    }

    private static void Watch()
    {
        using Mutex mutex = new Mutex(initiallyOwned: false, ObjectName(WatcherMutex));
        try
        {
            if (!mutex.WaitOne(0))
            {
                return;
            }
        }
        catch (AbandonedMutexException)
        {
        }

        try
        {
            using HidNotifications notifications = new HidNotifications();
            using EventWaitHandle stop = new EventWaitHandle(false, EventResetMode.ManualReset, ObjectName(StopSignal));
            WaitHandle[] signals = [stop, notifications.Changed];

            Span<HidDevice> devices = stackalloc HidDevice[DeviceCapacity];
            int deviceCount = 0;

            Stopwatch timer = Stopwatch.StartNew();
            TimeSpan previous = timer.Elapsed;
            DateTime previousUtc = DateTime.UtcNow;
            int previousOffset = (int)Math.Round((Native.LocalTime() - previousUtc).TotalMinutes);
            int previousGeneration = notifications.Generation;
            TimeSpan nextSync = TimeSpan.Zero;

            bool rescan = true;
            int waitMilliseconds = IdleWaitMilliseconds;
            while (!stop.WaitOne(0))
            {
                TimeSpan now = timer.Elapsed;
                DateTime utc = DateTime.UtcNow;
                int offset = (int)Math.Round((Native.LocalTime() - utc).TotalMinutes);
                TimeSpan gap = now - previous;
                int generation = notifications.Generation;
                if (generation != previousGeneration)
                {
                    rescan = true;
                }

                if (rescan || gap.TotalMilliseconds > waitMilliseconds + ResumeGraceMilliseconds ||
                    Math.Abs(((utc - previousUtc) - gap).TotalSeconds) >= ClockChangeThresholdSeconds ||
                    offset != previousOffset)
                {
                    nextSync = TimeSpan.Zero;
                }

                previous = now;
                previousUtc = utc;
                previousOffset = offset;
                previousGeneration = generation;

                try
                {
                    if (rescan)
                    {
                        deviceCount = HidDevice.Find(devices);
                        rescan = deviceCount == 0;
                    }
                    if (now >= nextSync)
                    {
                        for (int index = 0; index < deviceCount; index++)
                        {
                            if (stop.WaitOne(0))
                            {
                                break;
                            }

                            devices[index].Synchronize();
                        }

                        nextSync = timer.Elapsed + SyncInterval;
                    }

                    waitMilliseconds = IdleWaitMilliseconds;
                }
                catch
                {
                    rescan = true;
                    waitMilliseconds = RetryWaitMilliseconds;
                }

                WaitHandle.WaitAny(signals, waitMilliseconds);
            }
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }
}
