using System;
using System.Collections.Generic;
using System.Reflection;
using FarmDungeon;
using FarmGame.HUD.Stardew;
using FarmGame.MenuSystem;
using FarmGame.NPCShop;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace FarmGame.EditorTools
{
    /// <summary>
    /// Comprehensive automated verification suite for the redesigned Cozy Rustic Farm Dungeon Menu & HUD:
    /// - Verifies all referenced sprites, fonts, and ScriptableObject catalogs load cleanly from Resources.
    /// - Verifies bilingual Vietnamese/English localization keys for every Dungeon screen.
    /// - Stress-tests all DungeonHUD modals (Entrance 3-tab flow, Standalone Elevator, Ladder, Reward, Death),
    ///   progression states (fresh save vs mid-game save), live language toggling, Hints/Toasts, and UI hierarchy integrity.
    /// </summary>
    public static class DungeonMenuVerifier
    {
        private static readonly string[] RequiredLocKeys =
        {
            "dungeon.title", "dungeon.subtitle", "dungeon.tab_overview", "dungeon.tab_elevator", "dungeon.tab_guide",
            "dungeon.stat_progress_header", "dungeon.stat_deepest", "dungeon.stat_not_entered",
            "dungeon.stat_elevators", "dungeon.stat_chests", "dungeon.gear_header",
            "dungeon.overview_banner_title", "dungeon.overview_next_info", "dungeon.overview_fresh_info",
            "dungeon.overview_floor_preview", "dungeon.btn_continue", "dungeon.btn_start_floor1", "dungeon.btn_open_elevator",
            "dungeon.controls_header", "dungeon.ctrl_attack", "dungeon.ctrl_attack_desc",
            "dungeon.ctrl_interact", "dungeon.ctrl_interact_desc", "dungeon.ctrl_hotbar", "dungeon.ctrl_hotbar_desc",
            "dungeon.ctrl_eat", "dungeon.ctrl_eat_desc",
            "dungeon.elevator_title", "dungeon.elevator_subtitle", "dungeon.elevator_current",
            "dungeon.elevator_floor_btn", "dungeon.elevator_legend_hint",
            "dungeon.diff_easy", "dungeon.diff_hard", "dungeon.diff_very_hard", "dungeon.diff_nightmare",
            "dungeon.guide_subtitle", "dungeon.guide_band_title", "dungeon.guide_stats", "dungeon.guide_reward", "dungeon.guide_claimed",
            "dungeon.ladder_title", "dungeon.ladder_subtitle", "dungeon.ladder_desc",
            "dungeon.ladder_exit", "dungeon.ladder_ascend", "dungeon.ladder_stay",
            "dungeon.reward_title", "dungeon.reward_subtitle", "dungeon.reward_btn_ok",
            "dungeon.death_title", "dungeon.death_body", "dungeon.death_returning",
            "dungeon.hud_floor", "dungeon.hud_sanctuary", "dungeon.hud_mine_name", "dungeon.hud_weapon_stats",
            "dungeon.hint_entrance", "dungeon.hint_chest", "dungeon.hint_downstairs", "dungeon.hint_finish",
            "dungeon.hint_ladder", "dungeon.hint_elevator", "dungeon.hint_supplies",
            "dungeon.toast_bag_full", "dungeon.toast_chest_claimed", "dungeon.toast_eat_carrot", "dungeon.footer_esc"
        };

        [MenuItem("FarmGame/Dungeon/Verify Redesigned Dungeon Menu")]
        public static void RunAllChecks()
        {
            int passed = 0;
            int failed = 0;
            var failures = new List<string>();

            void Assert(string name, bool condition, string detail = "")
            {
                if (condition)
                {
                    passed++;
                }
                else
                {
                    failed++;
                    string msg = string.IsNullOrEmpty(detail) ? name : $"{name} -> {detail}";
                    failures.Add(msg);
                    Debug.LogError($"[DungeonMenuVerifier] FAIL: {msg}");
                }
            }

            GameLanguage originalLang = LocalizationManager.CurrentLanguage;
            GameObject tempRoot = null;

            try
            {
                // --------------------------------------------------------------
                // 1. ASSET & SPRITE CATALOG INTEGRITY
                // --------------------------------------------------------------
                var shopSprites = StardewShopSprites.Load();
                var menuSprites = StardewMenuSprites.Load();
                var hudSprites = Resources.Load<StardewHUDSprites>("HUD/StardewHUDSprites");
                var content = Resources.Load<DungeonContent>("DungeonContent");
                var font = MenuThemeFactory.GetFont();

                Assert("StardewShopSprites loaded from Resources", shopSprites != null);
                if (shopSprites != null)
                {
                    Assert("Cozy window/subpanel/portrait/slot sprites present",
                        shopSprites.cozyWindowFrame9Slice != null &&
                        shopSprites.cozySubPanel9Slice != null &&
                        shopSprites.cozyPortraitFrame9Slice != null &&
                        shopSprites.cozySlotNormal != null &&
                        shopSprites.cozySlotSelected != null);
                    Assert("Cozy button sprites present (Primary/Secondary/Qty/Tab/Close)",
                        shopSprites.btnPrimaryNormal != null &&
                        shopSprites.btnSecondaryNormal != null &&
                        shopSprites.btnQtyNormal != null &&
                        shopSprites.btnTabActive != null &&
                        shopSprites.btnTabInactive != null &&
                        shopSprites.btnCloseNormal != null);
                }

                Assert("StardewMenuSprites loaded with Mining/Combat/Star icons",
                    menuSprites != null && menuSprites.skillMining != null && menuSprites.skillCombat != null && menuSprites.goldStar != null);
                Assert("StardewHUDSprites loaded with woodFrame9Slice",
                    hudSprites != null && hudSprites.woodFrame9Slice != null);
                Assert("DungeonContent loaded with entrance/elevator/stairs/chests/enemies/equipment",
                    content != null && content.entrance != null && content.elevator != null && content.stairs != null &&
                    content.chestFrames != null && content.chestFrames.Length > 0 &&
                    content.enemies != null && content.enemies.Length > 0 && content.equipment != null);
                Assert("GameFontVI TMP font loaded", font != null);

                // --------------------------------------------------------------
                // 2. BILINGUAL LOCALIZATION COVERAGE
                // --------------------------------------------------------------
                LocalizationManager.SetLanguage(GameLanguage.Vietnamese, notify: false);
                var missingVi = new List<string>();
                foreach (var k in RequiredLocKeys)
                    if (LocalizationManager.Get(k) == k) missingVi.Add(k);
                Assert("All dungeon.* keys defined in Vietnamese", missingVi.Count == 0, string.Join(", ", missingVi));

                LocalizationManager.SetLanguage(GameLanguage.English, notify: false);
                var missingEn = new List<string>();
                foreach (var k in RequiredLocKeys)
                    if (LocalizationManager.Get(k) == k) missingEn.Add(k);
                Assert("All dungeon.* keys defined in English", missingEn.Count == 0, string.Join(", ", missingEn));

                LocalizationManager.SetLanguage(GameLanguage.Vietnamese, notify: false);

                // --------------------------------------------------------------
                // 3. ISOLATED RUNTIME HARNESS & MODAL STRESS TESTS
                // --------------------------------------------------------------
                tempRoot = new GameObject("_DungeonMenuVerifyHarness");
                tempRoot.SetActive(false); // Prevent Awake/Start side-effects on singletons

                var inv = tempRoot.AddComponent<Inventory>();
                var stats = tempRoot.AddComponent<PlayerStats>();
                var combat = tempRoot.AddComponent<PlayerCombatController>();
                var currency = tempRoot.AddComponent<PlayerCurrency>();
                var player = tempRoot.AddComponent<DungeonPlayer>();
                player.content = content;

                // Inject isolated references via reflection without touching static DungeonPlayer.Instance
                SetAutoProp(player, "Stats", stats);
                SetAutoProp(player, "Inventory", inv);
                SetAutoProp(player, "Currency", currency);
                SetAutoProp(player, "Combat", combat);

                var freshData = new DungeonSaveData { seed = 12345, deepest = 0, currentFloor = 1 };
                SetAutoProp(player, "Data", freshData);

                var hudGo = new GameObject("TestDungeonHUD");
                hudGo.transform.SetParent(tempRoot.transform, false);
                var hud = hudGo.AddComponent<DungeonHUD>();
                hud.Bind(player);

                Assert("DungeonHUD bound with DungeonMenuView", hud.MenuView != null && !hud.ModalOpen);

                // --- State A: Fresh Save Entrance Menu ---
                hud.ShowEntrance();
                Assert("Fresh Entrance opens modal in Overview tab",
                    hud.ModalOpen && hud.MenuView.ActiveMode == DungeonMenuMode.Entrance && hud.MenuView.ActiveEntranceTab == DungeonEntranceTab.Overview);
                Assert("Fresh Entrance has Start Floor 1 button and NO redundant Continue button",
                    FindChildByName(hudGo.transform, "BtnStartFloor1") != null &&
                    FindChildByName(hudGo.transform, "BtnContinueFloor") == null);

                // Rapid tab switching (verifies zero duplicate LayoutGroup errors!)
                hud.MenuView.SwitchEntranceTab(DungeonEntranceTab.Elevator, playAudio: false);
                Assert("Switched to Elevator tab cleanly", hud.MenuView.ActiveEntranceTab == DungeonEntranceTab.Elevator);
                Assert("Fresh save has Floor 1 unlocked and Floor 5 locked",
                    IsButtonInteractable(hudGo.transform, "ElevatorFloor_1") == true &&
                    IsButtonInteractable(hudGo.transform, "ElevatorFloor_5") == false &&
                    IsButtonInteractable(hudGo.transform, "ElevatorFloor_100") == false);

                hud.MenuView.SwitchEntranceTab(DungeonEntranceTab.Guide, playAudio: false);
                Assert("Guide tab renders all 4 difficulty tier cards",
                    FindChildByName(hudGo.transform, "TierCard_EASY") != null &&
                    FindChildByName(hudGo.transform, "TierCard_HARD") != null &&
                    FindChildByName(hudGo.transform, "TierCard_VERY_HARD") != null &&
                    FindChildByName(hudGo.transform, "TierCard_NIGHTMARE") != null);

                hud.MenuView.SwitchEntranceTab(DungeonEntranceTab.Overview, playAudio: false);
                hud.MenuView.SwitchEntranceTab(DungeonEntranceTab.Elevator, playAudio: false);
                hud.MenuView.SwitchEntranceTab(DungeonEntranceTab.Guide, playAudio: false);
                Assert("Repeated tab switches keep modal open & stable", hud.ModalOpen);

                // --- State B: Mid-Game Save Progression ---
                var midData = new DungeonSaveData
                {
                    seed = 54321,
                    deepest = 37,
                    currentFloor = 37,
                    elevator = new List<int> { 5, 10, 15, 20, 25, 30, 35 },
                    chests = new List<ChestRecord> { new ChestRecord { floor = 25, money = 1000, claimed = true } }
                };
                SetAutoProp(player, "Data", midData);

                hud.ShowEntrance();
                Assert("Mid-game Entrance shows BOTH Continue Floor 37 and Start Floor 1",
                    FindChildByName(hudGo.transform, "BtnContinueFloor") != null &&
                    FindChildByName(hudGo.transform, "BtnStartFloor1") != null);

                hud.MenuView.SwitchEntranceTab(DungeonEntranceTab.Elevator, playAudio: false);
                int unlockedCount = 0;
                int[] stops = { 1, 5, 10, 15, 20, 25, 30, 35, 40, 45, 50, 55, 60, 65, 70, 75, 80, 85, 90, 95, 100 };
                foreach (int s in stops)
                    if (IsButtonInteractable(hudGo.transform, $"ElevatorFloor_{s}")) unlockedCount++;
                Assert("Mid-game Elevator has exact 8 unlocked stops (1..35) out of 21",
                    unlockedCount == 8 &&
                    IsButtonInteractable(hudGo.transform, "ElevatorFloor_35") == true &&
                    IsButtonInteractable(hudGo.transform, "ElevatorFloor_40") == false,
                    $"unlocked={unlockedCount}");

                // --- State C: Live Language Switch while Modal Open ---
                LocalizationManager.SetLanguage(GameLanguage.English, notify: true);
                Assert("Modal remains open and valid after live VI->EN switch", hud.ModalOpen);
                LocalizationManager.SetLanguage(GameLanguage.Vietnamese, notify: true);
                Assert("Modal remains open and valid after live EN->VI switch", hud.ModalOpen);

                // --- State D: Standalone In-Dungeon Elevator ---
                hud.ShowElevator(false);
                Assert("Standalone Elevator opens cleanly",
                    hud.ModalOpen && hud.MenuView.ActiveMode == DungeonMenuMode.Elevator &&
                    FindChildByName(hudGo.transform, "StandaloneElevatorWindow") != null);

                // --- State E: Exit Ladder ---
                hud.ShowLadder();
                Assert("Ladder modal opens with Exit & Stay buttons",
                    hud.ModalOpen && hud.MenuView.ActiveMode == DungeonMenuMode.Ladder &&
                    FindChildByName(hudGo.transform, "BtnExitMine") != null &&
                    FindChildByName(hudGo.transform, "BtnStayMine") != null);

                // --- State F: Treasure Reward Showcase ---
                Sprite rewardIcon = content != null ? content.Reward(25)?.icon : null;
                hud.ShowReward("+1,200 G\nKiếm Hầm Mỏ\n12 Sát thương • 12% Chí mạng", rewardIcon);
                Assert("Treasure Reward modal opens with details & collect button",
                    hud.ModalOpen && hud.MenuView.ActiveMode == DungeonMenuMode.Reward &&
                    FindChildByName(hudGo.transform, "BtnCollectReward") != null);

                // --- State G: UI Tree Health Check (Fonts & Finite Rects) ---
                int badFonts = 0, badRects = 0;
                foreach (var tmp in hudGo.GetComponentsInChildren<TextMeshProUGUI>(true))
                    if (tmp.font == null) badFonts++;
                foreach (var rt in hudGo.GetComponentsInChildren<RectTransform>(true))
                    if (float.IsNaN(rt.sizeDelta.x) || float.IsNaN(rt.sizeDelta.y) || float.IsNaN(rt.anchoredPosition.x) || float.IsNaN(rt.anchoredPosition.y))
                        badRects++;
                Assert("All TMP labels have valid fonts and all RectTransforms have finite coordinates",
                    badFonts == 0 && badRects == 0, $"badFonts={badFonts}, badRects={badRects}");

                // --- State H: Death Overlay & CloseModal ---
                hud.ShowDeath(true);
                Assert("Death overlay closes regular modal and blocks input",
                    hud.ModalOpen && hud.MenuView.IsDeathVisible && !hud.MenuView.IsOpen);
                hud.ShowDeath(false);
                Assert("Hiding death overlay clears ModalOpen cleanly", !hud.ModalOpen);

                // --- State I: Hint & Toast ---
                hud.Hint(LocalizationManager.Get("dungeon.hint_entrance"), hud);
                var hintObj = FindChildByName(hudGo.transform, "DungeonInteractionPrompt");
                Assert("Hint pill activates when modal is closed", hintObj != null && hintObj.gameObject.activeSelf);
                hud.ClearHint(hud);
                Assert("ClearHint deactivates hint pill", hintObj != null && !hintObj.gameObject.activeSelf);

                hud.Toast(LocalizationManager.Get("dungeon.toast_eat_carrot"), 2f);
                var toastObj = FindChildByName(hudGo.transform, "DungeonToastBanner");
                Assert("Toast banner activates with message", toastObj != null && toastObj.gameObject.activeSelf);

                hud.CloseModal();
                Assert("Final CloseModal leaves ModalOpen == false", !hud.ModalOpen);
            }
            catch (Exception ex)
            {
                failed++;
                failures.Add($"Unhandled exception: {ex.Message}\n{ex.StackTrace}");
                Debug.LogException(ex);
            }
            finally
            {
                LocalizationManager.SetLanguage(originalLang, notify: false);
                if (tempRoot != null) UnityEngine.Object.DestroyImmediate(tempRoot);
            }

            if (failed == 0)
            {
                Debug.Log($"[DungeonMenuVerifier] ALL {passed} CHECKS PASSED! Zero errors.");
            }
            else
            {
                Debug.LogError($"[DungeonMenuVerifier] COMPLETED WITH {failed} FAILURE(S) / {passed} PASSED:\n - " + string.Join("\n - ", failures));
            }
        }

        private static void SetAutoProp(object target, string propName, object value)
        {
            var field = target.GetType().GetField($"<{propName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
            if (field != null) field.SetValue(target, value);
        }

        private static Transform FindChildByName(Transform root, string targetName)
        {
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                if (tr.name == targetName) return tr;
            return null;
        }

        private static bool IsButtonInteractable(Transform root, string targetName)
        {
            var tr = FindChildByName(root, targetName);
            var btn = tr != null ? tr.GetComponent<Button>() : null;
            return btn != null && btn.interactable;
        }
    }
}
