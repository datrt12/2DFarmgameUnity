using System;
using System.Collections;
using System.IO;
using FarmDungeon;
using FarmGame.MenuSystem;
using FarmGame.Skills;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FarmGame.EditorTools
{
    /// <summary>
    /// Comprehensive automated verification suite for the Unified Stardew Menu,
    /// Skill Progression, 50% Bonus Cap, Specialization Rules, and Save/Load Round-Trip.
    /// </summary>
    [InitializeOnLoad]
    public static class StardewGameMenuVerifier
    {
        private const string CaptureFlag = "FarmGame_CaptureStardewMenuShots";
        private const string ShotsDir = @"C:\Users\ADMIN\.gemini\antigravity\brain\3b97e38f-c546-425b-97b2-b929f0fdeb72\scratch";

        static StardewGameMenuVerifier()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("Tools/Farm Game/Capture Stardew Menu Screenshots")]
        public static void StartPlayModeCapture()
        {
            if (EditorApplication.isPlaying) return;
            Directory.CreateDirectory(ShotsDir);
            EditorSceneManager.OpenScene("Assets/Vung1.unity", OpenSceneMode.Single);
            SessionState.SetBool(CaptureFlag, true);
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            if (!SessionState.GetBool(CaptureFlag, false)) return;
            SessionState.SetBool(CaptureFlag, false);

            var go = new GameObject("__StardewMenuShotHost");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<ShotRunner>();
        }

        private sealed class ShotRunner : MonoBehaviour
        {
            private IEnumerator Start()
            {
                string prevOverride = DungeonSaveStore.PathOverride;
                string tempSave = Path.Combine(Path.GetTempPath(), "stardew-menu-verify-" + Guid.NewGuid().ToString("N") + ".json");
                DungeonSaveStore.PathOverride = tempSave;

                for (int i = 0; i < 20; i++) yield return null;

                var gm = GameMenuController.EnsureInstance();
                var sm = SkillManager.EnsureInstance();

                // 1. Inventory Tab
                gm.Open(GameMenuTab.Inventory);
                for (int i = 0; i < 25; i++) yield return null;
                yield return Capture("shot_1_inventory.png");

                // 2. Skills Tab with realistic levels
                var preview = new SkillSystemSaveData { statistics = new PlayerStatisticsSaveData { totalFarmEarnings = 18450, cropsHarvested = 64, rocksMined = 35, oresMined = 12, monstersDefeated = 19 } };
                preview.entries.Add(new SkillProgressSaveEntry { skillType = 0, level = 4, currentExp = 210, totalExp = 810 });
                preview.entries.Add(new SkillProgressSaveEntry { skillType = 1, level = 2, currentExp = 75, totalExp = 215 });
                preview.entries.Add(new SkillProgressSaveEntry { skillType = 2, level = 0, currentExp = 0, totalExp = 0 });
                preview.entries.Add(new SkillProgressSaveEntry { skillType = 3, level = 3, currentExp = 120, totalExp = 440 });
                sm.ImportSaveData(preview);
                gm.SelectTab(GameMenuTab.Skills, false);
                for (int i = 0; i < 15; i++) yield return null;
                yield return Capture("shot_2_skills.png");

                // 3. Settings Tab
                gm.SelectTab(GameMenuTab.Settings, false);
                for (int i = 0; i < 15; i++) yield return null;
                yield return Capture("shot_3_settings.png");

                // 4. Level 5 Specialization Modal
                var preview5 = new SkillSystemSaveData { statistics = preview.statistics };
                preview5.entries.Add(new SkillProgressSaveEntry { skillType = 0, level = 5, currentExp = 0, totalExp = 1020, pendingLevel5Choice = true });
                sm.ImportSaveData(preview5);
                SkillNotificationOverlay.Instance.OpenSpecializationModal(SkillType.Farming, 5);
                for (int i = 0; i < 25; i++) yield return null;
                yield return Capture("shot_4_specialization.png");

                // Clean up & exit Play Mode
                SkillNotificationOverlay.Instance.ForceCloseQuietly();
                gm.Close(true);
                DungeonSaveStore.PathOverride = prevOverride;
                if (File.Exists(tempSave)) File.Delete(tempSave);
                if (File.Exists(tempSave + ".bak")) File.Delete(tempSave + ".bak");

                Debug.Log("[StardewGameMenuVerifier] PlayMode UI screenshots captured cleanly!");
                EditorApplication.isPlaying = false;
                Destroy(gameObject);
            }

            private static IEnumerator Capture(string name)
            {
                string fullPath = Path.Combine(ShotsDir, name);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(fullPath);
                for (int i = 0; i < 10; i++) yield return null;
            }
        }
        [MenuItem("Tools/Farm Game/Verify Stardew Menu & Skill System")]
        public static void RunVerification()
        {
            int passed = 0;
            int failed = 0;

            void Assert(bool condition, string label)
            {
                if (condition)
                {
                    passed++;
                    Debug.Log($"[VERIFY PASS] {label}");
                }
                else
                {
                    failed++;
                    Debug.LogError($"[VERIFY FAIL] {label}");
                }
            }

            // 1. Asset & Sprite Catalog Verification
            var sprites = Resources.Load<StardewMenuSprites>("MenuSystem/StardewMenuSprites");
            Assert(sprites != null, "StardewMenuSprites asset loads from Resources/MenuSystem/StardewMenuSprites");
            if (sprites != null)
            {
                Assert(sprites.menuWindow9Slice != null && sprites.menuWindow9Slice.texture.filterMode == FilterMode.Point,
                    "menuWindow9Slice present & Point filtered (pixel perfect)");
                Assert(sprites.menuDividerH != null && sprites.itemSlotNormal != null && sprites.itemSlotSelected != null,
                    "Divider, ItemSlot, and SelectedSlot sprites loaded from MenuTiles..png");
                Assert(sprites.tabInventory != null && sprites.tabSkillsBlank != null && sprites.tabSettings != null && sprites.tabExit != null,
                    "All top navigation tab sprites loaded from Cursors..png");
                Assert(sprites.skillFarming != null && sprites.skillMining != null && sprites.skillFishing != null && sprites.skillCombat != null,
                    "All 4 skill icons loaded from Cursors..png");
                Assert(sprites.pipSmallEmpty != null && sprites.pipSmallFilled != null && sprites.pipBigEmpty != null && sprites.pipBigFilled != null,
                    "All 4 Stardew skill level pip sprites loaded");
                Assert(sprites.portraitBackground != null && sprites.levelUpBanner != null && sprites.trashCan != null && sprites.tooltipBox9Slice != null,
                    "Portrait daybg, LevelUp banner, TrashCan, and HoverBox tooltip loaded");
            }

            // 2. SkillSystemConfig Verification
            var cfg = Resources.Load<SkillSystemConfig>("Skills/SkillSystemConfig");
            Assert(cfg != null, "SkillSystemConfig loads from Resources/Skills/SkillSystemConfig");
            if (cfg != null)
            {
                Assert(cfg.skills.Count == 4, "SkillSystemConfig defines all 4 skills (Farming, Mining, Fishing, Combat)");
                Assert(cfg.GetSkillDefinition(SkillType.Fishing) != null && !cfg.GetSkillDefinition(SkillType.Fishing).isImplemented,
                    "Fishing skill architecture present & marked as ready/unimplemented");
                Assert(cfg.TryGetActionExp(SkillActionSource.FarmHarvest, out var fs, out int fExp) && fs == SkillType.Farming && fExp > 0,
                    "Configurable Farming Harvest EXP > 0");
                Assert(cfg.TryGetActionExp(SkillActionSource.MineOre, out var ms, out int mExp) && ms == SkillType.Mining && mExp > 0,
                    "Configurable Mining Ore EXP > 0");
                Assert(cfg.TryGetActionExp(SkillActionSource.CombatKillElite, out var cs, out int cExp) && cs == SkillType.Combat && cExp > 0,
                    "Configurable Combat Elite EXP > 0");
            }

            // 3. SkillManager Progression, Specialization, 50% Cap & Save/Load Verification
            var tempGo = new GameObject("TempSkillVerifier");
            try
            {
                var mgr = tempGo.AddComponent<SkillManager>();
                mgr.ResetAllToZero(notify: false);

                // Level Farming to 5
                int totalTo5 = 0;
                for (int i = 0; i < 5; i++) totalTo5 += mgr.Config.GetExpRequiredForNextLevel(i);
                mgr.AddExp(SkillType.Farming, totalTo5);
                var f5 = mgr.GetSnapshot(SkillType.Farming);
                Assert(f5.level == 5, $"Farming reaches Level 5 cleanly (actual={f5.level})");
                Assert(f5.pendingLevel5Choice && f5.level5Spec == SpecializationId.None,
                    "Level 5 Specialization unlocked & NOT auto-selected");

                // Reject wrong skill specialization
                bool wrongSpec = mgr.ChooseSpecialization(SkillType.Farming, 5, SpecializationId.Warrior);
                Assert(!wrongSpec, "Cross-skill Specialization choice rejected");

                // Choose Green Thumb (+10% growth speed)
                bool chosen5 = mgr.ChooseSpecialization(SkillType.Farming, 5, SpecializationId.GreenThumb);
                Assert(chosen5 && Mathf.Approximately(mgr.GetCropGrowthSpeedMultiplier(), 1.10f),
                    $"Green Thumb chosen -> Crop Growth Speed = {mgr.GetCropGrowthSpeedMultiplier():0.00}x (expected 1.10x)");

                // Cannot re-select once chosen
                bool reselect5 = mgr.ChooseSpecialization(SkillType.Farming, 5, SpecializationId.BountifulHarvest);
                Assert(!reselect5, "Level 5 Specialization locked after selection (no free reset)");

                // Advance Farming to Level 10 and choose Master Cultivator (+15% growth speed -> 1.25x total)
                int total5To10 = 0;
                for (int i = 5; i < 10; i++) total5To10 += mgr.Config.GetExpRequiredForNextLevel(i);
                mgr.AddExp(SkillType.Farming, total5To10);
                Assert(mgr.GetLevel(SkillType.Farming) == 10, "Farming reaches max Level 10");
                Assert(mgr.ChooseSpecialization(SkillType.Farming, 10, SpecializationId.MasterCultivator),
                    "Master Cultivator chosen at Level 10");
                Assert(Mathf.Approximately(mgr.GetCropGrowthSpeedMultiplier(), 1.25f),
                    $"Green Thumb + Master Cultivator = {mgr.GetCropGrowthSpeedMultiplier():0.00}x (expected 1.25x)");

                // Test strict 50% cap on Mining with BOTH Prospector (+10%) and Geologist (+15%) at Level 10!
                int totalTo10 = totalTo5 + total5To10;
                mgr.AddExp(SkillType.Mining, totalTo10);
                mgr.ChooseSpecialization(SkillType.Mining, 5, SpecializationId.Prospector);
                mgr.ChooseSpecialization(SkillType.Mining, 10, SpecializationId.Geologist);
                float miningChance = mgr.GetBonusDropChance(SkillType.Mining);
                Assert(miningChance <= 0.50001f && Mathf.Approximately(miningChance, 0.50f),
                    $"Mining Lv10 + Prospector + Geologist strictly capped at 50% (actual={miningChance:P1})");

                // Test Combat Warrior + Berserker -> 1.25x damage
                mgr.AddExp(SkillType.Combat, totalTo10);
                mgr.ChooseSpecialization(SkillType.Combat, 5, SpecializationId.Warrior);
                mgr.ChooseSpecialization(SkillType.Combat, 10, SpecializationId.Berserker);
                Assert(Mathf.Approximately(mgr.GetCombatDamageMultiplier(), 1.25f),
                    $"Combat Warrior + Berserker = {mgr.GetCombatDamageMultiplier():0.00}x (expected 1.25x)");

                // Deterministic roll check: roll=0.49 triggers bonus, roll=0.50 NEVER triggers (strictly <= 50%)
                int extraPass = mgr.RollBonusYield(SkillType.Mining, 1, out int multPass, deterministicRoll: 0.49f);
                int extraFail = mgr.RollBonusYield(SkillType.Mining, 1, out int multFail, deterministicRoll: 0.50f);
                Assert(extraPass > 0 && multPass >= 2 && extraFail == 0 && multFail == 1,
                    $"Bonus roll boundary verified (0.49 -> +{extraPass} x{multPass}, 0.50 -> +{extraFail} x{multFail})");

                // Save / Load Round-Trip inside DungeonSaveData + Validate()
                mgr.RecordFarmEarnings(12345);
                mgr.RecordCropHarvested(42);
                var saveData = new DungeonSaveData
                {
                    version = 1,
                    hasSkills = true,
                    skills = mgr.ExportSaveData()
                };
                string json = JsonUtility.ToJson(saveData);
                var restoredSave = JsonUtility.FromJson<DungeonSaveData>(json);
                DungeonSaveStore.Validate(restoredSave);

                mgr.ResetAllToZero(notify: false);
                Assert(mgr.GetLevel(SkillType.Farming) == 0 && mgr.Statistics.totalFarmEarnings == 0,
                    "ResetAllToZero clears runtime state cleanly");

                mgr.ImportSaveData(restoredSave.skills);
                var rf = mgr.GetSnapshot(SkillType.Farming);
                var rm = mgr.GetSnapshot(SkillType.Mining);
                var rc = mgr.GetSnapshot(SkillType.Combat);
                Assert(rf.level == 10 && rf.level5Spec == SpecializationId.GreenThumb && rf.level10Spec == SpecializationId.MasterCultivator,
                    "Save/Load restores Farming Lv10 & both Specializations accurately");
                Assert(rm.level == 10 && rm.level5Spec == SpecializationId.Prospector && rm.level10Spec == SpecializationId.Geologist,
                    "Save/Load restores Mining Lv10 & both Specializations accurately");
                Assert(rc.level == 10 && rc.level5Spec == SpecializationId.Warrior && rc.level10Spec == SpecializationId.Berserker,
                    "Save/Load restores Combat Lv10 & both Specializations accurately");
                Assert(mgr.Statistics.totalFarmEarnings == 12345 && mgr.Statistics.cropsHarvested == 42,
                    $"Save/Load restores Farm Earnings ({mgr.Statistics.totalFarmEarnings}) & Crops Harvested ({mgr.Statistics.cropsHarvested})");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempGo);
            }

            Debug.Log($"[StardewGameMenuVerifier] Verification complete: {passed} PASSED, {failed} FAILED.");
            if (failed > 0)
                throw new Exception($"StardewGameMenuVerifier failed {failed} checks!");
        }
    }
}
