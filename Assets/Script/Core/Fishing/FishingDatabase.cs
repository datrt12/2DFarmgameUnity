// ============================================================================
// [CHỨC NĂNG]: Cơ sở dữ liệu 24 Loài Cá & Hải sản
// [MODULE]:    Assets/Script/Core/Fishing/
// [MÔ TẢ]:     Lưu danh sách cá theo mùa, độ khó, kích thước, tỷ lệ rương báu và vật phẩm thưởng.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmGame.Fishing
{
    public enum FishBehaviorType
    {
        Smooth = 0,
        Mixed = 1,
        Sinker = 2,
        Floater = 3,
        Dart = 4
    }

    public enum FishRarity
    {
        Common = 0,
        Uncommon = 1,
        Rare = 2,
        Legendary = 3,
        Seafood = 4,
        Trash = 5
    }

    [Serializable]
    public sealed class FishEntry
    {
        public string fishId;
        public string displayName;
        public ItemData item;
        public FishRarity rarity = FishRarity.Common;
        public FishBehaviorType behavior = FishBehaviorType.Mixed;
        [Range(10, 95)] public int difficulty = 30;
        [Min(5)] public int minSizeCm = 15;
        [Min(5)] public int maxSizeCm = 45;

        [Header("Availability")]
        public bool spring = true;
        public bool summer = true;
        public bool autumn = true;
        public bool winter = true;
        public bool requireRain = false;
        [Range(0, 24)] public int minHour = 0;
        [Range(0, 24)] public int maxHour = 24;

        [Min(0.05f)] public float weight = 1f;
        [Tooltip("Instant catch without minigame (used for Seaweed / Algae / Trash).")]
        public bool skipMinigame = false;

        public bool IsRareOrLegendary => rarity == FishRarity.Rare || rarity == FishRarity.Legendary;

        public bool IsAvailable(SeasonType season, int hour, bool isRaining)
        {
            bool seasonOk = season switch
            {
                SeasonType.Spring => spring,
                SeasonType.Summer => summer,
                SeasonType.Autumn => autumn,
                SeasonType.Winter => winter,
                _ => true
            };
            if (!seasonOk) return false;
            if (requireRain && !isRaining) return false;

            int h = Mathf.Clamp(hour, 0, 23);
            if (minHour <= maxHour)
            {
                if (h < minHour || h >= maxHour) return false;
            }
            else
            {
                // Wraps past midnight (e.g. 18..2)
                if (h < minHour && h >= maxHour) return false;
            }
            return true;
        }

        public int RollSizeCm(float? deterministicRoll = null)
        {
            int lo = Mathf.Max(5, minSizeCm);
            int hi = Mathf.Max(lo, maxSizeCm);
            if (deterministicRoll.HasValue)
                return Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(lo, hi, Mathf.Clamp01(deterministicRoll.Value))), lo, hi);
            return UnityEngine.Random.Range(lo, hi + 1);
        }

        public string GetRarityLabel() => rarity switch
        {
            FishRarity.Common => "Thường",
            FishRarity.Uncommon => "Khá hiếm",
            FishRarity.Rare => "Quý hiếm",
            FishRarity.Legendary => "Huyền thoại",
            FishRarity.Seafood => "Hải sản",
            FishRarity.Trash => "Tảo / Rong",
            _ => ""
        };
    }

    /// <summary>
    /// Central Stardew-style Fishing catalog: holds all fish/seafood entries (season, weather, time, difficulty),
    /// extracted Stardew minigame UI sprites, and weighted catch selection logic.
    /// </summary>
    [CreateAssetMenu(fileName = "FishingDatabase", menuName = "FarmGame/Fishing/Fishing Database")]
    public sealed class FishingDatabase : ScriptableObject
    {
        public const string ResourcePath = "FishingDatabase";

        [Header("Fish & Seafood Catalog")]
        public List<FishEntry> entries = new();

        [Header("Stardew Minigame & World UI Sprites (from LooseSprites/Cursors..png)")]
        public Sprite bambooBarFrame;
        public Sprite greenCatchBar;
        public Sprite fishIcon;
        public Sprite rareFishIcon;
        public Sprite bobberSprite;
        public Sprite treasureChestSprite;
        public Sprite hitBannerSprite;

        [Header("Osu!mania 4K Minigame Database")]
        public FishingManiaDatabase maniaDatabase;

        [Header("Audio")]
        public AudioClip castClip;
        public AudioClip splashClip;
        public AudioClip biteClip;
        public AudioClip catchSuccessClip;
        public AudioClip escapeClip;

        [Header("Gameplay Tuning")]
        [Min(0)] public int castStaminaCost = 4;
        [Min(0.5f)] public float minCastDistance = 1.4f;
        [Min(1.5f)] public float maxCastDistance = 5.4f;
        [Min(0.5f)] public float minBiteWaitSeconds = 1.6f;
        [Min(1.0f)] public float maxBiteWaitSeconds = 4.2f;
        [Min(0.5f)] public float biteReactionWindow = 1.45f;
        [Range(0f, 1f)] public float baseTreasureChance = 0.16f;
        [Min(10)] public int treasureGoldMin = 60;
        [Min(20)] public int treasureGoldMax = 180;

        private static FishingDatabase cachedDefault;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() => cachedDefault = null;

        public static FishingDatabase LoadDefault()
        {
            if (cachedDefault == null)
                cachedDefault = Resources.Load<FishingDatabase>(ResourcePath);
            return cachedDefault;
        }

        public FishEntry FindById(string fishId)
        {
            if (entries == null || string.IsNullOrEmpty(fishId)) return null;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i] != null && string.Equals(entries[i].fishId, fishId, StringComparison.Ordinal))
                    return entries[i];
            return null;
        }

        public List<FishEntry> GetEligibleEntries(SeasonType season, int hour, bool isRaining)
        {
            var result = new List<FishEntry>();
            if (entries == null) return result;

            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e != null && e.item != null && e.weight > 0f && e.IsAvailable(season, hour, isRaining))
                    result.Add(e);
            }

            // Safety fallback: never return empty list if database has any valid item
            if (result.Count == 0)
            {
                for (int i = 0; i < entries.Count; i++)
                    if (entries[i] != null && entries[i].item != null)
                        result.Add(entries[i]);
            }
            return result;
        }

        public FishEntry PickCatch(
            SeasonType season,
            int hour,
            bool isRaining,
            float rareBonusChance = 0f,
            float castPowerNormalized = 0.5f,
            float? deterministicRoll = null)
        {
            var eligible = GetEligibleEntries(season, hour, isRaining);
            if (eligible.Count == 0) return null;

            float clampedRare = Mathf.Clamp01(rareBonusChance);
            float powerBoost = Mathf.Clamp01(castPowerNormalized);

            float totalWeight = 0f;
            float[] weights = new float[eligible.Count];
            for (int i = 0; i < eligible.Count; i++)
            {
                var e = eligible[i];
                float w = Mathf.Max(0.05f, e.weight);
                if (e.rarity == FishRarity.Rare)
                    w *= 1f + clampedRare * 2.0f + powerBoost * 0.45f;
                else if (e.rarity == FishRarity.Legendary)
                    w *= 1f + clampedRare * 2.5f + powerBoost * 0.60f;
                else if (e.rarity == FishRarity.Trash)
                    w *= Mathf.Lerp(1.15f, 0.45f, powerBoost);

                weights[i] = w;
                totalWeight += w;
            }

            float roll = (deterministicRoll.HasValue ? Mathf.Clamp01(deterministicRoll.Value) : UnityEngine.Random.value) * totalWeight;
            float acc = 0f;
            for (int i = 0; i < eligible.Count; i++)
            {
                acc += weights[i];
                if (roll <= acc) return eligible[i];
            }
            return eligible[eligible.Count - 1];
        }
    }
}
