// ============================================================================
// [CHỨC NĂNG]: Đồng hồ Thời gian & Chu kỳ 4 Mùa
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Tính toán phút/giờ/ngày/tháng/năm và phát sự kiện MinuteChanged, DayChanged, SeasonChanged.
// ============================================================================
using System;
using UnityEngine;

/// <summary>The sole persistent game clock. Existing crop APIs remain supported.</summary>
[DefaultExecutionOrder(-1000)]
public sealed class FarmGameTime : MonoBehaviour
{
    public static FarmGameTime Instance { get; private set; }
    [SerializeField] private GameDate startingDate = new GameDate(2026,3,1);
    [SerializeField, Range(0,23)] private int startingHour = 6;
    [SerializeField, Range(0,59)] private int startingMinute;
    [SerializeField, Min(.01f)] private float realSecondsPerGameMinute = 1;
    [SerializeField] private bool paused;
    private double fraction;
    private int hour, minute;
    public GameDate Date { get; private set; }
    public int Day => Date.day;
    public int Minute => minute;
    public int HourOfDay => hour;
    public double Hour => hour + (minute + fraction) / 60;
    public SeasonType Season => Date.Season;
    public bool IsPaused => paused;
    public bool IsNight => hour < 6 || hour >= 18;
    public float GrowthMultiplier => IsNight ? 1.2f : 1f;
    public double TotalGrowthSeconds { get; private set; }
    public double AbsoluteGameMinutes => new DateTime(Date.year,Date.month,Date.day).Ticks / (double)TimeSpan.TicksPerMinute + hour*60 + minute + fraction;
    public event Action<double> GameMinutesAdvanced;
    public string ClockText => $"{hour:00}:{minute:00}";
    public string Period => hour < 6 ? "Ban đêm" : hour < 11 ? "Buổi sáng" : hour < 14 ? "Buổi trưa" : hour < 18 ? "Buổi chiều" : hour < 21 ? "Buổi tối" : "Ban đêm";
    public float RealSecondsPerGameMinute
    {
        get => realSecondsPerGameMinute;
        set { if (float.IsNaN(value) || float.IsInfinity(value) || value < .01f) throw new ArgumentOutOfRangeException(nameof(value)); realSecondsPerGameMinute = value; }
    }
    public event Action MinuteChanged, HourChanged, DayChanged, MonthChanged, YearChanged, StateChanged;
    public event Action<SeasonType> SeasonChanged;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => Instance = null;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        var prefab = Resources.Load<GameObject>("FarmTimeSystem");
        if (prefab != null && Instance == null) Instantiate(prefab);
    }
    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this; DontDestroyOnLoad(gameObject);
        Date = startingDate.IsValid ? startingDate : new GameDate(2026,3,1);
        hour = Mathf.Clamp(startingHour,0,23); minute = Mathf.Clamp(startingMinute,0,59);
    }
    private void OnValidate() { if (float.IsNaN(realSecondsPerGameMinute) || float.IsInfinity(realSecondsPerGameMinute)) realSecondsPerGameMinute=1; realSecondsPerGameMinute=Mathf.Max(.01f,realSecondsPerGameMinute); }
    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    private void Update()
    {
        if (FarmGame.MenuSystem.UIStateManager.IsMainMenuScene) return;
        Advance(Time.deltaTime);
    }
    public void Pause() => paused = true;
    public void Resume() => paused = false;
    /// <summary>
    /// Advances exactly one calendar day to the specified morning hour (default 06:00),
    /// firing GameMinutesAdvanced once for overnight crop growth BEFORE firing DayChanged/MonthChanged/YearChanged/SeasonChanged.
    /// Guarantees Day increments strictly once and crops grow exactly once per night.
    /// </summary>
    public double AdvanceToNextMorning(int wakeHour = 6)
    {
        wakeHour = Mathf.Clamp(wakeHour, 0, 23);
        var oldDate = Date;
        int oldHour = hour;
        double currentMinutesOfDay = hour * 60.0 + minute + fraction;
        double overnightGameMinutes = (1440.0 - currentMinutesOfDay) + wakeHour * 60.0;
        if (overnightGameMinutes < 60.0) overnightGameMinutes = 60.0;

        double rate = Math.Max(.01, realSecondsPerGameMinute);
        TotalGrowthSeconds += overnightGameMinutes * rate;
        // Fire crop growth BEFORE DayChanged so yesterday's watered soil applies its wet bonus overnight
        GameMinutesAdvanced?.Invoke(overnightGameMinutes);

        Date = oldDate.NextDay();
        hour = wakeHour;
        minute = 0;
        fraction = 0;
        Notify(oldDate, oldHour);
        return overnightGameMinutes;
    }
    /// <summary>Scaled gameplay seconds; paused clocks ignore advances. Growth remains measured in gameplay seconds.</summary>
    public void Advance(double seconds)
    {
        if (paused || seconds <= 0 || double.IsNaN(seconds) || double.IsInfinity(seconds)) return;
        while (seconds > 0)
        {
            double rate = Math.Max(.01,realSecondsPerGameMinute);
            double step = Math.Min(seconds, (1-fraction)*rate);
            TotalGrowthSeconds += step * (IsNight ? 1.2 : 1);
            GameMinutesAdvanced?.Invoke(step/rate);
            fraction += step/rate; seconds -= step;
            if (fraction < 1-1e-10) break;
            fraction=0;
            var oldDate=Date; int oldHour=hour;
            if (++minute == 60)
            {
                minute=0;
                if (++hour == 24)
                {
                    hour=0;
                    if (Date.year==9999 && Date.month==12 && Date.day==31) { hour=23; minute=59; paused=true; StateChanged?.Invoke(); return; }
                    Date=Date.NextDay();
                }
            }
            Notify(oldDate,oldHour);
            if (paused) break;
        }
    }
    private void Notify(GameDate previous,int previousHour)
    {
        if (previous.year!=Date.year) YearChanged?.Invoke();
        if (previous.year!=Date.year || previous.month!=Date.month) MonthChanged?.Invoke();
        if (!previous.Equals(Date)) DayChanged?.Invoke();  // Kích hoạt vòng lặp qua ngày (cây lớn, thú sinh sản phẩm, rèn xong)
        if (previous.Season!=Season) SeasonChanged?.Invoke(Season);  // Kích hoạt đổi mùa trên bản đồ và cây trồng
        if (previousHour!=hour || !previous.Equals(Date)) HourChanged?.Invoke();
        MinuteChanged?.Invoke(); StateChanged?.Invoke();  // Cập nhật đồng hồ HUD từng phút
    }
    public GameTimeState ExportState() => new GameTimeState { date=Date,hour=hour,minute=minute,minuteFraction=fraction,totalGrowthSeconds=TotalGrowthSeconds,realSecondsPerGameMinute=realSecondsPerGameMinute,paused=paused };
    /// <summary>Validate before changing anything. Restore at the same time as crop state to preserve growth baselines.</summary>
    public void ImportState(GameTimeState state)
    {
        if (state==null || !state.date.IsValid || state.hour<0 || state.hour>23 || state.minute<0 || state.minute>59 || double.IsNaN(state.minuteFraction) || state.minuteFraction<0 || state.minuteFraction>=1 || double.IsNaN(state.totalGrowthSeconds) || double.IsInfinity(state.totalGrowthSeconds) || state.totalGrowthSeconds<0 || float.IsNaN(state.realSecondsPerGameMinute) || float.IsInfinity(state.realSecondsPerGameMinute) || state.realSecondsPerGameMinute<.01f) throw new ArgumentException("Invalid game time state.");
        var previous=Date; int previousHour=hour;
        Date=state.date; hour=state.hour; minute=state.minute; fraction=state.minuteFraction;
        TotalGrowthSeconds=state.totalGrowthSeconds; realSecondsPerGameMinute=state.realSecondsPerGameMinute; paused=state.paused;
        Notify(previous,previousHour);
    }
    // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
    private void OnDestroy() { if (Instance==this) Instance=null; }
}
