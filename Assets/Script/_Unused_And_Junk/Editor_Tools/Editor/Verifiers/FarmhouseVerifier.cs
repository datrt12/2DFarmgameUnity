using System;
using System.Collections.Generic;
using System.Linq;
using FarmDungeon;
using FarmGame.Farmhouse;
using FarmGame.MenuSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmGame.EditorTools
{
    /// <summary>
    /// Comprehensive automated verification suite for the Player Farmhouse, 4-Room Interior,
    /// Bed Sleep System, Unified Day Advancement, Storage Chests, Save/Load, and Dungeon Death Recovery.
    /// </summary>
    public static class FarmhouseVerifier
    {
        [MenuItem("Tools/Farm Game/Verify Farmhouse & Recovery System")]
        public static void RunAllChecks()
        {
            int pass = 0;
            int fail = 0;
            var failures = new List<string>();

            void Assert(string name, bool condition, string detail = "")
            {
                if (condition)
                {
                    pass++;
                }
                else
                {
                    fail++;
                    string msg = string.IsNullOrEmpty(detail) ? name : $"{name} -> {detail}";
                    failures.Add(msg);
                    Debug.LogError($"[FarmhouseVerifier] FAIL: {msg}");
                }
            }

            // ------------------------------------------------------------------
            // 1. SCENE STRUCTURE, INTERACTABLES & ZERO MISSING SCRIPTS
            // ------------------------------------------------------------------
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != "Assets/Vung1.unity")
                scene = EditorSceneManager.OpenScene("Assets/Vung1.unity", OpenSceneMode.Single);

            int missingScripts = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                {
                    var comps = tr.GetComponents<Component>();
                    for (int i = 0; i < comps.Length; i++)
                        if (comps[i] == null) missingScripts++;
                }
            }
            Assert("Scene Vung1 has 0 missing scripts", missingScripts == 0, $"missing={missingScripts}");

            var house = UnityEngine.Object.FindFirstObjectByType<FarmhouseController>(FindObjectsInactive.Include);
            Assert("FarmhouseController exists in Vung1.unity", house != null);

            if (house != null)
            {
                house.CacheChildren();
                Assert("ExteriorPorchSpawn assigned", house.exteriorPorchSpawn != null);
                Assert("InteriorEntrySpawn assigned", house.interiorEntrySpawn != null);
                Assert("BedroomWakeSpawn assigned", house.bedroomWakeSpawn != null);
                Assert("InteriorCameraBounds PolygonCollider2D assigned", house.interiorCameraBounds != null);

                var doors = house.GetComponentsInChildren<FarmhouseDoorInteractable>(true);
                Assert("Front Exterior Door exists", doors.Any(d => !d.isExitDoor && d.requiresOutside));
                Assert("Interior Exit Door exists", doors.Any(d => d.isExitDoor && d.requiresInside));

                var beds = house.GetComponentsInChildren<BedInteractable>(true);
                Assert("Bedroom BedInteractable exists", beds.Length == 1 && beds[0].requiresInside);

                var kitchens = house.GetComponentsInChildren<KitchenInteractable>(true);
                Assert("KitchenInteractable exists", kitchens.Length == 1 && kitchens[0].requiresInside);

                var chests = house.GetComponentsInChildren<ChestInteractable>(true);
                Assert("At least 2 persistent ChestInteractables exist", chests.Length >= 2, $"count={chests.Length}");
                Assert("All ChestInteractables have unique non-empty IDs",
                    chests.All(c => !string.IsNullOrWhiteSpace(c.chestId)) &&
                    chests.Select(c => c.chestId).Distinct().Count() == chests.Length);

                // Verify all SpriteRenderers inside PlayerFarmhouse have valid non-null Sprites (no placeholders/missing art)
                var srs = house.GetComponentsInChildren<SpriteRenderer>(true);
                int nullSprites = srs.Count(s => s.sprite == null);
                Assert("All Farmhouse SpriteRenderers have valid sprites", srs.Length > 40 && nullSprites == 0,
                    $"total={srs.Length}, null={nullSprites}");

                // Verify existing Vung1 landmarks were preserved untouched
                Assert("Existing Deep Mine Entrance preserved", GameObject.Find("Deep Mine Entrance") != null);
                Assert("Existing Town Gate preserved", GameObject.Find("Town Gate") != null);
                Assert("Existing NPC preserved", GameObject.Find("NPC") != null);

                // Verify spawn points are NOT blocked by any solid (non-trigger) collider
                Physics2D.SyncTransforms();
                Assert("ExteriorPorchSpawn unobstructed", IsPointClear(house.exteriorPorchSpawn.position, 0.28f));
                Assert("InteriorEntrySpawn unobstructed", IsPointClear(house.interiorEntrySpawn.position, 0.28f));
                Assert("BedroomWakeSpawn unobstructed", IsPointClear(house.bedroomWakeSpawn.position, 0.28f));
            }

            // ------------------------------------------------------------------
            // 2. RECOVERY MATH (SLEEP 100% & DUNGEON DEFEAT 50% + ODD MAX VALUES)
            // ------------------------------------------------------------------
            DayAdvanceController.CalculateRecoveredStats(DayAdvanceReason.Sleep, 100, 270, out int sHp, out int sEn);
            Assert("Sleep recovers 100% HP & 100% Stamina (even)", sHp == 100 && sEn == 270, $"({sHp},{sEn})");

            DayAdvanceController.CalculateRecoveredStats(DayAdvanceReason.Sleep, 101, 271, out int sOddHp, out int sOddEn);
            Assert("Sleep recovers 100% HP & 100% Stamina (odd)", sOddHp == 101 && sOddEn == 271, $"({sOddHp},{sOddEn})");

            DayAdvanceController.CalculateRecoveredStats(DayAdvanceReason.DungeonDefeat, 100, 270, out int dHp, out int dEn);
            Assert("DungeonDefeat recovers exact 50% HP & 50% Stamina (even)", dHp == 50 && dEn == 135, $"({dHp},{dEn})");

            DayAdvanceController.CalculateRecoveredStats(DayAdvanceReason.DungeonDefeat, 101, 271, out int dOddHp, out int dOddEn);
            Assert("DungeonDefeat rounds odd max consistently (HP=51, Stamina=136)", dOddHp == 51 && dOddEn == 136, $"({dOddHp},{dOddEn})");

            DayAdvanceController.CalculateRecoveredStats(DayAdvanceReason.DungeonDefeat, 1, 1, out int dMinHp, out int dMinEn);
            Assert("DungeonDefeat never leaves HP=0 on MaxHP=1", dMinHp >= 1 && dMinEn >= 0, $"({dMinHp},{dMinEn})");

            // Test PlayerStats.RecoverExactFraction directly on a temporary GameObject
            var tempStatsGo = new GameObject("_TempStatsTest");
            try
            {
                var stats = tempStatsGo.AddComponent<PlayerStats>();
                stats.Restore(0, 0, 101, 271);
                Assert("PlayerStats at HP=0 reports Dead", stats.Dead);

                stats.RecoverExactFraction(0.5f, 0.5f);
                Assert("PlayerStats.RecoverExactFraction(0.5, 0.5) restores 51/101 & 136/271 and clears Dead",
                    !stats.Dead && stats.Health == 51 && stats.Energy == 136,
                    $"HP={stats.Health}/{stats.maxHealth}, EN={stats.Energy}/{stats.maxEnergy}");

                stats.RecoverExactFraction(1f, 1f);
                Assert("PlayerStats.RecoverExactFraction(1, 1) restores 100% HP & Stamina",
                    stats.Health == 101 && stats.Energy == 271);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempStatsGo);
            }

            // ------------------------------------------------------------------
            // 3. UNIFIED TIME ADVANCEMENT (MID-DAY, END-OF-MONTH, END-OF-YEAR)
            // ------------------------------------------------------------------
            var tempTimeGo = new GameObject("_TempTimeTest");
            try
            {
                var time = tempTimeGo.AddComponent<FarmGameTime>();
                int minEvents = 0;
                int dayEvents = 0;
                double lastMinutesDelta = 0;
                int orderCheck = 0;
                bool minutesFiredBeforeDay = false;

                time.GameMinutesAdvanced += d =>
                {
                    minEvents++;
                    lastMinutesDelta = d;
                    if (orderCheck == 0) orderCheck = 1;
                };
                time.DayChanged += () =>
                {
                    dayEvents++;
                    if (orderCheck == 1) minutesFiredBeforeDay = true;
                };

                // Case A: Mid-day March 5 14:30 -> March 6 06:00
                time.ImportState(new GameTimeState
                {
                    date = new GameDate(2026, 3, 5),
                    hour = 14,
                    minute = 30,
                    realSecondsPerGameMinute = 1f
                });
                minEvents = 0; dayEvents = 0; orderCheck = 0; minutesFiredBeforeDay = false;
                time.AdvanceToNextMorning(6);
                Assert("Mid-day sleep advances to Day+1 at 06:00",
                    time.Date.year == 2026 && time.Date.month == 3 && time.Date.day == 6 &&
                    time.HourOfDay == 6 && time.Minute == 0,
                    $"{time.Date.year}-{time.Date.month}-{time.Date.day} {time.HourOfDay:00}:{time.Minute:00}");
                Assert("AdvanceToNextMorning fires GameMinutesAdvanced once (930m) BEFORE DayChanged once",
                    minEvents == 1 && dayEvents == 1 && Math.Abs(lastMinutesDelta - 930) < 0.01 && minutesFiredBeforeDay,
                    $"minEvents={minEvents}, dayEvents={dayEvents}, delta={lastMinutesDelta}, beforeDay={minutesFiredBeforeDay}");

                // Case B: End-of-Month (March 31 23:00 -> April 1 06:00)
                time.ImportState(new GameTimeState
                {
                    date = new GameDate(2026, 3, 31),
                    hour = 23,
                    minute = 0,
                    realSecondsPerGameMinute = 1f
                });
                minEvents = 0; dayEvents = 0;
                time.AdvanceToNextMorning(6);
                Assert("End-of-Month rollover (Mar 31 -> Apr 1 06:00)",
                    time.Date.year == 2026 && time.Date.month == 4 && time.Date.day == 1 &&
                    time.HourOfDay == 6 && time.Minute == 0 && dayEvents == 1,
                    $"{time.Date.year}-{time.Date.month}-{time.Date.day} {time.HourOfDay:00}:{time.Minute:00}, dayEvents={dayEvents}");

                // Case C: End-of-Year & Season Rollover (Dec 31 22:00 -> Jan 1 Year+1 06:00)
                time.ImportState(new GameTimeState
                {
                    date = new GameDate(2026, 12, 31),
                    hour = 22,
                    minute = 0,
                    realSecondsPerGameMinute = 1f
                });
                minEvents = 0; dayEvents = 0;
                time.AdvanceToNextMorning(6);
                Assert("End-of-Year rollover (Dec 31 2026 -> Jan 1 2027 06:00)",
                    time.Date.year == 2027 && time.Date.month == 1 && time.Date.day == 1 &&
                    time.HourOfDay == 6 && time.Minute == 0 && dayEvents == 1,
                    $"{time.Date.year}-{time.Date.month}-{time.Date.day} {time.HourOfDay:00}:{time.Minute:00}, dayEvents={dayEvents}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempTimeGo);
            }

            // ------------------------------------------------------------------
            // 4. NON-DUNGEON RESTRICTION
            // ------------------------------------------------------------------
            Assert("IsPlayerInDungeon() is FALSE in Vung1.unity (non-Dungeon death never triggers Dungeon Recovery)",
                !DayAdvanceController.IsPlayerInDungeon());

            // ------------------------------------------------------------------
            // 5. CHEST PERSISTENCE & SAVE/LOAD ROUND-TRIP
            // ------------------------------------------------------------------
            var tempChestGo = new GameObject("_TempChestTest");
            var tempItem = ScriptableObject.CreateInstance<ItemData>();
            try
            {
                tempItem.itemID = "test_turnip_999";
                tempItem.itemName = "Test Turnip";
                tempItem.maxStack = 99;

                var chest = tempChestGo.AddComponent<ChestInteractable>();
                chest.chestId = "test_chest_roundtrip";
                bool added = chest.AddItem(tempItem, 42);
                Assert("ChestInteractable.AddItem stores 42 items", added && chest.Items[0]?.quantity == 42);

                var exported = chest.ExportSave();
                var saveData = new DungeonSaveData
                {
                    hasFarmhouse = true,
                    farmhouse = new FarmhouseSaveData { playerInsideFarmhouse = true }
                };
                saveData.farmhouse.chests.Add(exported);

                string json = JsonUtility.ToJson(saveData);
                var reloaded = JsonUtility.FromJson<DungeonSaveData>(json);
                Assert("DungeonSaveData JSON round-trips FarmhouseSaveData + Chests",
                    reloaded != null && reloaded.hasFarmhouse && reloaded.farmhouse != null &&
                    reloaded.farmhouse.playerInsideFarmhouse &&
                    reloaded.farmhouse.chests.Count == 1 &&
                    reloaded.farmhouse.chests[0].chestId == "test_chest_roundtrip" &&
                    reloaded.farmhouse.chests[0].slots.Count == 1 &&
                    reloaded.farmhouse.chests[0].slots[0].quantity == 42);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempChestGo);
                UnityEngine.Object.DestroyImmediate(tempItem);
            }

            // ------------------------------------------------------------------
            // 6. LOCALIZATION KEYS (VIETNAMESE + ENGLISH)
            // ------------------------------------------------------------------
            string[] requiredKeys =
            {
                "house.enter_prompt", "house.exit_prompt", "house.bed_prompt",
                "house.chest_prompt", "house.kitchen_prompt", "house.kitchen_coming_soon",
                "house.chest_title", "house.chest_hint", "house.player_bag_label",
                "sleep.confirm_title", "sleep.confirm_desc", "sleep.btn_sleep",
                "sleep.transition_title", "sleep.morning_recovery",
                "death.defeated_title", "death.defeated_subtitle", "death.morning_recovery"
            };
            var prevLang = LocalizationManager.CurrentLanguage;
            bool allKeysOk = true;
            try
            {
                foreach (string key in requiredKeys)
                {
                    LocalizationManager.SetLanguage(GameLanguage.Vietnamese);
                    string vi = LocalizationManager.Get(key);
                    LocalizationManager.SetLanguage(GameLanguage.English);
                    string en = LocalizationManager.Get(key);
                    if (string.IsNullOrEmpty(vi) || vi == key || string.IsNullOrEmpty(en) || en == key)
                    {
                        allKeysOk = false;
                        Debug.LogError($"[FarmhouseVerifier] Missing localization key: {key}");
                    }
                }
            }
            finally
            {
                LocalizationManager.SetLanguage(prevLang);
            }
            Assert("All 15 Farmhouse & Recovery localization keys resolve in VI & EN", allKeysOk);

            // Summary
            if (fail == 0)
            {
                Debug.Log($"[FarmhouseVerifier] ALL {pass}/{pass} CHECKS PASSED!");
            }
            else
            {
                Debug.LogError($"[FarmhouseVerifier] COMPLETED WITH {fail} FAILURES ({pass} passed):\n- " +
                               string.Join("\n- ", failures));
            }
        }

        private static bool IsPointClear(Vector3 worldPos, float radius)
        {
            var hits = Physics2D.OverlapCircleAll(worldPos, radius);
            foreach (var h in hits)
            {
                if (h != null && !h.isTrigger)
                    return false;
            }
            return true;
        }
    }
}
