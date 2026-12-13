// ============================================================================
// [CHỨC NĂNG]: Quản lý Phát Âm thanh Hiệu ứng Gameplay (SFX)
// [MODULE]:    Assets/Script/Core/Audio/
// [MÔ TẢ]:     Singleton DontDestroyOnLoad với pool AudioSource 2D nối nhóm Mixer SFX, biến thiên pitch và chống spam.
// ============================================================================
using System;
using System.Collections.Generic;
using FarmDungeon;
using FarmGame.Farmhouse;
using FarmGame.MenuSystem;
using FarmGame.Skills;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace FarmGame.Audio
{
    /// <summary>
    /// Centralized pooled 2D Gameplay SFX manager routed strictly through GameAudioMixer's SFX group.
    /// Provides pitch variation, per-event cooldown debouncing, smart footstep surface detection,
    /// and automatic SkillManager SFX event wiring.
    /// </summary>
    [DefaultExecutionOrder(-1200)]
    public sealed class GameplaySFXManager : MonoBehaviour
    {
        private const int PoolSize = 8;

        public static GameplaySFXManager Instance { get; private set; }

        private GameplaySFXLibrary library;
        private AudioSource[] pool;
        private AudioMixerGroup sfxGroup;
        private int nextPoolIndex;
        private int lastFootstepIndex = -1;

        private readonly Dictionary<string, float> lastPlayedAt = new(32, StringComparer.Ordinal);

        // Cached scene references for zero-GC footstep surface detection
        private FarmSoilManager cachedSoil;
        private readonly List<Tilemap> surfaceTilemaps = new(8);
        private bool sceneIsDungeon;
        private bool sceneCacheValid;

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

        public static GameplaySFXManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("GameplaySFXManager");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameplaySFXManager>();
            return Instance;
        }

        public GameplaySFXLibrary Library
        {
            get
            {
                if (library == null) library = GameplaySFXLibrary.LoadDefault();
                return library;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }

            Instance = this;
            if (Application.isPlaying) DontDestroyOnLoad(gameObject);

            library = GameplaySFXLibrary.LoadDefault();
            InitializePool();
            BindMixerGroup();
            RefreshSceneSurfaceCache();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            SkillManager.OnExpGained += HandleSkillExpGained;
            SkillManager.OnLevelUp += HandleSkillLevelUp;
            SkillManager.OnSpecializationChosen += HandleSkillSpecChosen;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SkillManager.OnExpGained -= HandleSkillExpGained;
            SkillManager.OnLevelUp -= HandleSkillLevelUp;
            SkillManager.OnSpecializationChosen -= HandleSkillSpecChosen;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            BindMixerGroup();
            RefreshSceneSurfaceCache();
        }

        private void InitializePool()
        {
            if (pool != null && pool.Length == PoolSize) return;
            pool = new AudioSource[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                src.dopplerLevel = 0f;
                pool[i] = src;
            }
        }

        private void BindMixerGroup()
        {
            var sm = SettingsManager.EnsureInstance();
            if (sm != null) sfxGroup = sm.FindMixerGroup("SFX");
            if (pool == null) return;
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] != null && sfxGroup != null)
                    pool[i].outputAudioMixerGroup = sfxGroup;
            }
        }

        private void RefreshSceneSurfaceCache()
        {
            cachedSoil = FindFirstObjectByType<FarmSoilManager>();
            surfaceTilemaps.Clear();

            var active = SceneManager.GetActiveScene();
            sceneIsDungeon = DungeonManager.Instance != null ||
                             (active.IsValid() && active.name.IndexOf("dungeon", StringComparison.OrdinalIgnoreCase) >= 0);

            var allMaps = FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allMaps.Length; i++)
            {
                var tm = allMaps[i];
                if (tm == null) continue;
                if (cachedSoil != null && (tm == cachedSoil.FarmableTilemap || tm == cachedSoil.SoilStateTilemap))
                    continue;
                string n = tm.gameObject.name.ToLowerInvariant();
                if (n.Contains("path") || n.Contains("road") || n.Contains("stone") || n.Contains("cobble") ||
                    n.Contains("brick") || n.Contains("bridge") || n.Contains("wood") || n.Contains("floor") ||
                    n.Contains("pave") || n.Contains("ground") || n.Contains("walk") || n.Contains("dirt"))
                {
                    surfaceTilemaps.Add(tm);
                }
            }

            sceneCacheValid = true;
        }

        // =====================================================================
        // CORE POOLED PLAYBACK
        // =====================================================================

        public static void PlayClip(
            AudioClip clip,
            float volume = 0.65f,
            float pitchMin = 0.94f,
            float pitchMax = 1.06f,
            string cooldownKey = null,
            float cooldown = 0f)
        {
            if (!Application.isPlaying || clip == null) return;
            EnsureInstance().PlayInternal(clip, volume, pitchMin, pitchMax, cooldownKey, cooldown);
        }

        private void PlayInternal(
            AudioClip clip,
            float volume,
            float pitchMin,
            float pitchMax,
            string cooldownKey,
            float cooldown)
        {
            if (clip == null) return;

            float now = Time.unscaledTime;
            if (!string.IsNullOrEmpty(cooldownKey) && cooldown > 0f)
            {
                if (lastPlayedAt.TryGetValue(cooldownKey, out float last) && now - last < cooldown)
                    return;
                lastPlayedAt[cooldownKey] = now;
            }

            if (pool == null || pool.Length == 0) InitializePool();
            if (sfxGroup == null) BindMixerGroup();

            AudioSource chosen = AcquireSource();
            if (chosen == null) return;

            if (chosen.outputAudioMixerGroup == null && sfxGroup != null)
                chosen.outputAudioMixerGroup = sfxGroup;

            float scale = Library != null ? Library.masterSfxScale : 1f;
            float finalVol = Mathf.Clamp01(volume * scale);
            if (finalVol <= 0.001f) return;

            float lo = Mathf.Clamp(Mathf.Min(pitchMin, pitchMax), 0.5f, 2f);
            float hi = Mathf.Clamp(Mathf.Max(pitchMin, pitchMax), 0.5f, 2f);
            chosen.pitch = Mathf.Approximately(lo, hi) ? lo : UnityEngine.Random.Range(lo, hi);
            chosen.volume = finalVol;
            chosen.clip = clip;
            chosen.Play();
        }

        private AudioSource AcquireSource()
        {
            // Prefer a non-playing pooled AudioSource so active pitches are never disturbed
            for (int i = 0; i < pool.Length; i++)
            {
                int idx = (nextPoolIndex + i) % pool.Length;
                if (pool[idx] != null && !pool[idx].isPlaying)
                {
                    nextPoolIndex = (idx + 1) % pool.Length;
                    return pool[idx];
                }
            }

            // All busy: round-robin steal oldest slot
            var fallback = pool[nextPoolIndex];
            nextPoolIndex = (nextPoolIndex + 1) % pool.Length;
            return fallback;
        }

        // =====================================================================
        // FOOTSTEP SURFACE DETECTION & PLAYBACK
        // =====================================================================

        public static SurfaceType DetectSurfaceAt(Vector3 worldPos)
        {
            if (!Application.isPlaying) return SurfaceType.Grass;
            return EnsureInstance().DetectSurfaceInternal(worldPos);
        }

        private SurfaceType DetectSurfaceInternal(Vector3 worldPos)
        {
            if (!sceneCacheValid) RefreshSceneSurfaceCache();

            // 1. Stone when inside Dungeon (checked BEFORE IsIndoors because DungeonManager sets GameplayEnvironment.IsIndoors = true)
            if (sceneIsDungeon || DungeonManager.Instance != null)
                return SurfaceType.Stone;

            // 2. Wood when inside Farmhouse or any IndoorEnvironmentArea / Town interior
            if (GameplayEnvironment.IsIndoors) return SurfaceType.Wood;
            if (FarmhouseController.Instance != null && FarmhouseController.Instance.IsPlayerInside)
                return SurfaceType.Wood;

            // 3. Dirt when standing on tilled farm soil
            if (cachedSoil != null && cachedSoil.FarmableTilemap != null)
            {
                Vector3Int cell = cachedSoil.FarmableTilemap.WorldToCell(worldPos);
                if (cachedSoil.IsTilled(cell))
                    return SurfaceType.Dirt;
            }

            // 4. Inspect path/bridge/stone/wood/dirt overlay tilemaps if present at worldPos
            for (int i = 0; i < surfaceTilemaps.Count; i++)
            {
                var tm = surfaceTilemaps[i];
                if (tm == null || !tm.gameObject.activeInHierarchy) continue;
                Vector3Int cell = tm.WorldToCell(worldPos);
                TileBase tile = tm.GetTile(cell);
                if (tile == null) continue;

                string tileName = tile.name.ToLowerInvariant();
                string mapName = tm.gameObject.name.ToLowerInvariant();

                if (ContainsAny(tileName, "wood", "plank", "bridge", "dock", "porch", "floor") ||
                    ContainsAny(mapName, "wood", "plank", "bridge", "dock"))
                    return SurfaceType.Wood;

                if (ContainsAny(tileName, "stone", "cobble", "brick", "pave", "slate", "rock", "road", "gravel") ||
                    ContainsAny(mapName, "stone", "cobble", "brick", "pave", "road"))
                    return SurfaceType.Stone;

                if (ContainsAny(tileName, "dirt", "soil", "mud", "sand", "clay", "path") ||
                    ContainsAny(mapName, "dirt", "soil", "path"))
                    return SurfaceType.Dirt;
            }

            // 5. Default outdoor farm/town ground -> Grass
            return SurfaceType.Grass;
        }

        private static bool ContainsAny(string haystack, params string[] needles)
        {
            if (string.IsNullOrEmpty(haystack)) return false;
            for (int i = 0; i < needles.Length; i++)
                if (haystack.Contains(needles[i])) return true;
            return false;
        }

        public static void PlayFootstepAt(Vector3 worldPos)
        {
            if (!Application.isPlaying) return;
            var inst = EnsureInstance();
            PlayFootstep(inst.DetectSurfaceInternal(worldPos));
        }

        public static void PlayFootstep(SurfaceType surface)
        {
            if (!Application.isPlaying) return;
            var inst = EnsureInstance();
            var lib = inst.Library;
            if (lib == null) return;
            var clips = lib.GetFootsteps(surface);
            var clip = GameplaySFXLibrary.PickVariant(clips, ref inst.lastFootstepIndex);
            if (clip == null) return;
            inst.PlayInternal(clip, lib.footstepVolume, 0.90f, 1.10f, "footstep", 0.16f);
        }

        // =====================================================================
        // FARMING SFX HELPERS
        // =====================================================================

        public static void PlayHoeTill() =>
            PlayLibraryClip(l => l.hoeTill, 0.62f, 0.92f, 1.08f, "hoe_till", 0.08f);

        public static void PlaySeedPlant() =>
            PlayLibraryClip(l => l.seedPlant, 0.58f, 0.93f, 1.08f, "seed_plant", 0.07f);

        public static void PlayCropHarvest() =>
            PlayLibraryClip(l => l.cropHarvest, 0.65f, 0.94f, 1.08f, "crop_harvest", 0.08f);

        public static void PlayWaterPour() =>
            PlayLibraryClip(l => l.waterPour, 0.56f, 0.94f, 1.06f, "water_pour", 0.08f);

        public static void PlayWaterRefill() =>
            PlayLibraryClip(l => l.waterRefill, 0.60f, 0.95f, 1.05f, "water_refill", 0.12f);

        public static void PlayScytheCut() =>
            PlayLibraryClip(l => l.scytheCut, 0.58f, 0.92f, 1.08f, "scythe_cut", 0.08f);

        public static void PlayItemPickup() =>
            PlayLibraryClip(l => l.itemPickup, 0.52f, 0.94f, 1.12f, "item_pickup", 0.06f);

        // =====================================================================
        // TOOLS, TREES & MINING SFX HELPERS
        // =====================================================================

        public static void PlayAxeChop() =>
            PlayLibraryClip(l => l.axeChop, 0.64f, 0.91f, 1.07f, "axe_chop", 0.08f);

        public static void PlayTreeFall() =>
            PlayLibraryClip(l => l.treeFall, 0.72f, 0.93f, 1.03f, "tree_fall", 0.15f);

        public static void PlayPickaxeMine() =>
            PlayLibraryClip(l => l.pickaxeMine, 0.64f, 0.92f, 1.08f, "pickaxe_mine", 0.08f);

        public static void PlayRockBreak() =>
            PlayLibraryClip(l => l.rockBreak, 0.70f, 0.92f, 1.06f, "rock_break", 0.08f);

        public static void PlayToolImpact(EquipmentKind kind)
        {
            switch (kind)
            {
                case EquipmentKind.Hoe:
                case EquipmentKind.Shovel:
                    PlayHoeTill();
                    break;
                case EquipmentKind.Axe:
                    PlayAxeChop();
                    break;
                case EquipmentKind.Pickaxe:
                    PlayPickaxeMine();
                    break;
                case EquipmentKind.Scythe:
                    PlayScytheCut();
                    break;
            }
        }

        // =====================================================================
        // ANIMALS & FISHING SFX FALLBACK HELPERS
        // =====================================================================

        public static void PlayAnimalPet() =>
            PlayLibraryClip(l => l.animalPet, 0.60f, 0.95f, 1.08f, "animal_pet", 0.12f);

        public static void PlayAnimalHarvest() =>
            PlayLibraryClip(l => l.animalHarvest, 0.62f, 0.94f, 1.06f, "animal_harvest", 0.10f);

        public static void PlayAnimalFeed() =>
            PlayLibraryClip(l => l.animalFeed, 0.56f, 0.94f, 1.06f, "animal_feed", 0.10f);

        public static void PlayFishCast() =>
            PlayLibraryClip(l => l.fishCast, 0.58f, 0.95f, 1.06f, "fish_cast", 0.10f);

        public static void PlayFishSplash() =>
            PlayLibraryClip(l => l.fishSplash, 0.62f, 0.94f, 1.06f, "fish_splash", 0.10f);

        public static void PlayFishBite() =>
            PlayLibraryClip(l => l.fishBite, 0.72f, 0.98f, 1.04f, "fish_bite", 0.10f);

        public static void PlayFishCatch() =>
            PlayLibraryClip(l => l.fishCatch, 0.74f, 0.98f, 1.03f, "fish_catch", 0.12f);

        public static void PlayFishEscape() =>
            PlayLibraryClip(l => l.fishEscape, 0.58f, 0.95f, 1.04f, "fish_escape", 0.12f);

        // =====================================================================
        // ECONOMY, CRAFTING, COOKING & BLACKSMITH SFX HELPERS
        // =====================================================================

        public static void PlayCoinBuy() =>
            PlayLibraryClip(l => l.coinBuy, 0.62f, 0.96f, 1.06f, "coin_buy", 0.07f);

        public static void PlayCoinSell() =>
            PlayLibraryClip(l => l.coinSell, 0.64f, 0.96f, 1.06f, "coin_sell", 0.07f);

        public static void PlayCraft() =>
            PlayLibraryClip(l => l.craftComplete, 0.66f, 0.95f, 1.05f, "craft", 0.08f);

        public static void PlayCook() =>
            PlayLibraryClip(l => l.cookSizzle, 0.65f, 0.95f, 1.05f, "cook", 0.08f);

        public static void PlayBlacksmithAnvil() =>
            PlayLibraryClip(l => l.blacksmithAnvil, 0.72f, 0.95f, 1.05f, "blacksmith", 0.10f);

        // =====================================================================
        // DOORS & WORLD POLISH SFX HELPERS
        // =====================================================================

        public static void PlayDoorOpen() =>
            PlayLibraryClip(l => l.doorOpen, 0.64f, 0.95f, 1.05f, "door_open", 0.12f);

        public static void PlayDoorClose() =>
            PlayLibraryClip(l => l.doorClose, 0.62f, 0.95f, 1.05f, "door_close", 0.12f);

        public static void PlaySleepChime() =>
            PlayLibraryClip(l => l.sleepChime, 0.68f, 0.99f, 1.01f, "sleep_chime", 0.50f);

        public static void PlayPortalWarp() =>
            PlayLibraryClip(l => l.portalWarp, 0.72f, 0.97f, 1.03f, "portal_warp", 0.30f);

        // =====================================================================
        // SKILLS SFX (AUTO-WIRED TO SKILLMANAGER EVENTS)
        // =====================================================================

        public static void PlayExpGain()
        {
            var cfg = SkillSystemConfig.Load();
            AudioClip clip = cfg != null && cfg.expGainClip != null ? cfg.expGainClip : Instance?.Library?.expGain;
            PlayClip(clip, 0.34f, 0.96f, 1.08f, "skill_exp", 0.35f);
        }

        public static void PlayLevelUp()
        {
            var cfg = SkillSystemConfig.Load();
            AudioClip clip = cfg != null && cfg.levelUpClip != null ? cfg.levelUpClip : Instance?.Library?.levelUp;
            PlayClip(clip, 0.76f, 1.0f, 1.0f, "skill_levelup", 0.25f);
        }

        public static void PlaySpecChosen()
        {
            var cfg = SkillSystemConfig.Load();
            AudioClip clip = cfg != null && cfg.specializationChosenClip != null ? cfg.specializationChosenClip : Instance?.Library?.specChosen;
            PlayClip(clip, 0.76f, 1.0f, 1.0f, "skill_spec", 0.20f);
        }

        private void HandleSkillExpGained(SkillType skill, int amount, SkillProgressSnapshot snap)
        {
            if (amount > 0) PlayExpGain();
        }

        private void HandleSkillLevelUp(SkillType skill, int newLevel)
        {
            PlayLevelUp();
        }

        private void HandleSkillSpecChosen(SkillType skill, int milestone, SpecializationId chosen)
        {
            PlaySpecChosen();
        }

        private static void PlayLibraryClip(
            Func<GameplaySFXLibrary, AudioClip> selector,
            float volume,
            float pitchMin,
            float pitchMax,
            string cooldownKey,
            float cooldown)
        {
            if (!Application.isPlaying) return;
            var inst = EnsureInstance();
            var lib = inst.Library;
            if (lib == null) return;
            AudioClip clip = selector(lib);
            if (clip == null) return;
            inst.PlayInternal(clip, volume, pitchMin, pitchMax, cooldownKey, cooldown);
        }
    }
}
