// ============================================================================
// [CHỨC NĂNG]: StardewHUDSprites — Giao diện HUD Thông tin Người chơi
// [MODULE]:    Assets/Script/Core/HUD/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Giao diện HUD Thông tin Người chơi trong dự án FarmGame.
// ============================================================================
using UnityEngine;

namespace FarmGame.HUD.Stardew
{
    /// <summary>
    /// Holds pixel-perfect HUD sprites extracted directly from
    /// Assets/Titemap/Stardew valley/LooseSprites/Cursors..png.
    /// </summary>
    [CreateAssetMenu(fileName = "StardewHUDSprites", menuName = "FarmGame/HUD/Stardew HUD Sprites")]
    public sealed class StardewHUDSprites : ScriptableObject
    {
        [Header("Main Clock & Gold Frame")]
        public Sprite dayTimeMoneyBox;
        public Sprite clockHandArrow;
        public Sprite questBadge;

        [Header("Weather Icons (12x8)")]
        public Sprite weatherSunny;
        public Sprite weatherRainy;
        public Sprite weatherStorm;
        public Sprite weatherSpringWind;
        public Sprite weatherAutumnWind;
        public Sprite weatherSnow;

        [Header("Season Icons (12x8)")]
        public Sprite seasonSpring;
        public Sprite seasonSummer;
        public Sprite seasonAutumn;
        public Sprite seasonWinter;

        [Header("Vertical Vital Bars (12x56)")]
        public Sprite energyBarFrame;
        public Sprite healthBarFrame;

        [Header("Stardew 9-Slice Decorative HUD Frames")]
        public Sprite woodFrame9Slice;
        public Sprite parchmentFrame9Slice;
        public Sprite scrollPlaque9Slice;

        public Sprite GetSeasonSprite(SeasonType season)
        {
            return season switch
            {
                SeasonType.Spring => seasonSpring,
                SeasonType.Summer => seasonSummer,
                SeasonType.Autumn => seasonAutumn,
                SeasonType.Winter => seasonWinter,
                _ => seasonSpring
            };
        }

        public Sprite GetWeatherSprite(SeasonType season, bool isRaining)
        {
            if (season == SeasonType.Winter)
                return weatherSnow != null ? weatherSnow : weatherSunny;
            if (isRaining)
                return weatherRainy != null ? weatherRainy : weatherSunny;
            return weatherSunny;
        }
    }
}
