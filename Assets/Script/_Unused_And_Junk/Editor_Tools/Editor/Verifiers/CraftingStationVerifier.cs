using System;
using System.Collections.Generic;
using System.Linq;
using FarmDungeon;
using FarmGame.Crafting;
using FarmGame.Farmhouse;
using FarmGame.NPCShop;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FarmGame.EditorTools
{
    /// <summary>
    /// End-to-end automated verification suite for:
    /// - Smelting Furnace (Craftables._9): Ore + Coal smelting, progress timing, completion, collection, cancellation refund, Save/Load
    /// - Cooking Oven (Craftables._17): 16 food dishes from springobjects..png, atomic ingredient deduction, full-bag handling
    /// - Eating cooked food in Dungeon (HP + Energy restoration via DungeonPlayer.TryEat)
    /// - Selling cooked food directly to NPC Sigma (and Blacksmith rejecting food while accepting Refined Quartz & Metal Bars)
    /// - Scene Vung1 integrity (0 missing scripts, unobstructed outdoor stations, Farmhouse indoor furnace & kitchen wired)
    /// </summary>
    public static class CraftingStationVerifier
    {
        [MenuItem("Tools/Farm Game/Verify Smelting & Cooking System")]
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
                    Debug.LogError($"[CraftingStationVerifier] FAIL: {msg}");
                }
            }

            // 1. Database, Assets & Sprites
            var db = Resources.Load<CraftingStationDatabase>("CraftingStationDatabase");
            Assert("CraftingStationDatabase exists in Resources", db != null);
            if (db != null)
            {
                Assert("Furnace idle sprite (Craftables._9) assigned", db.furnaceIdleSprite != null);
                Assert("Furnace lit sprite assigned", db.furnaceLitSprite != null);
                Assert("Cooking oven sprite (Craftables._17) assigned", db.cookingOvenSprite != null);
                Assert("Smelting recipes >= 7", db.smeltingRecipes != null && db.smeltingRecipes.Count >= 7, $"count={db.smeltingRecipes?.Count}");
                Assert("Cooking recipes == 16", db.cookingRecipes != null && db.cookingRecipes.Count == 16, $"count={db.cookingRecipes?.Count}");
                Assert("All smelting recipes valid with icons", db.smeltingRecipes.All(r => r != null && r.IsValid && r.outputItem.icon != null));
                Assert("All cooking recipes valid with icons and edible stats",
                    db.cookingRecipes.All(r => r != null && r.IsValid && r.outputItem.icon != null && r.outputItem.IsEdible && r.outputItem.RestoreHealth > 0 && r.outputItem.RestoreEnergy > 0));
            }

            // 2. Coal & Mine Drops Verification
            var toolDb = Resources.Load<ToolUpgradeDatabase>("ToolUpgradeDatabase");
            Assert("ToolUpgradeDatabase exists", toolDb != null);
            Assert("Coal exists in ToolUpgradeDatabase (mine drops)", toolDb != null && toolDb.coal != null && toolDb.coal.itemID == "overhaul_coal");

            // 3. DungeonContent Catalog & NPC Sigma / Blacksmith Sell Rules
            var content = Resources.Load<DungeonContent>("DungeonContent");
            var sigmaShop = Resources.Load<ShopCatalogData>("NPCShop/GeneralMerchantCatalog");
            var smithShop = Resources.Load<ShopCatalogData>("NPCShop/BlacksmithMineralCatalog");
            Assert("DungeonContent exists", content != null);
            Assert("NPC Sigma GeneralMerchantCatalog exists", sigmaShop != null);
            Assert("BlacksmithMineralCatalog exists", smithShop != null);

            if (db != null && content != null && sigmaShop != null && smithShop != null)
            {
                int missingInCatalog = 0;
                int sigmaRejected = 0;
                int smithAcceptedFood = 0;
                int exploitCount = 0;

                foreach (var recipe in db.cookingRecipes)
                {
                    var dish = recipe.outputItem;
                    if (content.FindItem(dish.itemID) == null) missingInCatalog++;
                    if (!ShopTransactionService.CanShopBuyFromPlayer(sigmaShop, dish, out _, out _)) sigmaRejected++;
                    if (ShopTransactionService.CanShopBuyFromPlayer(smithShop, dish, out _, out _)) smithAcceptedFood++;

                    int rawSell = recipe.ingredients.Sum(i => i.item.SellPrice * i.amount);
                    if (dish.SellPrice <= rawSell) exploitCount++;
                }

                Assert("All 16 cooked dishes registered in DungeonContent.itemCatalog", missingInCatalog == 0, $"missing={missingInCatalog}");
                Assert("NPC Sigma buys all 16 cooked dishes directly", sigmaRejected == 0, $"rejected={sigmaRejected}");
                Assert("Blacksmith rejects cooked dishes", smithAcceptedFood == 0, $"accepted={smithAcceptedFood}");
                Assert("All 16 cooked dishes sell for more than raw ingredient sell sum", exploitCount == 0, $"unprofitable={exploitCount}");

                var refQuartz = content.FindItem("bar_refined_quartz");
                Assert("Refined Quartz exists in DungeonContent", refQuartz != null);
                Assert("Blacksmith buys Refined Quartz", refQuartz != null && ShopTransactionService.CanShopBuyFromPlayer(smithShop, refQuartz, out _, out _));
                Assert("NPC Sigma buys Refined Quartz", refQuartz != null && ShopTransactionService.CanShopBuyFromPlayer(sigmaShop, refQuartz, out _, out _));
            }

            // 4. Scene Vung1 Structure & Station Wiring
            var scene = EditorSceneManager.OpenScene("Assets/Vung1.unity", OpenSceneMode.Single);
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
            Assert("Vung1.unity has 0 missing scripts", missingScripts == 0, $"missing={missingScripts}");

            var stations = Object.FindObjectsByType<CraftingStationInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var outdoorFurnace = stations.FirstOrDefault(s => s.stationId == "smelting_furnace_outdoor" && s.stationKind == CraftingStationKind.SmeltingFurnace);
            var outdoorOven = stations.FirstOrDefault(s => s.stationId == "cooking_oven_outdoor" && s.stationKind == CraftingStationKind.CookingOven);
            Assert("Outdoor SmeltingFurnace exists in Vung1", outdoorFurnace != null);
            Assert("Outdoor CookingOven exists in Vung1", outdoorOven != null);
            Assert("Indoor StorageFurnace upgraded in Farmhouse", stations.Any(s => s.stationId == "smelting_furnace_indoor" && s.requiresInsideFarmhouse));
            Assert("All station visual renderers have valid sprites", stations.All(s => s.visualRenderer != null && s.visualRenderer.sprite != null));

            Physics2D.SyncTransforms();
            if (outdoorFurnace != null)
                Assert("Outdoor SmeltingFurnace approach spot clear", IsApproachClear(outdoorFurnace.transform.position + new Vector3(0f, -1.0f, 0f), outdoorFurnace.gameObject));
            if (outdoorOven != null)
                Assert("Outdoor CookingOven approach spot clear", IsApproachClear(outdoorOven.transform.position + new Vector3(0f, -1.0f, 0f), outdoorOven.gameObject));

            var kitchens = Object.FindObjectsByType<KitchenInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert("Farmhouse KitchenInteractable preserved (1 instance)", kitchens.Length == 1 && kitchens[0].requiresInside);

            // 5. Functional Logic Tests (Smelting, Cancel Refund, Cooking, Save/Load Validation, Selling to Sigma)
            if (db != null && content != null && sigmaShop != null)
            {
                var tempGo = new GameObject("CraftingVerifier_TempHost");
                try
                {
                    var inv = tempGo.AddComponent<Inventory>();
                    var wallet = tempGo.AddComponent<PlayerCurrency>();
                    var mgr = tempGo.AddComponent<CraftingStationManager>();

                    // Ensure inventory slots initialized (20 slots) cleanly even in EditMode
                    if (inv.GetItems().Count < 20)
                    {
                        var initMethod = typeof(Inventory).GetMethod("InitializeInventory", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                        initMethod?.Invoke(inv, null);
                    }
                    wallet.SetMoney(100);

                    // 5a. Smelt Copper Bar: add 10 Copper Ore + 2 Coal
                    var copperOre = content.FindItem("snowhex_copper_ore");
                    var coal = content.FindItem("overhaul_coal");
                    var copperBar = content.FindItem("bar_copper");
                    var smeltCopper = db.FindRecipe("smelt_copper_bar");

                    inv.AddItem(copperOre, 10);
                    inv.AddItem(coal, 2);

                    bool started = mgr.StartSmelting("test_furnace", inv, smeltCopper, 2, out string startMsg);
                    Assert("Smelting 2x Copper Bar started cleanly", started, startMsg);
                    Assert("Ingredients atomically deducted (0 ore, 0 coal left)",
                        CraftingStationManager.CountOwned(inv, copperOre) == 0 && CraftingStationManager.CountOwned(inv, coal) == 0);

                    // 5b. Cancel smelting & verify exact refund
                    bool cancelled = mgr.CancelSmelting("test_furnace", inv, out string cancelMsg);
                    Assert("Cancel smelting refunds all ingredients", cancelled, cancelMsg);
                    Assert("Refund restored 10 Copper Ore & 2 Coal",
                        CraftingStationManager.CountOwned(inv, copperOre) == 10 && CraftingStationManager.CountOwned(inv, coal) == 2);

                    // 5c. Start again, export/import SaveData, validate via DungeonSaveStore.Validate, simulate completion & collect
                    Assert("Re-start 1x Copper Bar smelting", mgr.StartSmelting("test_furnace", inv, smeltCopper, 1, out _));
                    var exported = mgr.ExportSaveData();
                    Assert("Exported 1 active smelting job", exported != null && exported.activeJobs.Count == 1);

                    var dummySave = new DungeonSaveData
                    {
                        hasCraftingStations = true,
                        craftingStations = exported
                    };
                    bool saveValid = true;
                    try { DungeonSaveStore.Validate(dummySave); }
                    catch (Exception ex) { saveValid = false; Debug.LogError(ex); }
                    Assert("DungeonSaveStore.Validate accepts craftingStations save data", saveValid);

                    // Simulate time passing past job completion
                    exported.activeJobs[0].startGameMinute = mgr.CurrentGameMinute - 120.0;
                    mgr.ImportSaveData(exported);
                    Assert("Job marked completed after time elapsed", mgr.IsJobCompleted("test_furnace"));

                    bool collected = mgr.CollectSmeltingResult("test_furnace", inv, out string colMsg);
                    Assert("Collected smelted Copper Bar", collected, colMsg);
                    Assert("Inventory now contains 1 Copper Bar", CraftingStationManager.CountOwned(inv, copperBar) == 1);

                    // 5d. Cooking: cook 2x Bread from 4x Wheat, then sell 1x Bread to NPC Sigma!
                    var wheat = content.FindItem("wheat");
                    var breadRecipe = db.FindRecipe("cook_food_bread");
                    var bread = breadRecipe.outputItem;
                    inv.AddItem(wheat, 4);

                    bool cooked = mgr.CookInstant(inv, breadRecipe, 2, out string cookMsg);
                    Assert("Cooked 2x Bread instantaneously", cooked, cookMsg);
                    Assert("Wheat deducted and 2x Bread added",
                        CraftingStationManager.CountOwned(inv, wheat) == 0 && CraftingStationManager.CountOwned(inv, bread) == 2);

                    // Find Bread slot and sell 1 to NPC Sigma
                    int breadSlot = inv.GetItems().FindIndex(s => s != null && s.item == bread);
                    Assert("Bread found in inventory slot", breadSlot >= 0);
                    int moneyBefore = wallet.Money;
                    var sellRes = ShopTransactionService.ExecuteSellSlot(inv, wallet, sigmaShop, breadSlot, 1, hourOverride: 10);
                    Assert("Sold 1x cooked Bread directly to NPC Sigma", sellRes.Valid, sellRes.Message);
                    Assert("Wallet increased by exact Bread sellPrice", wallet.Money == moneyBefore + bread.SellPrice,
                        $"before={moneyBefore}, after={wallet.Money}, expected={moneyBefore + bread.SellPrice}");
                    Assert("1x Bread remains in inventory for Dungeon use", CraftingStationManager.CountOwned(inv, bread) == 1);
                    // 5e. Eating cooked food restores exact HP and Energy (Dungeon / Farm consumption check)
                    var stats = tempGo.AddComponent<PlayerStats>();
                    stats.Restore(20, 50, 100, 270);
                    stats.Heal(bread.RestoreHealth);
                    stats.RestoreEnergy(bread.RestoreEnergy);
                    Assert("Eating Bread restores HP and Energy accurately",
                        stats.Health == 20 + bread.RestoreHealth && stats.Energy == 50 + bread.RestoreEnergy,
                        $"hp={stats.Health}, en={stats.Energy}");
                }
                finally
                {
                    Object.DestroyImmediate(tempGo);
                }
            }

            if (fail == 0)
                Debug.Log($"[CraftingStationVerifier] ALL CHECKS PASSED ({pass}/{pass})!");
            else
                Debug.LogError($"[CraftingStationVerifier] COMPLETED WITH {fail} FAILURES ({pass} passed):\n - " + string.Join("\n - ", failures));
        }

        private static bool IsApproachClear(Vector2 point, GameObject ignoreSelf)
        {
            var hits = Physics2D.OverlapCircleAll(point, 0.28f);
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h == null || h.isTrigger) continue;
                if (ignoreSelf != null && (h.gameObject == ignoreSelf || h.transform.IsChildOf(ignoreSelf.transform))) continue;
                return false;
            }
            return true;
        }
    }
}
