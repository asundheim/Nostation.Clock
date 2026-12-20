using System.Buffers.Binary;

namespace Nostation.Clock;

internal static class ClockProtocol
{
    internal const ushort VendorId = 0x4D58;
    internal const ushort ProductId = 0x5748;
    internal const ushort UsagePage = 0xFF60;
    internal const ushort Usage = 0x61;
    internal const byte GetDisplayMode = 0x3A;
    internal const byte SetDateTime = 0x37;
    internal const string DevicePathIdentity = "vid_4d58&pid_5748";
    internal const string ProductName = "NOSTATION";
    internal const int MinimumReportLength = 33;
    internal const int MaximumReportLength = 1024;
    internal const int TimeoutMilliseconds = 2000;
    private const byte ReportId = 0;
    private const byte Prefix = 0xFD;
    private const byte Acknowledged = 0xAA;
    private const int ReportIdOffset = 0;
    private const int PrefixOffset = 1;
    internal const int CommandOffset = 2;
    private const int StatusOffset = 3;
    private const int DisplayModeOffset = 4;
    private const int YearOffset = 3;
    private const int MonthOffset = 5;
    private const int DayOffset = 6;
    private const int WeekdayOffset = 7;
    private const int HourOffset = 8;
    private const int MinuteOffset = 9;
    private const int SecondOffset = 10;
    private const byte Sunday = 7;
    private const byte MaximumDisplayMode = 8;

    internal static void Command(byte command, Span<byte> report)
    {
        if (report.Length < MinimumReportLength)
        {
            throw new IOException("The HID output report is too short.");
        }

        report.Clear();
        report[PrefixOffset] = Prefix;
        report[CommandOffset] = command;
    }

    internal static void DateTimeReport(DateTime time, Span<byte> report)
    {
        Command(SetDateTime, report);
        BinaryPrimitives.WriteUInt16BigEndian(report.Slice(YearOffset, sizeof(ushort)), (ushort)time.Year);

        report[MonthOffset] = (byte)time.Month;
        report[DayOffset] = (byte)time.Day;
        report[WeekdayOffset] = time.DayOfWeek == DayOfWeek.Sunday ? Sunday : (byte)time.DayOfWeek;
        report[HourOffset] = (byte)time.Hour;
        report[MinuteOffset] = (byte)time.Minute;
        report[SecondOffset] = (byte)time.Second;
    }

    internal static bool IsResponse(ReadOnlySpan<byte> report, byte command) =>
        report.Length > StatusOffset && report[ReportIdOffset] == ReportId &&
        report[PrefixOffset] == Prefix && report[CommandOffset] == command;

    internal static void ValidateResponse(ReadOnlySpan<byte> report, byte command)
    {
        if (!IsResponse(report, command) || report[StatusOffset] != Acknowledged)
        {
            throw new IOException("The device did not acknowledge the command.");
        }

        if (command == GetDisplayMode &&
            (report.Length <= DisplayModeOffset || report[DisplayModeOffset] > MaximumDisplayMode))
        {
            throw new IOException("The device returned an invalid display mode.");
        }
    }
}

