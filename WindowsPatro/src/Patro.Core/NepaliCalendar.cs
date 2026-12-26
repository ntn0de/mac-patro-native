using System.Globalization;
namespace Patro.Core;

public readonly record struct NepaliDate(int Year, int Month, int Day);

public static class NepaliCalendar
{
    // Active Swift encoding, not the retained reference table.
    private static readonly int[] Encoded = [5315258,5314490,9459438,8673005,5315258,5315066,9459438,8673005,5315258,5314298,9459438,5327594,5315258,5314298,9459438,5327594,5315258,5314286,9459438,5315306,5315258,5314286,8673006,5315306,5315258,5265134,8673006,5315258,5315258,9459438,8673005,5315258,5314298,9459438,8673005,5315258,5314298,9459438,8473322,5315258,5314298,9459438,5327594,5315258,5314298,9459438,5327594,5315258,5314286,8673006,5315306,5315258,5265134,8673006,5315306,5315258,9459438,8673005,5315258,5314490,9459438,8673005,5315258,5314298,9459438,8473325,5315258,5314298,9459438,5327594,5315258,5314298,9459438,5327594,5315258,5314286,9459438,5315306,5315258,5265134,8673006,5315306,5315258,5265134,8673006,5315258,5314490,9459438,8673005,5315258,5314298,9459438,8669933,5315258,5314298,9459438,8473322,5315258,5314298,9459438,5327594,5315258,5314286,9459438,5315306,5315258,5265134,8673006,5315306,5315258,5265134,8673006,5315258,5315258,5527226,5528046,5527277,5528250,5528057,5527277,5527277];
    public const int MinYear = 1970;
    public static int MaxYear => MinYear + Encoded.Length - 1;
    private static readonly DateOnly Epoch = new(1913, 4, 13);
    private static readonly string[] Months = ["वैशाख", "जेठ", "असार", "साउन", "भदौ", "असोज", "कार्तिक", "मंसिर", "पुस", "माघ", "फागुन", "चैत"];
    private static readonly string[] Weekdays = ["आइतबार", "सोमबार", "मङ्गलबार", "बुधबार", "बिहिबार", "शुक्रबार", "शनिबार"];
    public static int? DaysInMonth(int year, int month) => year < MinYear || year > MaxYear || month < 1 || month > 12
        ? null : 29 + ((Encoded[year - MinYear] >> ((month - 1) * 2)) & 3);
    public static DateOnly? ToGregorian(NepaliDate date)
    {
        if (DaysInMonth(date.Year, date.Month) is not int length || date.Day < 1 || date.Day > length) return null;
        int days = date.Day - 1;
        for (int year = MinYear; year <= date.Year; year++)
            for (int month = 1; month <= (year == date.Year ? date.Month - 1 : 12); month++)
                days += DaysInMonth(year, month)!.Value;
        return Epoch.AddDays(days);
    }
    public static NepaliDate? FromGregorian(DateOnly date)
    {
        int days = date.DayNumber - Epoch.DayNumber;
        if (days < 0) return null;
        for (int year = MinYear; year <= MaxYear; year++)
            for (int month = 1; month <= 12; month++)
            {
                int length = DaysInMonth(year, month)!.Value;
                if (days < length) return new(year, month, days + 1);
                days -= length;
            }
        return null;
    }
    public static NepaliDate? Today(DateTimeOffset? instant = null) => FromGregorian(DateOnly.FromDateTime(
        TimeZoneInfo.ConvertTime(instant ?? DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(OperatingSystem.IsWindows() ? "Nepal Standard Time" : "Asia/Kathmandu")).DateTime));
    public static string Digits(int value) => string.Concat(value.ToString(CultureInfo.InvariantCulture).Select(c => c is >= '0' and <= '9' ? (char)('०' + c - '0') : c));
    public static string MonthName(int month) => month is >= 1 and <= 12 ? Months[month - 1] : "";
    public static string Format(NepaliDate date) => ToGregorian(date) is DateOnly day
        ? $"{Weekdays[(int)day.DayOfWeek]} {Digits(date.Day)}, {MonthName(date.Month)} {Digits(date.Year)}" : "";
}
