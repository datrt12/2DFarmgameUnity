using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarmDungeon;
using FarmGame.Animals;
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
    /// Comprehensive EditMode & PlayMode verification suite for the Animal Husbandry,
    /// Product Harvesting, Feed Trough, Multi-Day Growth, Save/Load, and NPC Sigma Livestock Shop.
    /// </summary>
    public static class AnimalSystemVerifier
    {
        [MenuItem("Tools/Farm Game/Verify Animal System")]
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
                    Debug.LogError($"[AnimalSystemVerifier] FAIL: {msg}");
                }
            }

            // ------------------------------------------------------------------
            // 1. ANIMAL DATABASE, 9 SPECIES & 14 PRODUCTS
            // ------------------------------------------------------------------
            var db = Resources.Load<AnimalDatabase>(AnimalDatabase.ResourcePath);
            Assert("AnimalDatabase loads via Resources", db != null);

            var content = AssetDatabase.LoadAssetAtPath<DungeonContent>("Assets/Resources/DungeonContent.asset");
            Assert("DungeonContent exists", content != null);

            var sigmaShop = Resources.Load<ShopCatalogData>("NPCShop/GeneralMerchantCatalog");
            var blacksmithShop = Resources.Load<ShopCatalogData>("NPCShop/BlacksmithMineralCatalog");
            Assert("Sigma GeneralMerchantCatalog exists", sigmaShop != null);

            if (db != null)
            {
                Assert("AnimalDatabase has all 9 livestock species", db.species != null && db.species.Count == 9, $"count={db.species?.Count}");
                Assert("Hay item assigned with icon", db.hayItem != null && db.hayItem.icon != null);
                Assert("Feed Trough empty & full sprites assigned", db.troughEmptySprite != null && db.troughFullSprite != null);
                Assert("Heart emote & shadow sprites assigned", db.heartEmoteSprite != null && db.shadowSprite != null);

                int badSpecies = 0;
                foreach (AnimalSpeciesId sp in Enum.GetValues(typeof(AnimalSpeciesId)))
                {
                    var cfg = db.GetSpecies(sp);
                    bool ok = cfg != null &&
                              cfg.icon != null &&
                              cfg.baseProduct != null &&
                              cfg.baseProduct.icon != null &&
                              cfg.buyPrice > 0 &&
                              cfg.adultSprites != null &&
                              cfg.adultSprites.walkDown != null && cfg.adultSprites.walkDown.All(x => x != null) &&
                              cfg.adultSprites.walkSide != null && cfg.adultSprites.walkSide.All(x => x != null) &&
                              cfg.adultSprites.walkUp != null && cfg.adultSprites.walkUp.All(x => x != null) &&
                              cfg.adultSprites.sleep != null && cfg.adultSprites.sleep.All(x => x != null) &&
                              cfg.adultSprites.eat != null && cfg.adultSprites.eat.All(x => x != null);
                    if (!ok) badSpecies++;
                }
                Assert("All 9 species have valid icons, products, and full Stardew animation frames", badSpecies == 0, $"bad={badSpecies}");

                var sheep = db.GetSpecies(AnimalSpeciesId.Sheep);
                Assert("Sheep has complete ShearedSheep visual sprite set", sheep != null && sheep.HasShearedVisual);

                // Dynamic sell pricing check
                var cow = db.GetSpecies(AnimalSpeciesId.WhiteCow);
                if (cow != null)
                {
                    int babyPrice = db.ComputeSellPrice(cow, isAdult: false, friendship: 0);
                    int adult0Price = db.ComputeSellPrice(cow, isAdult: true, friendship: 0);
                    int adultMaxPrice = db.ComputeSellPrice(cow, isAdult: true, friendship: AnimalDatabase.MaxFriendship);
                    Assert("Dynamic resale scales Baby < Adult 0-heart < Adult 5-heart (> buyPrice)",
                        babyPrice < adult0Price && adult0Price < adultMaxPrice && adultMaxPrice > cow.buyPrice,
                        $"baby={babyPrice}, adult0={adult0Price}, adult5={adultMaxPrice}");
                }

                // Verify all 14 products in DungeonContent & Sigma shop
                string[] expectedProductIds =
                {
                    "animal_hay", "animal_egg_white", "animal_egg_white_large", "animal_egg_brown",
                    "animal_egg_brown_large", "animal_duck_egg", "animal_duck_feather", "animal_rabbit_foot",
                    "animal_milk", "animal_milk_large", "animal_goat_milk", "animal_goat_milk_large",
                    "animal_wool", "animal_truffle"
                };
                int missingInCatalog = 0;
                int rejectedBySigma = 0;
                int acceptedByBlacksmith = 0;
                foreach (var pid in expectedProductIds)
                {
                    var item = content != null ? content.FindItem(pid) : null;
                    if (item == null || item.icon == null) { missingInCatalog++; continue; }
                    if (sigmaShop != null && !ShopTransactionService.CanShopBuyFromPlayer(sigmaShop, item, out _, out _))
                        rejectedBySigma++;
                    if (blacksmithShop != null && ShopTransactionService.CanShopBuyFromPlayer(blacksmithShop, item, out _, out _))
                        acceptedByBlacksmith++;
                }
                Assert("All 14 animal products registered in DungeonContent", missingInCatalog == 0, $"missing={missingInCatalog}");
                Assert("NPC Sigma buys all 14 animal products", rejectedBySigma == 0, $"rejected={rejectedBySigma}");
                Assert("Blacksmith rejects all 14 animal products", acceptedByBlacksmith == 0, $"accepted={acceptedByBlacksmith}");

                Assert("NPC Sigma sells Hay (Cỏ khô) in GeneralMerchantCatalog",
                    sigmaShop != null && sigmaShop.products.Any(p => p != null && p.item != null && p.item.itemID == "animal_hay"));
            }

            // ------------------------------------------------------------------
            // 2. VUNG1 SCENE PASTURE & ZERO MISSING SCRIPTS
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

            Assert("Legacy static Pasture_WhiteCow_1 prop removed", GameObject.Find("Pasture_WhiteCow_1") == null);
            var trough = Object.FindFirstObjectByType<FarmFeedTrough>(FindObjectsInactive.Include);
            Assert("Interactive FarmFeedTrough exists in Vung1 pasture", trough != null && trough.visualRenderer != null && trough.database != null);

            // ------------------------------------------------------------------
            // 3. SAVE / LOAD ROUNDTRIP & CHECKSUM VALIDATION
            // ------------------------------------------------------------------
            string tempSave = Path.Combine(Path.GetTempPath(), $"farm_animals_test_{Guid.NewGuid():N}.json");
            string prevOverride = DungeonSaveStore.PathOverride;
            try
            {
                DungeonSaveStore.PathOverride = tempSave;
                var saveData = new DungeonSaveData
                {
                    hasFarmAnimals = true,
                    farmAnimals = new FarmAnimalsSaveData
                    {
                        starterSeeded = true,
                        troughHayCount = 11,
                        maxCapacity = 12,
                        lastProcessedDaySerial = 739680,
                        animals = new List<FarmAnimalRecord>
                        {
                            new FarmAnimalRecord
                            {
                                uid = "test_cow_1", species = (int)AnimalSpeciesId.WhiteCow, nickname = "Bò Test",
                                ageDays = 4, friendship = 620, fedToday = true, pettedToday = true,
                                daysSinceProduce = 0, hasReadyProduct = true, isSheared = false, posX = 30f, posY = 3.5f
                            }
                        }
                    }
                };
                Assert("DungeonSaveStore.Write succeeds with farmAnimals", DungeonSaveStore.Write(saveData, out string wErr), wErr);
                var loaded = DungeonSaveStore.Read(out string rErr);
                Assert("DungeonSaveStore.Read restores farmAnimals cleanly",
                    loaded != null && loaded.hasFarmAnimals && loaded.farmAnimals != null &&
                    loaded.farmAnimals.troughHayCount == 11 && loaded.farmAnimals.animals.Count == 1 &&
                    loaded.farmAnimals.animals[0].friendship == 620 && loaded.farmAnimals.animals[0].hasReadyProduct,
                    rErr);

                bool rejectedBad = false;
                try
                {
                    var bad = new DungeonSaveData
                    {
                        hasFarmAnimals = true,
                        farmAnimals = new FarmAnimalsSaveData
                        {
                            animals = new List<FarmAnimalRecord> { new FarmAnimalRecord { uid = "x", species = 99, friendship = 0 } }
                        }
                    };
                    DungeonSaveStore.Validate(bad);
                }
                catch (InvalidDataException) { rejectedBad = true; }
                Assert("DungeonSaveStore.Validate rejects invalid animal species", rejectedBad);
            }
            finally
            {
                DungeonSaveStore.PathOverride = prevOverride;
                if (File.Exists(tempSave)) File.Delete(tempSave);
                if (File.Exists(tempSave + ".bak")) File.Delete(tempSave + ".bak");
            }

            // ------------------------------------------------------------------
            // 4. DAILY FEEDING -> GROWTH & PRODUCTION LOGIC (EDITMODE SIMULATION)
            // ------------------------------------------------------------------
            var simGo = new GameObject("AnimalLogicSim_Temp");
            try
            {
                var simMgr = simGo.AddComponent<FarmAnimalManager>();
                simMgr.ImportSaveData(new FarmAnimalsSaveData
                {
                    starterSeeded = true,
                    troughHayCount = 0,
                    maxCapacity = 12,
                    lastProcessedDaySerial = 100,
                    animals = new List<FarmAnimalRecord>
                    {
                        new FarmAnimalRecord
                        {
                            uid = "sim_chick", species = (int)AnimalSpeciesId.WhiteChicken, nickname = "Gà Con",
                            ageDays = 0, friendship = 100, fedToday = false, daysSinceProduce = 0, hasReadyProduct = false
                        },
                        new FarmAnimalRecord
                        {
                            uid = "sim_sheep", species = (int)AnimalSpeciesId.Sheep, nickname = "Cừu Con",
                            ageDays = 0, friendship = 100, fedToday = false, daysSinceProduce = 0, hasReadyProduct = false
                        },
                        new FarmAnimalRecord
                        {
                            uid = "sim_cow_adult", species = (int)AnimalSpeciesId.WhiteCow, nickname = "Bò Lớn",
                            ageDays = 3, friendship = 200, fedToday = false, daysSinceProduce = 0, hasReadyProduct = false
                        }
                    }
                });

                var simChick = simMgr.Animals[0];
                var simSheep = simMgr.Animals[1];
                var simCow = simMgr.Animals[2];

                // Unfed for 2 days -> ZERO growth, ZERO products, friendship drops
                simMgr.AdvanceDays(2, 102);
                Assert("Unfed baby Chicken does not grow across 2 days", simChick.ageDays == 0 && simChick.friendship < 100, $"age={simChick.ageDays}, f={simChick.friendship}");
                Assert("Unfed baby Sheep does not grow across 2 days", simSheep.ageDays == 0 && !simSheep.hasReadyProduct, $"age={simSheep.ageDays}");
                Assert("Unfed adult Cow does not produce Milk", !simCow.hasReadyProduct && simCow.daysSinceProduce == 0);

                // Feed Chicken 1 day -> grows to age 1/2 (still baby)
                simChick.fedToday = true;
                simMgr.AdvanceDays(1, 103);
                Assert("Fed baby Chicken grows +1 day (age 1/2), still baby", simChick.ageDays == 1, $"age={simChick.ageDays}");
                Assert("Still-unfed Sheep remains age 0", simSheep.ageDays == 0, $"age={simSheep.ageDays}");
                Assert("Still-unfed adult Cow still has no Milk", !simCow.hasReadyProduct);

                // Feed Chicken 2nd day -> reaches maturity (age 2/2) and resets daysSinceProduce after laying Egg
                simChick.fedToday = true;
                simMgr.AdvanceDays(1, 104);
                Assert("Fed baby Chicken matures on day 2 (age 2) and lays Egg", simChick.ageDays == 2 && simChick.daysSinceProduce == 0, $"age={simChick.ageDays}, dsp={simChick.daysSinceProduce}");

                // Feed Sheep 3 days + Cow 1 day -> Sheep matures with Wool ready; Cow produces Milk
                simCow.fedToday = true;
                simSheep.fedToday = true;
                simMgr.AdvanceDays(1, 105);
                Assert("Fed adult Cow produces Milk next morning", simCow.hasReadyProduct);
                Assert("Fed baby Sheep grows to age 1/3", simSheep.ageDays == 1 && !simSheep.hasReadyProduct);

                simSheep.fedToday = true;
                simMgr.AdvanceDays(1, 106);
                Assert("Fed baby Sheep grows to age 2/3 (not adult yet)", simSheep.ageDays == 2 && !simSheep.hasReadyProduct);

                simSheep.fedToday = true;
                simMgr.AdvanceDays(1, 107);
                Assert("Fed baby Sheep matures on day 3 with Wool ready", simSheep.ageDays == 3 && simSheep.hasReadyProduct && !simSheep.isSheared);

                // Simulate shearing Sheep -> unfed 2 days does NOT regrow wool -> fed 2 days DOES regrow wool
                simSheep.hasReadyProduct = false;
                simSheep.isSheared = true;
                simSheep.daysSinceProduce = 0;
                simMgr.AdvanceDays(2, 109);
                Assert("Unfed sheared Sheep does NOT regrow wool", simSheep.isSheared && !simSheep.hasReadyProduct && simSheep.daysSinceProduce == 0);

                simSheep.fedToday = true;
                simMgr.AdvanceDays(1, 110);
                Assert("Sheared Sheep fed 1/2 days is still regrowing", simSheep.isSheared && !simSheep.hasReadyProduct && simSheep.daysSinceProduce == 1);

                simSheep.fedToday = true;
                simMgr.AdvanceDays(1, 111);
                Assert("Sheared Sheep fed 2/2 days regrows Wool & becomes ready", !simSheep.isSheared && simSheep.hasReadyProduct);

                // Trough auto-feed feeds hungry animals immediately & morning breakfast
                simMgr.State.troughHayCount = 2;
                int fedNow = simMgr.FeedHungryAnimalsFromTrough();
                Assert("Trough immediately feeds 2 hungry animals when 2 Hay available",
                    fedNow == 2 && simMgr.State.troughHayCount == 0 && simMgr.HungryCount == 1,
                    $"fed={fedNow}, hay={simMgr.State.troughHayCount}, hungry={simMgr.HungryCount}");
            }
            finally
            {
                Object.DestroyImmediate(simGo);
            }

            if (fail == 0)
                Debug.Log($"[AnimalSystemVerifier] ALL {pass} CHECKS PASSED (0 failures).");
            else
                Debug.LogError($"[AnimalSystemVerifier] COMPLETED WITH {fail} FAILURES ({pass} passed):\n - " + string.Join("\n - ", failures));
        }

        [MenuItem("Tools/Farm Game/Run Live PlayMode Animal Test")]
        public static void TriggerPlayModeTest()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogWarning("[AnimalPlayModeTest] Enter Play Mode first.");
                return;
            }
            var host = new GameObject("AnimalPlayModeTestRunner");
            host.AddComponent<AnimalPlayModeTestRunner>();
        }
    }

    public sealed class AnimalPlayModeTestRunner : MonoBehaviour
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
                    Debug.LogError($"[AnimalPlayModeTest] FAIL: {label}" + (string.IsNullOrEmpty(detail) ? "" : $" -> {detail}"));
                }
            }

            string prevOverride = DungeonSaveStore.PathOverride;
            string tempSave = Path.Combine(Path.GetTempPath(), $"farm_animal_playmode_{Guid.NewGuid():N}.json");
            DungeonSaveStore.PathOverride = tempSave;

            try
            {
                float timeout = Time.unscaledTime + 8f;
                while ((DungeonPlayer.Instance == null || !DungeonPlayer.Instance.Ready) && Time.unscaledTime < timeout)
                    yield return null;

                var player = DungeonPlayer.Instance;
                Assert("DungeonPlayer ready in Play Mode", player != null && player.Ready);
                if (player == null || !player.Ready) yield break;

                // Ensure clean free inventory slots (including Hotbar slot 0) so existing saves with a full bag don't distort test results
                var invItems = player.Inventory.GetItems();
                for (int i = 0; i < invItems.Count; i++)
                {
                    if (invItems[i] != null && invItems[i].quantity > 0)
                        player.Inventory.RemoveItemFromSlot(i, invItems[i].quantity);
                }
                player.Hotbar?.SelectSlot(0);

                var mgr = FarmAnimalManager.EnsureInstance();
                mgr.SeedStarterPasture();
                mgr.SyncSceneEntities();
                Assert("FarmAnimalManager seeded 6 starter animals", mgr.AnimalCount >= 6, $"count={mgr.AnimalCount}");

                // Verify live FarmAnimalEntity actors spawned in pasture
                var entities = FindObjectsByType<FarmAnimalEntity>(FindObjectsSortMode.None);
                Assert("Live FarmAnimalEntity actors spawned in Vung1", entities.Length >= 6, $"count={entities.Length}");

                // 1. Direct harvest Milk from starter Cow
                var cowRec = mgr.Animals.FirstOrDefault(a => a.SpeciesId == AnimalSpeciesId.WhiteCow && a.hasReadyProduct);
                Assert("Starter WhiteCow has Milk ready", cowRec != null);
                if (cowRec != null)
                {
                    bool ok = mgr.InteractWithAnimal(cowRec, player, out string msg, out bool harvested, out ItemData prod);
                    Assert("Milking Cow succeeded & returned Milk item", ok && harvested && prod != null && prod.itemID.StartsWith("animal_milk"), msg);
                    Assert("Milk added to Player Inventory", FindSlot(player.Inventory, prod) >= 0);
                    Assert("Cow hasReadyProduct cleared after milking", !cowRec.hasReadyProduct);
                }

                // 2. Direct harvest Wool from starter Sheep -> swaps to Sheared state!
                var sheepRec = mgr.Animals.FirstOrDefault(a => a.SpeciesId == AnimalSpeciesId.Sheep && a.hasReadyProduct);
                Assert("Starter Sheep has Wool ready", sheepRec != null);
                ItemData woolItem = null;
                if (sheepRec != null)
                {
                    bool ok = mgr.InteractWithAnimal(sheepRec, player, out string msg, out bool harvested, out woolItem);
                    Assert("Shearing Sheep succeeded & returned Wool", ok && harvested && woolItem != null && woolItem.itemID == "animal_wool", msg);
                    Assert("Sheep marked isSheared=true after shearing", sheepRec.isSheared && !sheepRec.hasReadyProduct);
                }

                // 3. Petting starter Chicken increases friendship
                var chickenRec = mgr.Animals.FirstOrDefault(a => a.SpeciesId == AnimalSpeciesId.WhiteChicken);
                if (chickenRec != null)
                {
                    int fBefore = chickenRec.friendship;
                    bool ok = mgr.InteractWithAnimal(chickenRec, player, out string msg, out bool harvested, out _);
                    Assert("Petting Chicken succeeded & raised friendship", ok && !harvested && chickenRec.pettedToday && chickenRec.friendship > fBefore, msg);
                }

                // 4. Feed Trough Hay deposit
                var hayItem = mgr.Database.hayItem;
                int troughBefore = mgr.State.troughHayCount;
                player.Inventory.AddItem(hayItem, 5);
                int haySlot = FindSlot(player.Inventory, hayItem);
                if (haySlot >= 0 && player.Hotbar != null) player.Hotbar.SelectSlot(haySlot);
                bool depOk = mgr.DepositHayFromPlayer(player, out int deposited);
                Assert("Deposited 5 Hay into Feed Trough", depOk && deposited > 0 && mgr.State.troughHayCount == troughBefore + deposited);

                // 5. Open NPC Sigma Shop UI -> switch to Mua vật nuôi & Bán vật nuôi tabs!
                var sigma = FindFirstObjectByType<MerchantNPCController>();
                var shopUI = NPCShopUIController.EnsureInstance();
                Assert("NPC Sigma controller exists in Vung1", sigma != null);
                if (sigma != null)
                {
                    shopUI.OpenGeneralMerchant(sigma.shopCatalog, sigma);
                    shopUI.SwitchMode(NPCShopWindowMode.MerchantBuyAnimals, playAudio: false);
                    Assert("Sigma Shop opened MerchantBuyAnimals tab", shopUI.IsOpen && shopUI.CurrentMode == NPCShopWindowMode.MerchantBuyAnimals);
                    shopUI.SwitchMode(NPCShopWindowMode.MerchantSellAnimals, playAudio: false);
                    Assert("Sigma Shop opened MerchantSellAnimals tab", shopUI.IsOpen && shopUI.CurrentMode == NPCShopWindowMode.MerchantSellAnimals);
                    shopUI.Close();
                    Assert("Sigma Shop closed cleanly", !shopUI.IsOpen);
                }

                // 6. Buy Baby Pig with EMPTY trough -> verify unfed baby does NOT grow & shows hungry bubble!
                player.Currency.SetMoney(10000);
                int countBefore = mgr.AnimalCount;
                mgr.State.troughHayCount = 0;
                foreach (var a in mgr.Animals) a.fedToday = false;
                bool buyOk = mgr.BuyAnimal(AnimalSpeciesId.Pig, player.Currency, out string buyMsg, out var babyPig);
                Assert("Bought Baby Pig from Sigma (empty trough)", buyOk && babyPig != null && mgr.AnimalCount == countBefore + 1, buyMsg);
                Assert("Gold deducted accurately (-4500G)", player.Currency.Money == 5500, $"money={player.Currency.Money}");
                var babyPigEntity = babyPig != null ? mgr.GetLiveEntity(babyPig.uid) : null;
                Assert("Live Pig entity spawned in pasture & shows Hungry bubble when trough empty",
                    babyPigEntity != null && !babyPig.fedToday && babyPigEntity.IsShowingHungryBubble);

                // 6b. Advance 1 day while UNFED -> Baby Pig stays age 0, Sheep stays sheared, no new ground drops!
                int dropsBeforeUnfed = FindObjectsByType<Collectable>(FindObjectsSortMode.None).Length;
                var clock = FarmGameTime.Instance;
                Assert("FarmGameTime available", clock != null);
                if (clock != null)
                {
                    clock.AdvanceToNextMorning();
                }
                yield return null;
                int dropsAfterUnfed = FindObjectsByType<Collectable>(FindObjectsSortMode.None).Length;
                Assert("Unfed Baby Pig did NOT grow overnight (age=0)", babyPig != null && babyPig.ageDays == 0, $"age={babyPig?.ageDays}");
                Assert("Unfed sheared Sheep did NOT regrow wool", sheepRec != null && sheepRec.isSheared && !sheepRec.hasReadyProduct);
                Assert("Unfed animals spawned ZERO ground drops (no eggs/truffles)", dropsAfterUnfed == dropsBeforeUnfed, $"before={dropsBeforeUnfed}, after={dropsAfterUnfed}");

                // 6c. Hand-feed Baby Pig directly with Hay -> fedToday=true & Hungry bubble disappears!
                player.Inventory.AddItem(hayItem, 2);
                int handHaySlot = FindSlot(player.Inventory, hayItem);
                if (handHaySlot >= 0 && handHaySlot < 7 && player.Hotbar != null) player.Hotbar.SelectSlot(handHaySlot);
                bool handFeedOk = mgr.InteractWithAnimal(babyPig, player, out string handFeedMsg, out _, out _);
                babyPigEntity?.RefreshVisualState();
                Assert("Hand-feeding Baby Pig succeeded & cleared Hungry bubble",
                    handFeedOk && babyPig.fedToday && (babyPigEntity == null || !babyPigEntity.IsShowingHungryBubble), handFeedMsg);

                // 7. Advance 4 fed days -> Baby Pig matures & drops Truffle; Chickens drop Eggs; Sheep regrows Wool!
                int dropsBefore = FindObjectsByType<Collectable>(FindObjectsSortMode.None).Length;
                if (clock != null)
                {
                    for (int d = 0; d < 4; d++)
                    {
                        mgr.State.troughHayCount = 12; // Keep trough stocked across 4 days
                        clock.AdvanceToNextMorning();
                    }
                }
                yield return null;

                Assert("Baby Pig grew into Adult after 4 fed days", babyPig != null && babyPig.ageDays >= 4, $"age={babyPig?.ageDays}");
                Assert("Sheep regrew wool (isSheared=false, hasReadyProduct=true)", sheepRec != null && !sheepRec.isSheared && sheepRec.hasReadyProduct);
                var dropsAfter = FindObjectsByType<Collectable>(FindObjectsSortMode.None);
                bool hasEggOrTruffle = dropsAfter.Any(c => c.Item != null && (c.Item.itemID.StartsWith("animal_egg") || c.Item.itemID == "animal_truffle"));
                Assert("Ground products (Eggs / Truffle) spawned on pasture after advancing fed days", dropsAfter.Length > dropsBefore && hasEggOrTruffle);

                // 7b. Save & Reload on Day 6+ must NOT advance animals by an extra day or reset fedToday!
                int pigAgeBeforeReload = babyPig.ageDays;
                int troughBeforeReload = mgr.State.troughHayCount;
                bool pigFedBeforeReload = babyPig.fedToday;
                Assert("SaveNow succeeds before ReloadSavedGame test", player.SaveNow(showToast: false));
                Assert("ReloadSavedGame succeeds cleanly", player.ReloadSavedGame());
                var pigAfterReload = mgr.Animals.FirstOrDefault(a => a.uid == babyPig.uid);
                Assert("ReloadSavedGame did NOT spuriously advance day or consume hay",
                    pigAfterReload != null && pigAfterReload.ageDays == pigAgeBeforeReload &&
                    pigAfterReload.fedToday == pigFedBeforeReload && mgr.State.troughHayCount == troughBeforeReload,
                    $"age={pigAfterReload?.ageDays}/{pigAgeBeforeReload}, hay={mgr.State.troughHayCount}/{troughBeforeReload}");

                // 8. Sell the Pig back to Sigma
                int moneyBeforeSellAnimal = player.Currency.Money;
                bool sellAnimalOk = mgr.SellAnimal(babyPig.uid, player.Currency, out string sellAnimalMsg, out int earnedAnimalGold);
                Assert("Sold Pig back to Sigma & received gold", sellAnimalOk && earnedAnimalGold > 0 && player.Currency.Money == moneyBeforeSellAnimal + earnedAnimalGold && mgr.AnimalCount == countBefore, sellAnimalMsg);
                Assert("Sold Pig live entity removed", mgr.GetLiveEntity(babyPig.uid) == null);

                // 9. Sell harvested Wool to Sigma via ShopTransactionService
                var sigmaCatalog = Resources.Load<ShopCatalogData>("NPCShop/GeneralMerchantCatalog");
                int woolSlot = FindSlot(player.Inventory, woolItem);
                int moneyBeforeSellWool = player.Currency.Money;
                var sellWoolRes = ShopTransactionService.ExecuteSellSlot(player.Inventory, player.Currency, sigmaCatalog, woolSlot, 1, hourOverride: 12);
                Assert("Sold harvested Wool to Sigma", sellWoolRes.Valid && player.Currency.Money > moneyBeforeSellWool, sellWoolRes.Message);

                if (fail == 0)
                    Debug.Log($"[AnimalPlayModeTest] ALL {pass} PLAYMODE E2E CHECKS PASSED (0 failures)!");
                else
                    Debug.LogError($"[AnimalPlayModeTest] FAILED: {fail} failures, {pass} passed.");
            }
            finally
            {
                DungeonSaveStore.PathOverride = prevOverride;
                if (File.Exists(tempSave)) File.Delete(tempSave);
                if (File.Exists(tempSave + ".bak")) File.Delete(tempSave + ".bak");
                Destroy(gameObject);
            }
        }

        private static int FindSlot(Inventory inv, ItemData item)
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
