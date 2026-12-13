// ============================================================================
// [CHỨC NĂNG]: FarmWeather — Hệ thống Canh tác Nông nghiệp
// [MODULE]:    Assets/Script/Core/Farming/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Canh tác Nông nghiệp trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;
/// <summary>Calendar-driven weather; unloaded maps use the same forecast.</summary>
public sealed class FarmWeather : MonoBehaviour
{
    [Serializable] public sealed class DayWeather { public long day; public bool rain; }
    public FarmingSettings settings;
    public event Action WeatherChanged;
    public List<DayWeather> overrides=new();
    FarmGameTime clock;
    public bool IsRaining=>clock!=null&&RainOnDay((long)Math.Floor(clock.AbsoluteGameMinutes/1440));
    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    void Start(){clock=GetComponent<FarmGameTime>();clock.DayChanged+=Changed;Changed();}
    void Changed()=>WeatherChanged?.Invoke();
    public bool RainOnDay(long day)
    {
        var date=new DateTime(day*TimeSpan.TicksPerDay);
        if(new GameDate(date.Year,date.Month,date.Day).Season==SeasonType.Winter)return false;
        var entry=overrides.Find(x=>x.day==day);if(entry!=null)return entry.rain;
        unchecked { uint h=(uint)day^(uint)(settings!=null?settings.weatherSeed:271828);h^=h>>16;h*=0x7feb352d;h^=h>>15;h*=0x846ca68b;h^=h>>16;return (h%10000)/10000f<(settings!=null?settings.dailyRainChance:0); }
    }
    public void SetRain(bool rain)
    {
        if(clock==null)clock=GetComponent<FarmGameTime>();
        long day=(long)Math.Floor(clock.AbsoluteGameMinutes/1440);
        var entry=overrides.Find(x=>x.day==day);if(entry==null)overrides.Add(new DayWeather{day=day,rain=rain});else entry.rain=rain;
        Changed();FarmDungeon.DungeonPlayer.Instance?.MarkDirty();
    }
    // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
    void OnDestroy(){if(clock!=null)clock.DayChanged-=Changed;}
}
