// ============================================================================
// [CHỨC NĂNG]: GameDate — Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene) trong dự án FarmGame.
// ============================================================================
using System;

/// <summary>Gregorian dates, years 1..9999. No dependency on the operating system clock.</summary>
[Serializable]
public struct GameDate : IEquatable<GameDate>
{
    public int year, month, day;
    public GameDate(int year, int month, int day)
    {
        var validated = new DateTime(year, month, day);
        this.year = validated.Year; this.month = validated.Month; this.day = validated.Day;
    }
    public bool IsValid => year >= 1 && year <= 9999 && month >= 1 && month <= 12 && day >= 1 && day <= DaysInMonth(year, month);
    public static bool IsLeapYear(int year) => DateTime.IsLeapYear(year);
    public static int DaysInMonth(int year, int month) => DateTime.DaysInMonth(year, month);
    public int MondayIndex => ((int)new DateTime(year, month, day).DayOfWeek + 6) % 7;
    public GameDate NextDay() { var d = new DateTime(year, month, day).AddDays(1); return new GameDate(d.Year,d.Month,d.Day); }
    public SeasonType Season => month >= 1 && month <= 3 ? SeasonType.Spring : month >= 4 && month <= 6 ? SeasonType.Summer : month >= 7 && month <= 9 ? SeasonType.Autumn : SeasonType.Winter;
    private static readonly string[] Weekdays = { "THỨ HAI", "THỨ BA", "THỨ TƯ", "THỨ NĂM", "THỨ SÁU", "THỨ BẢY", "CHỦ NHẬT" };
    public string WeekdayName => Weekdays[MondayIndex];
    public static string SeasonName(SeasonType season) => season == SeasonType.Spring ? "MÙA XUÂN" : season == SeasonType.Summer ? "MÙA HÈ" : season == SeasonType.Autumn ? "MÙA THU" : "MÙA ĐÔNG";
    public bool Equals(GameDate other) => year == other.year && month == other.month && day == other.day;
    public override bool Equals(object obj) => obj is GameDate other && Equals(other);
    public override int GetHashCode() => (year * 13 + month) * 32 + day;
    public override string ToString() => $"{day:00}/{month:00}/{year:0000}";
}

[Serializable]
public sealed class GameTimeState
{
    public GameDate date;
    public int hour, minute;
    public double minuteFraction, totalGrowthSeconds;
    public float realSecondsPerGameMinute = 1;
    public bool paused;
}
