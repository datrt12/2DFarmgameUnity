// ============================================================================
// [CHỨC NĂNG]: Điều phối Toàn bộ Màn chơi Hướng dẫn Mở đầu (8 Mục)
// [MODULE]:    Assets/Script/Core/Tutorial/
// [MÔ TẢ]:     Quản lý tuần tự 8 mục hướng dẫn, rơi 1 vật phẩm dưới đất mỗi mục,
//              theo dõi hành động thực tế của người chơi và chuyển sang Vung1 khi hoàn tất.
// ============================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using FarmDungeon;
using FarmGame.Fishing;
using FarmGame.HUD.Stardew;
using FarmGame.MenuSystem;
using UnityEngine;

namespace FarmGame.Tutorial
{
    public sealed class TutorialIntroManager : MonoBehaviour
    {
        public static TutorialIntroManager Instance { get; private set; }
        public static bool IsTutorialModalOpen => Instance != null && Instance.ui != null && (Instance.ui.IsCompletionModalOpen || Instance.ui.IsSkipDialogOpen);

        [Header("Scene References")]
        public FarmSoilManager soilManager;
        public FarmCropManager cropManager;
        public ForestTree tutorialTree;
        public DungeonRock[] tutorialRocks;
        public TutorialCombatEnemy tutorialEnemy;
        public Transform exitPortalPoint;
        public Collider2D exitPortalTrigger;
        public TutorialTeleportPortal exitPortal;

        [Header("Zone Focus Points")]
        public Vector3[] zoneTargets = new Vector3[TutorialConstants.TotalSteps];

        public int CurrentStepIndex => (int)currentStep;
        public TutorialStepType CurrentStep => currentStep;
        public bool IsTutorialFinished => tutorialFinished;
        public TutorialStepPickup ActivePickup => currentPickup;
        public TutorialIntroUI UI => ui;

        private DungeonPlayer player;
        private PlayerMovement movement;
        private PlayerFarmActions farmActions;
        private PlayerFishingController fishing;
        private FarmInteractionTarget targeting;
        private TutorialIntroUI ui;
        private TutorialStepPickup currentPickup;

        private TutorialStepType currentStep = TutorialStepType.Movement;
        private bool stepObjectiveReady;
        private bool tutorialFinished;
        private bool transitioningOut;
        private bool initialized;

        // Per-step tracking flags
        private Vector3 stepStartPos;
        private float totalMovedInStep1;
        private Vector3 lastPlayerPos;
        private int hotbarSwitchCount;
        private bool treeFelled;
        private bool hoedSoil;
        private bool plantedSeed;
        private bool wateredSoil;
        private bool fishCaught;
        private bool mapOpened;
        private bool bagOpened;
        private bool oreMined;
        private bool enemyDefeated;
        private bool foodConsumed;
        private bool recoverySplashApplied;

        // World beacon + directional arrow around player
        private SpriteRenderer beaconRenderer;
        private SpriteRenderer compassArrow;
        private Texture2D beaconTex, arrowTex;
        private Sprite beaconSprite, arrowSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void Awake()
        {
            Instance = this;
        }

        private IEnumerator Start()
        {
            // Wait until persistent DungeonPlayer is ready
            float wait = 0f;
            while ((DungeonPlayer.Instance == null || !DungeonPlayer.Instance.Ready) && wait < 12f)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }

            player = DungeonPlayer.Instance;
            if (player == null)
            {
                Debug.LogWarning("[TutorialIntroManager] DungeonPlayer not found; waiting for redirect.");
                yield break;
            }

            BindSceneActors();
            FreezeTutorialClockAndWeather();
            OrganizeHotbarForTutorial();

            // Subscribe to live gameplay events
            if (player.Hotbar != null) player.Hotbar.OnSelectedItemChanged += HandleHotbarChanged;
            if (soilManager != null) soilManager.SoilChanged += HandleSoilChanged;
            if (farmActions != null) farmActions.OnActionCommitted += HandleFarmActionCommitted;
            if (fishing != null) fishing.OnFishCaught += HandleFishCaught;
            if (player != null) player.OnFoodConsumed += HandleFoodConsumed;
            ForestTree.OnTreeFelled += HandleTreeFelled;

            if (tutorialRocks != null)
            {
                foreach (var rock in tutorialRocks)
                    if (rock != null) rock.OnBroken += HandleRockBroken;
            }
            if (tutorialEnemy != null)
                tutorialEnemy.OnDefeated += HandleEnemyDefeated;
            if (exitPortal != null)
                exitPortal.OnPortalEntered += FinishAndGoToFarm;

            var uiGo = new GameObject("TutorialIntroUI");
            uiGo.transform.SetParent(transform, false);
            ui = uiGo.AddComponent<TutorialIntroUI>();
            ui.Initialize(SkipTutorialToFarm, FinishAndGoToFarm, StayForFreePractice);

            BuildWorldGuides();
            initialized = true;

            BeginStep(TutorialStepType.Movement);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (player != null)
            {
                if (player.Hotbar != null) player.Hotbar.OnSelectedItemChanged -= HandleHotbarChanged;
                player.OnFoodConsumed -= HandleFoodConsumed;
            }
            if (soilManager != null) soilManager.SoilChanged -= HandleSoilChanged;
            if (farmActions != null) farmActions.OnActionCommitted -= HandleFarmActionCommitted;
            if (fishing != null) fishing.OnFishCaught -= HandleFishCaught;
            ForestTree.OnTreeFelled -= HandleTreeFelled;

            if (tutorialRocks != null)
            {
                foreach (var rock in tutorialRocks)
                    if (rock != null) rock.OnBroken -= HandleRockBroken;
            }
            if (tutorialEnemy != null)
                tutorialEnemy.OnDefeated -= HandleEnemyDefeated;
            if (exitPortal != null)
                exitPortal.OnPortalEntered -= FinishAndGoToFarm;

            if (beaconSprite != null) Destroy(beaconSprite);
            if (arrowSprite != null) Destroy(arrowSprite);
            if (beaconTex != null) Destroy(beaconTex);
            if (arrowTex != null) Destroy(arrowTex);
        }

        private void BindSceneActors()
        {
            movement = player.GetComponent<PlayerMovement>();
            farmActions = player.GetComponent<PlayerFarmActions>();
            fishing = player.GetComponent<PlayerFishingController>();
            targeting = player.GetComponent<FarmInteractionTarget>();
            targeting?.BindScene();
            fishing?.BindWaterSources();

            if (UnityEngine.EventSystems.EventSystem.current == null)
            {
                var esGo = new GameObject("TutorialEventSystem",
                    typeof(UnityEngine.EventSystems.EventSystem),
                    typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
                esGo.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();
            }

            if (soilManager == null) soilManager = FindFirstObjectByType<FarmSoilManager>();
            if (cropManager == null) cropManager = FindFirstObjectByType<FarmCropManager>();
            if (tutorialTree == null) tutorialTree = FindFirstObjectByType<ForestTree>();
            if (tutorialRocks == null || tutorialRocks.Length == 0)
                tutorialRocks = FindObjectsByType<DungeonRock>(FindObjectsSortMode.None);
            if (tutorialEnemy == null) tutorialEnemy = FindFirstObjectByType<TutorialCombatEnemy>();
            if (exitPortal == null) exitPortal = FindFirstObjectByType<TutorialTeleportPortal>();

            if (tutorialTree != null)
            {
                tutorialTree.skipSavePersistence = true;
                tutorialTree.matureMaxHp = 4;
                tutorialTree.SetStageImmediate(ForestTreeStage.Mature, 0, 4);
            }

            ConfigureTutorialRocks();

            if (exitPortal != null)
                exitPortal.SetUnlocked(false);
            else if (exitPortalTrigger != null)
                exitPortalTrigger.enabled = false;
        }

        private void ConfigureTutorialRocks()
        {
            if (tutorialRocks == null || tutorialRocks.Length == 0 || player == null) return;
            var db = player.content?.equipment;
            var copperBand = db != null ? db.MiningAt(1) : null;
            Sprite oreSpr = copperBand != null && copperBand.nodeSprite != null ? copperBand.nodeSprite : player.content?.ore;
            Sprite dmgSpr = copperBand != null && copperBand.damagedSprite != null ? copperBand.damagedSprite : oreSpr;
            Color tint = copperBand != null && copperBand.nodeSprite == null ? copperBand.tint : Color.white;
            foreach (var rock in tutorialRocks)
            {
                if (rock == null) continue;
                rock.gameObject.SetActive(true);
                rock.ConfigureStandalone(4, 1, EquipmentTier.Wood, oreSpr, dmgSpr, tint, isOre: true);
            }
        }

        private static void FreezeTutorialClockAndWeather()
        {
            if (FarmGameTime.Instance == null) return;
            FarmGameTime.Instance.ImportState(new GameTimeState
            {
                date = new GameDate(2026, 3, 1),
                hour = 9,
                minute = 0,
                minuteFraction = 0,
                totalGrowthSeconds = 0,
                realSecondsPerGameMinute = 1f,
                paused = true
            });
            var weather = FarmGameTime.Instance.GetComponent<FarmWeather>();
            if (weather != null)
            {
                weather.SetRain(false);
            }
        }

        /// <summary>
        /// Places the 6 core tutorial tools on Hotbar slots 1..6 and leaves slot 7 free
        /// so seeds, fertilizer, and food picked up during the tutorial appear directly on the Hotbar.
        /// </summary>
        private void OrganizeHotbarForTutorial()
        {
            if (player?.Inventory == null) return;
            var inv = player.Inventory;
            var desiredOrder = new[]
            {
                ToolType.Hoe,
                ToolType.WateringCan,
                ToolType.Axe,
                ToolType.Pickaxe,
                ToolType.FishingRod,
                ToolType.Sword
            };

            for (int targetSlot = 0; targetSlot < desiredOrder.Length; targetSlot++)
            {
                var items = inv.GetItems();
                if (targetSlot < items.Count && items[targetSlot]?.item != null && items[targetSlot].item.toolType == desiredOrder[targetSlot])
                    continue;

                int found = -1;
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i]?.item != null && items[i].item.toolType == desiredOrder[targetSlot])
                    {
                        found = i;
                        break;
                    }
                }
                if (found >= 0 && found != targetSlot)
                    inv.MoveSlot(found, targetSlot);
            }

            // Free slot 6 (key '7') if occupied by Shovel or another item
            var currentItems = inv.GetItems();
            if (currentItems.Count > 6 && currentItems[6] != null && currentItems[6].item != null)
            {
                for (int emptySlot = 7; emptySlot < currentItems.Count; emptySlot++)
                {
                    if (currentItems[emptySlot] == null || currentItems[emptySlot].item == null)
                    {
                        inv.MoveSlot(6, emptySlot);
                        break;
                    }
                }
            }

            player.Hotbar?.SelectSlot(0);
        }

        private void BuildWorldGuides()
        {
            // Pulsing target ring on ground
            beaconTex = CreateRingTexture(32, new Color(0.32f, 0.88f, 1f, 0.9f), new Color(0.32f, 0.88f, 1f, 0.14f));
            beaconSprite = Sprite.Create(beaconTex, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f), 20f);
            var bGo = new GameObject("TutorialBeacon");
            bGo.transform.SetParent(transform, false);
            beaconRenderer = bGo.AddComponent<SpriteRenderer>();
            beaconRenderer.sprite = beaconSprite;
            beaconRenderer.sortingLayerName = "MatDat";
            beaconRenderer.sortingOrder = 5;

            // Directional chevron arrow near player pointing toward active objective
            arrowTex = CreateArrowTexture(16);
            arrowSprite = Sprite.Create(arrowTex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
            var aGo = new GameObject("TutorialDirectionArrow");
            aGo.transform.SetParent(transform, false);
            compassArrow = aGo.AddComponent<SpriteRenderer>();
            compassArrow.sprite = arrowSprite;
            compassArrow.sortingLayerName = "NguoiChoi";
            compassArrow.sortingOrder = 29500;
            compassArrow.color = new Color(1f, 0.86f, 0.25f, 0.92f);
        }

        private static Texture2D CreateRingTexture(int size, Color border, Color fill)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            Vector2 c = new((size - 1) * 0.5f, (size - 1) * 0.5f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c);
                    if (d >= 11f && d <= 14.5f) tex.SetPixel(x, y, border);
                    else if (d < 11f) tex.SetPixel(x, y, fill);
                    else tex.SetPixel(x, y, Color.clear);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateArrowTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    tex.SetPixel(x, y, Color.clear);

            // Right-pointing pixel chevron
            for (int row = 2; row <= 13; row++)
            {
                int distFromMid = Mathf.Abs(row - 7);
                int tipX = 13 - distFromMid;
                for (int x = Mathf.Max(3, tipX - 3); x <= tipX; x++)
                    tex.SetPixel(x, row, Color.white);
            }
            tex.Apply();
            return tex;
        }

        // =====================================================================
        // STEP STATE MACHINE
        // =====================================================================

        private void BeginStep(TutorialStepType step)
        {
            currentStep = step;
            stepObjectiveReady = false;
            ClearActivePickup();

            stepStartPos = player != null ? player.transform.position : Vector3.zero;
            lastPlayerPos = stepStartPos;
            totalMovedInStep1 = 0f;
            hotbarSwitchCount = 0;
            treeFelled = false;
            hoedSoil = false;
            plantedSeed = false;
            wateredSoil = false;
            fishCaught = false;
            mapOpened = false;
            bagOpened = false;
            oreMined = false;
            enemyDefeated = false;
            foodConsumed = false;
            recoverySplashApplied = false;

            switch (step)
            {
                case TutorialStepType.Movement:
                    // Step 1 spawns its ground drop immediately ahead so player walks over to collect it
                    SpawnStepPickup(TutorialStepType.Movement, FindItem("carrotseed", "parsnipseed"), 3,
                        GetZoneTarget(0), GetZoneTarget(0), "Hạt Cà rốt x3");
                    break;

                case TutorialStepType.TreeChopping:
                    if (tutorialTree != null && tutorialTree.Stage != ForestTreeStage.Mature)
                    {
                        tutorialTree.skipSavePersistence = true;
                        tutorialTree.matureMaxHp = 4;
                        tutorialTree.SetStageImmediate(ForestTreeStage.Mature, 0, 4);
                    }
                    break;

                case TutorialStepType.Farming:
                    EnsureItemInInventory("carrotseed", 3);
                    break;

                case TutorialStepType.MiningOre:
                {
                    bool anyRockActive = false;
                    if (tutorialRocks != null)
                    {
                        foreach (var rock in tutorialRocks)
                        {
                            if (rock != null && rock.gameObject.activeInHierarchy)
                            {
                                anyRockActive = true;
                                break;
                            }
                        }
                    }
                    if (!anyRockActive) ConfigureTutorialRocks();
                    break;
                }

                case TutorialStepType.CombatAndRecovery:
                    EnsureEdibleInInventory();
                    if (tutorialEnemy != null)
                    {
                        if (tutorialEnemy.IsDefeated) tutorialEnemy.ResetForTutorial();
                        tutorialEnemy.ActivateCombat();
                    }
                    break;
            }

            RefreshStepUI();
        }

        private Vector3 GetZoneTarget(int idx)
        {
            if (zoneTargets != null && idx >= 0 && idx < zoneTargets.Length && zoneTargets[idx] != Vector3.zero)
                return zoneTargets[idx];

            return idx switch
            {
                0 => new Vector3(6f, 0f, 0f),
                1 => new Vector3(13f, 0f, 0f),
                2 => new Vector3(21.5f, 0f, 0f),
                3 => new Vector3(30f, 0f, 0f),
                4 => new Vector3(40f, -1f, 0f),
                5 => new Vector3(49f, 0f, 0f),
                6 => new Vector3(58f, 0f, 0f),
                7 => new Vector3(67f, 0f, 0f),
                _ => exitPortalPoint != null ? exitPortalPoint.position : new Vector3(73f, 0f, 0f)
            };
        }

        private void Update()
        {
            if (!initialized || player == null || transitioningOut) return;

            UpdateWorldGuides();

            if (tutorialFinished)
            {
                if (exitPortal == null && exitPortalPoint != null && Vector2.Distance(player.transform.position, exitPortalPoint.position) < 1.35f)
                    FinishAndGoToFarm();
                return;
            }

            // Continuous live checks for steps that track position or modal states
            switch (currentStep)
            {
                case TutorialStepType.Movement:
                {
                    float d = Vector3.Distance(player.transform.position, lastPlayerPos);
                    if (d > 0.001f && d < 3f) totalMovedInStep1 += d;
                    lastPlayerPos = player.transform.position;
                    if (!stepObjectiveReady && totalMovedInStep1 >= 2.0f)
                    {
                        stepObjectiveReady = true;
                        RefreshStepUI();
                    }
                    break;
                }

                case TutorialStepType.Farming:
                    PollFarmingProgress();
                    break;

                case TutorialStepType.MapAndInventory:
                    PollMapAndInventoryProgress();
                    break;

                case TutorialStepType.CombatAndRecovery:
                    PollCombatRecoveryProgress();
                    break;
            }
        }

        private void UpdateWorldGuides()
        {
            Vector3 targetPos = tutorialFinished
                ? (exitPortalPoint != null ? exitPortalPoint.position : new Vector3(73f, 0f, 0f))
                : (currentPickup != null ? currentPickup.transform.position : GetZoneTarget(CurrentStepIndex));

            if (beaconRenderer != null)
            {
                beaconRenderer.enabled = currentPickup == null;
                beaconRenderer.transform.position = targetPos + new Vector3(0f, -0.15f, 0f);
                float pulse = 0.95f + Mathf.Sin(Time.unscaledTime * 4f) * 0.14f;
                beaconRenderer.transform.localScale = new Vector3(pulse, pulse * 0.65f, 1f);
            }

            if (compassArrow != null)
            {
                Vector3 dir = targetPos - player.transform.position;
                float dist = dir.magnitude;
                compassArrow.enabled = dist > 1.8f;
                if (compassArrow.enabled)
                {
                    Vector3 norm = dir.normalized;
                    compassArrow.transform.position = player.transform.position + norm * 1.15f + new Vector3(0f, 0.55f, 0f);
                    float angle = Mathf.Atan2(norm.y, norm.x) * Mathf.Rad2Deg;
                    compassArrow.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                }
            }
        }

        // =====================================================================
        // EVENT HANDLERS & POLLERS PER STEP
        // =====================================================================

        private void HandleHotbarChanged(ItemData _)
        {
            if (!initialized || currentStep != TutorialStepType.Items || stepObjectiveReady) return;
            hotbarSwitchCount++;
            if (hotbarSwitchCount >= 1)
            {
                stepObjectiveReady = true;
                Vector3 dropPos = GetZoneTarget(1);
                SpawnStepPickup(TutorialStepType.Items, FindItem("fertilizer_basic", "speed_gro"), 2,
                    dropPos + Vector3.up * 0.6f, dropPos, "Phân bón cơ bản x2");
                RefreshStepUI();
            }
        }

        private void HandleTreeFelled(ForestTree tree)
        {
            if (!initialized || currentStep != TutorialStepType.TreeChopping || stepObjectiveReady) return;
            treeFelled = true;
            stepObjectiveReady = true;
            Vector3 pos = tree != null ? tree.transform.position + Vector3.down * 0.4f : GetZoneTarget(2);
            SpawnStepPickup(TutorialStepType.TreeChopping, player.content?.equipment?.wood ?? FindItem("wood"), 3,
                pos + Vector3.up * 0.6f, pos, "Gỗ x3");
            RefreshStepUI();
        }

        private void HandleSoilChanged(Vector3Int cell)
        {
            if (!initialized || currentStep != TutorialStepType.Farming || soilManager == null) return;
            if (soilManager.IsTilled(cell)) hoedSoil = true;
            if (soilManager.IsWet(cell)) wateredSoil = true;
            CheckFarmingComplete();
        }

        private void HandleFarmActionCommitted(FarmActionKind kind, Vector3Int cell)
        {
            if (!initialized || currentStep != TutorialStepType.Farming) return;
            if (kind == FarmActionKind.Hoe) hoedSoil = true;
            if (kind == FarmActionKind.Plant) plantedSeed = true;
            if (kind == FarmActionKind.Water) wateredSoil = true;
            CheckFarmingComplete();
        }

        private void PollFarmingProgress()
        {
            if (stepObjectiveReady) return;
            bool changed = false;
            if (!hoedSoil && soilManager != null && soilManager.CaptureTilledCells().Count > 0)
            {
                hoedSoil = true;
                changed = true;
            }
            if (cropManager != null)
            {
                foreach (var entry in cropManager.PlantedCrops)
                {
                    if (entry.Value != null)
                    {
                        if (!hoedSoil) { hoedSoil = true; changed = true; }
                        if (!plantedSeed) { plantedSeed = true; changed = true; }
                        if (entry.Value.IsWet && !wateredSoil) { wateredSoil = true; changed = true; }
                    }
                }
            }
            if (changed) CheckFarmingComplete();
        }

        private void CheckFarmingComplete()
        {
            if (stepObjectiveReady) { RefreshStepUI(); return; }
            if (hoedSoil && plantedSeed && wateredSoil)
            {
                stepObjectiveReady = true;
                Vector3 dropPos = GetZoneTarget(3) + new Vector3(3.0f, 0f, 0f);
                SpawnStepPickup(TutorialStepType.Farming, FindItem("speed_gro", "fertilizer_basic"), 2,
                    dropPos + Vector3.up * 0.6f, dropPos, "Thuốc kích tăng trưởng x2");
            }
            RefreshStepUI();
        }

        private void HandleFishCaught(FishEntry fish, int sizeCm, bool hasTreasure)
        {
            if (!initialized || currentStep != TutorialStepType.Fishing || stepObjectiveReady) return;
            fishCaught = true;
            stepObjectiveReady = true;
            Vector3 dropPos = GetZoneTarget(4) + new Vector3(0f, 1.4f, 0f);
            var reward = FindItem("food_baked_fish", "fish_carp", "carrot");
            SpawnStepPickup(TutorialStepType.Fishing, reward, 1,
                dropPos + Vector3.up * 0.5f, dropPos, reward != null ? reward.itemName : "Cá nướng");
            RefreshStepUI();
        }

        private void PollMapAndInventoryProgress()
        {
            if (stepObjectiveReady) return;
            bool changed = false;

            if (!mapOpened)
            {
                bool hudMap = PlayerHUDController.Instance != null && PlayerHUDController.Instance.mapWindow != null &&
                              PlayerHUDController.Instance.mapWindow.activeSelf;
                bool menuMap = GameMenuController.IsMenuOpen && GameMenuController.Instance != null &&
                               GameMenuController.Instance.ActiveTab == GameMenuTab.Map;
                if (hudMap || menuMap) { mapOpened = true; changed = true; }
            }

            if (!bagOpened)
            {
                bool menuBag = GameMenuController.IsMenuOpen && GameMenuController.Instance != null &&
                               GameMenuController.Instance.ActiveTab == GameMenuTab.Inventory;
                var legacyBag = FindFirstObjectByType<InventoryUI>();
                bool rawBag = legacyBag != null && legacyBag.IsOpen && !GameMenuController.IsMenuOpen;
                if (menuBag || rawBag) { bagOpened = true; changed = true; }
            }

            bool modalsClosed = !GameMenuController.IsMenuOpen && !PlayerHUDController.ModalOpen;
            if (mapOpened && bagOpened && modalsClosed)
            {
                stepObjectiveReady = true;
                Vector3 dropPos = GetZoneTarget(5);
                var bread = FindItem("food_bread", "carrot");
                SpawnStepPickup(TutorialStepType.MapAndInventory, bread, 2,
                    dropPos + Vector3.up * 0.6f, dropPos, bread != null ? $"{bread.itemName} x2" : "Bánh mì x2");
                changed = true;
            }

            if (changed) RefreshStepUI();
        }

        private void HandleRockBroken(DungeonRock rock)
        {
            if (!initialized || currentStep != TutorialStepType.MiningOre || stepObjectiveReady) return;
            oreMined = true;
            stepObjectiveReady = true;
            Vector3 pos = rock != null ? rock.transform.position : GetZoneTarget(6);
            var ore = player.content?.equipment?.OreAt(1) ?? FindItem("copper_ore", "dungeon_cave_stone");
            SpawnStepPickup(TutorialStepType.MiningOre, ore, 2,
                pos + Vector3.up * 0.6f, pos, ore != null ? $"{ore.itemName} x2" : "Quặng đồng x2");
            RefreshStepUI();
        }

        private void HandleEnemyDefeated(TutorialCombatEnemy enemy)
        {
            if (!initialized || currentStep != TutorialStepType.CombatAndRecovery) return;
            enemyDefeated = true;

            // Guarantee player needs healing/energy so they can practice pressing [R] with food!
            ApplyRecoveryPracticeDrainIfFull();
            CheckCombatAndRecoveryComplete();
        }

        private void ApplyRecoveryPracticeDrainIfFull()
        {
            if (recoverySplashApplied || player?.Stats == null) return;
            recoverySplashApplied = true;
            bool fullHp = player.Stats.Health >= player.Stats.maxHealth;
            bool fullEn = player.Stats.Energy >= player.Stats.maxEnergy;
            if (fullHp)
            {
                int dmg = Mathf.Min(20, Mathf.Max(0, player.Stats.Health - 20));
                if (dmg > 0) player.Stats.TakeDamage(dmg);
            }
            if (fullEn)
            {
                int cost = Mathf.Min(30, Mathf.Max(0, player.Stats.Energy - 30));
                if (cost > 0) player.Stats.ConsumeEnergy(cost);
            }
            player.HUD?.Toast("Slime phản công! Chọn thức ăn trên Hotbar và nhấn [R] để hồi Máu & Thể lực!");
        }

        private void HandleFoodConsumed(ItemData item, int healAmt, int energyAmt)
        {
            if (!initialized || currentStep != TutorialStepType.CombatAndRecovery) return;
            foodConsumed = true;
            CheckCombatAndRecoveryComplete();
        }

        private void PollCombatRecoveryProgress()
        {
            if (stepObjectiveReady) return;
            if (tutorialEnemy != null && player != null && !recoverySplashApplied &&
                Vector2.Distance(player.transform.position, tutorialEnemy.transform.position) <= 2.4f &&
                player.Stats != null && player.Stats.Health >= player.Stats.maxHealth && player.Stats.Energy >= player.Stats.maxEnergy)
            {
                // If Slime is engaged and hasn't landed a hit yet, let Slime's attack or defeat handle it
            }
            CheckCombatAndRecoveryComplete();
        }

        private void CheckCombatAndRecoveryComplete()
        {
            if (stepObjectiveReady) { RefreshStepUI(); return; }
            if (enemyDefeated && foodConsumed)
            {
                stepObjectiveReady = true;
                Vector3 pos = tutorialEnemy != null ? tutorialEnemy.transform.position : GetZoneTarget(7);
                var meal = FindItem("food_super_meal", "food_bread", "carrot");
                SpawnStepPickup(TutorialStepType.CombatAndRecovery, meal, 1,
                    pos + Vector3.up * 0.6f, pos, meal != null ? meal.itemName : "Phần thưởng Sinh tồn");
            }
            RefreshStepUI();
        }

        // =====================================================================
        // PICKUP COMPLETION & TRANSITION
        // =====================================================================

        private void SpawnStepPickup(TutorialStepType step, ItemData item, int amount, Vector3 origin, Vector3 dest, string label)
        {
            ClearActivePickup();
            if (item == null) return;
            currentPickup = TutorialStepPickup.Spawn(step, item, amount, origin, dest, label);
            if (currentPickup != null)
                currentPickup.OnStepPickupCollected += HandleStepPickupCollected;
        }

        private void ClearActivePickup()
        {
            if (currentPickup != null)
            {
                currentPickup.OnStepPickupCollected -= HandleStepPickupCollected;
                Destroy(currentPickup.gameObject);
                currentPickup = null;
            }
        }

        private void HandleStepPickupCollected(TutorialStepType step, TutorialStepPickup pickup)
        {
            if (step != currentStep || tutorialFinished) return;
            if (currentPickup != null)
            {
                currentPickup.OnStepPickupCollected -= HandleStepPickupCollected;
                currentPickup = null;
            }

            UIAudioController.PlayConfirm();
            int nextIndex = (int)currentStep + 1;
            if (nextIndex < TutorialConstants.TotalSteps)
            {
                player?.HUD?.Toast($"Hoàn thành Bước {nextIndex}/{TutorialConstants.TotalSteps}!");
                BeginStep((TutorialStepType)nextIndex);
            }
            else
            {
                CompleteAllTutorialSteps();
            }
        }

        private void CompleteAllTutorialSteps()
        {
            tutorialFinished = true;
            if (exitPortal != null) exitPortal.SetUnlocked(true);
            else if (exitPortalTrigger != null) exitPortalTrigger.enabled = true;

            if (ui != null)
            {
                ui.SetStepView(
                    TutorialConstants.TotalSteps - 1,
                    "Hoàn thành Hướng dẫn!",
                    "Cổng Dịch Chuyển phía Đông đã bừng sáng! Hãy bước vào cánh cổng hoặc bấm nút để đến Nông trại.",
                    new[] { ("Hoàn thành tất cả 8 mục", true) },
                    null);
                string pName = player?.Data?.playerName;
                string fName = player?.Data?.farmName;
                ui.ShowCompletionModal(pName, fName);
            }
        }

        private void StayForFreePractice()
        {
            player?.HUD?.Toast("Bạn có thể tự do luyện tập thêm hoặc đi vào Cổng phía Đông để sang Nông trại!");
        }

        public void SkipTutorialToFarm() => FinishAndGoToFarm();

        public void FinishAndGoToFarm()
        {
            if (transitioningOut) return;
            if (player == null) player = DungeonPlayer.Instance;
            if (movement == null && player != null) movement = player.GetComponent<PlayerMovement>();
            if (player == null || movement == null)
            {
                Debug.LogWarning("[TutorialIntroManager] FinishAndGoToFarm aborted: Player or PlayerMovement missing.");
                return;
            }

            transitioningOut = true;
            player.Tools?.Cancel();
            player.Combat?.CancelAttack();
            farmActions?.CancelAction();
            fishing?.CancelFishing();

            UIStateManager.EnsureInstance().TransitionToSceneWithSpawn(
                TutorialConstants.FarmScenePath,
                TutorialConstants.FarmStartSpawnID,
                "common.loading_farm",
                saveAfterArrive: true,
                fallbackPosition: TutorialConstants.DefaultFarmStartPosition,
                onBeforeLoad: PreparePlayerForFarm,
                onFailed: () => transitioningOut = false);
        }

        private void PreparePlayerForFarm()
        {
            if (player != null)
            {
                if (player.Stats != null)
                    player.Stats.Restore(player.Stats.maxHealth, player.Stats.maxEnergy, player.Stats.maxHealth, player.Stats.maxEnergy);
                if (player.Data != null)
                    player.Data.tutorialCompleted = true;
            }

            if (FarmGameTime.Instance != null)
            {
                FarmGameTime.Instance.ImportState(new GameTimeState
                {
                    date = new GameDate(2026, 3, 1),
                    hour = 6,
                    minute = 0,
                    minuteFraction = 0,
                    totalGrowthSeconds = 0,
                    realSecondsPerGameMinute = 1f,
                    paused = false
                });
                FarmGameTime.Instance.Resume();
            }
        }

        // =====================================================================
        // UI FORMATTING
        // =====================================================================

        private void RefreshStepUI()
        {
            if (ui == null) return;
            var subtasks = new List<(string label, bool done)>();
            string title = "";
            string body = "";
            string pickupHint = null;

            switch (currentStep)
            {
                case TutorialStepType.Movement:
                    title = "Hướng dẫn Di chuyển";
                    body = "Dùng phím <color=#9E3B0B><b>[W A S D]</b></color> hoặc <color=#9E3B0B><b>[Mũi tên]</b></color> để di chuyển sang phải đến vòng tròn sáng.";
                    subtasks.Add(("Di chuyển làm quen", stepObjectiveReady));
                    subtasks.Add(("Nhặt hạt giống trên đất", currentPickup == null && stepObjectiveReady));
                    if (currentPickup != null) pickupHint = "Hãy đi tới nhặt [Hạt Cà rốt x3] phát sáng dưới đất để hoàn thành Bước 1!";
                    break;

                case TutorialStepType.Items:
                    title = "Hướng dẫn Item & Hotbar";
                    body = "Nhấn các phím <color=#9E3B0B><b>[1] - [7]</b></color> hoặc click vào thanh Hotbar bên dưới để đổi vật phẩm cầm tay.";
                    subtasks.Add(("Chuyển ô Hotbar", stepObjectiveReady));
                    subtasks.Add(("Nhặt Phân bón dưới đất", false));
                    if (currentPickup != null) pickupHint = "Tuyệt! Hãy đi tới nhặt [Phân bón cơ bản x2] dưới đất để hoàn thành Bước 2!";
                    break;

                case TutorialStepType.TreeChopping:
                    title = "Hướng dẫn Chặt cây";
                    body = "Chọn Rìu <color=#9E3B0B><b>[Phím 3]</b></color>, lại gần cây Sồi và nhấn <color=#9E3B0B><b>[Chuột trái]</b></color> liên tục để chặt đổ cây.";
                    subtasks.Add(("Chặt đổ cây Sồi", treeFelled));
                    subtasks.Add(("Nhặt Gỗ rơi ra", false));
                    if (currentPickup != null) pickupHint = "Cây đã đổ! Hãy nhặt [Gỗ x3] dưới đất để hoàn thành Bước 3!";
                    break;

                case TutorialStepType.Farming:
                    title = "Cuốc đất, Trồng cây & Tưới nước";
                    body = "Dùng Cuốc <color=#9E3B0B><b>[1]</b></color> cuốc đất -> Gieo hạt <color=#9E3B0B><b>[7]</b></color> -> Tưới nước <color=#9E3B0B><b>[2]</b></color>. (Có thể bón phân sau khi tưới!)";
                    subtasks.Add(("Cuốc đất", hoedSoil));
                    subtasks.Add(("Gieo hạt", plantedSeed));
                    subtasks.Add(("Tưới nước", wateredSoil));
                    if (currentPickup != null) pickupHint = "Đất đã ẩm mượt! Nhặt [Thuốc kích tăng trưởng x2] dưới đất để qua Bước 4!";
                    break;

                case TutorialStepType.Fishing:
                    title = "Hướng dẫn Câu cá";
                    body = "Ra cầu gỗ, chọn Cần câu <color=#9E3B0B><b>[5]</b></color>, giữ & thả <color=#9E3B0B><b>[Chuột trái] / [E]</b></color> xuống hồ, nhấn khi thấy <b>HIT!</b>.";
                    subtasks.Add(("Câu thành công 1 con cá", fishCaught));
                    subtasks.Add(("Nhặt vật phẩm thưởng", false));
                    if (currentPickup != null) pickupHint = "Cá đã lên bờ! Nhặt phần thưởng dưới đất để hoàn thành Bước 5!";
                    break;

                case TutorialStepType.MapAndInventory:
                    title = "Mở Bản đồ & Túi đồ";
                    body = "Nhấn <color=#9E3B0B><b>[M]</b></color> (hoặc bấm Minimap) xem Bản đồ, nhấn <color=#9E3B0B><b>[Tab]</b></color> mở Túi đồ rồi đóng lại.";
                    subtasks.Add(("Mở Bản đồ [M]", mapOpened));
                    subtasks.Add(("Mở Túi đồ [Tab]", bagOpened));
                    if (currentPickup != null) pickupHint = "Rất tốt! Hãy nhặt [Bánh mì x2] dưới đất để chuẩn bị cho khu vực mỏ!";
                    break;

                case TutorialStepType.MiningOre:
                    title = "Hướng dẫn Khai thác quặng";
                    body = "Chọn Cúp <color=#9E3B0B><b>[4]</b></color>, tiến đến mỏ đá đồng phía trước và nhấn <color=#9E3B0B><b>[Chuột trái]</b></color> để đập vỡ quặng.";
                    subtasks.Add(("Đập vỡ mỏ quặng", oreMined));
                    subtasks.Add(("Nhặt Quặng dưới đất", false));
                    if (currentPickup != null) pickupHint = "Quặng đã rơi! Nhặt [Quặng đồng x2] để hoàn thành Bước 7!";
                    break;

                case TutorialStepType.CombatAndRecovery:
                    title = "Đánh quái & Hồi Máu / Stamina";
                    body = "Chọn Kiếm <color=#9E3B0B><b>[6]</b></color> nhấn <color=#9E3B0B><b>[Chuột trái] / [Space]</b></color> hạ Slime. Chọn thức ăn nhấn <color=#9E3B0B><b>[R]</b></color> để hồi phục!";
                    subtasks.Add(("Hạ gục Slime", enemyDefeated));
                    subtasks.Add(("Ăn thức ăn [R] hồi phục", foodConsumed));
                    if (currentPickup != null) pickupHint = "Chiến thắng! Nhặt phần thưởng cuối dưới đất để mở Cổng Dịch Chuyển!";
                    break;
            }

            ui.SetStepView((int)currentStep, title, body, subtasks, pickupHint);
        }

        // =====================================================================
        // HELPERS & VERIFICATION API
        // =====================================================================

        private ItemData FindItem(params string[] ids)
        {
            if (player?.content == null) return null;
            for (int i = 0; i < ids.Length; i++)
            {
                if (string.IsNullOrEmpty(ids[i])) continue;
                var found = player.content.FindItem(ids[i]);
                if (found != null) return found;
            }
            return null;
        }

        private void EnsureItemInInventory(string itemId, int minCount)
        {
            if (player?.Inventory == null) return;
            var item = FindItem(itemId);
            if (item == null) return;
            int total = 0;
            foreach (var s in player.Inventory.GetItems())
                if (s != null && s.item == item) total += s.quantity;
            if (total < minCount)
                player.Inventory.AddItem(item, minCount - total);
        }

        private void EnsureEdibleInInventory()
        {
            if (player?.Inventory == null) return;
            var items = player.Inventory.GetItems();
            int edibleSlot = -1;
            for (int i = 0; i < items.Count; i++)
            {
                var s = items[i];
                if (s != null && s.item != null && s.quantity > 0 && (s.item.IsEdible || s.item == player.content?.ration))
                {
                    edibleSlot = i;
                    if (i <= 6) return;
                    break;
                }
            }

            if (edibleSlot < 0)
            {
                var food = FindItem("food_bread", "carrot") ?? player.content?.ration;
                if (food != null)
                {
                    player.Inventory.AddItem(food, 2);
                    items = player.Inventory.GetItems();
                    for (int i = 0; i < items.Count; i++)
                    {
                        var s = items[i];
                        if (s != null && s.item == food && s.quantity > 0)
                        {
                            edibleSlot = i;
                            break;
                        }
                    }
                }
            }

            // Ensure edible item is reachable on Hotbar slot 7 (index 6) if currently stored in bag slots >= 7
            if (edibleSlot > 6 && items.Count > 6)
            {
                var slot6 = items[6];
                bool slot6IsCoreTool = slot6 != null && slot6.item != null && slot6.item.toolType != ToolType.None && slot6.item.toolType != ToolType.Shovel;
                if (!slot6IsCoreTool)
                    player.Inventory.MoveSlot(edibleSlot, 6);
            }
        }

        /// <summary>Deterministic verification helper for PlayMode test suite.</summary>
        public void VerifyCompleteCurrentStepObjective()
        {
            switch (currentStep)
            {
                case TutorialStepType.Movement:
                    stepObjectiveReady = true;
                    break;
                case TutorialStepType.Items:
                    HandleHotbarChanged(player?.Hotbar?.GetSelectedItem());
                    break;
                case TutorialStepType.TreeChopping:
                    HandleTreeFelled(tutorialTree);
                    break;
                case TutorialStepType.Farming:
                    hoedSoil = true;
                    plantedSeed = true;
                    wateredSoil = true;
                    CheckFarmingComplete();
                    break;
                case TutorialStepType.Fishing:
                    HandleFishCaught(null, 30, false);
                    break;
                case TutorialStepType.MapAndInventory:
                    mapOpened = true;
                    bagOpened = true;
                    stepObjectiveReady = true;
                    Vector3 dropPos = GetZoneTarget(5);
                    var bread = FindItem("food_bread", "carrot");
                    SpawnStepPickup(TutorialStepType.MapAndInventory, bread, 2, dropPos, dropPos, "Bánh mì x2");
                    RefreshStepUI();
                    break;
                case TutorialStepType.MiningOre:
                    HandleRockBroken(tutorialRocks != null && tutorialRocks.Length > 0 ? tutorialRocks[0] : null);
                    break;
                case TutorialStepType.CombatAndRecovery:
                    enemyDefeated = true;
                    ApplyRecoveryPracticeDrainIfFull();
                    foodConsumed = true;
                    CheckCombatAndRecoveryComplete();
                    break;
            }
        }
    }
}
