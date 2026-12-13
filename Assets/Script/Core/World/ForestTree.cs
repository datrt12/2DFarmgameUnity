// ============================================================================
// [CHỨC NĂNG]: Hệ thống Cây Rừng 3 Loài & Tái sinh
// [MODULE]:    Assets/Script/Core/World/
// [MÔ TẢ]:     Quản lý HP cây (Sồi, Phong, Thông), chặt đổ tán rơi gỗ/nhựa/hạt giống và mọc lại qua ngày.
// ============================================================================
using System;
using System.Collections.Generic;
using FarmDungeon;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Full Stardew-style choppable Forest Tree (Oak, Maple, Pine).
/// Supports directional chop shake, leaf bursts, falling canopy animation leaving a persistent stump,
/// chopping the stump for extra wood & sap, species seed & sap drops, 4-season visuals,
/// multi-day automatic regrowth, and full checksummed save/load persistence.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SortingGroup))]
public sealed class ForestTree : MonoBehaviour
{
    public const float CanopyPivotLocalY = 0.625f; // 10px / 16 PPU -> exact zero-seam alignment with stump

    private static readonly List<ForestTree> ActiveTrees = new();

    [Header("Identity & Species")]
    public string persistentID;
    public ForestTreeSpecies species = ForestTreeSpecies.Oak;
    public ForestTreeLibrary library;
    public ForestTreeStage initialStage = ForestTreeStage.Mature;
    public bool skipSavePersistence;

    public static event Action<ForestTree> OnTreeFelled;

    [Header("Health & Tool Tier")]
    [Min(1)] public int matureMaxHp = 10;
    [Min(1)] public int stumpMaxHp = 6;
    [Min(1)] public int youngMaxHp = 4;
    [Range(0, 5)] public int minimumTier = 0;

    [Header("Visual Children")]
    public SpriteRenderer stumpRenderer;
    public SpriteRenderer canopyRenderer;
    public SpriteRenderer growthRenderer;
    public SpriteRenderer shadowRenderer;

    [Header("Colliders & Canopy Fade")]
    public BoxCollider2D trunkCollider;
    public BoxCollider2D hitCollider;
    public BoxCollider2D canopyFadeCollider;
    public TreeCanopyFader canopyFader;

    public ForestTreeStage Stage { get; private set; } = ForestTreeStage.Mature;
    public int CurrentHp { get; private set; }
    public int DaysInStage { get; private set; }
    public int LastProcessedDaySerial { get; private set; }

    public bool IsChoppable =>
        Stage == ForestTreeStage.Mature ||
        Stage == ForestTreeStage.Stump ||
        Stage == ForestTreeStage.YoungTree;

    private SeasonType currentSeason = SeasonType.Spring;
    private FarmGameTime subscribedClock;
    private bool initialized;
    private bool restoredFromSave;
    private bool pendingSolidEnable;
    private bool pendingFallLoot;
    private Vector3 pendingFallLootOrigin;
    private float shakeTimer;
    private float shakeDuration;
    private float shakeSign = 1f;
    private float flashUntil;
    private Vector3 baseCanopyLocalPos = new(0f, CanopyPivotLocalY, 0f);
    private Vector3 baseStumpLocalPos = Vector3.zero;
    private readonly Collider2D[] overlapBuffer = new Collider2D[8];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveTrees.Clear();
        OnTreeFelled = null;
    }

    public static IReadOnlyList<ForestTree> AllActive => ActiveTrees;

    public static void ApplySeasonToAll(SeasonType season)
    {
        for (int i = 0; i < ActiveTrees.Count; i++)
            if (ActiveTrees[i] != null)
                ActiveTrees[i].ApplySeason(season);
    }

    public static void RestoreAllInScene()
    {
        var trees = FindObjectsByType<ForestTree>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < trees.Length; i++)
            if (trees[i] != null)
                trees[i].RestoreState();
    }

    public static int ComputeDaySerial(GameDate date)
    {
        if (!date.IsValid) return 0;
        return (int)(new DateTime(date.year, date.month, date.day).Ticks / TimeSpan.TicksPerDay);
    }

    public static int GetCurrentDaySerial()
    {
        var clock = FarmGameTime.Instance;
        return clock != null && clock.Date.IsValid ? ComputeDaySerial(clock.Date) : 0;
    }

    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    private void Awake()
    {
        EnsureStructureReferences();
        if (library == null) library = ForestTreeLibrary.LoadDefault();
        if (!initialized)
        {
            Stage = initialStage;
            CurrentHp = GetMaxHpForStage(Stage);
            DaysInStage = 0;
            LastProcessedDaySerial = GetCurrentDaySerial();
            initialized = true;
        }
    }

    // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
    private void OnEnable()
    {
        if (!ActiveTrees.Contains(this)) ActiveTrees.Add(this);
        EnsureStructureReferences();
        if (library == null) library = ForestTreeLibrary.LoadDefault();
        ConnectClock();
        SyncSeasonFromScene();
        RefreshVisualsAndColliders();
    }

    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    private void Start()
    {
        ConnectClock();
        RestoreState();
    }

    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    private void OnDisable()
    {
        ActiveTrees.Remove(this);
        DisconnectClock();
        FlushPendingFallLootIfSafe();
    }

    private void ConnectClock()
    {
        if (subscribedClock == null && FarmGameTime.Instance != null)
        {
            subscribedClock = FarmGameTime.Instance;
            subscribedClock.DayChanged += HandleDayChanged;
            subscribedClock.SeasonChanged += ApplySeason;
        }
    }

    private void DisconnectClock()
    {
        if (subscribedClock != null)
        {
            subscribedClock.DayChanged -= HandleDayChanged;
            subscribedClock.SeasonChanged -= ApplySeason;
            subscribedClock = null;
        }
    }

    private void SyncSeasonFromScene()
    {
        if (FarmGameTime.Instance != null)
        {
            currentSeason = FarmGameTime.Instance.Season;
            return;
        }
        var sc = FindFirstObjectByType<FarmSeasonController>();
        if (sc != null)
            currentSeason = sc.AppliedSeason;
    }

    public void EnsureStructureReferences()
    {
        if (stumpRenderer == null)
        {
            var tr = transform.Find("Stump");
            if (tr != null) stumpRenderer = tr.GetComponent<SpriteRenderer>();
        }
        if (canopyRenderer == null)
        {
            var tr = transform.Find("Canopy");
            if (tr != null) canopyRenderer = tr.GetComponent<SpriteRenderer>();
        }
        if (growthRenderer == null)
        {
            var tr = transform.Find("Growth");
            if (tr != null) growthRenderer = tr.GetComponent<SpriteRenderer>();
        }
        if (shadowRenderer == null)
        {
            var tr = transform.Find("Shadow");
            if (tr != null) shadowRenderer = tr.GetComponent<SpriteRenderer>();
        }
        if (canopyFader == null)
            canopyFader = GetComponentInChildren<TreeCanopyFader>(true);
        if (canopyFadeCollider == null && canopyFader != null)
            canopyFadeCollider = canopyFader.GetComponent<BoxCollider2D>();

        if (trunkCollider == null)
        {
            var cols = GetComponents<BoxCollider2D>();
            for (int i = 0; i < cols.Length; i++)
            {
                if (!cols[i].isTrigger) { trunkCollider = cols[i]; break; }
            }
        }
        if (hitCollider == null)
        {
            var hitTr = transform.Find("ChopHitbox");
            if (hitTr != null) hitCollider = hitTr.GetComponent<BoxCollider2D>();
        }

        if (canopyRenderer != null)
            baseCanopyLocalPos = new Vector3(0f, CanopyPivotLocalY, 0f);
        if (stumpRenderer != null)
            baseStumpLocalPos = Vector3.zero;
    }

    public int GetMaxHpForStage(ForestTreeStage stage) => stage switch
    {
        ForestTreeStage.Mature => Mathf.Max(1, matureMaxHp),
        ForestTreeStage.Stump => Mathf.Max(1, stumpMaxHp),
        ForestTreeStage.YoungTree => Mathf.Max(1, youngMaxHp),
        _ => 0
    };

    public bool Accepts(ToolDefinition tool)
    {
        if (tool == null || tool.kind != EquipmentKind.Axe) return false;
        if ((int)tool.tier < minimumTier) return false;
        return IsChoppable;
    }

    public bool Hit(ToolDefinition tool, Vector3 attackerPosition)
    {
        if (!Accepts(tool)) return false;  // Chỉ cho phép chặt cây bằng Rìu đạt cấp bậc yêu cầu

        int damage = Mathf.Max(1, tool.power);
        CurrentHp = Mathf.Max(0, CurrentHp - damage);
        shakeSign = attackerPosition.x <= transform.position.x ? -1f : 1f;
        shakeDuration = 0.24f;
        shakeTimer = shakeDuration;
        flashUntil = Time.time + 0.11f;

        FarmActionFeedback.EmitTool(transform.position + Vector3.up * 0.55f, EquipmentKind.Axe);

        var spData = GetSpeciesData();
        int sIdx = (int)currentSeason;
        if (spData != null && (Stage == ForestTreeStage.Mature || Stage == ForestTreeStage.YoungTree))
        {
            Vector3 canopyCenter = transform.position + new Vector3(0f, Stage == ForestTreeStage.Mature ? 2.4f : 1.1f, 0f);
            ForestTreeLeafParticle.SpawnBurst(
                canopyCenter,
                spData.GetLeaf(sIdx, false),
                spData.GetLeaf(sIdx, true),
                Stage == ForestTreeStage.Mature ? 3 : 2,
                Stage == ForestTreeStage.Mature ? 0.85f : 0.4f);
        }

        if (CurrentHp <= 0)
        {
            HandleStageDepleted(attackerPosition);
        }
        else
        {
            SaveStateToPlayerData();
        }

        return true;
    }

    private void HandleStageDepleted(Vector3 attackerPosition)
    {
        int todaySerial = GetCurrentDaySerial();
        var spData = GetSpeciesData();
        int sIdx = (int)currentSeason;

        if (Stage == ForestTreeStage.Mature)
        {
            // Fall away from player: player on left -> fall right (negative Z angle = -90)
            float fallSign = attackerPosition.x <= transform.position.x ? -1f : 1f;
            Sprite canopySprite = canopyRenderer != null ? canopyRenderer.sprite : spData?.GetCanopy(sIdx);
            Sprite leafA = spData?.GetLeaf(sIdx, false);
            Sprite leafB = spData?.GetLeaf(sIdx, true);
            Vector3 pivotWorld = canopyRenderer != null
                ? canopyRenderer.transform.position
                : transform.position + new Vector3(0f, CanopyPivotLocalY, 0f);

            Stage = ForestTreeStage.Stump;
            CurrentHp = GetMaxHpForStage(ForestTreeStage.Stump);
            DaysInStage = 0;
            LastProcessedDaySerial = todaySerial;
            pendingFallLoot = true;
            pendingFallLootOrigin = pivotWorld + new Vector3(fallSign < 0f ? 1.8f : -1.8f, -0.25f, 0f);

            RefreshVisualsAndColliders();
            SaveStateToPlayerData();

            AudioClip fallClip = library != null && library.fallImpactSound != null
                ? library.fallImpactSound
                : DungeonPlayer.Instance?.content?.hit;

            if (Application.isPlaying)
            {
                ForestTreeFallingCanopy.Spawn(
                    pivotWorld,
                    transform.lossyScale,
                    canopySprite,
                    leafA,
                    leafB,
                    fallSign,
                    fallClip,
                    landingPos =>
                    {
                        if (!pendingFallLoot) return;
                        pendingFallLoot = false;
                        SpawnMatureFellDrops(landingPos);
                    });
            }
            else
            {
                pendingFallLoot = false;
                SpawnMatureFellDrops(pendingFallLootOrigin);
            }
            OnTreeFelled?.Invoke(this);
        }
        else if (Stage == ForestTreeStage.Stump)
        {
            SpawnStumpChopDrops(transform.position + Vector3.up * 0.2f);
            FarmActionFeedback.EmitTool(transform.position + Vector3.up * 0.25f, EquipmentKind.Axe);

            Stage = ForestTreeStage.Cleared;
            CurrentHp = 0;
            DaysInStage = 0;
            LastProcessedDaySerial = todaySerial;

            RefreshVisualsAndColliders();
            SaveStateToPlayerData();
        }
        else if (Stage == ForestTreeStage.YoungTree)
        {
            SpawnYoungTreeChopDrops(transform.position + Vector3.up * 0.3f);
            if (spData != null)
            {
                ForestTreeLeafParticle.SpawnBurst(
                    transform.position + Vector3.up * 1.0f,
                    spData.GetLeaf(sIdx, false),
                    spData.GetLeaf(sIdx, true),
                    5, 0.55f);
            }

            Stage = ForestTreeStage.Cleared;
            CurrentHp = 0;
            DaysInStage = 0;
            LastProcessedDaySerial = todaySerial;

            RefreshVisualsAndColliders();
            SaveStateToPlayerData();
            OnTreeFelled?.Invoke(this);
        }
    }

    private void FlushPendingFallLootIfSafe()
    {
        if (!pendingFallLoot) return;
        pendingFallLoot = false;
        // Record drops directly so scene transitions mid-fall never lose loot
        SpawnMatureFellDrops(pendingFallLootOrigin);
    }

    private ForestTreeLibrary ResolveLibrary() => library != null ? library : ForestTreeLibrary.LoadDefault();

    private void SpawnMatureFellDrops(Vector3 center)
    {
        var lib = ResolveLibrary();
        if (lib == null) return;

        int woodCount = UnityEngine.Random.Range(lib.matureWoodMin, lib.matureWoodMax + 1);
        int sapCount = UnityEngine.Random.Range(lib.matureSapMin, lib.matureSapMax + 1);
        var spData = GetSpeciesData();
        int seedCount = (spData != null && spData.seedItem != null && UnityEngine.Random.value <= lib.matureSeedChance)
            ? UnityEngine.Random.Range(lib.matureSeedMin, lib.matureSeedMax + 1)
            : 0;

        SpawnScatteredStacks(lib.woodItem, woodCount, center, 2, 1.15f);
        if (sapCount > 0) SpawnScatteredStacks(lib.sapItem, sapCount, center, 1, 0.95f);
        if (seedCount > 0 && spData != null) SpawnScatteredStacks(spData.seedItem, seedCount, center, 1, 1.05f);
    }

    private void SpawnStumpChopDrops(Vector3 center)
    {
        var lib = ResolveLibrary();
        if (lib == null) return;

        int woodCount = UnityEngine.Random.Range(lib.stumpWoodMin, lib.stumpWoodMax + 1);
        int sapCount = UnityEngine.Random.Range(lib.stumpSapMin, lib.stumpSapMax + 1);

        SpawnScatteredStacks(lib.woodItem, woodCount, center, 1, 0.75f);
        if (sapCount > 0) SpawnScatteredStacks(lib.sapItem, sapCount, center, 1, 0.70f);
    }

    private void SpawnYoungTreeChopDrops(Vector3 center)
    {
        var lib = ResolveLibrary();
        if (lib == null) return;

        int woodCount = UnityEngine.Random.Range(lib.youngWoodMin, lib.youngWoodMax + 1);
        int sapCount = UnityEngine.Random.Range(lib.youngSapMin, lib.youngSapMax + 1);

        SpawnScatteredStacks(lib.woodItem, woodCount, center, 1, 0.65f);
        if (sapCount > 0) SpawnScatteredStacks(lib.sapItem, sapCount, center, 1, 0.65f);
    }

    private void SpawnScatteredStacks(ItemData item, int totalAmount, Vector3 origin, int splitPieces, float radius)
    {
        if (item == null || totalAmount <= 0) return;
        var drops = DungeonPlayer.Instance?.GetComponent<EquipmentWorldDrops>();

        int pieces = Mathf.Clamp(splitPieces, 1, totalAmount);
        int baseQty = totalAmount / pieces;
        int remainder = totalAmount % pieces;

        for (int i = 0; i < pieces; i++)
        {
            int qty = baseQty + (i < remainder ? 1 : 0);
            if (qty <= 0) continue;
            Vector2 offset = UnityEngine.Random.insideUnitCircle * radius;
            if (offset.sqrMagnitude < 0.08f) offset = new Vector2(0.4f * (i % 2 == 0 ? 1f : -1f), -0.25f);
            Vector3 target = origin + new Vector3(offset.x, offset.y, 0f);

            if (drops != null)
                drops.Spawn(item, qty, origin, target);
            else if (Application.isPlaying)
                Collectable.SpawnDrop(item, qty, origin, target);
        }
    }

    private void HandleDayChanged()
    {
        int todaySerial = GetCurrentDaySerial();
        if (LastProcessedDaySerial <= 0)
        {
            LastProcessedDaySerial = todaySerial > 0 ? todaySerial - 1 : 0;
        }

        int elapsedDays = todaySerial > 0 ? Math.Max(1, todaySerial - LastProcessedDaySerial) : 1;
        AdvanceDays(elapsedDays, todaySerial);
    }

    /// <summary>
    /// Advances tree regrowth deterministically by the given number of game days.
    /// Public for both daily clock ticks and automated verification tests.
    /// </summary>
    public void AdvanceDays(int daysElapsed, int newDaySerial = -1)
    {
        if (daysElapsed <= 0) return;
        var lib = ResolveLibrary();
        int clearedDays = lib != null ? Mathf.Max(1, lib.clearedToSeedDays) : 1;
        int stageDays = lib != null ? Mathf.Max(1, lib.daysPerGrowthStage) : 1;
        int stumpDays = lib != null ? Mathf.Max(1, lib.stumpToYoungDays) : 3;
        bool growWinter = lib == null || lib.growInWinter;

        bool changed = false;
        for (int d = 0; d < daysElapsed; d++)
        {
            if (Stage == ForestTreeStage.Mature) break;
            if (!growWinter && currentSeason == SeasonType.Winter) continue;

            DaysInStage++;
            changed = true;

            switch (Stage)
            {
                case ForestTreeStage.Cleared:
                    if (DaysInStage >= clearedDays)
                    {
                        Stage = ForestTreeStage.Seed;
                        DaysInStage = 0;
                        CurrentHp = 0;
                    }
                    break;
                case ForestTreeStage.Seed:
                    if (DaysInStage >= stageDays)
                    {
                        Stage = ForestTreeStage.Sprout;
                        DaysInStage = 0;
                        CurrentHp = 0;
                    }
                    break;
                case ForestTreeStage.Sprout:
                    if (DaysInStage >= stageDays)
                    {
                        Stage = ForestTreeStage.Sapling;
                        DaysInStage = 0;
                        CurrentHp = 0;
                    }
                    break;
                case ForestTreeStage.Sapling:
                    if (DaysInStage >= stageDays)
                    {
                        Stage = ForestTreeStage.YoungTree;
                        DaysInStage = 0;
                        CurrentHp = GetMaxHpForStage(ForestTreeStage.YoungTree);
                    }
                    break;
                case ForestTreeStage.YoungTree:
                    if (DaysInStage >= stageDays)
                    {
                        Stage = ForestTreeStage.Mature;
                        DaysInStage = 0;
                        CurrentHp = GetMaxHpForStage(ForestTreeStage.Mature);
                    }
                    break;
                case ForestTreeStage.Stump:
                    if (DaysInStage >= stumpDays)
                    {
                        Stage = ForestTreeStage.YoungTree;
                        DaysInStage = 0;
                        CurrentHp = GetMaxHpForStage(ForestTreeStage.YoungTree);
                    }
                    break;
            }
        }

        if (newDaySerial > 0) LastProcessedDaySerial = newDaySerial;
        else if (LastProcessedDaySerial > 0) LastProcessedDaySerial += daysElapsed;
        else LastProcessedDaySerial = GetCurrentDaySerial();

        if (changed)
        {
            RefreshVisualsAndColliders();
            SaveStateToPlayerData();
            OnTreeFelled?.Invoke(this);
        }
    }

    public void SetStageImmediate(ForestTreeStage newStage, int daysInStage = 0, int? hpOverride = null)
    {
        Stage = newStage;
        DaysInStage = Mathf.Max(0, daysInStage);
        CurrentHp = hpOverride.HasValue ? Mathf.Max(0, hpOverride.Value) : GetMaxHpForStage(newStage);
        LastProcessedDaySerial = GetCurrentDaySerial();
        initialized = true;
        RefreshVisualsAndColliders();
    }

    public void ApplySeason(SeasonType season)
    {
        currentSeason = season;
        RefreshVisualsAndColliders();
    }

    public void RestoreState()
    {
        EnsureStructureReferences();
        if (library == null) library = ForestTreeLibrary.LoadDefault();
        SyncSeasonFromScene();

        if (skipSavePersistence)
        {
            Stage = initialStage;
            CurrentHp = GetMaxHpForStage(Stage);
            DaysInStage = 0;
            LastProcessedDaySerial = GetCurrentDaySerial();
            initialized = true;
            RefreshVisualsAndColliders();
            return;
        }

        var data = DungeonPlayer.Instance?.Data;
        int todaySerial = GetCurrentDaySerial();
        ForestTreeRecord record = null;
        if (data != null && data.hasForestTrees && data.forestTrees != null && !string.IsNullOrEmpty(persistentID))
        {
            for (int i = 0; i < data.forestTrees.Count; i++)
            {
                if (data.forestTrees[i] != null && data.forestTrees[i].id == persistentID)
                {
                    record = data.forestTrees[i];
                    break;
                }
            }
        }

        if (record != null)
        {
            Stage = (ForestTreeStage)Mathf.Clamp(record.stage, 0, (int)ForestTreeStage.Stump);
            CurrentHp = Mathf.Clamp(record.hp, 0, Mathf.Max(1, GetMaxHpForStage(Stage)));
            if (IsChoppable && CurrentHp <= 0) CurrentHp = GetMaxHpForStage(Stage);
            DaysInStage = Mathf.Max(0, record.daysInStage);
            LastProcessedDaySerial = record.lastProcessedDaySerial;
            initialized = true;
            restoredFromSave = true;

            if (todaySerial > 0 && LastProcessedDaySerial > 0 && todaySerial > LastProcessedDaySerial)
            {
                AdvanceDays(todaySerial - LastProcessedDaySerial, todaySerial);
                return;
            }
        }
        else if (!restoredFromSave || data != null)
        {
            Stage = initialStage;
            CurrentHp = GetMaxHpForStage(Stage);
            DaysInStage = 0;
            LastProcessedDaySerial = todaySerial;
            initialized = true;
        }

        RefreshVisualsAndColliders();
    }

    private void SaveStateToPlayerData()
    {
        if (skipSavePersistence) return;
        var player = DungeonPlayer.Instance;
        if (player?.Data == null || string.IsNullOrEmpty(persistentID)) return;

        var data = player.Data;
        data.forestTrees ??= new List<ForestTreeRecord>();
        data.hasForestTrees = true;

        ForestTreeRecord existing = null;
        for (int i = 0; i < data.forestTrees.Count; i++)
        {
            if (data.forestTrees[i] != null && data.forestTrees[i].id == persistentID)
            {
                existing = data.forestTrees[i];
                break;
            }
        }

        if (existing == null)
        {
            existing = new ForestTreeRecord { id = persistentID };
            data.forestTrees.Add(existing);
        }

        existing.stage = (int)Stage;
        existing.hp = CurrentHp;
        existing.daysInStage = DaysInStage;
        existing.lastProcessedDaySerial = LastProcessedDaySerial > 0 ? LastProcessedDaySerial : GetCurrentDaySerial();
        player.MarkDirty();
    }

    public ForestTreeSpeciesSprites GetSpeciesData()
    {
        var lib = ResolveLibrary();
        return lib != null ? lib.GetSpecies(species) : null;
    }

    public void RefreshVisualsAndColliders()
    {
        EnsureStructureReferences();
        var spData = GetSpeciesData();
        int sIdx = Mathf.Clamp((int)currentSeason, 0, 3);

        bool showStump = Stage == ForestTreeStage.Mature || Stage == ForestTreeStage.Stump;
        bool showCanopy = Stage == ForestTreeStage.Mature;
        bool showGrowth = Stage == ForestTreeStage.Seed || Stage == ForestTreeStage.Sprout ||
                          Stage == ForestTreeStage.Sapling || Stage == ForestTreeStage.YoungTree;
        bool showShadow = Stage == ForestTreeStage.Mature || Stage == ForestTreeStage.Stump || Stage == ForestTreeStage.YoungTree;

        if (stumpRenderer != null)
        {
            stumpRenderer.enabled = showStump;
            if (showStump && spData != null)
            {
                var sp = spData.GetStump(sIdx);
                if (sp != null) stumpRenderer.sprite = sp;
            }
            stumpRenderer.color = Color.white;
        }

        if (canopyRenderer != null)
        {
            canopyRenderer.enabled = showCanopy;
            if (showCanopy && spData != null)
            {
                var sp = spData.GetCanopy(sIdx);
                if (sp != null) canopyRenderer.sprite = sp;
            }
            if (!showCanopy)
            {
                canopyRenderer.transform.localRotation = Quaternion.identity;
                canopyRenderer.transform.localPosition = baseCanopyLocalPos;
                canopyRenderer.color = Color.white;
            }
        }

        if (growthRenderer != null)
        {
            growthRenderer.enabled = showGrowth;
            if (showGrowth && spData != null)
            {
                Sprite stageSprite = Stage switch
                {
                    ForestTreeStage.Seed => spData.GetSeed(sIdx),
                    ForestTreeStage.Sprout => spData.GetSprout(sIdx),
                    ForestTreeStage.Sapling => spData.GetSapling(sIdx),
                    ForestTreeStage.YoungTree => spData.GetYoungTree(sIdx),
                    _ => null
                };
                if (stageSprite != null) growthRenderer.sprite = stageSprite;
            }
            growthRenderer.color = Color.white;
        }

        if (shadowRenderer != null)
        {
            shadowRenderer.enabled = showShadow;
            if (showShadow)
            {
                shadowRenderer.transform.localScale = Stage == ForestTreeStage.Mature
                    ? new Vector3(2.2f, 0.85f, 1f)
                    : Stage == ForestTreeStage.Stump
                        ? new Vector3(1.15f, 0.55f, 1f)
                        : new Vector3(0.95f, 0.45f, 1f);
            }
        }

        if (canopyFadeCollider != null)
            canopyFadeCollider.enabled = showCanopy;
        if (canopyFader != null)
        {
            canopyFader.enabled = showCanopy;
            if (!showCanopy && canopyRenderer != null)
            {
                var c = canopyRenderer.color;
                c.a = 1f;
                canopyRenderer.color = c;
            }
        }

        bool wantSolid = Stage == ForestTreeStage.Mature || Stage == ForestTreeStage.Stump || Stage == ForestTreeStage.YoungTree;
        if (trunkCollider != null)
        {
            if (wantSolid)
            {
                trunkCollider.size = Stage == ForestTreeStage.YoungTree
                    ? new Vector2(0.45f, 0.30f)
                    : new Vector2(0.75f, 0.45f);
                trunkCollider.offset = new Vector2(0f, 0.22f);

                if (!trunkCollider.enabled && IsPlayerOverlappingTrunkArea())
                {
                    pendingSolidEnable = true;
                }
                else
                {
                    trunkCollider.enabled = true;
                    pendingSolidEnable = false;
                }
            }
            else
            {
                trunkCollider.enabled = false;
                pendingSolidEnable = false;
            }
        }

        if (hitCollider != null)
        {
            hitCollider.enabled = IsChoppable;
            if (Stage == ForestTreeStage.Mature)
            {
                hitCollider.size = new Vector2(1.15f, 1.35f);
                hitCollider.offset = new Vector2(0f, 0.65f);
            }
            else if (Stage == ForestTreeStage.Stump)
            {
                hitCollider.size = new Vector2(1.05f, 0.85f);
                hitCollider.offset = new Vector2(0f, 0.38f);
            }
            else if (Stage == ForestTreeStage.YoungTree)
            {
                hitCollider.size = new Vector2(0.90f, 1.10f);
                hitCollider.offset = new Vector2(0f, 0.55f);
            }
        }
    }

    private bool IsPlayerOverlappingTrunkArea()
    {
        if (!Application.isPlaying) return false;
        Vector2 center = (Vector2)transform.position + new Vector2(0f, 0.22f);
        int count = Physics2D.OverlapBox(center, new Vector2(0.85f, 0.65f), 0f, ContactFilter2D.noFilter, overlapBuffer);
        for (int i = 0; i < count; i++)
        {
            var col = overlapBuffer[i];
            if (col != null && !col.isTrigger && col.GetComponentInParent<PlayerMovement>() != null)
                return true;
        }
        return false;
    }

    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    private void Update()
    {
        if (pendingSolidEnable && trunkCollider != null && !IsPlayerOverlappingTrunkArea())
        {
            trunkCollider.enabled = true;
            pendingSolidEnable = false;
        }

        if (shakeTimer > 0f)
        {
            shakeTimer = Mathf.Max(0f, shakeTimer - Time.deltaTime);
            float norm = shakeDuration > 0f ? shakeTimer / shakeDuration : 0f;
            float damped = Mathf.Sin(norm * Mathf.PI * 4f) * norm;

            if (canopyRenderer != null && canopyRenderer.enabled)
                canopyRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, damped * 5.5f * shakeSign);
            if (stumpRenderer != null && stumpRenderer.enabled)
                stumpRenderer.transform.localPosition = baseStumpLocalPos + new Vector3(damped * 0.055f * shakeSign, 0f, 0f);
            if (growthRenderer != null && growthRenderer.enabled)
                growthRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, damped * 7f * shakeSign);

            if (shakeTimer <= 0f)
            {
                if (canopyRenderer != null) canopyRenderer.transform.localRotation = Quaternion.identity;
                if (stumpRenderer != null) stumpRenderer.transform.localPosition = baseStumpLocalPos;
                if (growthRenderer != null) growthRenderer.transform.localRotation = Quaternion.identity;
            }
        }

        bool flashing = Time.time < flashUntil;
        Color flashTint = new Color(1f, 0.88f, 0.65f, 1f);
        if (stumpRenderer != null && stumpRenderer.enabled)
            stumpRenderer.color = flashing ? flashTint : Color.white;
        if (growthRenderer != null && growthRenderer.enabled)
            growthRenderer.color = flashing ? flashTint : Color.white;
        if (canopyRenderer != null && canopyRenderer.enabled)
        {
            float alpha = canopyRenderer.color.a;
            canopyRenderer.color = flashing
                ? new Color(flashTint.r, flashTint.g, flashTint.b, alpha)
                : new Color(1f, 1f, 1f, alpha);
        }
    }
}
