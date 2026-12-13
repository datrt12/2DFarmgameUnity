// ============================================================================
// [CHỨC NĂNG]: Quản lý Âm thanh Môi trường Đa lớp (AmbientManager)
// [MODULE]:    Assets/Script/Core/Audio/
// [MÔ TẢ]:     Singleton DontDestroyOnLoad điều phối đa lớp âm thanh môi trường
//              (chim ban ngày, dế ban đêm, mưa ngoài trời, mưa trong nhà, hang động Dungeon),
//              gắn trực tiếp vào AudioMixer group Ambient và tự động giảm khi câu cá Osu!mania.
// ============================================================================
using System;
using System.Collections.Generic;
using FarmGame.Fishing;
using FarmGame.MenuSystem;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace FarmGame.Audio
{
    /// <summary>
    /// Persistent multi-layer ambient soundscape crossfader routed to SettingsManager's "Ambient" mixer group.
    /// Smoothly layers day birds, night crickets, outdoor rain, muffled indoor rain, and dungeon cave ambience.
    /// Automatically ducks during active FishingMinigameUI rhythm gameplay.
    /// </summary>
    [DefaultExecutionOrder(-1190)]
    public sealed class AmbientManager : MonoBehaviour
    {
        public static AmbientManager Instance { get; private set; }

        private sealed class AmbientLayer
        {
            public readonly string name;
            public readonly AudioSource source;
            public float currentBaseVolume;
            public float targetBaseVolume;
            public bool hasRandomizedStart;

            public AmbientLayer(string layerName, Transform parent)
            {
                name = layerName;
                var go = new GameObject(layerName);
                go.transform.SetParent(parent, false);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0f;
                source.priority = 16;
                source.volume = 0f;
            }
        }

        private BGMAudioLibrary library;
        private AmbientLayer dayBirdsLayer;
        private AmbientLayer nightCricketsLayer;
        private AmbientLayer rainOutdoorLayer;
        private AmbientLayer rainIndoorLayer;
        private AmbientLayer dungeonCaveLayer;
        private AmbientLayer[] allLayers;

        private float fishingDuckFactor = 1f;
        private readonly Dictionary<int, float> externalDucks = new();

        private FarmGameTime cachedClock;
        private FarmWeather cachedWeather;
        private FishingMinigameUI cachedFishingUI;
        private float nextRefProbeTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            EnsureInstance();
        }

        public static AmbientManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var existing = FindFirstObjectByType<AmbientManager>();
            if (existing != null)
            {
                Instance = existing;
                return Instance;
            }
            var go = new GameObject("AmbientManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<AmbientManager>();
            return Instance;
        }

        // [Khởi tạo] Tạo các lớp AudioSource môi trường và định tuyến vào nhóm Mixer Ambient
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            library = BGMAudioLibrary.Load();
            CreateLayers();
            RouteToAmbientMixerGroup();
        }

        // [Kích hoạt] Đăng ký sự kiện chuyển scene và cập nhật cài đặt
        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            SettingsManager.OnSettingsApplied += HandleSettingsApplied;
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện
        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SettingsManager.OnSettingsApplied -= HandleSettingsApplied;
        }

        // [Khởi chạy] Đảm bảo nhóm Mixer và liên kết tham chiếu môi trường ban đầu
        private void Start()
        {
            RouteToAmbientMixerGroup();
            RefreshSceneReferences(force: true);
        }

        // [Cập nhật khung hình] Tính toán trọng số từng lớp ambient và nội suy mượt bằng unscaledDeltaTime
        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

            if (library == null)
            {
                library = BGMAudioLibrary.Load();
                if (library == null) return;
            }

            if (Time.unscaledTime >= nextRefProbeTime)
            {
                RefreshSceneReferences(force: false);
                nextRefProbeTime = Time.unscaledTime + 0.5f;
            }

            EvaluateTargets();
            UpdateFishingDuck(dt);
            UpdateLayers(dt);
        }

        // [Hủy đối tượng] Dọn dẹp singleton
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Applies an external ducking multiplier (0..1) owned by a specific system.</summary>
        public void SetExternalDuck(UnityEngine.Object owner, float multiplier)
        {
            if (owner == null) return;
            int id = owner.GetInstanceID();
            float clamped = Mathf.Clamp01(multiplier);
            if (clamped >= 0.999f)
                externalDucks.Remove(id);
            else
                externalDucks[id] = clamped;
        }

        /// <summary>Clears an external ducking multiplier owned by the specified system.</summary>
        public void ClearExternalDuck(UnityEngine.Object owner)
        {
            if (owner == null) return;
            externalDucks.Remove(owner.GetInstanceID());
        }

        private void CreateLayers()
        {
            dayBirdsLayer = new AmbientLayer("Amb_DayBirds", transform);
            nightCricketsLayer = new AmbientLayer("Amb_NightCrickets", transform);
            rainOutdoorLayer = new AmbientLayer("Amb_RainOutdoor", transform);
            rainIndoorLayer = new AmbientLayer("Amb_RainIndoor", transform);
            dungeonCaveLayer = new AmbientLayer("Amb_DungeonCave", transform);

            allLayers = new[]
            {
                dayBirdsLayer,
                nightCricketsLayer,
                rainOutdoorLayer,
                rainIndoorLayer,
                dungeonCaveLayer
            };
        }

        private void RouteToAmbientMixerGroup()
        {
            var settings = SettingsManager.EnsureInstance();
            AudioMixerGroup ambientGroup = settings != null ? settings.FindMixerGroup("Ambient") : null;
            if (ambientGroup == null || allLayers == null) return;

            for (int i = 0; i < allLayers.Length; i++)
            {
                if (allLayers[i]?.source != null)
                    allLayers[i].source.outputAudioMixerGroup = ambientGroup;
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RouteToAmbientMixerGroup();
            cachedFishingUI = null;
            RefreshSceneReferences(force: true);
        }

        private void HandleSettingsApplied(SettingsData _)
        {
            RouteToAmbientMixerGroup();
        }

        private void RefreshSceneReferences(bool force)
        {
            var clock = FarmGameTime.Instance;
            if (clock != cachedClock)
            {
                cachedClock = clock;
                cachedWeather = cachedClock != null ? cachedClock.GetComponent<FarmWeather>() : null;
            }
            else if (cachedClock != null && cachedWeather == null)
            {
                cachedWeather = cachedClock.GetComponent<FarmWeather>();
            }

            if (force || cachedFishingUI == null)
                cachedFishingUI = FindFirstObjectByType<FishingMinigameUI>();
        }

        private void EvaluateTargets()
        {
            dayBirdsLayer.targetBaseVolume = 0f;
            nightCricketsLayer.targetBaseVolume = 0f;
            rainOutdoorLayer.targetBaseVolume = 0f;
            rainIndoorLayer.targetBaseVolume = 0f;
            dungeonCaveLayer.targetBaseVolume = 0f;

            Scene activeScene = SceneManager.GetActiveScene();
            string sceneName = activeScene.IsValid() ? activeScene.name : string.Empty;

            // 1. Dungeon -> cave ambient only
            if (FarmDungeon.DungeonManager.Instance != null ||
                sceneName.IndexOf("Dungeon", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                dungeonCaveLayer.targetBaseVolume = library.dungeonCaveVolume;
                return;
            }

            // 2. MainMenu -> very subtle morning birds (0 = silent)
            if (UIStateManager.IsMainMenuScene || string.Equals(sceneName, "MainMenu", StringComparison.OrdinalIgnoreCase))
            {
                dayBirdsLayer.targetBaseVolume = library.menuDayBirdsVolume;
                return;
            }

            // 3. TutorialIntro -> gentle outdoor birds
            if (sceneName.IndexOf("Tutorial", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                dayBirdsLayer.targetBaseVolume = library.tutorialDayBirdsVolume;
                return;
            }

            // 4. Farm / Town gameplay scenes
            bool indoors = GameplayEnvironment.IsIndoors;
            bool raining = cachedWeather != null && cachedWeather.IsRaining;
            bool isNight = cachedClock != null && library.IsNightHour(cachedClock.HourOfDay);

            if (indoors)
            {
                // Indoor: quiet if clear, muffled rain if raining
                if (raining)
                    rainIndoorLayer.targetBaseVolume = library.rainIndoorVolume;
                return;
            }

            // Outdoors
            if (raining)
            {
                rainOutdoorLayer.targetBaseVolume = library.rainOutdoorVolume;
                float wildlifeDuck = library.rainOutdoorWildlifeDuckMultiplier;
                if (isNight)
                    nightCricketsLayer.targetBaseVolume = library.nightCricketsVolume * wildlifeDuck;
                else
                    dayBirdsLayer.targetBaseVolume = library.dayBirdsVolume * wildlifeDuck;
            }
            else
            {
                if (isNight)
                    nightCricketsLayer.targetBaseVolume = library.nightCricketsVolume;
                else
                    dayBirdsLayer.targetBaseVolume = library.dayBirdsVolume;
            }
        }

        private void UpdateFishingDuck(float dt)
        {
            bool fishingActive = cachedFishingUI != null && cachedFishingUI.IsRunning;
            float target = fishingActive ? 0f : 1f;
            float duration = fishingActive ? library.fishingDuckFadeDuration : library.fishingRestoreFadeDuration;
            float speed = 1f / Mathf.Max(0.05f, duration);
            fishingDuckFactor = Mathf.MoveTowards(fishingDuckFactor, target, speed * dt);
        }

        private void UpdateLayers(float dt)
        {
            float fadeRate = 1f / Mathf.Max(0.05f, library.ambientCrossfadeDuration);
            float masterMult = library.ambientMasterScale * fishingDuckFactor * GetExternalDuckMultiplier();

            SyncLayer(dayBirdsLayer, library.dayBirds, fadeRate, masterMult, dt);
            SyncLayer(nightCricketsLayer, library.nightCrickets, fadeRate, masterMult, dt);
            SyncLayer(rainOutdoorLayer, library.rainOutdoor, fadeRate, masterMult, dt);
            SyncLayer(rainIndoorLayer, library.rainIndoor, fadeRate, masterMult, dt);
            SyncLayer(dungeonCaveLayer, library.dungeonCave, fadeRate, masterMult, dt);
        }

        private static void SyncLayer(AmbientLayer layer, AudioClip clip, float fadeRate, float masterMult, float dt)
        {
            if (layer == null || layer.source == null) return;

            float effectiveTarget = clip != null ? layer.targetBaseVolume : 0f;
            layer.currentBaseVolume = Mathf.MoveTowards(layer.currentBaseVolume, effectiveTarget, fadeRate * dt);

            float finalVol = layer.currentBaseVolume * masterMult;

            if (clip != null && (effectiveTarget > 0.0005f || finalVol > 0.0005f))
            {
                if (layer.source.clip != clip)
                {
                    layer.source.Stop();
                    layer.source.clip = clip;
                    layer.hasRandomizedStart = false;
                }

                if (!layer.source.isPlaying && finalVol > 0.0005f)
                {
                    if (!layer.hasRandomizedStart && clip.length > 2f)
                    {
                        layer.source.time = UnityEngine.Random.Range(0f, clip.length * 0.45f);
                        layer.hasRandomizedStart = true;
                    }
                    layer.source.Play();
                }

                layer.source.volume = finalVol;
            }
            else
            {
                layer.source.volume = 0f;
                if (layer.source.isPlaying)
                    layer.source.Stop();
            }
        }

        private float GetExternalDuckMultiplier()
        {
            if (externalDucks.Count == 0) return 1f;
            float min = 1f;
            foreach (var kvp in externalDucks)
            {
                if (kvp.Value < min) min = kvp.Value;
            }
            return min;
        }
    }
}
