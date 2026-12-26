using System.Text.Json.Serialization;
namespace Patro.Core;

public sealed class YearData
{
    [JsonPropertyName("last_updated_at")] public required long LastUpdatedAt { get; init; }
    [JsonPropertyName("data")] public required List<MonthData> Data { get; init; }
    public DayData? FindDay(NepaliDate date) => NepaliCalendar.ToGregorian(date) is null ? null :
        Data.FirstOrDefault(m => m.Month == date.Month)?.Days.FirstOrDefault(d => int.TryParse(d.DayInEn, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int day) && day == date.Day);
}
public sealed class MonthData
{
    [JsonPropertyName("month")] public required int Month { get; init; }
    [JsonPropertyName("days")] public required List<DayData> Days { get; init; }
}
public sealed class DayData
{
    [JsonPropertyName("isHoliday")] public required bool IsHoliday { get; init; }
    private string eventText = "";
    [JsonPropertyName("event")] public string Event { get => eventText; init => eventText = value ?? ""; }
    [JsonPropertyName("tithi")] public string? Tithi { get; init; }
    [JsonPropertyName("day")] public required string Day { get; init; }
    [JsonPropertyName("dayInEn")] public required string DayInEn { get; init; }
    [JsonPropertyName("en")] public required string En { get; init; }
}
