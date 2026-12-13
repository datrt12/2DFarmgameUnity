// ============================================================================
// [CHỨC NĂNG]: GameTimeUI — Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene)
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Thế giới (Thời gian, Mùa, Rừng, Thị trấn, Scene) trong dự án FarmGame.
// ============================================================================
using TMPro;
using UnityEngine;

/// <summary>Event-driven text; analog hands and atmosphere remain in FarmTimePresentation.</summary>
public sealed class GameTimeUI : MonoBehaviour
{
    public TMP_Text dateLabel, seasonLabel, timeLabel;
    private FarmGameTime clock;
    // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
    private void OnEnable() { Bind(); }
    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    private void Start() { Bind(); }
    private void Bind()
    {
        if(clock!=null)return;
        clock=FarmGameTime.Instance;
        if(clock==null)return;
        clock.MinuteChanged += RefreshTime;
        clock.DayChanged += RefreshDate;
        Refresh();
    }
    public void Refresh()
    {
        if(clock==null)return;
        RefreshDate();
        RefreshTime();
    }
    private void RefreshDate()
    {
        dateLabel.text = clock.Date.WeekdayName + "  " + clock.Date;
        seasonLabel.text = GameDate.SeasonName(clock.Season) + "   [L] Lịch";
    }
    private void RefreshTime() => timeLabel.text = clock.ClockText;
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    private void OnDisable()
    {
        if (clock == null) return;
        clock.MinuteChanged -= RefreshTime;
        clock.DayChanged -= RefreshDate;
        clock = null;
    }
}
