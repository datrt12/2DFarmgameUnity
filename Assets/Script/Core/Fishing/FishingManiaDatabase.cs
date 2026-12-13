// ============================================================================
// [CHỨC NĂNG]: FishingManiaDatabase — Cơ sở dữ liệu Skin & Beatmap Câu cá 4K
// [MODULE]:    Assets/Script/Core/Fishing/
// [MÔ TẢ]:     ScriptableObject độc lập (cùng tên file để Unity gắn đúng MonoScript GUID khi build exe),
//              lưu skin VASD 4K, hitsound và toàn bộ biểu đồ nốt nhạc + AudioClip Osu!mania.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;

namespace FarmGame.Fishing
{
    /// <summary>
    /// Stores the extracted VASD 4K mania skin sprites, clean hitsound clips,
    /// and all parsed 4K beatmap charts (native 4K + auto-converted Standard->4K).
    /// </summary>
    [CreateAssetMenu(fileName = "FishingManiaDatabase", menuName = "FarmGame/Fishing/Fishing Mania Database")]
    public sealed class FishingManiaDatabase : ScriptableObject
    {
        public const string ResourcePath = "FishingManiaDatabase";

        [Header("VASD 4K Skin Sprites")]
        public Sprite noteOuter;         // D & K (purple 11.png)
        public Sprite noteInner;         // F & J (silver 11s.png)
        public Sprite noteHoldHead;      // Hold head (yellow 5.png)
        public Sprite noteHoldBody;      // Hold body (9-sliced cropped holdbody0.png)
        public Sprite receptorIdle;      // Circular idle ring (r10@2x)
        public Sprite receptorPressed;   // Circular pressed ring (r10as@2x)

        [Header("Judgement Sprites")]
        public Sprite judge300g;
        public Sprite judge300;
        public Sprite judge200;
        public Sprite judge100;
        public Sprite judge50;
        public Sprite judgeMiss;

        [Header("Combo Digits (0-9)")]
        public Sprite[] comboDigits = new Sprite[10];

        [Header("Hitsound Audio")]
        public AudioClip hitNormalClip;
        public AudioClip missClip;

        [Header("Parsed 4K Beatmaps")]
        public List<ManiaChartEntry> charts = new();

        private static FishingManiaDatabase cachedDefault;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() => cachedDefault = null;

        public static FishingManiaDatabase LoadDefault()
        {
            if (cachedDefault == null)
                cachedDefault = Resources.Load<FishingManiaDatabase>(ResourcePath);
            return cachedDefault;
        }

        /// <summary>
        /// Picks a beatmap chart whose NPS matches the hooked fish's difficulty (10..95) & rarity.
        /// </summary>
        public ManiaChartEntry PickChartForFish(FishEntry fish, int? deterministicIndex = null)
        {
            if (charts == null || charts.Count == 0)
                return null;

            int diff = fish != null ? Mathf.Clamp(fish.difficulty, 10, 95) : 30;

            float minNps, maxNps;
            if (diff <= 34)
            {
                // Common / easy fish: chill 1.2 - 4.2 NPS
                minNps = 1.0f;
                maxNps = 4.3f;
            }
            else if (diff <= 54)
            {
                // Uncommon / Seafood: medium 2.8 - 7.5 NPS
                minNps = 2.6f;
                maxNps = 7.6f;
            }
            else if (diff <= 74)
            {
                // Rare fish: exciting 6.0 - 12.2 NPS (native 4K mania shine here!)
                minNps = 5.8f;
                maxNps = 12.2f;
            }
            else
            {
                // Legendary fish: intense 10.5 - 18.0 NPS
                minNps = 10.5f;
                maxNps = 20.0f;
            }

            var eligible = new List<ManiaChartEntry>();
            for (int i = 0; i < charts.Count; i++)
            {
                var c = charts[i];
                if (c == null || c.notes == null || c.notes.Count < 10) continue;
                if (c.averageNps >= minNps && c.averageNps <= maxNps)
                    eligible.Add(c);
            }

            if (eligible.Count == 0)
            {
                // Closest NPS fallback
                float targetNps = (minNps + maxNps) * 0.5f;
                ManiaChartEntry best = charts[0];
                float bestDist = float.MaxValue;
                for (int i = 0; i < charts.Count; i++)
                {
                    var c = charts[i];
                    if (c == null || c.notes == null || c.notes.Count < 10) continue;
                    float d = Mathf.Abs(c.averageNps - targetNps);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = c;
                    }
                }
                return best;
            }

            if (deterministicIndex.HasValue)
                return eligible[Mathf.Abs(deterministicIndex.Value) % eligible.Count];

            return eligible[UnityEngine.Random.Range(0, eligible.Count)];
        }
    }
}
