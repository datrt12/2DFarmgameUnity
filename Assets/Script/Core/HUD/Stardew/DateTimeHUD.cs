// ============================================================================
// [CHỨC NĂNG]: HUD Đồng hồ, Ngày/Tháng & Thời tiết
// [MODULE]:    Assets/Script/Core/HUD/
// [MÔ TẢ]:     Cập nhật kim đồng hồ, giờ AM/PM, ngày trong tuần, mùa hiện tại và icon thời tiết.
// ============================================================================
using System;
using FarmGame.MenuSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmGame.HUD.Stardew
{
    /// <summary>
    /// Event-driven Stardew Valley Date, Weather, Season & 12-hour AM/PM Clock HUD.
    /// Subscribes directly to FarmGameTime and FarmWeather (zero per-frame polling).
    /// </summary>
    public sealed class DateTimeHUD : MonoBehaviour
    {
        [Header("Asset Sprites")]
        [SerializeField] private StardewHUDSprites sprites;

        [Header("UI References")]
        [SerializeField] private TMP_Text dateText;
        [SerializeField] private TMP_Text timeText;
        [SerializeField] private Image weatherIcon;
        [SerializeField] private Image seasonIcon;
        [SerializeField] private RectTransform clockHand;
        [SerializeField] private Button calendarOpenButton;

        private FarmGameTime clock;
        private FarmWeather weather;

        public string CurrentDateText => dateText != null ? dateText.text : string.Empty;
        public string CurrentTimeText => timeText != null ? timeText.text : string.Empty;

        public void ConfigureReferences(
            StardewHUDSprites spriteCatalog,
            TMP_Text dateLabel,
            TMP_Text timeLabel,
            Image weatherImg,
            Image seasonImg,
            RectTransform handRect,
            Button calBtn)
        {
            sprites = spriteCatalog;
            dateText = dateLabel;
            timeText = timeLabel;
            weatherIcon = weatherImg;
            seasonIcon = seasonImg;
            clockHand = handRect;
            calendarOpenButton = calBtn;
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
            if (calendarOpenButton != null)
            {
                calendarOpenButton.onClick.RemoveListener(HandleOpenCalendar);
                calendarOpenButton.onClick.AddListener(HandleOpenCalendar);
            }
            BindClock();
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
            if (calendarOpenButton != null)
                calendarOpenButton.onClick.RemoveListener(HandleOpenCalendar);
            UnbindClock();
        }

        public void BindClock()
        {
            var nextClock = FarmGameTime.Instance;
            if (nextClock == clock && clock != null)
            {
                RefreshAll();
                return;
            }

            UnbindClock();
            clock = nextClock;
            if (clock == null) return;

            clock.MinuteChanged += RefreshTimeAndHand;
            clock.DayChanged += RefreshDateAndIcons;
            clock.SeasonChanged += HandleSeasonChanged;
            clock.StateChanged += RefreshAll;

            weather = clock.GetComponent<FarmWeather>();
            if (weather != null) weather.WeatherChanged += RefreshWeatherIcon;

            RefreshAll();
        }

        private void UnbindClock()
        {
            if (clock != null)
            {
                clock.MinuteChanged -= RefreshTimeAndHand;
                clock.DayChanged -= RefreshDateAndIcons;
                clock.SeasonChanged -= HandleSeasonChanged;
                clock.StateChanged -= RefreshAll;
            }
            if (weather != null)
            {
                weather.WeatherChanged -= RefreshWeatherIcon;
            }
            clock = null;
            weather = null;
        }

        private void HandleLanguageChanged(GameLanguage _) => RefreshAll();
        private void HandleSeasonChanged(SeasonType _) => RefreshDateAndIcons();

        private void HandleOpenCalendar()
        {
            if (clock == null) return;
            var cal = clock.GetComponent<CalendarUI>();
            if (cal == null) return;
            if (CalendarUI.IsOpen) cal.Close();
            else cal.Open();
        }

        public void RefreshAll()
        {
            if (clock == null) return;
            RefreshDateAndIcons();
            RefreshTimeAndHand();
        }

        private void RefreshDateAndIcons()
        {
            if (clock == null) return;
            if (dateText != null)
            {
                dateText.text = FormatStardewDate(clock.Date);
            }
            if (seasonIcon != null && sprites != null)
            {
                var spr = sprites.GetSeasonSprite(clock.Season);
                if (spr != null) seasonIcon.sprite = spr;
            }
            RefreshWeatherIcon();
        }

        private void RefreshWeatherIcon()
        {
            if (clock == null || weatherIcon == null || sprites == null) return;
            bool raining = weather != null && weather.IsRaining;
            var spr = sprites.GetWeatherSprite(clock.Season, raining);
            if (spr != null) weatherIcon.sprite = spr;
        }

        private void RefreshTimeAndHand()
        {
            if (clock == null) return;
            if (timeText != null)
            {
                timeText.text = FormatStardewClock(clock.HourOfDay, clock.Minute);
            }
            if (clockHand != null)
            {
                // Stardew sun/moon semicircular dial is on the left side of the box:
                // 6:00 am points UP (0 deg), 12:00 pm points LEFT (90 deg), 6:00 pm points DOWN (180 deg).
                // Map 6:00 -> 24:00 (18 hours) smoothly across the left semicircle (0 deg -> 180 deg).
                double hour = clock.Hour;
                double shifted = hour >= 6.0 ? hour - 6.0 : hour + 18.0; // 0..24 starting at 6am
                float t = Mathf.Clamp01((float)(shifted / 18.0));
                float angleZ = Mathf.Lerp(15f, 175f, t);
                clockHand.localEulerAngles = new Vector3(0f, 0f, angleZ);
            }
        }

        public static string FormatStardewDate(GameDate date)
        {
            DayOfWeek dow = date.IsValid ? new DateTime(date.year, date.month, date.day).DayOfWeek : DayOfWeek.Monday;
            if (LocalizationManager.CurrentLanguage == GameLanguage.Vietnamese)
            {
                string viDay = dow switch
                {
                    DayOfWeek.Monday => "T2.",
                    DayOfWeek.Tuesday => "T3.",
                    DayOfWeek.Wednesday => "T4.",
                    DayOfWeek.Thursday => "T5.",
                    DayOfWeek.Friday => "T6.",
                    DayOfWeek.Saturday => "T7.",
                    _ => "CN."
                };
                return $"{viDay} {date.day}";
            }

            string enDay = dow switch
            {
                DayOfWeek.Monday => "Mon.",
                DayOfWeek.Tuesday => "Tue.",
                DayOfWeek.Wednesday => "Wed.",
                DayOfWeek.Thursday => "Thu.",
                DayOfWeek.Friday => "Fri.",
                DayOfWeek.Saturday => "Sat.",
                _ => "Sun."
            };
            return $"{enDay} {date.day}";
        }

        public static string FormatStardewClock(int hour24, int minute)
        {
            string period = hour24 >= 12 ? "pm" : "am";
            int hour12 = hour24 % 12;
            if (hour12 == 0) hour12 = 12;
            return $"{hour12}:{minute:00} {period}";
        }
    }
}
