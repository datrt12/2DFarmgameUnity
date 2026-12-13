using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarmDungeon;
using FarmGame.NPCShop;
using UnityEditor;
using UnityEngine;

namespace FarmGame.EditorTools
{
    /// <summary>
    /// Comprehensive automated regression & integrity test suite for:
    /// 1. General Merchant Buy/Sell, Seasonal Rules, High-Value/Protected Items, Inventory Full, Insufficient Gold.
    /// 2. Blacksmith Tool Upgrades (Basic -> Copper -> Steel -> Gold -> Iridium + Trash Can), 2-day calendar logic,
    ///    single active job enforcement, inventory-full safe retention, real gameplay area/capacity/refund effects.
    /// 3. Blacksmith Mineral-Only Trade isolation (accepts Ores/Minerals/Bars, rejects Crops/Seeds/Tools).
    /// 4. Atomic Save / Load round-trip via DungeonSaveStore without touching user save files.
    /// 5. Scene & Asset Integrity (zero missing scripts, zero duplicate item IDs, Point-filtered pixel art).
    /// </summary>
    public static class NPCShopVerificationSuite
    {
        [MenuItem("FarmGame/NPC Shop/Run Full Verification Suite")]
        public static string RunAllTests()
        {
            var report = new List<string>();
            int passed = 0;
            int failed = 0;

            void Check(string name, Action test)
            {
                try
                {
                    test();
                    passed++;
                    report.Add($"[PASS] {name}");
                }
                catch (Exception ex)
                {
                    failed++;
                    report.Add($"[FAIL] {name}: {ex.Message}");
                }
            }

            void Assert(bool cond, string msg)
            {
                if (!cond) throw new Exception(msg);
            }

            var content = Resources.Load<DungeonContent>("DungeonContent");
            var merchantCatalog = ShopCatalogData.LoadGeneralMerchant();
            var mineralCatalog = ShopCatalogData.LoadBlacksmithMinerals();
            var upgradeConfig = ToolUpgradeConfig.Load();
            var shopSprites = StardewShopSprites.Load();

            // --- 1. DATA & ASSET INTEGRITY ---
            Check("Catalogs & Configs Loaded From Resources", () =>
            {
                Assert(content != null, "DungeonContent missing");
                Assert(merchantCatalog != null && merchantCatalog.products.Count >= 20, "GeneralMerchantCatalog missing or too small");
                Assert(mineralCatalog != null && mineralCatalog.products.Count >= 10, "BlacksmithMineralCatalog missing or too small");
                Assert(upgradeConfig != null && upgradeConfig.steps.Count == 4, "ToolUpgradeConfig missing or wrong steps count");
                Assert(shopSprites != null && shopSprites.merchantPortrait != null && shopSprites.blacksmithPortrait != null, "StardewShopSprites or portraits missing");
            });

            Check("Zero Duplicate Item IDs in DungeonContent", () =>
            {
                var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var it in content.itemCatalog)
                {
                    Assert(it != null && !string.IsNullOrWhiteSpace(it.itemID), "Null or empty itemID in catalog");
                    Assert(ids.Add(it.itemID), $"Duplicate itemID found: {it.itemID}");
                }
            });

            Check("Blacksmith Mineral Catalog Contains ONLY Mineral/Ore/Bar Items", () =>
            {
                foreach (var entry in mineralCatalog.products)
                {
                    Assert(entry != null && entry.item != null, "Null mineral product entry");
                    Assert(entry.item.IsMineralOrMiningResource(), $"Non-mineral item in Blacksmith catalog: {entry.item.itemID}");
                }
            });

            Check("Character Sprite Sheets Have Point Filtering & 16 Sliced Frames", () =>
            {
                foreach (var p in new[] {
                    "Assets/Art/Environment/Tilemaps/Stardew valley/Characters/Abigail..png",
                    "Assets/Art/Environment/Tilemaps/Stardew valley/Characters/Sandy..png"
                })
                {
                    var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                    Assert(imp != null && imp.filterMode == FilterMode.Point, $"{p} must use Point filtering");
                    int spCount = AssetDatabase.LoadAllAssetsAtPath(p).OfType<Sprite>().Count();
                    Assert(spCount == 16, $"{p} expected 16 sprites (4 dirs x 4 frames), got {spCount}");
                }
            });

            // Create isolated temp GameObject for runtime Inventory + Currency + UpgradeManager tests
            var tempGo = new GameObject("_NPCShopTestHarness");
            try
            {
                var inv = tempGo.AddComponent<Inventory>();
                var wallet = tempGo.AddComponent<PlayerCurrency>();
                var mgr = tempGo.AddComponent<ToolUpgradeManager>();
                mgr.Config = upgradeConfig;

                void SetSlots(List<ItemStack> next)
                {
                    var live = inv.GetItems();
                    live.Clear();
                    live.AddRange(next);
                }

                void ResetHarness(int money)
                {
                    SetSlots(Enumerable.Repeat<ItemStack>(null, 20).ToList());
                    wallet.SetMoney(money);
                    mgr.ResetState();
                }

                // --- 2. GENERAL MERCHANT BUY TESTS ---
                Check("Merchant Buy: Single & Multiple Seeds in Correct Season", () =>
                {
                    ResetHarness(1000);
                    var parsnipSeedEntry = merchantCatalog.products.First(p => p.item.itemID == "parsnipseed");
                    int unit = ShopTransactionService.GetBuyUnitPrice(parsnipSeedEntry);
                    Assert(unit == 20, $"Expected Parsnip Seed 20G, got {unit}");

                    var r1 = ShopTransactionService.ExecuteBuy(inv, wallet, merchantCatalog, parsnipSeedEntry, 1, SeasonType.Spring, 10, content.cropCatalog);
                    Assert(r1.Valid && wallet.Money == 980, $"Buy x1 failed: {r1.Message}");

                    var r2 = ShopTransactionService.ExecuteBuy(inv, wallet, merchantCatalog, parsnipSeedEntry, 5, SeasonType.Spring, 10, content.cropCatalog);
                    Assert(r2.Valid && wallet.Money == 880, $"Buy x5 failed: {r2.Message}");
                    Assert(ToolUpgradeManager.CountMaterial(inv, parsnipSeedEntry.item) == 6, "Expected 6 parsnip seeds in inventory");
                });

                Check("Merchant Buy: Out-of-Season Seed Blocked Cleanly", () =>
                {
                    ResetHarness(1000);
                    var parsnipSeedEntry = merchantCatalog.products.First(p => p.item.itemID == "parsnipseed"); // Spring only
                    var r = ShopTransactionService.ExecuteBuy(inv, wallet, merchantCatalog, parsnipSeedEntry, 1, SeasonType.Winter, 10, content.cropCatalog);
                    Assert(!r.Valid && r.Result == ShopTransactionResult.OutOfSeason, $"Expected OutOfSeason, got {r.Result}");
                    Assert(wallet.Money == 1000, "Money must not change on rejected out-of-season buy");
                });

                Check("Merchant Buy: Insufficient Funds Blocked (Atomic Rollback)", () =>
                {
                    ResetHarness(10);
                    var entry = merchantCatalog.products.First(p => p.item.itemID == "parsnipseed");
                    var r = ShopTransactionService.ExecuteBuy(inv, wallet, merchantCatalog, entry, 1, SeasonType.Spring, 10, content.cropCatalog);
                    Assert(!r.Valid && r.Result == ShopTransactionResult.InsufficientFunds, $"Expected InsufficientFunds, got {r.Result}");
                    Assert(wallet.Money == 10 && ToolUpgradeManager.CountMaterial(inv, entry.item) == 0, "State mutated on failed buy");
                });

                Check("Merchant Buy: Inventory Full Blocked (Money Unchanged)", () =>
                {
                    ResetHarness(5000);
                    var hoe = content.FindItem("snowhex_wood_hoe");
                    // Fill all 20 slots with non-stackable tools (maxStack=1)
                    var full = new List<ItemStack>();
                    for (int i = 0; i < 20; i++) full.Add(new ItemStack(hoe, 1));
                    SetSlots(full);

                    var entry = merchantCatalog.products.First(p => p.item.itemID == "parsnipseed");
                    var r = ShopTransactionService.ExecuteBuy(inv, wallet, merchantCatalog, entry, 1, SeasonType.Spring, 10, content.cropCatalog);
                    Assert(!r.Valid && r.Result == ShopTransactionResult.InventoryFull, $"Expected InventoryFull, got {r.Result}");
                    Assert(wallet.Money == 5000, "Money must never be deducted when Inventory is full");
                });

                // --- 3. GENERAL MERCHANT SELL TESTS ---
                Check("Merchant Sell: Crops, Minerals, Stacked Partial & Full Sales", () =>
                {
                    ResetHarness(100);
                    var carrot = content.FindItem("carrot");
                    var copperOre = content.FindItem("snowhex_copper_ore");
                    inv.AddItem(carrot, 10);
                    inv.AddItem(copperOre, 4);

                    var s1 = ShopTransactionService.ExecuteSellSlot(inv, wallet, merchantCatalog, 0, 4, 10);
                    Assert(s1.Valid && wallet.Money == 100 + 4 * carrot.SellPrice, $"Sell partial carrot failed: {s1.Message}");
                    Assert(inv.GetItems()[0].quantity == 6, "Expected 6 carrots remaining");

                    var s2 = ShopTransactionService.ExecuteSellSlot(inv, wallet, merchantCatalog, 1, 4, 10);
                    Assert(s2.Valid && inv.GetItems()[1] == null, $"Sell full copper ore failed: {s2.Message}");
                });

                Check("Merchant Sell: Tools, Weapons & Protected Items Rejected", () =>
                {
                    ResetHarness(100);
                    var hoe = content.FindItem("snowhex_wood_hoe");
                    var sword = content.FindItem("snowhex_wood_sword");
                    inv.AddItem(hoe, 1);
                    inv.AddItem(sword, 1);

                    var r1 = ShopTransactionService.ExecuteSellSlot(inv, wallet, merchantCatalog, 0, 1, 10);
                    var r2 = ShopTransactionService.ExecuteSellSlot(inv, wallet, merchantCatalog, 1, 1, 10);
                    Assert(!r1.Valid && r1.Result == ShopTransactionResult.ItemNotSellable, "Tool must be protected from sale");
                    Assert(!r2.Valid && r2.Result == ShopTransactionResult.ItemNotSellable, "Weapon must be protected from sale");
                    Assert(wallet.Money == 100 && inv.GetItems()[0] != null && inv.GetItems()[1] != null, "Protected items mutated!");
                });

                // --- 4. BLACKSMITH MINERAL-ONLY TRADE TESTS ---
                Check("Blacksmith Mineral Trade: Accepts Ore/Mineral/Bar, Rejects Crops/Seeds", () =>
                {
                    ResetHarness(5000);
                    var barCopperEntry = mineralCatalog.products.First(p => p.item.itemID == "bar_copper");
                    var buyBar = ShopTransactionService.ExecuteBuy(inv, wallet, mineralCatalog, barCopperEntry, 2, SeasonType.Spring, 10);
                    Assert(buyBar.Valid && ToolUpgradeManager.CountMaterial(inv, barCopperEntry.item) == 2, $"Buy copper bar failed: {buyBar.Message}");

                    var sellBar = ShopTransactionService.ExecuteSellSlot(inv, wallet, mineralCatalog, 0, 1, 10);
                    Assert(sellBar.Valid && ToolUpgradeManager.CountMaterial(inv, barCopperEntry.item) == 1, $"Sell copper bar failed: {sellBar.Message}");

                    // Add a crop & seed and verify Blacksmith REJECTS selling them!
                    var carrot = content.FindItem("carrot");
                    var seed = content.FindItem("parsnipseed");
                    inv.AddItem(carrot, 3);
                    inv.AddItem(seed, 3);

                    var rejCrop = ShopTransactionService.ExecuteSellSlot(inv, wallet, mineralCatalog, 1, 1, 10);
                    var rejSeed = ShopTransactionService.ExecuteSellSlot(inv, wallet, mineralCatalog, 2, 1, 10);
                    Assert(!rejCrop.Valid && rejCrop.Result == ShopTransactionResult.ItemCategoryRejected, "Blacksmith must reject Crops!");
                    Assert(!rejSeed.Valid && rejSeed.Result == ShopTransactionResult.ItemCategoryRejected, "Blacksmith must reject Seeds!");
                });

                // --- 5. BLACKSMITH TOOL UPGRADE FULL LIFECYCLE TESTS ---
                Check("Blacksmith Upgrade: Hoe Basic -> Copper, 2 Calendar Days (Across Month!), Retrieve", () =>
                {
                    ResetHarness(5000);
                    var basicHoe = content.FindItem("snowhex_wood_hoe");
                    var copperBar = content.FindItem("bar_copper");
                    inv.AddItem(basicHoe, 1);
                    inv.AddItem(copperBar, 5);

                    // Submit on March 30, 2026 -> Completion MUST be April 1, 2026 (2 in-game days!)
                    var submitDate = new GameDate(2026, 3, 30);
                    bool ok = mgr.TrySubmitUpgrade(inv, wallet, UpgradeableToolType.Hoe, 0, out string msg, submitDate);
                    Assert(ok, $"Submit Copper Hoe failed: {msg}");
                    Assert(wallet.Money == 3000, $"Expected 3000G left, got {wallet.Money}");
                    Assert(ToolUpgradeManager.CountMaterial(inv, copperBar) == 0, "Expected 5 copper bars consumed");
                    Assert(inv.GetItems()[0] == null, "Expected Basic Hoe removed from inventory during forging");
                    Assert(mgr.HasActiveJob && !mgr.HasCompletedJobReady, "Job should be InProgress");
                    Assert(mgr.ActiveJob.completionDate.Equals(new GameDate(2026, 4, 1)), $"Expected 01/04/2026, got {mgr.ActiveJob.completionDate}");

                    // Day +1 (March 31): Still InProgress, cannot retrieve yet
                    mgr.EvaluateCompletion(false, ToolUpgradeManager.DateToDaySerial(new GameDate(2026, 3, 31)));
                    Assert(!mgr.HasCompletedJobReady, "Must NOT complete after only 1 day");
                    Assert(!mgr.TryRetrieveTool(inv, out _), "Cannot retrieve before completion");

                    // Block concurrent second upgrade while active
                    inv.AddItem(content.FindItem("snowhex_wood_pickaxe"), 1);
                    inv.AddItem(copperBar, 5);
                    Assert(!mgr.TrySubmitUpgrade(inv, wallet, UpgradeableToolType.Pickaxe, 0, out _, submitDate), "Second concurrent upgrade must be blocked!");

                    // Day +2 (April 1): Completed!
                    mgr.EvaluateCompletion(false, ToolUpgradeManager.DateToDaySerial(new GameDate(2026, 4, 1)));
                    Assert(mgr.HasCompletedJobReady, "Must be Completed on Day +2");

                    // Fill Inventory completely -> Retrieve MUST keep tool safely without losing it!
                    var filler = content.FindItem("snowhex_wood_axe");
                    var fullSlots = Enumerable.Range(0, 20).Select(_ => new ItemStack(filler, 1)).ToList();
                    SetSlots(fullSlots);
                    Assert(!mgr.TryRetrieveTool(inv, out _), "Retrieve must fail cleanly when Inventory is full");
                    Assert(mgr.HasCompletedJobReady && mgr.ActiveJob != null, "Tool must remain safely retained at Blacksmith when Inventory full!");

                    // Free slot 0 -> Retrieve succeeds and grants Copper Hoe!
                    fullSlots[0] = null;
                    SetSlots(fullSlots);
                    Assert(mgr.TryRetrieveTool(inv, out string retMsg), $"Retrieve failed after freeing slot: {retMsg}");
                    Assert(!mgr.HasActiveJob, "ActiveJob must clear after retrieval");
                    Assert(inv.GetItems()[0]?.item?.itemID == "snowhex_copper_hoe", $"Expected snowhex_copper_hoe in slot 0, got {inv.GetItems()[0]?.item?.itemID}");
                });

                Check("Blacksmith Upgrade: Pickaxe Full Chain Basic->Copper->Steel->Gold->Iridium & Max Cap", () =>
                {
                    ResetHarness(100000);
                    var bars = new[] { "bar_copper", "bar_iron", "bar_gold", "bar_iridium" };
                    var expectedCosts = new[] { 2000, 5000, 10000, 25000 };
                    var expectedIds = new[] { "snowhex_copper_pickaxe", "snowhex_silver_pickaxe", "snowhex_gold_pickaxe", "snowhex_diamond_pickaxe" };

                    inv.AddItem(content.FindItem("snowhex_wood_pickaxe"), 1);
                    var day = new GameDate(2026, 3, 1);

                    for (int step = 0; step < 4; step++)
                    {
                        int beforeGold = wallet.Money;
                        inv.AddItem(content.FindItem(bars[step]), 5);
                        Assert(mgr.TrySubmitUpgrade(inv, wallet, UpgradeableToolType.Pickaxe, 0, out string sm, day), $"Step {step} submit failed: {sm}");
                        Assert(wallet.Money == beforeGold - expectedCosts[step], $"Step {step} wrong cost deducted");
                        day = ToolUpgradeManager.AddGameDays(day, 2);
                        mgr.EvaluateCompletion(false, ToolUpgradeManager.DateToDaySerial(day));
                        Assert(mgr.TryRetrieveTool(inv, out string rm), $"Step {step} retrieve failed: {rm}");
                        Assert(inv.GetItems()[0]?.item?.itemID == expectedIds[step], $"Step {step} wrong resulting item");
                    }

                    // Attempt to upgrade Iridium Pickaxe -> MUST be blocked!
                    inv.AddItem(content.FindItem("bar_iridium"), 5);
                    Assert(!mgr.TrySubmitUpgrade(inv, wallet, UpgradeableToolType.Pickaxe, 0, out _, day), "Iridium tool must NEVER upgrade further!");
                });

                Check("Blacksmith Upgrade: Missing Gold & Missing Bars Blocked Cleanly", () =>
                {
                    ResetHarness(100); // Not enough gold
                    var axe = content.FindItem("snowhex_wood_axe");
                    var bar = content.FindItem("bar_copper");
                    inv.AddItem(axe, 1);
                    inv.AddItem(bar, 5);
                    Assert(!mgr.TrySubmitUpgrade(inv, wallet, UpgradeableToolType.Axe, 0, out _), "Insufficient gold must block upgrade");

                    wallet.SetMoney(5000);
                    inv.RemoveItem(bar, 2); // Only 3 bars left
                    Assert(!mgr.TrySubmitUpgrade(inv, wallet, UpgradeableToolType.Axe, 0, out _), "Insufficient bars must block upgrade");
                    Assert(wallet.Money == 5000 && inv.GetItems()[0]?.item == axe, "State mutated after rejected upgrade");
                });

                Check("Blacksmith Upgrade: Trash Can Pricing (1000/2500/5000/12500G) & Refund %", () =>
                {
                    ResetHarness(50000);
                    var bars = new[] { "bar_copper", "bar_iron", "bar_gold", "bar_iridium" };
                    var costs = new[] { 1000, 2500, 5000, 12500 };
                    var refunds = new[] { 0.15f, 0.30f, 0.45f, 0.60f };
                    var day = new GameDate(2026, 3, 1);

                    for (int i = 0; i < 4; i++)
                    {
                        int before = wallet.Money;
                        inv.AddItem(content.FindItem(bars[i]), 5);
                        Assert(mgr.TrySubmitUpgrade(inv, wallet, UpgradeableToolType.TrashCan, -1, out string m, day), $"Trash step {i} failed: {m}");
                        Assert(wallet.Money == before - costs[i], $"Trash step {i} expected cost {costs[i]}");
                        day = ToolUpgradeManager.AddGameDays(day, 2);
                        mgr.EvaluateCompletion(false, ToolUpgradeManager.DateToDaySerial(day));
                        Assert(mgr.TryRetrieveTool(inv, out _), $"Trash step {i} retrieve failed");
                        Assert(Mathf.Abs(mgr.TrashCanRefundFraction - refunds[i]) < 0.001f, $"Trash step {i} wrong refund fraction");
                    }
                });

                Check("Real Gameplay Effects: Hoe/WateringCan Area Patterns & Capacities", () =>
                {
                    Assert(ToolAreaPattern.GetChargedCells(Vector3Int.zero, Vector2.down, ToolUpgradeTier.Basic, true).Count == 1, "Basic must be 1 tile");
                    Assert(ToolAreaPattern.GetChargedCells(Vector3Int.zero, Vector2.down, ToolUpgradeTier.Copper, true).Count == 3, "Copper must be 3 tiles");
                    Assert(ToolAreaPattern.GetChargedCells(Vector3Int.zero, Vector2.down, ToolUpgradeTier.Steel, true).Count == 5, "Steel must be 5 tiles");
                    Assert(ToolAreaPattern.GetChargedCells(Vector3Int.zero, Vector2.down, ToolUpgradeTier.Gold, true).Count == 9, "Gold must be 3x3 = 9 tiles");
                    Assert(ToolAreaPattern.GetChargedCells(Vector3Int.zero, Vector2.down, ToolUpgradeTier.Iridium, true).Count == 18, "Iridium must be 6x3 = 18 tiles");
                    Assert(ToolUpgradeConfig.GetWateringCanCapacity(ToolUpgradeTier.Basic) == 20 &&
                           ToolUpgradeConfig.GetWateringCanCapacity(ToolUpgradeTier.Copper) == 40 &&
                           ToolUpgradeConfig.GetWateringCanCapacity(ToolUpgradeTier.Steel) == 55 &&
                           ToolUpgradeConfig.GetWateringCanCapacity(ToolUpgradeTier.Gold) == 70 &&
                           ToolUpgradeConfig.GetWateringCanCapacity(ToolUpgradeTier.Iridium) == 100, "Watering can capacities mismatch");
                });

                // --- 6. SAVE / LOAD ROUND-TRIP TEST (ISOLATED TEMP FILE) ---
                Check("Save / Load Round-Trip: Active Forging Job Restores & Completes on Day +2", () =>
                {
                    ResetHarness(10000);
                    var basicCan = content.FindItem("watering_can");
                    var copperBar = content.FindItem("bar_copper");
                    inv.AddItem(basicCan, 1);
                    inv.AddItem(copperBar, 5);

                    var day10 = new GameDate(2026, 3, 10);
                    Assert(mgr.TrySubmitUpgrade(inv, wallet, UpgradeableToolType.WateringCan, 0, out _, day10), "Submit watering can failed");

                    string tmpPath = Path.Combine(Path.GetTempPath(), $"farmgame_npcshop_test_{Guid.NewGuid():N}.json");
                    string prevOverride = DungeonSaveStore.PathOverride;
                    try
                    {
                        DungeonSaveStore.PathOverride = tmpPath;
                        var save = new DungeonSaveData
                        {
                            version = 1,
                            money = wallet.Money,
                            hasToolUpgrades = true,
                            toolUpgrades = mgr.ExportSaveData()
                        };
                        Assert(DungeonSaveStore.Write(save, out string wErr), $"Save write failed: {wErr}");

                        // Simulate quit & clean restart
                        mgr.ResetState();
                        Assert(!mgr.HasActiveJob, "Reset failed");

                        var loaded = DungeonSaveStore.Read(out string rErr);
                        Assert(loaded != null && loaded.hasToolUpgrades && loaded.toolUpgrades != null, $"Save read failed: {rErr}");

                        mgr.ImportSaveData(loaded.toolUpgrades);
                        Assert(mgr.HasActiveJob && mgr.ActiveJob.toolType == UpgradeableToolType.WateringCan, "ActiveJob not restored!");
                        Assert(mgr.ActiveJob.completionDate.Equals(new GameDate(2026, 3, 12)), "Completion date corrupted after reload!");
                        Assert(loaded.money == 8000, "Money not preserved accurately");

                        // Advance to day 12 after reload & retrieve
                        mgr.EvaluateCompletion(false, ToolUpgradeManager.DateToDaySerial(new GameDate(2026, 3, 12)));
                        Assert(mgr.HasCompletedJobReady, "Loaded job did not complete on Day 12");
                        Assert(mgr.TryRetrieveTool(inv, out _), "Retrieve after reload failed");
                        Assert(inv.GetItems()[0]?.item?.itemID == "watering_can_copper", "Expected watering_can_copper after reload!");
                    }
                    finally
                    {
                        DungeonSaveStore.PathOverride = prevOverride;
                        if (File.Exists(tmpPath)) File.Delete(tmpPath);
                        if (File.Exists(tmpPath + ".bak")) File.Delete(tmpPath + ".bak");
                    }
                });

                // --- 7. VUNG1 SCENE INTEGRITY ---
                Check("Vung1 Scene: Both NPCs Present, Animated, Zero Missing Scripts", () =>
                {
                    var merchant = GameObject.Find("NPC");
                    var smith = GameObject.Find("SnowHex workshop/SnowHex Blacksmith");
                    Assert(merchant != null && merchant.GetComponent<MerchantNPCController>() != null, "Merchant NPC missing in Vung1");
                    Assert(smith != null && smith.GetComponent<BlacksmithNPCController>() != null, "Blacksmith NPC missing in Vung1");
                    Assert(merchant.GetComponent<Animator>()?.runtimeAnimatorController != null, "Merchant Animator missing");
                    Assert(smith.GetComponent<Animator>()?.runtimeAnimatorController != null, "Blacksmith Animator missing");

                    int missing = 0;
                    foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                        foreach (var t in go.GetComponentsInChildren<Transform>(true))
                            missing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                    Assert(missing == 0, $"Found {missing} Missing Scripts in Vung1!");
                });
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempGo);
            }

            string summary = $"=== NPC SHOP & BLACKSMITH VERIFICATION: {passed} PASSED, {failed} FAILED ===\n" + string.Join("\n", report);
            if (failed > 0) Debug.LogError(summary);
            else Debug.Log(summary);
            return summary;
        }
    }
}
