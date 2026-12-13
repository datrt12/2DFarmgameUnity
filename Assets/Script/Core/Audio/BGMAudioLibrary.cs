// ============================================================================
// [CHỨC NĂNG]: Thư viện Dữ liệu Nhạc nền (BGM) & Âm thanh Môi trường (Ambient)
// [MODULE]:    Assets/Script/Core/Audio/
// [MÔ TẢ]:     ScriptableObject lưu trữ danh sách AudioClip BGM/Ambient, cấu hình crossfade,
//              âm lượng tương đối và khung giờ ngày/đêm. Tải từ Resources/Audio/BGMAudioLibrary.
// ============================================================================
using UnityEngine;

namespace FarmGame.Audio
{
    /// <summary>
    /// Central ScriptableObject holding all BGM and Ambient AudioClips, crossfade durations,
    /// relative layer volumes, and day/night transition hours.
    /// Loaded at runtime from Resources/Audio/BGMAudioLibrary.
    /// </summary>
    [CreateAssetMenu(fileName = "BGMAudioLibrary", menuName = "FarmGame/Audio/BGM Audio Library")]
    public sealed class BGMAudioLibrary : ScriptableObject
    {
        public const string ResourcePath = "Audio/BGMAudioLibrary";

        private static BGMAudioLibrary cached;
        private static bool attemptedLoad;

        [Header("BGM Clips")]
        public AudioClip mainMenu;
        public AudioClip tutorialIntro;
        public AudioClip farmSpring;
        public AudioClip farmSummer;
        public AudioClip farmFall;
        public AudioClip farmWinter;
        public AudioClip farmNight;
        public AudioClip indoor;
        public AudioClip town;
        public AudioClip dungeon;

        [Header("Ambient Clips")]
        public AudioClip dayBirds;
        public AudioClip nightCrickets;
        public AudioClip rainOutdoor;
        public AudioClip rainIndoor;
        public AudioClip dungeonCave;

        [Header("Crossfade & Ducking Durations (Seconds)")]
        [Min(0.05f)] public float bgmCrossfadeDuration = 1.8f;
        [Min(0.05f)] public float ambientCrossfadeDuration = 1.6f;
        [Min(0.05f)] public float fishingDuckFadeDuration = 0.45f;
        [Min(0.05f)] public float fishingRestoreFadeDuration = 1.0f;

        [Header("BGM Relative Volumes")]
        [Range(0f, 1f)] public float bgmMasterScale = 0.70f;
        [Range(0f, 1f)] public float mainMenuVolume = 0.72f;
        [Range(0f, 1f)] public float tutorialIntroVolume = 0.66f;
        [Range(0f, 1f)] public float farmDayVolume = 0.68f;
        [Range(0f, 1f)] public float farmNightVolume = 0.60f;
        [Range(0f, 1f)] public float indoorVolume = 0.56f;
        [Range(0f, 1f)] public float indoorFallbackScale = 0.78f;
        [Range(0f, 1f)] public float townVolume = 0.68f;
        [Range(0f, 1f)] public float dungeonVolume = 0.70f;
        [Range(0f, 1f)] public float outdoorRainBgmDuckMultiplier = 0.85f;

        [Header("Ambient Relative Volumes")]
        [Range(0f, 1f)] public float ambientMasterScale = 0.62f;
        [Range(0f, 1f)] public float dayBirdsVolume = 0.50f;
        [Range(0f, 1f)] public float nightCricketsVolume = 0.48f;
        [Range(0f, 1f)] public float rainOutdoorVolume = 0.75f;
        [Range(0f, 1f)] public float rainIndoorVolume = 0.42f;
        [Range(0f, 1f)] public float dungeonCaveVolume = 0.58f;
        [Range(0f, 1f)] public float menuDayBirdsVolume = 0.14f;
        [Range(0f, 1f)] public float tutorialDayBirdsVolume = 0.22f;
        [Range(0f, 1f)] public float rainOutdoorWildlifeDuckMultiplier = 0.08f;

        [Header("Day / Night Schedule")]
        [Tooltip("Hour of day (0-23) when night BGM and night crickets begin.")]
        [Range(0, 23)] public int nightStartHour = 18;
        [Tooltip("Hour of day (0-23) when morning/daytime resumes.")]
        [Range(0, 23)] public int nightEndHour = 6;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            cached = null;
            attemptedLoad = false;
        }

        public static BGMAudioLibrary Load(bool forceReload = false)
        {
            if (forceReload || (!attemptedLoad && cached == null))
            {
                attemptedLoad = true;
                cached = Resources.Load<BGMAudioLibrary>(ResourcePath);
            }
            return cached;
        }

        public bool IsNightHour(int hourOfDay)
        {
            int h = ((hourOfDay % 24) + 24) % 24;
            int start = Mathf.Clamp(nightStartHour, 0, 23);
            int end = Mathf.Clamp(nightEndHour, 0, 23);
            if (start == end) return false;
            if (start > end) return h >= start || h < end;
            return h >= start && h < end;
        }

        public AudioClip GetMainMenuClip()
        {
            return FirstNonNull(mainMenu, farmSpring, tutorialIntro);
        }

        public AudioClip GetTutorialClip()
        {
            return FirstNonNull(tutorialIntro, farmSpring, mainMenu);
        }

        public AudioClip GetDungeonClip()
        {
            return FirstNonNull(dungeon, farmNight);
        }

        public AudioClip GetSeasonFarmClip(SeasonType season)
        {
            AudioClip primary = season switch
            {
                SeasonType.Spring => farmSpring,
                SeasonType.Summer => farmSummer,
                SeasonType.Autumn => farmFall,
                SeasonType.Winter => farmWinter,
                _ => farmSpring
            };
            return FirstNonNull(primary, farmSpring, farmSummer, farmFall, farmWinter);
        }

        public AudioClip GetFarmNightClip(SeasonType season)
        {
            return FirstNonNull(farmNight, GetSeasonFarmClip(season));
        }

        public AudioClip GetTownClip(SeasonType season)
        {
            return FirstNonNull(town, GetSeasonFarmClip(season));
        }

        public AudioClip GetIndoorClip(SeasonType season, out bool usedFallback)
        {
            if (indoor != null)
            {
                usedFallback = false;
                return indoor;
            }
            usedFallback = true;
            return FirstNonNull(farmNight, GetSeasonFarmClip(season));
        }

        private static AudioClip FirstNonNull(params AudioClip[] clips)
        {
            if (clips == null) return null;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null) return clips[i];
            }
            return null;
        }

        private void OnValidate()
        {
            bgmCrossfadeDuration = Mathf.Max(0.05f, bgmCrossfadeDuration);
            ambientCrossfadeDuration = Mathf.Max(0.05f, ambientCrossfadeDuration);
            fishingDuckFadeDuration = Mathf.Max(0.05f, fishingDuckFadeDuration);
            fishingRestoreFadeDuration = Mathf.Max(0.05f, fishingRestoreFadeDuration);
        }
    }
}
