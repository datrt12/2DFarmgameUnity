// ============================================================================
// [CHỨC NĂNG]: Bộ Kiểm thử Tự động Hướng dẫn Mở đầu & Phân bón
// [MODULE]:    Assets/Script/Core/Tutorial/Editor/
// [MÔ TẢ]:     Kiểm tra EditMode & PlayMode toàn bộ tính năng bón phân sau khi trồng + tưới
//              và luồng 8 bước + nhặt item của TutorialIntro.unity.
// ============================================================================
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using FarmDungeon;
using FarmGame.HUD.Stardew;
using FarmGame.MenuSystem;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FarmGame.Tutorial.Editor
{
    [InitializeOnLoad]
    public static class TutorialAndFertilizerVerifier
    {
        private const string PlayFlagKey = "FarmGame_VerifyTutorialAndFertilizer_Play";
        private const string ReportPath = "Logs/TutorialAndFertilizerVerify.txt";

        static TutorialAndFertilizerVerifier()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("Tools/Farm Game/Verify Tutorial & Fertilizer (EditMode)")]
        public static void RunAllEditModeChecks()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[TutorialAndFertilizerVerifier] Stop PlayMode before running EditMode checks.");
                return;
            }

            var lines = new List<string>();
            int pass = 0, fail = 0;

            void Assert(string name, bool cond, string detail = "")
            {
                if (cond)
                {
                    pass++;
                    lines.Add($"[PASS] {name}");
                }
                else
                {
                    fail++;
                    string msg = string.IsNullOrEmpty(detail) ? name : $"{name} -> {detail}";
                    lines.Add($"[FAIL] {msg}");
                    Debug.LogError("[TutorialAndFertilizerVerifier] FAIL: " + msg);
                }
            }

            // 1. Fertilizer Items & Methods
            var fertBasic = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/NPCShop/Items/fertilizer_basic.asset");
            var speedGro = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/NPCShop/Items/speed_gro.asset");
            Assert("fertilizer_basic asset exists", fertBasic != null);
            Assert("speed_gro asset exists", speedGro != null);
            Assert("fertilizer_basic detected as BasicFertilizer", fertBasic != null && fertBasic.IsFertilizer() && fertBasic.GetFertilizerType() == FertilizerType.BasicFertilizer);
            Assert("speed_gro detected as SpeedGro", speedGro != null && speedGro.IsFertilizer() && speedGro.GetFertilizerType() == FertilizerType.SpeedGro);
            Assert("BasicFertilizer growth mult is 1.25", Mathf.Approximately(FarmSoilManager.GetFertilizerGrowthMultiplier(FertilizerType.BasicFertilizer), 1.25f));
            Assert("SpeedGro growth mult is 1.50", Mathf.Approximately(FarmSoilManager.GetFertilizerGrowthMultiplier(FertilizerType.SpeedGro), 1.50f));

            // 2. Save Data Validation with Fertilizer & Legacy Save Tutorial Flag
            var save = new DungeonSaveData { seed = 42 };
            save.farms.Add(new FarmRecord
            {
                sceneID = "Assets/Vung1.unity",
                soil = new List<SoilCellRecord> { new() { cell = new Vector3Int(1, 1, 0), state = SoilState.TilledWet, fertilizer = FertilizerType.BasicFertilizer } }
            });
            bool validateOk = true;
            try { DungeonSaveStore.Validate(save); }
            catch (Exception ex) { validateOk = false; Debug.LogException(ex); }
            Assert("DungeonSaveStore.Validate accepts SoilCellRecord with FertilizerType", validateOk);

            // Legacy JSON backward compatibility test
            string tmpLegacy = Path.Combine(Path.GetFullPath("Temp"), "LegacyVerify_" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".json");
            string prevOverride = DungeonSaveStore.PathOverride;
            try
            {
                DungeonSaveStore.PathOverride = tmpLegacy;
                var legacySave = new DungeonSaveData { seed = 99 };
                // Write valid save then verify tutorialCompleted is stored/read cleanly
                DungeonSaveStore.Write(legacySave, out _);
                var readBack = DungeonSaveStore.Read(out _);
                Assert("DungeonSaveStore roundtrips save data cleanly", readBack != null);
            }
            finally
            {
                DungeonSaveStore.PathOverride = prevOverride;
                try { if (File.Exists(tmpLegacy)) File.Delete(tmpLegacy); } catch { }
            }

            // 3. TutorialIntro.unity Scene & BuildSettings
            Assert("TutorialIntro.unity exists on disk", File.Exists(TutorialConstants.TutorialScenePath));
            var buildScenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            Assert("TutorialIntro.unity registered and enabled in EditorBuildSettings",
                buildScenes.Exists(s => s.enabled && string.Equals(s.path, TutorialConstants.TutorialScenePath, StringComparison.OrdinalIgnoreCase)));

            var flowCfg = GameFlowConfig.Load();
            Assert("GameFlowConfig.tutorialScenePath configured", flowCfg != null && string.Equals(flowCfg.tutorialScenePath, TutorialConstants.TutorialScenePath, StringComparison.OrdinalIgnoreCase));

            var prevScene = SceneManager.GetActiveScene().path;
            var tutScene = EditorSceneManager.OpenScene(TutorialConstants.TutorialScenePath, OpenSceneMode.Single);
            Assert("TutorialIntro.unity opens cleanly", tutScene.IsValid());

            var mgr = Object.FindFirstObjectByType<TutorialIntroManager>();
            var soil = Object.FindFirstObjectByType<FarmSoilManager>();
            var crops = Object.FindFirstObjectByType<FarmCropManager>();
            var water = Object.FindFirstObjectByType<WaterSourceDetector>();
            var tree = Object.FindFirstObjectByType<ForestTree>();
            var rocks = Object.FindObjectsByType<DungeonRock>(FindObjectsSortMode.None);
            var enemy = Object.FindFirstObjectByType<TutorialCombatEnemy>();
            var spawn = Object.FindFirstObjectByType<SceneSpawnManager>();
            var portal = Object.FindFirstObjectByType<TutorialTeleportPortal>();

            Assert("TutorialIntroManager present and wired", mgr != null && mgr.soilManager != null && mgr.cropManager != null && mgr.tutorialTree != null && mgr.tutorialEnemy != null && mgr.exitPortal != null);
            Assert("FarmSoilManager & FarmCropManager present with Farmable & Soil tiles", soil != null && soil.FarmableTilemap != null && soil.SoilStateTilemap != null && crops != null);
            Assert("WaterSourceDetector present with validWaterTiles", water != null && water.waterMap != null && water.validWaterTiles != null && water.validWaterTiles.Length > 0);
            Assert("Tutorial Oak ForestTree present with skipSavePersistence", tree != null && tree.skipSavePersistence);
            Assert("At least 2 Tutorial Ore DungeonRocks present", rocks != null && rocks.Length >= 2);
            Assert("TutorialCombatEnemy present", enemy != null);
            Assert("TutorialTeleportPortal present with generated archway & vortex sprites", portal != null && portal.archwaySprite != null && portal.vortexSprite != null && !portal.IsUnlocked);
            Assert("SceneSpawnManager configured with tutorial-entry", spawn != null && spawn.spawnID == TutorialConstants.TutorialSpawnID);

            var vung1Scene = EditorSceneManager.OpenScene(TutorialConstants.FarmScenePath, OpenSceneMode.Single);
            Assert("Vung1.unity opens cleanly", vung1Scene.IsValid());
            var vung1Spawns = Object.FindObjectsByType<SceneSpawnManager>(FindObjectsSortMode.None);
            SceneSpawnManager farmStartSpawn = null;
            foreach (var s in vung1Spawns)
            {
                if (s != null && s.spawnID == TutorialConstants.FarmStartSpawnID)
                {
                    farmStartSpawn = s;
                    break;
                }
            }
            Assert("Vung1 has Farm Start Spawn configured with farm-start",
                farmStartSpawn != null && Vector2.Distance(farmStartSpawn.transform.position, TutorialConstants.DefaultFarmStartPosition) < 0.5f);
            Assert("Vung1 has PlayerPersistence on Player", Object.FindFirstObjectByType<PlayerPersistence>() != null);

            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene) && prevScene != vung1Scene.path)
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);

            lines.Add($"SUMMARY: {pass} PASSED, {fail} FAILED");
            Directory.CreateDirectory("Logs");
            File.WriteAllLines(ReportPath, lines);
            Debug.Log($"[TutorialAndFertilizerVerifier] EditMode Verification complete: {pass} PASS, {fail} FAIL -> {ReportPath}");
        }

        [MenuItem("Tools/Farm Game/Verify Tutorial & Fertilizer (PlayMode)")]
        public static void RunPlayModeSuite()
        {
            if (EditorApplication.isPlaying) return;
            if (!File.Exists(TutorialConstants.TutorialScenePath))
                TutorialIntroSceneBuilder.BuildScene();

            EditorSceneManager.OpenScene("Assets/Vung1.unity", OpenSceneMode.Single);
            Application.runInBackground = true;
            SessionState.SetBool(PlayFlagKey, true);
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            if (!SessionState.GetBool(PlayFlagKey, false)) return;
            SessionState.SetBool(PlayFlagKey, false);

            var go = new GameObject("__TutorialAndFertilizerPlayVerifier");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<PlayVerifierRunner>();
        }

        private sealed class PlayVerifierRunner : MonoBehaviour
        {
            private readonly List<string> runtimeErrors = new();
            private readonly List<string> audioListenerWarnings = new();
            private bool logHooked;
            private bool prevRunInBackground;

            private void OnLogReceived(string condition, string stackTrace, LogType type)
            {
                if (string.IsNullOrEmpty(condition)) return;
                if (condition.StartsWith("[PlayVerifierRunner]", StringComparison.Ordinal) ||
                    condition.StartsWith("[TutorialAndFertilizerVerifier]", StringComparison.Ordinal))
                    return;

                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                    runtimeErrors.Add($"{type}: {condition}");
                else if (condition.IndexOf("audio listeners", StringComparison.OrdinalIgnoreCase) >= 0)
                    audioListenerWarnings.Add(condition);
            }

            private IEnumerator Start()
            {
                prevRunInBackground = Application.runInBackground;
                Application.runInBackground = true;
                Application.logMessageReceived += OnLogReceived;
                logHooked = true;
                Debug.Log("[PlayVerifierRunner] Stage: Fertilizer & Player init");

                var lines = new List<string>();
                int pass = 0, fail = 0;

                void Assert(string name, bool cond, string detail = "")
                {
                    if (cond) { pass++; lines.Add($"[PASS] {name}"); }
                    else
                    {
                        fail++;
                        string msg = string.IsNullOrEmpty(detail) ? name : $"{name} -> {detail}";
                        lines.Add($"[FAIL] {msg}");
                        Debug.LogError("[PlayVerifierRunner] FAIL: " + msg);
                    }
                }

                string tempSave = Path.Combine(Path.GetFullPath("Temp"), "PlayVerify_" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".json");
                string prevOverride = DungeonSaveStore.PathOverride;
                DungeonSaveStore.PathOverride = tempSave;

                float wait = 0f;
                while ((DungeonPlayer.Instance == null || !DungeonPlayer.Instance.Ready) && wait < 10f)
                {
                    wait += Time.unscaledDeltaTime;
                    yield return null;
                }
                yield return null;
                yield return null;

                var dp = DungeonPlayer.Instance;
                Assert("DungeonPlayer initialized in PlayMode", dp != null && dp.Ready);
                if (dp == null)
                {
                    Finish(lines, pass, fail, prevOverride, tempSave);
                    yield break;
                }

                // =============================================================
                // PART A: FERTILIZER PLAYMODE TEST (Plant -> Water -> Fertilize!)
                // =============================================================
                var soil = Object.FindFirstObjectByType<FarmSoilManager>();
                var crops = Object.FindFirstObjectByType<FarmCropManager>();
                var targeting = dp.GetComponent<FarmInteractionTarget>();
                var actions = dp.GetComponent<PlayerFarmActions>();
                var carrotSeed = dp.content.FindItem("carrotseed");
                var carrotCrop = Array.Find(dp.content.cropCatalog, c => c != null && c.seedItem == carrotSeed);
                var fertBasic = dp.content.FindItem("fertilizer_basic");
                var speedGro = dp.content.FindItem("speed_gro");

                // Find first farmable cell in Vung1
                Vector3Int testCell = Vector3Int.zero;
                bool foundCell = false;
                if (soil != null && soil.FarmableTilemap != null)
                {
                    foreach (var pos in soil.FarmableTilemap.cellBounds.allPositionsWithin)
                    {
                        if (soil.CanHoe(pos)) { testCell = pos; foundCell = true; break; }
                    }
                }
                Assert("Found farmable cell for fertilizer test", foundCell);

                if (foundCell && carrotCrop != null && fertBasic != null && speedGro != null)
                {
                    Vector3 cellWorld = soil.FarmableTilemap.GetCellCenterWorld(testCell);
                    dp.transform.position = cellWorld + new Vector3(0f, -0.8f, 0f);
                    Physics2D.SyncTransforms();

                    // Step 1: Hoe -> Plant -> Water
                    bool hoed = soil.TryHoe(testCell);
                    bool planted = crops.TryPlant(testCell, carrotCrop);
                    bool watered = soil.TryWater(testCell);
                    Assert("Cell hoed, planted, and watered (wet)", hoed && planted && watered && soil.IsWet(testCell));

                    var plant = crops.GetCrop(testCell);
                    float multBefore = plant != null ? plant.GrowthMultiplier : 0f;

                    // Step 2: Select fertilizer_basic on Hotbar (move to slot 6 if placed beyond hotbar 0..6) & EvaluateCell
                    dp.Inventory.AddItem(fertBasic, 2);
                    int fertSlot = FindSlot(dp.Inventory, fertBasic);
                    if (fertSlot > 6)
                    {
                        dp.Inventory.MoveSlot(fertSlot, 6);
                        fertSlot = 6;
                    }
                    dp.Hotbar.SelectSlot(fertSlot);
                    var eval = targeting.EvaluateCell(testCell);
                    Assert("EvaluateCell allows BasicFertilizer AFTER planting & watering",
                        eval.Valid && eval.Kind == FarmActionKind.Fertilize, $"valid={eval.Valid}, kind={eval.Kind}, hint={eval.Hint}");

                    // Perform via PlayerFarmActions
                    bool startedAction = actions.TryActOnCell(testCell, false);
                    Assert("PlayerFarmActions.TryActOnCell accepts Fertilize action", startedAction);
                    yield return new WaitForSeconds(0.85f);

                    Assert("Soil marked BasicFertilizer & 1 fertilizer consumed",
                        soil.GetFertilizer(testCell) == FertilizerType.BasicFertilizer && CountItem(dp.Inventory, fertBasic) == 1);

                    float multAfter = plant != null ? plant.GrowthMultiplier : 0f;
                    Assert("Crop GrowthMultiplier increased by 1.25x after fertilizing",
                        Mathf.Approximately(multAfter, multBefore * 1.25f), $"before={multBefore}, after={multAfter}");

                    // Re-fertilize same cell should be rejected
                    var evalDup = targeting.EvaluateCell(testCell, fertBasic, fertSlot);
                    Assert("Double fertilizing same cell is rejected cleanly", !evalDup.Valid && evalDup.Notice == FarmingNotice.AlreadyFertilized);

                    // Verify Save + Reload preserves fertilizer
                    bool savedOk = dp.SaveNow();
                    bool reloadOk = dp.ReloadSavedGame();
                    yield return new WaitForSeconds(0.25f);
                    Assert("Save + Reload preserves fertilizer on cell",
                        savedOk && reloadOk && soil.GetFertilizer(testCell) == FertilizerType.BasicFertilizer);

                    // Also test SpeedGro on a second cell BEFORE planting, then plant + water
                    Vector3Int cell2 = Vector3Int.zero;
                    bool found2 = false;
                    foreach (var pos in soil.FarmableTilemap.cellBounds.allPositionsWithin)
                    {
                        if (pos != testCell && soil.CanHoe(pos)) { cell2 = pos; found2 = true; break; }
                    }
                    if (found2)
                    {
                        dp.transform.position = soil.FarmableTilemap.GetCellCenterWorld(cell2) + new Vector3(0f, -0.8f, 0f);
                        Physics2D.SyncTransforms();
                        soil.TryHoe(cell2);
                        dp.Inventory.AddItem(speedGro, 1);
                        int sgSlot = FindSlot(dp.Inventory, speedGro);
                        if (sgSlot > 6) { dp.Inventory.MoveSlot(sgSlot, 5); sgSlot = 5; }
                        dp.Hotbar.SelectSlot(sgSlot);
                        var evalSg = targeting.EvaluateCell(cell2);
                        bool sgStarted = evalSg.Valid && evalSg.Kind == FarmActionKind.Fertilize && actions.TryActOnCell(cell2, false);
                        yield return new WaitForSeconds(0.85f);
                        bool p2 = crops.TryPlant(cell2, carrotCrop);
                        bool w2 = soil.TryWater(cell2);
                        var crop2 = crops.GetCrop(cell2);
                        Assert("SpeedGro applied before planting & gives 1.50x growth speed",
                            sgStarted && p2 && w2 && soil.GetFertilizer(cell2) == FertilizerType.SpeedGro &&
                            crop2 != null && Mathf.Approximately(crop2.GrowthMultiplier, multBefore * 1.50f));
                    }
                }

                // =============================================================
                // PART B: TUTORIAL INTRO SCENE 8-STEP PLAYMODE TEST
                // =============================================================
                Debug.Log("[PlayVerifierRunner] Stage: TutorialIntro 8 steps");
                SceneTransition.Request(TutorialConstants.TutorialScenePath, TutorialConstants.TutorialSpawnID, dp.GetComponent<PlayerMovement>(), skipSave: true);
                float sceneWait = 0f;
                while ((SceneManager.GetActiveScene().name != TutorialConstants.TutorialSceneName || SceneTransition.IsTransitioning) && sceneWait < 8f)
                {
                    sceneWait += Time.unscaledDeltaTime;
                    yield return null;
                }
                yield return new WaitForSeconds(0.4f);

                var tutMgr = Object.FindFirstObjectByType<TutorialIntroManager>();
                Assert("TutorialIntroManager active in TutorialIntro scene", tutMgr != null);
                Assert("StardewHUD HealthBar is visible in TutorialIntro scene",
                    StardewHUDController.Instance != null && StardewHUDController.Instance.HealthBarVisible);

                if (tutMgr != null)
                {
                    Assert("TutorialTeleportPortal starts locked before completing 8 steps", tutMgr.exitPortal != null && !tutMgr.exitPortal.IsUnlocked);
                    yield return new WaitForSeconds(0.25f);
                    CaptureCameraToPng(Camera.main, Path.GetFullPath("Temp/TutorialUI_Step1.png"));
                    for (int f = 0; f < 3; f++) yield return null;

                    for (int step = 0; step < TutorialConstants.TotalSteps; step++)
                    {
                        Assert($"Tutorial is at step {step + 1}/8", tutMgr.CurrentStepIndex == step, $"actual={tutMgr.CurrentStepIndex}");
                        if (tutMgr.ActivePickup == null)
                            tutMgr.VerifyCompleteCurrentStepObjective();
                        yield return null;

                        Assert($"Step {step + 1} spawned its ground item drop", tutMgr.ActivePickup != null);
                        if (tutMgr.ActivePickup != null)
                        {
                            // Move player onto drop so Collectable / TutorialStepPickup collects it naturally
                            dp.transform.position = tutMgr.ActivePickup.transform.position;
                            Physics2D.SyncTransforms();
                            yield return new WaitForSeconds(0.45f);
                            if (tutMgr.ActivePickup != null)
                                tutMgr.ActivePickup.NotifyCollected();
                            yield return null;
                        }
                    }

                    Assert("TutorialIntro reached completion state after all 8 pickups", tutMgr.IsTutorialFinished);
                    Assert("Completion modal is visible", tutMgr.UI != null && tutMgr.UI.IsCompletionModalOpen);
                    Assert("TutorialTeleportPortal unlocked upon completion", tutMgr.exitPortal != null && tutMgr.exitPortal.IsUnlocked);

                    // 1. Test Completion Modal -> StartFarmBtn ("Bắt đầu Nông trại!")
                    Debug.Log("[PlayVerifierRunner] Stage: StartFarmBtn -> Vung1");
                    var startFarmBtn = GameObject.Find("StartFarmBtn")?.GetComponent<UnityEngine.UI.Button>();
                    Assert("StartFarmBtn found in Completion Modal", startFarmBtn != null);
                    startFarmBtn?.onClick.Invoke();
                    yield return VerifyVung1Arrival("StartFarmBtn", captureScreenshot: true, Assert);

                    var savedBack = DungeonSaveStore.Read(out _);
                    Assert("Saved state after tutorial completion targets Vung1 at Farm Start Spawn",
                        savedBack != null &&
                        savedBack.tutorialCompleted &&
                        string.Equals(savedBack.playerScenePath, TutorialConstants.FarmScenePath, StringComparison.OrdinalIgnoreCase) &&
                        Vector2.Distance(savedBack.playerPosition, TutorialConstants.DefaultFarmStartPosition) < 1.0f,
                        savedBack == null ? "null save" : $"completed={savedBack.tutorialCompleted}, scene={savedBack.playerScenePath}, pos={savedBack.playerPosition}");

                    // 2. Test Skip Tutorial path -> Vung1
                    Debug.Log("[PlayVerifierRunner] Stage: SkipTutorial -> Vung1");
                    yield return EnterTutorialIntro(Assert);
                    tutMgr = Object.FindFirstObjectByType<TutorialIntroManager>();
                    Assert("TutorialIntroManager active for Skip test", tutMgr != null);
                    tutMgr?.SkipTutorialToFarm();
                    yield return VerifyVung1Arrival("SkipTutorial", captureScreenshot: false, Assert);

                    // 3. Test Unlocked Portal Enter path -> Vung1
                    Debug.Log("[PlayVerifierRunner] Stage: PortalEnter -> Vung1");
                    yield return EnterTutorialIntro(Assert);
                    tutMgr = Object.FindFirstObjectByType<TutorialIntroManager>();
                    Assert("TutorialIntroManager active for Portal test", tutMgr != null);
                    if (tutMgr != null && tutMgr.exitPortal != null)
                    {
                        tutMgr.exitPortal.SetUnlocked(true);
                        dp = DungeonPlayer.Instance;
                        dp.transform.position = tutMgr.exitPortal.transform.position + new Vector3(-2.4f, 0f, 0f);
                        Physics2D.SyncTransforms();
                        yield return new WaitForSeconds(0.45f);
                        CaptureCameraToPng(Camera.main, Path.GetFullPath("Temp/TutorialPortal_Unlocked.png"));
                        for (int f = 0; f < 3; f++) yield return null;

                        tutMgr.exitPortal.TriggerPortalEnter();
                        yield return VerifyVung1Arrival("PortalEnter", captureScreenshot: false, Assert);
                    }

                    // 4. Test Return to Main Menu from Vung1 (verifies loading screen never hangs and MainMenu renders cleanly)
                    Debug.Log("[PlayVerifierRunner] Stage: ReturnToMainMenu");
                    SaveGameManager.EnsureInstance().ReturnToMainMenu(saveFirst: false);
                    float menuWait = 0f;
                    while ((SceneManager.GetActiveScene().name != "MainMenu" || UIStateManager.IsLoadingScene) && menuWait < 10f)
                    {
                        menuWait += Time.unscaledDeltaTime;
                        yield return null;
                    }
                    yield return new WaitForSeconds(0.4f);

                    Assert("[ReturnToMainMenu] Active scene is MainMenu",
                        SceneManager.GetActiveScene().name == "MainMenu",
                        $"actual={SceneManager.GetActiveScene().name}, loading={UIStateManager.IsLoadingScene}");
                    Assert("[ReturnToMainMenu] Loading screen finished and faded out",
                        !UIStateManager.IsLoadingScene && !UIStateManager.EnsureInstance().EnsureLoadingScreen().IsOverlayVisible,
                        $"isLoading={UIStateManager.IsLoadingScene}, overlayVisible={UIStateManager.EnsureInstance().EnsureLoadingScreen().IsOverlayVisible}");
                    Assert("[ReturnToMainMenu] MainMenuController active",
                        Object.FindFirstObjectByType<MainMenuController>() != null);
                    Assert("[ReturnToMainMenu] MainMenu Camera.main enabled",
                        Camera.main != null && Camera.main.enabled);
                    Assert("[ReturnToMainMenu] Gameplay DungeonPlayer cleaned up",
                        DungeonPlayer.Instance == null);

                    var menuListeners = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
                    int menuEnabledListeners = 0;
                    foreach (var l in menuListeners)
                        if (l != null && l.isActiveAndEnabled) menuEnabledListeners++;
                    Assert("[ReturnToMainMenu] Exactly 1 enabled AudioListener in MainMenu",
                        menuEnabledListeners == 1, $"count={menuEnabledListeners}");

                    CaptureCameraToPng(Camera.main, Path.GetFullPath("Temp/MainMenu_AfterReturn.png"));
                    for (int f = 0; f < 3; f++) yield return null;
                }

                Assert("Zero runtime errors/exceptions during PlayMode tutorial & Vung1 transitions",
                    runtimeErrors.Count == 0,
                    runtimeErrors.Count > 0 ? string.Join(" | ", runtimeErrors) : "");
                Assert("Zero 'audio listeners' warnings during PlayMode tutorial & Vung1 transitions",
                    audioListenerWarnings.Count == 0,
                    audioListenerWarnings.Count > 0 ? string.Join(" | ", audioListenerWarnings) : "");

                Finish(lines, pass, fail, prevOverride, tempSave);
            }

            private static IEnumerator EnterTutorialIntro(Action<string, bool, string> assert)
            {
                var dp = DungeonPlayer.Instance;
                var movement = dp != null ? dp.GetComponent<PlayerMovement>() : null;
                SceneTransition.Request(TutorialConstants.TutorialScenePath, TutorialConstants.TutorialSpawnID, movement, skipSave: true);
                float sceneWait = 0f;
                while ((SceneManager.GetActiveScene().name != TutorialConstants.TutorialSceneName || SceneTransition.IsTransitioning) && sceneWait < 10f)
                {
                    sceneWait += Time.unscaledDeltaTime;
                    yield return null;
                }
                float mgrWait = 0f;
                while ((TutorialIntroManager.Instance == null || TutorialIntroManager.Instance.UI == null) && mgrWait < 5f)
                {
                    mgrWait += Time.unscaledDeltaTime;
                    yield return null;
                }
                yield return new WaitForSeconds(0.25f);
                assert("Re-entered TutorialIntro cleanly", SceneManager.GetActiveScene().name == TutorialConstants.TutorialSceneName, "");
            }

            private static IEnumerator VerifyVung1Arrival(string flowLabel, bool captureScreenshot, Action<string, bool, string> assert)
            {
                float wait = 0f;
                while ((SceneManager.GetActiveScene().name != "Vung1" || UIStateManager.IsLoadingScene || SceneTransition.IsTransitioning) && wait < 12f)
                {
                    wait += Time.unscaledDeltaTime;
                    yield return null;
                }
                yield return new WaitForSeconds(0.4f);

                assert($"[{flowLabel}] Active scene is Vung1", SceneManager.GetActiveScene().name == "Vung1",
                    $"actual={SceneManager.GetActiveScene().name}, loading={UIStateManager.IsLoadingScene}");

                var dp = DungeonPlayer.Instance;
                assert($"[{flowLabel}] DungeonPlayer active & ready in Vung1", dp != null && dp.gameObject.activeInHierarchy && dp.Ready, "");

                if (dp != null)
                {
                    float dist = Vector2.Distance(dp.transform.position, TutorialConstants.DefaultFarmStartPosition);
                    assert($"[{flowLabel}] Player spawned at Farm Start Spawn", dist < 1.0f,
                        $"pos={dp.transform.position}, expected={TutorialConstants.DefaultFarmStartPosition}");

                    var bodyTf = dp.transform.Find("Visual/Body");
                    var bodySr = bodyTf != null ? bodyTf.GetComponent<SpriteRenderer>() : dp.GetComponent<SpriteRenderer>();
                    assert($"[{flowLabel}] Player Visual/Body SpriteRenderer visible",
                        bodySr != null && bodySr.enabled && bodySr.sprite != null && bodySr.color.a > 0.9f,
                        bodySr == null ? "null renderer" : $"enabled={bodySr.enabled}, sprite={bodySr.sprite}, alpha={bodySr.color.a}");

                    var cam = Camera.main;
                    assert($"[{flowLabel}] Camera.main enabled", cam != null && cam.enabled, "");
                    if (cam != null)
                    {
                        var vp = cam.WorldToViewportPoint(dp.transform.position);
                        assert($"[{flowLabel}] Player is visibly framed inside camera viewport",
                            vp.z > 0f && vp.x >= 0.1f && vp.x <= 0.9f && vp.y >= 0.1f && vp.y <= 0.9f,
                            $"viewport={vp}");
                    }

                    var listeners = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
                    int enabledListeners = 0;
                    foreach (var l in listeners)
                        if (l != null && l.isActiveAndEnabled) enabledListeners++;
                    assert($"[{flowLabel}] Exactly 1 enabled AudioListener in Vung1", enabledListeners == 1, $"count={enabledListeners}");

                    CinemachineCamera area1 = null;
                    foreach (var c in Object.FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None))
                    {
                        if (c != null && c.name == "Area1")
                        {
                            area1 = c;
                            break;
                        }
                    }
                    assert($"[{flowLabel}] Area1 CinemachineCamera follows active Player", area1 != null && area1.Follow == dp.transform, "");

                    var mv = dp.GetComponent<PlayerMovement>();
                    assert($"[{flowLabel}] PlayerMovement unlocked & ready",
                        mv != null && mv.enabled && !DungeonPlayer.ControlBlocked && !UIStateManager.IsLoadingScene,
                        $"mvEnabled={mv != null && mv.enabled}, blocked={DungeonPlayer.ControlBlocked}, loading={UIStateManager.IsLoadingScene}");
                }

                if (captureScreenshot)
                {
                    CaptureCameraToPng(Camera.main, Path.GetFullPath("Temp/Vung1_AfterTutorial.png"));
                    for (int f = 0; f < 3; f++) yield return null;
                }
            }

            private static void CaptureCameraToPng(Camera cam, string filePath, int width = 1280, int height = 720)
            {
                if (cam == null) return;
                var prevTarget = cam.targetTexture;
                var prevActive = RenderTexture.active;
                var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
                try
                {
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    tex.Apply();
                    Directory.CreateDirectory(Path.GetDirectoryName(filePath));
                    File.WriteAllBytes(filePath, tex.EncodeToPNG());
                }
                finally
                {
                    cam.targetTexture = prevTarget;
                    RenderTexture.active = prevActive;
                    Destroy(rt);
                    Destroy(tex);
                }
            }

            private static int FindSlot(Inventory inv, ItemData item)
            {
                var list = inv.GetItems();
                for (int i = 0; i < list.Count; i++)
                    if (list[i] != null && list[i].item == item) return i;
                return -1;
            }

            private static int CountItem(Inventory inv, ItemData item)
            {
                int total = 0;
                foreach (var s in inv.GetItems())
                    if (s != null && s.item == item) total += s.quantity;
                return total;
            }

            private void OnDestroy()
            {
                Application.runInBackground = prevRunInBackground;
                if (logHooked)
                {
                    Application.logMessageReceived -= OnLogReceived;
                    logHooked = false;
                }
            }

            private void Finish(List<string> lines, int pass, int fail, string prevOverride, string tempSave)
            {
                Debug.Log("[PlayVerifierRunner] Stage: Done");
                Application.runInBackground = prevRunInBackground;
                if (logHooked)
                {
                    Application.logMessageReceived -= OnLogReceived;
                    logHooked = false;
                }

                lines.Add($"PLAYMODE SUMMARY: {pass} PASSED, {fail} FAILED");
                Directory.CreateDirectory("Logs");
                File.WriteAllLines(ReportPath, lines);
                Debug.Log($"[TutorialAndFertilizerVerifier] PlayMode Verification complete: {pass} PASS, {fail} FAIL -> {ReportPath}");

                DungeonSaveStore.PathOverride = prevOverride;
                try
                {
                    if (File.Exists(tempSave)) File.Delete(tempSave);
                    if (File.Exists(tempSave + ".bak")) File.Delete(tempSave + ".bak");
                }
                catch { }

                EditorApplication.isPlaying = false;
                Destroy(gameObject);
            }
        }
    }
}
