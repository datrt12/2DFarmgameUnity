// ============================================================================
// [CHỨC NĂNG]: Quản lý Nhạc nền Động (BGMManager)
// [MODULE]:    Assets/Script/Core/Audio/
// [MÔ TẢ]:     Singleton DontDestroyOnLoad tự động chuyển nhạc nền A/B crossfade mượt mà theo
//              Scene (MainMenu, Tutorial, Dungeon, Farm/Town), Mùa, Ngày/Đêm, Trong nhà,
//              và tự động giảm/tạm dừng khi chơi Minigame Câu cá Osu!mania.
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
    public enum BGMContext
    {
        None = 0,
        MainMenu,
        TutorialIntro,
        Dungeon,
        Indoor,
        Town,
        FarmNight,
        FarmSpring,
        FarmSummer,
        FarmAutumn,
        FarmWinter,
        CustomOverride
    }

    /// <summary>
    /// Persistent dual-source A/B crossfading BGM manager.
    /// Auto-bootstraps before scene load so direct Play from any scene works seamlessly.
    /// Uses unscaledDeltaTime for all fades so pause menus or day-advance fades never freeze transitions.
    /// </summary>
    [DefaultExecutionOrder(-1200)]
    public sealed class BGMManager : MonoBehaviour
    {
        public static BGMManager Instance { get; private set; }

        public BGMAudioLibrary Library => library;
        public BGMContext CurrentContext { get; private set; } = BGMContext.None;
        public AudioClip CurrentClip => activeSource != null ? activeSource.clip : null;
        public bool IsDuckedForFishing => fishingDuckTarget < 0.5f;

        private BGMAudioLibrary library;
        private AudioSource sourceA;
        private AudioSource sourceB;
        private AudioSource activeSource;
        private AudioSource outgoingSource;

        // Crossfade state (tracks normalized progress/volume independently of duck multipliers)
        private float activeBaseVolume;
        private float outgoingBaseVolume;
        private float activeTargetBaseVolume;
        private float activeFadeSpeed = 1f;
        private float outgoingFadeSpeed = 1f;

        // Fishing & external ducking
        private float fishingDuckFactor = 1f;
        private float fishingDuckTarget = 1f;
        private bool pausedForFishing;
        private readonly Dictionary<int, float> externalDucks = new();

        // Custom override
        private bool hasCustomOverride;
        private AudioClip overrideClip;
        private float overrideVolumeScale = 1f;
        private float overrideFadeDuration = -1f;

        // Cached scene/world references (zero per-frame Find allocations)
        private FarmGameTime subscribedClock;
        private FarmWeather subscribedWeather;
        private FarmSeasonController cachedSeasonController;
        private TownRuntime cachedTownRuntime;
        private FishingMinigameUI cachedFishingUI;
        private Transform cachedPlayer;
        private float nextSceneRefProbeTime;
        private bool contextDirty = true;
        private bool lastIndoorState;
        private bool lastRainState;
        private bool lastInTownState;
        private int lastHour = -1;
        private SeasonType lastSeason = SeasonType.Spring;
        private bool loggedMissingLibrary;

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

        public static BGMManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var existing = FindFirstObjectByType<BGMManager>();
            if (existing != null)
            {
                Instance = existing;
                return Instance;
            }
            var go = new GameObject("BGMManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<BGMManager>();
            return Instance;
        }

        // [Khởi tạo] Tạo 2 AudioSource A/B, gắn Mixer group Music và tải thư viện nhạc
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
            CreateSources();
            RouteToMusicMixerGroup();
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện chuyển scene và thay đổi cài đặt âm thanh
        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            SettingsManager.OnSettingsApplied += HandleSettingsApplied;
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SettingsManager.OnSettingsApplied -= HandleSettingsApplied;
            UnsubscribeWorldEvents();
        }

        // [Khởi chạy] Đồng bộ ngữ cảnh đầu tiên và tắt BGM cũ trùng lặp nếu có
        private void Start()
        {
            RouteToMusicMixerGroup();
            RefreshSceneReferences(force: true);
            SilenceLegacyBgmSources();
            EvaluateContext(immediateCheck: true);
        }

        // [Cập nhật khung hình] Theo dõi trạng thái môi trường, minigame câu cá và nội suy crossfade
        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

            if (library == null)
            {
                library = BGMAudioLibrary.Load();
                if (library == null)
                {
                    if (!loggedMissingLibrary)
                    {
                        loggedMissingLibrary = true;
                        Debug.LogWarning("[BGMManager] BGMAudioLibrary not found at Resources/Audio/BGMAudioLibrary. Run 'FarmGame/Audio/Setup BGM & Ambient Assets'.");
                    }
                    return;
                }
            }

            if (Time.unscaledTime >= nextSceneRefProbeTime)
            {
                RefreshSceneReferences(force: false);
                nextSceneRefProbeTime = Time.unscaledTime + 0.5f;
            }

            // Cheap zero-GC state polling for things without global events (indoors, town bounds, etc.)
            bool indoors = GameplayEnvironment.IsIndoors;
            bool raining = subscribedWeather != null && subscribedWeather.IsRaining;
            int hour = subscribedClock != null ? subscribedClock.HourOfDay : 12;
            SeasonType season = ResolveCurrentSeason();
            Scene activeScene = SceneManager.GetActiveScene();
            string sceneName = activeScene.IsValid() ? activeScene.name : string.Empty;
            bool inTown = !indoors && IsInTownExterior(sceneName);

            if (contextDirty || indoors != lastIndoorState || raining != lastRainState ||
                inTown != lastInTownState || hour != lastHour || season != lastSeason)
            {
                lastIndoorState = indoors;
                lastRainState = raining;
                lastInTownState = inTown;
                lastHour = hour;
                lastSeason = season;
                contextDirty = false;
                EvaluateContext(immediateCheck: false);
            }

            UpdateFishingDuck(dt);
            UpdateCrossfade(dt);
        }

        // [Hủy đối tượng] Dọn dẹp singleton
        private void OnDestroy()
        {
            UnsubscribeWorldEvents();
            if (Instance == this) Instance = null;
        }

        /// <summary>Temporarily overrides automatic context selection with a specific BGM clip.</summary>
        public void PlayOverride(AudioClip clip, float volumeScale = 1f, float fadeDuration = -1f)
        {
            hasCustomOverride = true;
            overrideClip = clip;
            overrideVolumeScale = Mathf.Clamp01(volumeScale);
            overrideFadeDuration = fadeDuration;
            contextDirty = true;
            EvaluateContext(immediateCheck: false);
        }

        /// <summary>Clears any custom BGM override and returns to automatic context music.</summary>
        public void ClearOverride()
        {
            if (!hasCustomOverride) return;
            hasCustomOverride = false;
            overrideClip = null;
            overrideVolumeScale = 1f;
            overrideFadeDuration = -1f;
            contextDirty = true;
            EvaluateContext(immediateCheck: false);
        }

        /// <summary>Applies an external ducking multiplier (0..1) owned by a specific system (e.g., cutscene).</summary>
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

        /// <summary>Removes an external ducking multiplier owned by the specified system.</summary>
        public void ClearExternalDuck(UnityEngine.Object owner)
        {
            if (owner == null) return;
            externalDucks.Remove(owner.GetInstanceID());
        }

        /// <summary>Forces an immediate re-evaluation of the active scene/world BGM context.</summary>
        public void ForceRefreshContext()
        {
            contextDirty = true;
            EvaluateContext(immediateCheck: false);
        }

        private void CreateSources()
        {
            sourceA = CreateChildSource("BGM_SourceA");
            sourceB = CreateChildSource("BGM_SourceB");
            activeSource = sourceA;
            outgoingSource = sourceB;
        }

        private AudioSource CreateChildSource(string objName)
        {
            var child = new GameObject(objName);
            child.transform.SetParent(transform, false);
            var src = child.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            src.priority = 0;
            src.volume = 0f;
            return src;
        }

        private void RouteToMusicMixerGroup()
        {
            var settings = SettingsManager.EnsureInstance();
            AudioMixerGroup musicGroup = settings != null ? settings.FindMixerGroup("Music") : null;
            if (musicGroup == null) return;
            if (sourceA != null) sourceA.outputAudioMixerGroup = musicGroup;
            if (sourceB != null) sourceB.outputAudioMixerGroup = musicGroup;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RouteToMusicMixerGroup();
            cachedSeasonController = null;
            cachedTownRuntime = null;
            cachedFishingUI = null;
            cachedPlayer = null;
            RefreshSceneReferences(force: true);
            SilenceLegacyBgmSources();
            contextDirty = true;
            EvaluateContext(immediateCheck: false);
        }

        private void HandleSettingsApplied(SettingsData _)
        {
            RouteToMusicMixerGroup();
        }

        private void RefreshSceneReferences(bool force)
        {
            var clock = FarmGameTime.Instance;
            if (clock != subscribedClock)
            {
                UnsubscribeWorldEvents();
                subscribedClock = clock;
                if (subscribedClock != null)
                {
                    subscribedClock.HourChanged += MarkContextDirty;
                    subscribedClock.SeasonChanged += HandleSeasonChanged;
                    subscribedClock.StateChanged += MarkContextDirty;
                    subscribedWeather = subscribedClock.GetComponent<FarmWeather>();
                    if (subscribedWeather != null)
                        subscribedWeather.WeatherChanged += MarkContextDirty;
                }
            }
            else if (subscribedClock != null && subscribedWeather == null)
            {
                subscribedWeather = subscribedClock.GetComponent<FarmWeather>();
                if (subscribedWeather != null)
                    subscribedWeather.WeatherChanged += MarkContextDirty;
            }

            if (force || cachedSeasonController == null)
                cachedSeasonController = FindFirstObjectByType<FarmSeasonController>();

            if (force || cachedTownRuntime == null)
                cachedTownRuntime = FindFirstObjectByType<TownRuntime>();

            if (force || cachedFishingUI == null)
                cachedFishingUI = FindFirstObjectByType<FishingMinigameUI>();

            if (force || cachedPlayer == null)
            {
                var p = GameObject.FindGameObjectWithTag("Player");
                if (p != null) cachedPlayer = p.transform;
            }
        }

        private void UnsubscribeWorldEvents()
        {
            if (subscribedClock != null)
            {
                subscribedClock.HourChanged -= MarkContextDirty;
                subscribedClock.SeasonChanged -= HandleSeasonChanged;
                subscribedClock.StateChanged -= MarkContextDirty;
                subscribedClock = null;
            }
            if (subscribedWeather != null)
            {
                subscribedWeather.WeatherChanged -= MarkContextDirty;
                subscribedWeather = null;
            }
        }

        private void MarkContextDirty() => contextDirty = true;
        private void HandleSeasonChanged(SeasonType _) => contextDirty = true;

        /// <summary>
        /// Silences any legacy scene AudioSource playing temporary "Fire Keepers.mp3" or
        /// standalone MenuBGM / BGM objects so overlapping double-BGM can never happen.
        /// </summary>
        public void SilenceLegacyBgmSources()
        {
            var sources = FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < sources.Length; i++)
            {
                var src = sources[i];
                if (src == null || src == sourceA || src == sourceB) continue;
                if (src.transform.IsChildOf(transform)) continue;

                // Never interfere with FishingMinigameUI rhythm audio
                if (src.GetComponentInParent<FishingMinigameUI>() != null) continue;

                bool isFireKeepers = src.clip != null &&
                                     src.clip.name.IndexOf("Fire Keepers", StringComparison.OrdinalIgnoreCase) >= 0;
                string goName = src.gameObject.name;
                bool isLegacyBgmObject = src.loop &&
                                         (string.Equals(goName, "MenuBGM", StringComparison.OrdinalIgnoreCase) ||
                                          string.Equals(goName, "BGM", StringComparison.OrdinalIgnoreCase));

                if (isFireKeepers || isLegacyBgmObject)
                {
                    if (src.isPlaying) src.Stop();
                    src.playOnAwake = false;
                    src.mute = true;
                    src.enabled = false;
                }
            }
        }

        private void EvaluateContext(bool immediateCheck)
        {
            if (library == null) return;

            BGMContext desiredContext;
            AudioClip desiredClip;
            float desiredVolume;
            float fadeDuration = library.bgmCrossfadeDuration;

            if (hasCustomOverride)
            {
                desiredContext = BGMContext.CustomOverride;
                desiredClip = overrideClip;
                desiredVolume = library.bgmMasterScale * overrideVolumeScale;
                if (overrideFadeDuration > 0f) fadeDuration = overrideFadeDuration;
            }
            else
            {
                ResolveAutomaticContext(out desiredContext, out desiredClip, out desiredVolume);
            }

            CurrentContext = desiredContext;
            TransitionTo(desiredClip, desiredVolume, fadeDuration);
        }

        private void ResolveAutomaticContext(out BGMContext context, out AudioClip clip, out float targetVolume)
        {
            Scene activeScene = SceneManager.GetActiveScene();
            string sceneName = activeScene.IsValid() ? activeScene.name : string.Empty;

            // 1. MainMenu
            if (UIStateManager.IsMainMenuScene || string.Equals(sceneName, "MainMenu", StringComparison.OrdinalIgnoreCase))
            {
                context = BGMContext.MainMenu;
                clip = library.GetMainMenuClip();
                targetVolume = library.bgmMasterScale * library.mainMenuVolume;
                return;
            }

            // 2. TutorialIntro
            if (sceneName.IndexOf("Tutorial", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                context = BGMContext.TutorialIntro;
                clip = library.GetTutorialClip();
                targetVolume = library.bgmMasterScale * library.tutorialIntroVolume;
                return;
            }

            // 3. Dungeon (must be checked BEFORE GameplayEnvironment.IsIndoors because DungeonManager sets indoor=true)
            if (FarmDungeon.DungeonManager.Instance != null ||
                sceneName.IndexOf("Dungeon", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                context = BGMContext.Dungeon;
                clip = library.GetDungeonClip();
                targetVolume = library.bgmMasterScale * library.dungeonVolume;
                return;
            }

            SeasonType season = ResolveCurrentSeason();

            // 4. Indoor (IndoorEnvironmentArea, Farmhouse, Greenhouse, Town house interiors)
            if (GameplayEnvironment.IsIndoors)
            {
                context = BGMContext.Indoor;
                clip = library.GetIndoorClip(season, out bool usedFallback);
                float indoorScale = usedFallback ? library.indoorVolume * library.indoorFallbackScale : library.indoorVolume;
                targetVolume = library.bgmMasterScale * indoorScale;
                return;
            }

            bool isRainingOutdoors = subscribedWeather != null && subscribedWeather.IsRaining;
            float rainDuck = isRainingOutdoors ? library.outdoorRainBgmDuckMultiplier : 1f;

            // 5. Town exterior (Vung2 or TownRuntime exterior bounds)
            if (IsInTownExterior(sceneName))
            {
                context = BGMContext.Town;
                clip = library.GetTownClip(season);
                targetVolume = library.bgmMasterScale * library.townVolume * rainDuck;
                return;
            }

            // 6. Farm Night
            bool isNight = subscribedClock != null && library.IsNightHour(subscribedClock.HourOfDay);
            if (isNight)
            {
                context = BGMContext.FarmNight;
                clip = library.GetFarmNightClip(season);
                targetVolume = library.bgmMasterScale * library.farmNightVolume * rainDuck;
                return;
            }

            // 7. Farm Daytime by Season
            context = season switch
            {
                SeasonType.Spring => BGMContext.FarmSpring,
                SeasonType.Summer => BGMContext.FarmSummer,
                SeasonType.Autumn => BGMContext.FarmAutumn,
                SeasonType.Winter => BGMContext.FarmWinter,
                _ => BGMContext.FarmSpring
            };
            clip = library.GetSeasonFarmClip(season);
            targetVolume = library.bgmMasterScale * library.farmDayVolume * rainDuck;
        }

        private bool IsInTownExterior(string sceneName)
        {
            if (string.Equals(sceneName, "Vung2", StringComparison.OrdinalIgnoreCase) ||
                sceneName.IndexOf("Town", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            if (cachedTownRuntime != null && !cachedTownRuntime.IsInside)
            {
                if (cachedTownRuntime.exteriorBounds != null && cachedPlayer != null)
                    return cachedTownRuntime.exteriorBounds.OverlapPoint(cachedPlayer.position);
                return true;
            }

            return false;
        }

        private SeasonType ResolveCurrentSeason()
        {
            if (subscribedClock != null) return subscribedClock.Season;
            if (cachedSeasonController != null) return cachedSeasonController.AppliedSeason;
            return SeasonType.Spring;
        }

        private void TransitionTo(AudioClip targetClip, float targetBaseVol, float fadeDuration)
        {
            float safeFade = Mathf.Max(0.05f, fadeDuration);
            targetBaseVol = Mathf.Clamp01(targetBaseVol);

            // Already playing this clip on activeSource -> just smoothly adjust target volume if changed
            if (activeSource.clip == targetClip)
            {
                if (Mathf.Abs(targetBaseVol - activeTargetBaseVolume) > 0.0005f)
                {
                    activeTargetBaseVolume = targetBaseVol;
                    activeFadeSpeed = Mathf.Max(0.15f, Mathf.Abs(activeTargetBaseVolume - activeBaseVolume) / safeFade);
                }
                if (targetClip != null && !activeSource.isPlaying && !pausedForFishing)
                {
                    activeSource.Play();
                }
                return;
            }

            // Target clip is still fading out on outgoingSource (e.g., rapid indoor/outdoor toggle) -> swap cleanly!
            if (targetClip != null && outgoingSource.clip == targetClip && (outgoingSource.isPlaying || pausedForFishing))
            {
                SwapSources();
                activeTargetBaseVolume = targetBaseVol;
                activeFadeSpeed = Mathf.Max(0.1f, Mathf.Max(targetBaseVol, 0.5f) / safeFade);
                outgoingFadeSpeed = Mathf.Max(0.1f, Mathf.Max(outgoingBaseVolume, 0.5f) / safeFade);
                return;
            }

            // Otherwise, promote outgoingSource to become the new activeSource and fade previous active out
            SwapSources();
            outgoingFadeSpeed = Mathf.Max(0.1f, Mathf.Max(outgoingBaseVolume, 0.5f) / safeFade);

            activeSource.Stop();
            activeSource.clip = targetClip;
            activeBaseVolume = 0f;
            activeTargetBaseVolume = targetClip != null ? targetBaseVol : 0f;
            activeFadeSpeed = Mathf.Max(0.1f, Mathf.Max(activeTargetBaseVolume, 0.5f) / safeFade);

            if (targetClip != null && !pausedForFishing)
            {
                activeSource.volume = 0f;
                activeSource.Play();
            }
        }

        private void SwapSources()
        {
            (activeSource, outgoingSource) = (outgoingSource, activeSource);
            (activeBaseVolume, outgoingBaseVolume) = (outgoingBaseVolume, activeBaseVolume);
        }

        private void UpdateFishingDuck(float dt)
        {
            bool fishingActive = cachedFishingUI != null && cachedFishingUI.IsRunning;
            fishingDuckTarget = fishingActive ? 0f : 1f;

            float duration = fishingActive
                ? (library != null ? library.fishingDuckFadeDuration : 0.45f)
                : (library != null ? library.fishingRestoreFadeDuration : 1.0f);
            float speed = 1f / Mathf.Max(0.05f, duration);

            if (!fishingActive && pausedForFishing)
            {
                pausedForFishing = false;
                if (activeSource != null && activeSource.clip != null)
                {
                    if (activeSource.time > 0f) activeSource.UnPause();
                    else activeSource.Play();
                }
                if (outgoingSource != null && outgoingSource.clip != null && outgoingBaseVolume > 0.001f)
                {
                    outgoingSource.UnPause();
                }
            }

            fishingDuckFactor = Mathf.MoveTowards(fishingDuckFactor, fishingDuckTarget, speed * dt);

            if (fishingActive && !pausedForFishing && fishingDuckFactor <= 0.001f)
            {
                pausedForFishing = true;
                if (activeSource != null && activeSource.isPlaying) activeSource.Pause();
                if (outgoingSource != null && outgoingSource.isPlaying) outgoingSource.Pause();
            }
        }

        private void UpdateCrossfade(float dt)
        {
            float duckMult = fishingDuckFactor * GetExternalDuckMultiplier();

            if (!pausedForFishing)
            {
                activeBaseVolume = Mathf.MoveTowards(activeBaseVolume, activeTargetBaseVolume, activeFadeSpeed * dt);
                outgoingBaseVolume = Mathf.MoveTowards(outgoingBaseVolume, 0f, outgoingFadeSpeed * dt);
            }

            if (activeSource != null)
            {
                activeSource.volume = activeBaseVolume * duckMult;
                if (activeSource.clip == null && activeSource.isPlaying)
                    activeSource.Stop();
            }

            if (outgoingSource != null)
            {
                outgoingSource.volume = outgoingBaseVolume * duckMult;
                if (outgoingBaseVolume <= 0.0005f && outgoingSource.isPlaying)
                {
                    outgoingSource.Stop();
                    outgoingSource.volume = 0f;
                }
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
