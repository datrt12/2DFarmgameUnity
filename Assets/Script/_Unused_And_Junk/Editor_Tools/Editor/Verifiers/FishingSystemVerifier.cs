using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarmDungeon;
using FarmGame.Fishing;
using FarmGame.NPCShop;
using FarmGame.Skills;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FarmGame.EditorTools
{
    /// <summary>
    /// Comprehensive automated EditMode & PlayMode verification suite for the Stardew Fishing System.
    /// </summary>
    public static class FishingSystemVerifier
    {
        [MenuItem("Tools/Farm Game/Verify Fishing System")]
        public static void RunAllEditModeChecks()
        {
            int pass = 0;
            int fail = 0;
            var failures = new List<string>();

            void Assert(string name, bool condition, string detail = "")
            {
                if (condition) pass++;
                else
                {
                    fail++;
                    string msg = string.IsNullOrEmpty(detail) ? name : $"{name} -> {detail}";
                    failures.Add(msg);
                    Debug.LogError($"[FishingSystemVerifier] FAIL: {msg}");
                }
            }

            // ------------------------------------------------------------------
            // 1. DATABASE, 24 FISH/SEAFOOD ITEMS & 7 UI SPRITES
            // ------------------------------------------------------------------
            var db = Resources.Load<FishingDatabase>(FishingDatabase.ResourcePath);
            Assert("FishingDatabase loads from Resources", db != null);

            var content = AssetDatabase.LoadAssetAtPath<DungeonContent>("Assets/Resources/DungeonContent.asset");
            Assert("DungeonContent exists", content != null);

            if (db != null)
            {
                Assert("Database has 24 fish/seafood entries", db.entries != null && db.entries.Count == 24, $"count={db.entries?.Count}");
                Assert("UI bambooBarFrame sprite assigned", db.bambooBarFrame != null);
                Assert("UI greenCatchBar sprite assigned with 9-slice border", db.greenCatchBar != null && db.greenCatchBar.border.sqrMagnitude > 0f);
                Assert("UI fishIcon sprite assigned", db.fishIcon != null);
                Assert("UI rareFishIcon sprite assigned", db.rareFishIcon != null);
                Assert("UI bobberSprite assigned", db.bobberSprite != null);
                Assert("UI treasureChestSprite assigned", db.treasureChestSprite != null);
                Assert("UI hitBannerSprite assigned", db.hitBannerSprite != null);

                var seenIds = new HashSet<string>();
                int badEntries = 0;
                int unregistered = 0;
                foreach (var e in db.entries)
                {
                    bool ok = e != null &&
                              !string.IsNullOrEmpty(e.fishId) &&
                              seenIds.Add(e.fishId) &&
                              e.item != null &&
                              e.item.icon != null &&
                              e.item.SellPrice > 0 &&
                              e.item.IsFishOrSeafood() &&
                              e.minSizeCm <= e.maxSizeCm;
                    if (!ok) badEntries++;
                    if (content != null && (e?.item == null || content.FindItem(e.item.itemID) == null))
                        unregistered++;
                }
                Assert("All 24 fish/seafood entries have valid icons, prices & unique IDs", badEntries == 0, $"bad={badEntries}");
                Assert("All 24 fish/seafood items registered in DungeonContent.itemCatalog", unregistered == 0, $"unregistered={unregistered}");

                // Availability rules: all 4 seasons x day/night x sunny/rainy
                foreach (SeasonType season in Enum.GetValues(typeof(SeasonType)))
                {
                    var dayEligible = db.GetEligibleEntries(season, 10, false);
                    var nightEligible = db.GetEligibleEntries(season, 20, true);
                    Assert($"Season {season} daytime sunny has >= 6 eligible fish", dayEligible.Count >= 6, $"count={dayEligible.Count}");
                    Assert($"Season {season} nighttime rainy has >= 6 eligible fish", nightEligible.Count >= 6, $"count={nightEligible.Count}");
                    Assert($"PickCatch returns valid fish in {season}", db.PickCatch(season, 12, false, 0.2f, 0.7f, 0.5f) != null);
                }

                var catfish = db.FindById("fish_catfish");
                Assert("Catfish requires rain (excluded sunny Spring, included rainy Spring)",
                    catfish != null && !catfish.IsAvailable(SeasonType.Spring, 12, false) && catfish.IsAvailable(SeasonType.Spring, 12, true));

                var puffer = db.FindById("fish_pufferfish");
                Assert("Pufferfish restricted to Summer 12:00-16:00",
                    puffer != null && puffer.IsAvailable(SeasonType.Summer, 13, false) && !puffer.IsAvailable(SeasonType.Summer, 8, false) && !puffer.IsAvailable(SeasonType.Winter, 13, false));

                var bream = db.FindById("fish_bream");
                Assert("Bream restricted to evening 18:00-24:00",
                    bream != null && bream.IsAvailable(SeasonType.Spring, 20, false) && !bream.IsAvailable(SeasonType.Spring, 10, false));
            }

            // Fishing rod check
            var rod = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Item/FishingRodBasic.asset");
            Assert("FishingRodBasic exists with ToolType.FishingRod", rod != null && rod.toolType == ToolType.FishingRod);
            Assert("FishingRodBasic registered in DungeonContent", content != null && rod != null && content.FindItem(rod.itemID) != null);

            // ------------------------------------------------------------------
            // 2. SHOP COMPATIBILITY (GENERAL MERCHANT ACCEPTS, BLACKSMITH REJECTS)
            // ------------------------------------------------------------------
            var generalShop = Resources.Load<ShopCatalogData>("NPCShop/GeneralMerchantCatalog");
            var blacksmithShop = Resources.Load<ShopCatalogData>("NPCShop/BlacksmithMineralCatalog");
            if (db != null && generalShop != null && blacksmithShop != null)
            {
                var carp = db.FindById("fish_carp")?.item;
                var lobster = db.FindById("seafood_lobster")?.item;
                Assert("General Merchant buys Fish (Carp)", ShopTransactionService.CanShopBuyFromPlayer(generalShop, carp, out _, out _));
                Assert("General Merchant buys Seafood (Lobster)", ShopTransactionService.CanShopBuyFromPlayer(generalShop, lobster, out _, out _));
                Assert("Blacksmith Minerals Shop rejects Fish", !ShopTransactionService.CanShopBuyFromPlayer(blacksmithShop, carp, out _, out _));
            }

            // ------------------------------------------------------------------
            // 3. SCENE VUNG1 & PLAYER PREFAB WIRING
            // ------------------------------------------------------------------
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != "Assets/Vung1.unity")
                scene = EditorSceneManager.OpenScene("Assets/Vung1.unity", OpenSceneMode.Single);

            int missingScripts = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                    foreach (var c in tr.GetComponents<Component>())
                        if (c == null) missingScripts++;
            Assert("Vung1 has 0 missing scripts", missingScripts == 0, $"missing={missingScripts}");

            var scenePlayer = Object.FindFirstObjectByType<DungeonPlayer>(FindObjectsInactive.Include);
            Assert("Vung1 Player has PlayerFishingController with database assigned",
                scenePlayer != null && scenePlayer.GetComponent<PlayerFishingController>() != null && scenePlayer.GetComponent<PlayerFishingController>().database != null);

            var waterDetector = Object.FindFirstObjectByType<WaterSourceDetector>(FindObjectsInactive.Include);
            Assert("Vung1 has WaterSourceDetector with waterMap & validWaterTiles",
                waterDetector != null && waterDetector.waterMap != null && waterDetector.validWaterTiles != null && waterDetector.validWaterTiles.Length > 0);

            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
            Assert("Player.prefab has PlayerFishingController with database assigned",
                playerPrefab != null && playerPrefab.GetComponent<PlayerFishingController>() != null && playerPrefab.GetComponent<PlayerFishingController>().database != null);

            // ------------------------------------------------------------------
            // 4. OSU!MANIA 4K DATABASE, SKIN SPRITES & BEATMAPS VERIFICATION
            // ------------------------------------------------------------------
            var maniaDb = db != null && db.maniaDatabase != null
                ? db.maniaDatabase
                : Resources.Load<FishingManiaDatabase>(FishingManiaDatabase.ResourcePath);
            Assert("FishingManiaDatabase loads and is linked on FishingDatabase", maniaDb != null && db != null && db.maniaDatabase == maniaDb);
            if (maniaDb != null)
            {
                var maniaScript = MonoScript.FromScriptableObject(maniaDb);
                string maniaYaml = File.Exists("Assets/Resources/FishingManiaDatabase.asset")
                    ? File.ReadAllText("Assets/Resources/FishingManiaDatabase.asset")
                    : string.Empty;
                Assert("FishingManiaDatabase.asset has valid MonoScript (required for standalone exe build)",
                    maniaScript != null && !maniaYaml.Contains("m_Script: {fileID: 0}"),
                    $"monoScript={(maniaScript != null ? maniaScript.name : "NULL")}");
            }

            if (maniaDb != null)
            {
                Assert("VASD 4K noteOuter (purple D/K) sprite assigned", maniaDb.noteOuter != null);
                Assert("VASD 4K noteInner (silver F/J) sprite assigned", maniaDb.noteInner != null);
                Assert("VASD 4K noteHoldHead (yellow LN) sprite assigned", maniaDb.noteHoldHead != null);
                Assert("VASD 4K noteHoldBody sprite assigned with 9-slice border", maniaDb.noteHoldBody != null && maniaDb.noteHoldBody.border.sqrMagnitude > 0f);
                Assert("VASD 4K receptorIdle & receptorPressed sprites assigned", maniaDb.receptorIdle != null && maniaDb.receptorPressed != null);
                Assert("VASD 4K judgement sprites (300g..Miss) all assigned",
                    maniaDb.judge300g != null && maniaDb.judge300 != null && maniaDb.judge200 != null &&
                    maniaDb.judge100 != null && maniaDb.judge50 != null && maniaDb.judgeMiss != null);
                Assert("VASD 4K comboDigits (0..9) all assigned",
                    maniaDb.comboDigits != null && maniaDb.comboDigits.Length == 10 && maniaDb.comboDigits.All(s => s != null));
                Assert("Hitsound soft-hitnormal clip assigned", maniaDb.hitNormalClip != null);

                int chartCount = maniaDb.charts != null ? maniaDb.charts.Count : 0;
                int native4K = maniaDb.charts != null ? maniaDb.charts.Count(c => c != null && c.isNativeMania4K) : 0;
                int converted4K = maniaDb.charts != null ? maniaDb.charts.Count(c => c != null && !c.isNativeMania4K) : 0;
                Assert("At least 20 4K charts parsed (native + converted Standard->4K)", chartCount >= 20, $"total={chartCount}");
                Assert("Native 4K Mania charts parsed (>= 10)", native4K >= 10, $"native={native4K}");
                Assert("Converted Standard->4K charts parsed (>= 10)", converted4K >= 10, $"converted={converted4K}");

                int badCharts = 0;
                int badSegments = 0;
                if (maniaDb.charts != null)
                {
                    foreach (var c in maniaDb.charts)
                    {
                        bool ok = c != null && c.audioClip != null && c.notes != null && c.notes.Count >= 30 &&
                                  c.notes.All(n => n.lane >= 0 && n.lane <= 3 && n.endTimeSec >= n.timeSec);
                        if (!ok) badCharts++;

                        if (c == null || !c.SelectExcitingSegment(16f, out _, out _, out var segNotes, deterministicChoice: 0) || segNotes == null || segNotes.Count == 0)
                            badSegments++;
                    }
                }
                Assert("All parsed 4K charts have valid AudioClip and 0..3 lane notes", badCharts == 0, $"bad={badCharts}");
                Assert("All parsed 4K charts slice valid 15-20s exciting segments", badSegments == 0, $"badSeg={badSegments}");

                if (db != null)
                {
                    var easyChart = maniaDb.PickChartForFish(db.FindById("fish_carp"), deterministicIndex: 0);
                    var legendChart = maniaDb.PickChartForFish(db.FindById("fish_legend"), deterministicIndex: 0);
                    Assert("Difficulty matching scales from Common fish to Legendary fish",
                        easyChart != null && legendChart != null && legendChart.averageNps > easyChart.averageNps && legendChart.isNativeMania4K,
                        $"easy={easyChart?.averageNps:0.0} NPS, legend={legendChart?.averageNps:0.0} NPS");
                }
            }

            // ------------------------------------------------------------------
            // 5. DETERMINISTIC OSU!MANIA 4K MINIGAME SIMULATION (WIN / PERFECT / TREASURE / LOSS)
            // ------------------------------------------------------------------
            if (db != null)
            {
                var carpEntry = db.FindById("fish_carp");
                var legendEntry = db.FindById("fish_legend");
                var tempHost = new GameObject("TempFishingMinigameTest");
                tempHost.hideFlags = HideFlags.DontSave;
                try
                {
                    var mg = tempHost.AddComponent<FishingMinigameUI>();
                    bool[] pressed = new bool[4];
                    bool[] held = new bool[4];

                    // Case A: Common fish + Treasure, hitting notes on-beat -> Caught, Perfect, TreasureCaptured!
                    bool winCallbackFired = false;
                    FishingMinigameResult winResult = default;
                    mg.StartMinigameDeterministic(db, carpEntry, fishingLevel: 3, fishingSpeedMult: 1f, spawnTreasure: true, r =>
                    {
                        winCallbackFired = true;
                        winResult = r;
                    }, chartSeed: 0, segmentSeed: 0);

                    int peakCombo = 0;
                    for (int step = 0; step < 3000 && mg.IsRunning; step++)
                    {
                        mg.GetLanesToHitNow(0.012f, pressed, held);
                        mg.StepSimulation(0.01f, pressed, held);
                        if (mg.MaxCombo > peakCombo) peakCombo = mg.MaxCombo;
                    }
                    Assert("4K Mania hitting notes on-beat catches fish cleanly (Perfect + Treasure)",
                        winCallbackFired && winResult.Caught && winResult.Perfect && winResult.TreasureCaptured && !mg.IsRunning && peakCombo >= 5,
                        $"fired={winCallbackFired}, caught={winResult.Caught}, perfect={winResult.Perfect}, treasure={winResult.TreasureCaptured}, peakCombo={peakCombo}");

                    // Case B: Legendary native 4K chart hitting notes on-beat -> Caught!
                    bool legendWon = false;
                    FishingMinigameResult legendRes = default;
                    mg.StartMinigameDeterministic(db, legendEntry, fishingLevel: 5, fishingSpeedMult: 1f, spawnTreasure: false, r =>
                    {
                        legendWon = true;
                        legendRes = r;
                    }, chartSeed: 0, segmentSeed: 0);
                    bool wasNative4K = mg.CurrentChart != null && mg.CurrentChart.isNativeMania4K;
                    for (int step = 0; step < 3000 && mg.IsRunning; step++)
                    {
                        mg.GetLanesToHitNow(0.012f, pressed, held);
                        mg.StepSimulation(0.01f, pressed, held);
                    }
                    Assert("Legendary fish plays native 4K Mania chart and catches when played accurately",
                        wasNative4K && legendWon && legendRes.Caught && !mg.IsRunning,
                        $"native4K={wasNative4K}, fired={legendWon}, caught={legendRes.Caught}");

                    // Case C: Missing all notes -> Progress drains to 0, Fish escapes!
                    bool loseCallbackFired = false;
                    FishingMinigameResult loseResult = default;
                    mg.StartMinigameDeterministic(db, legendEntry, fishingLevel: 0, fishingSpeedMult: 1f, spawnTreasure: false, r =>
                    {
                        loseCallbackFired = true;
                        loseResult = r;
                    }, chartSeed: 0, segmentSeed: 0);
                    for (int step = 0; step < 3000 && mg.IsRunning; step++)
                    {
                        mg.StepSimulation(0.01f, null, null);
                    }
                    Assert("4K Mania missing all notes drains progress and fish escapes",
                        loseCallbackFired && !loseResult.Caught && !mg.IsRunning,
                        $"fired={loseCallbackFired}, caught={loseResult.Caught}");

                    // Case D: SettingsData keybinding rebind + duplicate lane swap + reset
                    var testSettings = FarmGame.MenuSystem.SettingsData.CreateDefault();
                    testSettings.Clamp();
                    Assert("Default keybindings are D F J K and Skills=K",
                        testSettings.maniaKey0 == "D" && testSettings.maniaKey1 == "F" &&
                        testSettings.maniaKey2 == "J" && testSettings.maniaKey3 == "K" &&
                        testSettings.skillsMenuKey == "K");

                    testSettings.RebindManiaLane(3, UnityEngine.InputSystem.Key.L);
                    Assert("Rebinding Lane 4 to L persists on SettingsData", testSettings.maniaKey3 == "L");

                    testSettings.RebindManiaLane(0, UnityEngine.InputSystem.Key.F);
                    Assert("Rebinding duplicate lane key swaps lanes cleanly (D<->F)",
                        testSettings.maniaKey0 == "F" && testSettings.maniaKey1 == "D",
                        $"lane0={testSettings.maniaKey0}, lane1={testSettings.maniaKey1}");

                    testSettings.ResetKeybindingsToDefault();
                    Assert("ResetKeybindingsToDefault restores D F J K + K",
                        testSettings.maniaKey0 == "D" && testSettings.maniaKey1 == "F" &&
                        testSettings.maniaKey2 == "J" && testSettings.maniaKey3 == "K" &&
                        testSettings.skillsMenuKey == "K");
                }
                finally
                {
                    Object.DestroyImmediate(tempHost);
                }
            }

            if (fail == 0)
                Debug.Log($"[FishingSystemVerifier] ALL {pass} CHECKS PASSED (0 failures).");
            else
                Debug.LogError($"[FishingSystemVerifier] COMPLETED WITH {fail} FAILURES ({pass} passed):\n - " + string.Join("\n - ", failures));
        }

        [MenuItem("Tools/Farm Game/Run Live PlayMode Fishing Test")]
        public static void TriggerPlayModeFishingTest()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogWarning("[FishingPlayModeTest] Enter Play Mode first.");
                return;
            }
            var host = new GameObject("FishingPlayModeTestRunner");
            host.AddComponent<FishingPlayModeTestRunner>();
        }
    }

    public sealed class FishingPlayModeTestRunner : MonoBehaviour
    {
        private IEnumerator Start()
        {
            int pass = 0;
            int fail = 0;
            void Assert(string label, bool cond, string detail = "")
            {
                if (cond) pass++;
                else
                {
                    fail++;
                    Debug.LogError($"[FishingPlayModeTest] FAIL: {label}" + (string.IsNullOrEmpty(detail) ? "" : $" -> {detail}"));
                }
            }

            string prevOverride = DungeonSaveStore.PathOverride;
            string tempSave = Path.Combine(Path.GetTempPath(), $"farm_fishing_playmode_{Guid.NewGuid():N}.json");
            DungeonSaveStore.PathOverride = tempSave;

            try
            {
                float timeout = Time.unscaledTime + 8f;
                while ((DungeonPlayer.Instance == null || !DungeonPlayer.Instance.Ready) && Time.unscaledTime < timeout)
                    yield return null;

                var player = DungeonPlayer.Instance;
                Assert("DungeonPlayer ready in Play Mode", player != null && player.Ready);
                if (player == null || !player.Ready) yield break;

                var fishing = player.Fishing != null ? player.Fishing : player.GetComponent<PlayerFishingController>();
                Assert("PlayerFishingController active on Player", fishing != null);
                if (fishing == null) yield break;

                // Ensure player has FishingRodBasic and select it in Hotbar
                var rod = player.content?.FindItem("fishing_rod_basic");
                Assert("FishingRodBasic resolvable from content", rod != null);
                if (rod != null && player.Inventory != null)
                {
                    int rodSlot = FindItemSlot(player.Inventory, rod);
                    if (rodSlot < 0)
                    {
                        player.Inventory.AddItem(rod, 1);
                        rodSlot = FindItemSlot(player.Inventory, rod);
                    }
                    if (rodSlot >= 0 && player.Hotbar != null)
                        player.Hotbar.SelectSlot(rodSlot);
                }
                Assert("Fishing rod selected in Hotbar", fishing.IsRodSelected);

                // Find a real water tile in Vung1.unity via WaterSourceDetector
                var detector = FindFirstObjectByType<WaterSourceDetector>();
                Assert("WaterSourceDetector found in Vung1", detector != null && detector.waterMap != null);
                Vector3 waterCenter = Vector3.zero;
                bool foundWater = false;
                if (detector != null && detector.waterMap != null)
                {
                    var bounds = detector.waterMap.cellBounds;
                    foreach (var cell in bounds.allPositionsWithin)
                    {
                        Vector3 world = detector.waterMap.GetCellCenterWorld(cell);
                        if (detector.Contains(world))
                        {
                            waterCenter = world;
                            foundWater = true;
                            break;
                        }
                    }
                }
                Assert("Found real water tile in Vung1 waterMap", foundWater);
                if (!foundWater) yield break;

                // Position player 2.2 units from water and face water
                player.Stats.Restore(player.Stats.maxHealth, player.Stats.maxEnergy, player.Stats.maxHealth, player.Stats.maxEnergy);
                player.transform.position = waterCenter + new Vector3(0f, 2.2f, 0f);
                Physics2D.SyncTransforms();

                int energyBefore = player.Stats.Energy;
                int fishCaughtBefore = SkillManager.EnsureInstance().Statistics.fishCaught;
                int fishExpBefore = SkillManager.EnsureInstance().GetSnapshot(SkillType.Fishing).totalExp;

                // 1. Charge & Cast into water
                bool charged = fishing.BeginCharging(Vector2.down);
                Assert("BeginCharging succeeded", charged && fishing.State == FishingState.Charging && PlayerFishingController.IsFishingActive);
                Assert("MovementBlocked is true while fishing", DungeonPlayer.MovementBlocked);

                bool casted = fishing.ReleaseCast(Vector2.down, 0.5f);
                Assert("ReleaseCast landed on real water tile", casted && fishing.State == FishingState.Casting);
                Assert("Casting consumed stamina", player.Stats.Energy == energyBefore - fishing.database.castStaminaCost,
                    $"before={energyBefore}, after={player.Stats.Energy}");
                Assert("FishingBobberVisual spawned", FindFirstObjectByType<FishingBobberVisual>() != null);

                // Wait for bobber arc to splash into water (~0.4s)
                yield return new WaitForSeconds(0.5f);
                Assert("Transitioned to WaitingForBite after splash", fishing.State == FishingState.WaitingForBite);

                // 2. Trigger Bite ("HIT!") & Hook Fish
                FishEntry caughtEntry = null;
                int caughtSize = 0;
                fishing.OnFishCaught += (entry, cm, _) => { caughtEntry = entry; caughtSize = cm; };

                fishing.TriggerBite();
                Assert("State entered Biting (HIT!)", fishing.State == FishingState.Biting);

                fishing.HookFish();
                if (fishing.State == FishingState.Minigame)
                {
                    Assert("FishingMinigameUI is running with 4K beatmap chart",
                        fishing.MinigameUI != null && fishing.MinigameUI.IsRunning &&
                        fishing.MinigameUI.CurrentChart != null && fishing.MinigameUI.ActiveNoteCount > 0,
                        $"chart={fishing.MinigameUI?.CurrentChart?.DisplayLabel}, notes={fishing.MinigameUI?.ActiveNoteCount}");

                    // Let real live frames + DSP audio playback run for 0.35s to verify real-time sync & rendering
                    float tBefore = fishing.MinigameUI.CurrentSongTime;
                    yield return new WaitForSeconds(0.35f);
                    Assert("Live DSP song clock advanced smoothly during real PlayMode frames",
                        fishing.MinigameUI.CurrentSongTime > tBefore + 0.15f,
                        $"before={tBefore:0.00}, after={fishing.MinigameUI.CurrentSongTime:0.00}");
                    Assert("Fishing beatmap music AudioSource is actively playing in PlayMode",
                        fishing.MinigameUI.IsMusicPlaying && fishing.MinigameUI.ActiveMusicClip != null,
                        $"isPlaying={fishing.MinigameUI.IsMusicPlaying}, clip={fishing.MinigameUI.ActiveMusicClip?.name}");

                    // Switch to deterministic fast-forward and simulate pressing D F J K on-beat to catch fish!
                    fishing.MinigameUI.SetManualStepMode(true);
                    bool[] pressed = new bool[4];
                    bool[] held = new bool[4];
                    for (int i = 0; i < 3000 && fishing.State == FishingState.Minigame; i++)
                    {
                        fishing.MinigameUI.GetLanesToHitNow(0.015f, pressed, held);
                        fishing.MinigameUI.StepSimulation(0.01f, pressed, held);
                    }
                }

                Assert("Fish caught callback fired with valid FishEntry", caughtEntry != null && caughtEntry.item != null && caughtSize > 0);
                Assert("Caught fish added to Player Inventory", caughtEntry != null && FindItemSlot(player.Inventory, caughtEntry.item) >= 0);
                Assert("SkillManager fishCaught incremented", SkillManager.EnsureInstance().Statistics.fishCaught == fishCaughtBefore + 1);
                Assert("SkillManager Fishing EXP increased", SkillManager.EnsureInstance().GetSnapshot(SkillType.Fishing).totalExp > fishExpBefore);

                // Wait for ReelingResult cooldown to return to Idle
                yield return new WaitForSeconds(0.8f);
                Assert("Returned cleanly to Idle after catch", fishing.State == FishingState.Idle && !PlayerFishingController.IsFishingActive);

                // 3. Test selling the caught fish at General Merchant shop!
                var generalShop = Resources.Load<ShopCatalogData>("NPCShop/GeneralMerchantCatalog");
                if (caughtEntry != null && caughtEntry.item != null && generalShop != null)
                {
                    int slotIdx = FindItemSlot(player.Inventory, caughtEntry.item);
                    int moneyBefore = player.Currency.Money;
                    var sellRes = ShopTransactionService.ExecuteSellSlot(player.Inventory, player.Currency, generalShop, slotIdx, 1, hourOverride: 12);
                    Assert("Selling caught fish at General Merchant succeeded", sellRes.Valid && player.Currency.Money > moneyBefore, sellRes.Message);
                }

                if (fail == 0)
                    Debug.Log($"[FishingPlayModeTest] ALL {pass} PLAYMODE E2E CHECKS PASSED (0 failures)!");
                else
                    Debug.LogError($"[FishingPlayModeTest] FAILED: {fail} failures, {pass} passed.");
            }
            finally
            {
                DungeonSaveStore.PathOverride = prevOverride;
                if (File.Exists(tempSave)) File.Delete(tempSave);
                if (File.Exists(tempSave + ".bak")) File.Delete(tempSave + ".bak");
                Destroy(gameObject);
            }
        }

        private static int FindItemSlot(Inventory inv, ItemData item)
        {
            if (inv == null || item == null) return -1;
            var items = inv.GetItems();
            for (int i = 0; i < items.Count; i++)
                if (items[i] != null && items[i].item == item && items[i].quantity > 0)
                    return i;
            return -1;
        }
    }
}
