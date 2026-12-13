using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarmDungeon;
using FarmGame.Crafting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace FarmGame.EditorTools
{
    /// <summary>
    /// Idempotent Editor Builder for the Smelting Furnace (Craftables._9) and Cooking Oven (Craftables._17) system.
    /// Extracts exact sprites from Craftables..png and springobjects..png, creates 16 edible cooked dishes +
    /// Refined Quartz ItemData assets, builds Resources/CraftingStationDatabase.asset, registers all items in
    /// DungeonContent, and wires both outdoor & indoor stations into Assets/Vung1.unity.
    /// </summary>
    [InitializeOnLoad]
    public static class CraftingStationBuilder
    {
        private const string CraftablesPath = "Assets/Titemap/Stardew valley/TileSheets/Craftables..png";
        private const string SpringObjectsPath = "Assets/Titemap/Stardew valley/Maps/springobjects..png";
        private const string SoftCirclePath = "Assets/Art/Farmhouse/soft_circle.png";

        private const string ArtDir = "Assets/Art/Crafting";
        private const string FoodArtDir = "Assets/Art/Crafting/Food";
        private const string DataDir = "Assets/Data/Crafting";
        private const string PrefabsDir = "Assets/Prefabs/Crafting";
        private const string DatabasePath = "Assets/Resources/CraftingStationDatabase.asset";
        private const string DungeonContentPath = "Assets/Resources/DungeonContent.asset";
        private const string Vung1ScenePath = "Assets/Vung1.unity";

        static CraftingStationBuilder()
        {
            EditorApplication.delayCall += TryAutoBuildOnce;
        }

        private static void TryAutoBuildOnce()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (File.Exists(DatabasePath)) return;
            var activeScene = EditorSceneManager.GetActiveScene();
            if (activeScene.isDirty)
            {
                Debug.LogWarning("[CraftingStationBuilder] Active scene has unsaved changes. Save your scene and run Tools -> Farm Game -> Build Smelting & Cooking System.");
                return;
            }
            string prevScenePath = activeScene.path;
            try
            {
                BuildAll();
                CraftingStationVerifier.RunAllChecks();
                if (!string.IsNullOrEmpty(prevScenePath) && prevScenePath != Vung1ScenePath && File.Exists(prevScenePath))
                    EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        private readonly struct DishSpec
        {
            public readonly string Id;
            public readonly string Name;
            public readonly string Desc;
            public readonly int SpringObjectId;
            public readonly int SellPrice;
            public readonly int RestoreHp;
            public readonly int RestoreEnergy;
            public readonly CookingRecipeCategory Category;
            public readonly (string itemId, int amount)[] Ingredients;

            public DishSpec(
                string id, string name, string desc, int springObjectId,
                int sellPrice, int restoreHp, int restoreEnergy,
                CookingRecipeCategory category,
                params (string itemId, int amount)[] ingredients)
            {
                Id = id;
                Name = name;
                Desc = desc;
                SpringObjectId = springObjectId;
                SellPrice = sellPrice;
                RestoreHp = restoreHp;
                RestoreEnergy = restoreEnergy;
                Category = category;
                Ingredients = ingredients;
            }
        }

        [MenuItem("Tools/Farm Game/Build Smelting & Cooking System")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Stop Play Mode before running Build Smelting & Cooking System.");

            Directory.CreateDirectory(ArtDir);
            Directory.CreateDirectory(FoodArtDir);
            Directory.CreateDirectory(DataDir);
            Directory.CreateDirectory(PrefabsDir);
            Directory.CreateDirectory("Assets/Resources");

            var craftablesRaw = LoadRawTexture(CraftablesPath);
            var springRaw = LoadRawTexture(SpringObjectsPath);

            try
            {
                // 1. Extract exact Craftables._9 (Smelting Furnace) + lit furnace + Craftables._17 (Cooking Oven)
                var furnaceIdle = ExtractNamedSubSpriteOrFallback(
                    craftablesRaw, CraftablesPath, "Craftables._9",
                    fallbackRectUnityBL: new Rect(79, 671, 17, 30),
                    outPath: $"{ArtDir}/smelting_furnace_idle.png", ppu: 16f, pivot: new Vector2(0.5f, 0.18f));

                var furnaceLit = ExtractTopLeftRect(
                    craftablesRaw, 96, 32, 16, 32,
                    outPath: $"{ArtDir}/smelting_furnace_lit.png", ppu: 16f, pivot: new Vector2(0.5f, 0.18f));

                var cookingOven = ExtractNamedSubSpriteOrFallback(
                    craftablesRaw, CraftablesPath, "Craftables._17",
                    fallbackRectUnityBL: new Rect(15, 607, 17, 27),
                    outPath: $"{ArtDir}/cooking_oven.png", ppu: 16f, pivot: new Vector2(0.5f, 0.18f));

                // 2. Create Refined Quartz ItemData (SpringObjects #338)
                var refinedQuartzIcon = ExtractSpringObject(springRaw, $"{ArtDir}/bar_refined_quartz.png", 338);
                var refinedQuartz = CreateOrUpdateItem(
                    assetPath: $"{DataDir}/bar_refined_quartz.asset",
                    itemId: "bar_refined_quartz",
                    itemName: "Thạch anh tinh luyện",
                    description: "Thạch anh được nung trong lò rèn thành thỏi trong suốt có giá trị cao.",
                    icon: refinedQuartzIcon,
                    buyPrice: 240,
                    sellPrice: 120,
                    group: ShopItemGroup.MetalBar,
                    isEdible: false,
                    restoreHp: 0,
                    restoreEnergy: 0);

                // 3. Create 16 Cooked Dish ItemData assets from springobjects..png
                var dishSpecs = GetDishSpecs();
                var createdItems = new List<ItemData> { refinedQuartz };
                var dishItems = new Dictionary<string, ItemData>(StringComparer.Ordinal);

                foreach (var spec in dishSpecs)
                {
                    var icon = ExtractSpringObject(springRaw, $"{FoodArtDir}/{spec.Id}.png", spec.SpringObjectId);
                    var item = CreateOrUpdateItem(
                        assetPath: $"{DataDir}/{spec.Id}.asset",
                        itemId: spec.Id,
                        itemName: spec.Name,
                        description: spec.Desc,
                        icon: icon,
                        buyPrice: spec.SellPrice * 2,
                        sellPrice: spec.SellPrice,
                        group: ShopItemGroup.Food,
                        isEdible: true,
                        restoreHp: spec.RestoreHp,
                        restoreEnergy: spec.RestoreEnergy);
                    createdItems.Add(item);
                    dishItems[spec.Id] = item;
                }

                // 4. Register all new ItemData assets in DungeonContent.itemCatalog
                var content = AssetDatabase.LoadAssetAtPath<DungeonContent>(DungeonContentPath);
                if (content == null)
                    throw new InvalidOperationException($"Missing {DungeonContentPath}");
                RegisterItemsInDungeonContent(content, createdItems);

                // 5. Build CraftingStationDatabase ScriptableObject in Resources
                var db = AssetDatabase.LoadAssetAtPath<CraftingStationDatabase>(DatabasePath);
                if (db == null)
                {
                    db = ScriptableObject.CreateInstance<CraftingStationDatabase>();
                    AssetDatabase.CreateAsset(db, DatabasePath);
                }

                db.furnaceIdleSprite = furnaceIdle;
                db.furnaceLitSprite = furnaceLit;
                db.cookingOvenSprite = cookingOven;
                db.glowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SoftCirclePath);

                db.smeltingRecipes = BuildSmeltingRecipes(content, refinedQuartz);
                db.cookingRecipes = BuildCookingRecipes(content, dishSpecs, dishItems);
                EditorUtility.SetDirty(db);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                // 6. Wire outdoor & indoor stations into Vung1.unity and save Prefabs
                WireStationsIntoVung1(db);

                AssetDatabase.SaveAssets();
                Debug.Log($"[CraftingStationBuilder] PASS: Built {db.smeltingRecipes.Count} smelting recipes, {db.cookingRecipes.Count} cooking dishes, Craftables._9 & Craftables._17 stations in Vung1.unity.");
            }
            finally
            {
                if (craftablesRaw != null) Object.DestroyImmediate(craftablesRaw);
                if (springRaw != null) Object.DestroyImmediate(springRaw);
            }
        }

        private static DishSpec[] GetDishSpecs() => new[]
        {
            new DishSpec("food_bread", "Bánh mì nướng",
                "Ổ bánh mì vàng rụm thơm mùi lúa mì mới nướng. Dễ làm và rất tiện mang vào hầm ngục.",
                216, 115, 25, 55, CookingRecipeCategory.Crops, ("wheat", 2)),

            new DishSpec("food_fried_egg", "Trứng ốp la",
                "Trứng gà chiên lòng đào nóng hổi, hồi nhanh thể lực buổi sáng.",
                194, 75, 30, 60, CookingRecipeCategory.Ranching, ("animal_egg_white", 1)),

            new DishSpec("food_parsnip_soup", "Súp củ cải vàng",
                "Bát súp củ cải vàng nấu cùng sữa tươi ấm bụng và bổ dưỡng.",
                199, 235, 45, 95, CookingRecipeCategory.Crops, ("parsnip", 1), ("animal_milk", 1)),

            new DishSpec("food_hashbrowns", "Khoai tây chiên giòn",
                "Khoai tây bào áp chảo giòn rụm, cung cấp nguồn năng lượng bền bỉ.",
                210, 250, 45, 100, CookingRecipeCategory.Crops, ("potato", 2)),

            new DishSpec("food_salad", "Salad nông trại",
                "Rau cải xoăn, củ cải đỏ và cà chua tươi trộn giòn mát.",
                196, 440, 55, 120, CookingRecipeCategory.Crops, ("kale", 1), ("radish", 1), ("tomato", 1)),

            new DishSpec("food_omelet", "Trứng cuộn sữa",
                "Trứng gà nâu đánh bông cùng sữa bò, mềm mịn béo ngậy.",
                195, 245, 50, 110, CookingRecipeCategory.Ranching, ("animal_egg_brown", 1), ("animal_milk", 1)),

            new DishSpec("food_pancakes", "Bánh kếp sữa tươi",
                "Chồng bánh kếp xốp mềm nướng vàng từ lúa mì, trứng và sữa bò.",
                211, 295, 55, 130, CookingRecipeCategory.Ranching, ("wheat", 1), ("animal_egg_white", 1), ("animal_milk", 1)),

            new DishSpec("food_spaghetti", "Mì Ý sốt cà chua",
                "Sợi mì lúa mì quyện nước sốt cà chua chín đỏ đậm đà.",
                224, 265, 50, 110, CookingRecipeCategory.Crops, ("wheat", 1), ("tomato", 2)),

            new DishSpec("food_baked_fish", "Cá nướng thảo mộc",
                "Cá thái dương nướng lửa hồng kèm cà rốt ngọt thanh.",
                198, 165, 45, 90, CookingRecipeCategory.Seafood, ("fish_sunfish", 1), ("carrot", 1)),

            new DishSpec("food_sashimi", "Sashimi cá tươi",
                "Cá chép thái lát mỏng cuốn rong biển thanh mát, dễ chế biến.",
                227, 105, 40, 80, CookingRecipeCategory.Seafood, ("fish_carp", 1), ("fish_seaweed", 1)),

            new DishSpec("food_fried_calamari", "Mực chiên giòn",
                "Mực ống tẩm bột lúa mì chiên vàng giòn rụm, bán rất được giá.",
                202, 245, 55, 105, CookingRecipeCategory.Seafood, ("seafood_squid", 1), ("wheat", 1)),

            new DishSpec("food_blueberry_tart", "Bánh tart việt quất",
                "Chiếc bánh tart ngọt thanh phủ đầy việt quất chín mọng.",
                234, 290, 60, 135, CookingRecipeCategory.Crops, ("blueberry", 2), ("wheat", 1), ("animal_egg_white", 1)),

            new DishSpec("food_pumpkin_soup", "Súp bí ngô kem béo",
                "Món súp bí ngô hầm sữa thượng hạng giúp hồi phục mạnh mẽ trong mỏ sâu.",
                236, 620, 80, 180, CookingRecipeCategory.DungeonFeast, ("pumpkin", 1), ("animal_milk", 1)),

            new DishSpec("food_salmon_dinner", "Cá hồi áp chảo",
                "Cá hồi nướng da giòn ăn kèm cải xoăn và cà rốt bổ dưỡng.",
                212, 430, 75, 160, CookingRecipeCategory.Seafood, ("fish_salmon", 1), ("kale", 1), ("carrot", 1)),

            new DishSpec("food_survival_burger", "Burger thám hiểm",
                "Khẩu phần chiến đấu lý tưởng cho thợ mỏ khi chinh phục các tầng sâu hầm ngục.",
                241, 560, 90, 190, CookingRecipeCategory.DungeonFeast, ("wheat", 1), ("carrot", 1), ("cabbage", 1), ("animal_egg_white", 1)),

            new DishSpec("food_super_meal", "Đại tiệc hầm ngục",
                "Món ăn đỉnh cao từ nấm Truffle và rau củ thượng hạng — hồi tối đa Máu và Thể lực!",
                237, 1380, 100, 270, CookingRecipeCategory.DungeonFeast, ("cauliflower", 1), ("beetroot", 1), ("cranberry", 1), ("animal_truffle", 1))
        };

        private static List<CraftingRecipeEntry> BuildSmeltingRecipes(DungeonContent content, ItemData refinedQuartz)
        {
            ItemData Req(string id)
            {
                var found = content.FindItem(id);
                if (found == null)
                    throw new InvalidOperationException($"[CraftingStationBuilder] Required item '{id}' not found in DungeonContent!");
                return found;
            }

            var coal = Req("overhaul_coal");

            CraftingRecipeEntry Make(string id, string name, string desc, ItemData output, int outAmt, int minutes, params (ItemData item, int amount)[] ings)
            {
                var entry = new CraftingRecipeEntry
                {
                    recipeId = id,
                    stationKind = CraftingStationKind.SmeltingFurnace,
                    displayName = name,
                    description = desc,
                    outputItem = output,
                    outputAmount = outAmt,
                    processGameMinutes = minutes,
                    ingredients = new List<CraftingIngredient>()
                };
                foreach (var (item, amount) in ings)
                    entry.ingredients.Add(new CraftingIngredient { item = item, amount = amount });
                return entry;
            }

            return new List<CraftingRecipeEntry>
            {
                Make("smelt_copper_bar", "Thỏi Đồng",
                    "Nung nóng 5 Quặng Đồng cùng 1 Than đá để đúc thành 1 Thỏi Đồng nguyên chất.",
                    Req("bar_copper"), 1, 15, (Req("snowhex_copper_ore"), 5), (coal, 1)),

                Make("smelt_iron_bar", "Thỏi Sắt",
                    "Tinh luyện 5 Quặng Bạc với Than đá tạo thành 1 Thỏi Sắt/Thép cứng cáp để nâng cấp công cụ.",
                    Req("bar_iron"), 1, 25, (Req("snowhex_silver_ore"), 5), (coal, 1)),

                Make("smelt_gold_bar", "Thỏi Vàng",
                    "Nung chảy 5 Quặng Vàng ở nhiệt độ cao để đúc 1 Thỏi Vàng ròng.",
                    Req("bar_gold"), 1, 35, (Req("snowhex_gold_ore"), 5), (coal, 1)),

                Make("smelt_iridium_diamond", "Thỏi Iridium (Kim Cương)",
                    "Luyện 5 Quặng Kim Cương với Than đá thành 1 Thỏi Iridium tối thượng.",
                    Req("bar_iridium"), 1, 50, (Req("snowhex_diamond_ore"), 5), (coal, 1)),

                Make("smelt_iridium_crimson", "Thỏi Iridium (Huyết Thạch)",
                    "Nung 3 Quặng Huyết Thạch tầng sâu cùng Than đá thu được ngay 2 Thỏi Iridium!",
                    Req("bar_iridium"), 2, 60, (Req("snowhex_crimson_ore"), 3), (coal, 1)),

                Make("smelt_refined_quartz", "Thạch anh tinh luyện",
                    "Nung chảy Thạch anh mỏ đá thành Thạch anh tinh luyện giá trị cao.",
                    refinedQuartz, 1, 20, (Req("overhaul_quartz"), 1), (coal, 1)),

                Make("smelt_charcoal", "Than củi (Đốt gỗ)",
                    "Đốt 10 Gỗ trong lò kín để tự chế tạo Than đá khi bạn cần thêm nhiên liệu nung quặng.",
                    coal, 1, 15, (Req("snowhex_wood"), 10))
            };
        }

        private static List<CraftingRecipeEntry> BuildCookingRecipes(
            DungeonContent content, DishSpec[] specs, Dictionary<string, ItemData> dishItems)
        {
            var list = new List<CraftingRecipeEntry>(specs.Length);
            foreach (var spec in specs)
            {
                var entry = new CraftingRecipeEntry
                {
                    recipeId = "cook_" + spec.Id,
                    stationKind = CraftingStationKind.CookingOven,
                    cookingCategory = spec.Category,
                    displayName = spec.Name,
                    description = spec.Desc,
                    outputItem = dishItems[spec.Id],
                    outputAmount = 1,
                    processGameMinutes = 0,
                    ingredients = new List<CraftingIngredient>()
                };

                foreach (var (itemId, amount) in spec.Ingredients)
                {
                    var ingItem = content.FindItem(itemId);
                    if (ingItem == null)
                        throw new InvalidOperationException($"[CraftingStationBuilder] Cooking ingredient '{itemId}' not found in DungeonContent for dish '{spec.Id}'!");
                    entry.ingredients.Add(new CraftingIngredient { item = ingItem, amount = amount });
                }
                list.Add(entry);
            }
            return list;
        }

        private static void WireStationsIntoVung1(CraftingStationDatabase db)
        {
            var scene = EditorSceneManager.OpenScene(Vung1ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
                throw new InvalidOperationException($"Failed to open {Vung1ScenePath}");

            // Remove previous outdoor container for idempotency
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "CraftingStations_Outdoor")
                    Object.DestroyImmediate(root);
            }

            var container = new GameObject("CraftingStations_Outdoor");

            // 1. Outdoor Smelting Furnace (Craftables._9) right beside NPC Blacksmith ("Cô gái bán than!") on Workshop Plaza
            var furnacePos = new Vector3(29.1f, -1.6f, 0f);
            var furnaceGo = CreateStationObject(
                "SmeltingFurnace_Outdoor",
                container.transform,
                furnacePos,
                stationId: "smelting_furnace_outdoor",
                kind: CraftingStationKind.SmeltingFurnace,
                sprite: db.furnaceIdleSprite,
                glowSprite: db.glowSprite,
                glowColor: new Color(1f, 0.44f, 0.12f, 0.28f),
                requiresInside: false);

            // 2. Outdoor Cooking Oven (Craftables._17) right beside NPC Sigma on the same Workshop/Market Plaza
            var ovenPos = new Vector3(21.1f, -1.6f, 0f);
            var ovenGo = CreateStationObject(
                "CookingOven_Outdoor",
                container.transform,
                ovenPos,
                stationId: "cooking_oven_outdoor",
                kind: CraftingStationKind.CookingOven,
                sprite: db.cookingOvenSprite,
                glowSprite: db.glowSprite,
                glowColor: new Color(1f, 0.68f, 0.22f, 0.18f),
                requiresInside: false);

            // Save reusable prefabs
            PrefabUtility.SaveAsPrefabAsset(furnaceGo, $"{PrefabsDir}/SmeltingFurnace.prefab");
            PrefabUtility.SaveAsPrefabAsset(ovenGo, $"{PrefabsDir}/CookingOven.prefab");

            // 3. Also upgrade the existing decorative StorageFurnace inside PlayerFarmhouse so it works too!
            var storageFurnace = GameObject.Find("PlayerFarmhouse/Interior/Room_Storage/StorageFurnace");
            if (storageFurnace != null)
            {
                var sr = storageFurnace.GetComponent<SpriteRenderer>();
                if (sr != null && db.furnaceIdleSprite != null)
                    sr.sprite = db.furnaceIdleSprite;

                var interact = storageFurnace.GetComponent<CraftingStationInteractable>();
                if (interact == null) interact = storageFurnace.AddComponent<CraftingStationInteractable>();
                interact.stationId = "smelting_furnace_indoor";
                interact.stationKind = CraftingStationKind.SmeltingFurnace;
                interact.interactRange = 2.15f;
                interact.requiresInsideFarmhouse = true;
                interact.visualRenderer = sr;

                var glowObj = GameObject.Find("PlayerFarmhouse/Interior/Room_Storage/FurnaceGlow");
                if (glowObj != null)
                    interact.glowRenderer = glowObj.GetComponent<SpriteRenderer>();

                EditorUtility.SetDirty(storageFurnace);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static GameObject CreateStationObject(
            string name, Transform parent, Vector3 worldPos,
            string stationId, CraftingStationKind kind,
            Sprite sprite, Sprite glowSprite, Color glowColor, bool requiresInside)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = "NguoiChoi";
            sr.sortingOrder = 0;

            var sg = go.AddComponent<SortingGroup>();
            sg.sortingLayerName = "NguoiChoi";
            go.AddComponent<WorldDepthSorting>();

            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = false;
            col.size = new Vector2(0.86f, 0.56f);
            col.offset = new Vector2(0f, 0.24f);

            SpriteRenderer glowSr = null;
            if (glowSprite != null)
            {
                var glowGo = new GameObject("WarmGlow");
                glowGo.transform.SetParent(go.transform, false);
                glowGo.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                glowGo.transform.localScale = new Vector3(1.85f, 1.55f, 1f);
                glowSr = glowGo.AddComponent<SpriteRenderer>();
                glowSr.sprite = glowSprite;
                glowSr.color = glowColor;
                glowSr.sortingLayerName = "NguoiChoi";
                glowSr.sortingOrder = -1;
                glowSr.enabled = kind == CraftingStationKind.CookingOven;
            }

            var interact = go.AddComponent<CraftingStationInteractable>();
            interact.stationId = stationId;
            interact.stationKind = kind;
            interact.interactRange = 2.15f;
            interact.requiresInsideFarmhouse = requiresInside;
            interact.visualRenderer = sr;
            interact.glowRenderer = glowSr;

            return go;
        }

        // =====================================================================
        // SPRITE & ITEM HELPERS
        // =====================================================================

        private static Texture2D LoadRawTexture(string assetPath)
        {
            byte[] bytes = File.ReadAllBytes(assetPath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(bytes);
            return tex;
        }

        private static Sprite ExtractNamedSubSpriteOrFallback(
            Texture2D rawTex, string sourceAssetPath, string subSpriteName,
            Rect fallbackRectUnityBL, string outPath, float ppu, Vector2 pivot)
        {
            Rect r = fallbackRectUnityBL;
            var all = AssetDatabase.LoadAllAssetsAtPath(sourceAssetPath);
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] is Sprite s && s.name == subSpriteName)
                    {
                        r = s.rect;
                        break;
                    }
                }
            }

            int x = Mathf.Clamp(Mathf.RoundToInt(r.x), 0, rawTex.width - 1);
            int yBL = Mathf.Clamp(Mathf.RoundToInt(r.y), 0, rawTex.height - 1);
            int w = Mathf.Clamp(Mathf.RoundToInt(r.width), 1, rawTex.width - x);
            int h = Mathf.Clamp(Mathf.RoundToInt(r.height), 1, rawTex.height - yBL);

            var crop = new Texture2D(w, h, TextureFormat.RGBA32, false);
            crop.SetPixels(rawTex.GetPixels(x, yBL, w, h));
            crop.Apply();
            File.WriteAllBytes(outPath, crop.EncodeToPNG());
            Object.DestroyImmediate(crop);

            return ImportCrispSprite(outPath, ppu, pivot);
        }

        private static Sprite ExtractTopLeftRect(
            Texture2D rawTex, int x, int topY, int w, int h,
            string outPath, float ppu, Vector2 pivot)
        {
            int yBL = Mathf.Clamp(rawTex.height - topY - h, 0, rawTex.height - h);
            var crop = new Texture2D(w, h, TextureFormat.RGBA32, false);
            crop.SetPixels(rawTex.GetPixels(x, yBL, w, h));
            crop.Apply();
            File.WriteAllBytes(outPath, crop.EncodeToPNG());
            Object.DestroyImmediate(crop);

            return ImportCrispSprite(outPath, ppu, pivot);
        }

        private static Sprite ExtractSpringObject(Texture2D springRaw, string outPath, int objectId)
        {
            int col = objectId % 24;
            int row = objectId / 24;
            return ExtractTopLeftRect(springRaw, col * 16, row * 16, 16, 16, outPath, 16f, new Vector2(0.5f, 0.5f));
        }

        private static Sprite ImportCrispSprite(string assetPath, float ppu, Vector2 pivot)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = ppu;
                imp.filterMode = FilterMode.Point;
                imp.mipmapEnabled = false;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.alphaIsTransparency = true;

                var settings = new TextureImporterSettings();
                imp.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = pivot;
                settings.spriteMeshType = SpriteMeshType.FullRect;
                imp.SetTextureSettings(settings);

                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static ItemData CreateOrUpdateItem(
            string assetPath, string itemId, string itemName, string description, Sprite icon,
            int buyPrice, int sellPrice, ShopItemGroup group,
            bool isEdible, int restoreHp, int restoreEnergy)
        {
            var item = AssetDatabase.LoadAssetAtPath<ItemData>(assetPath);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemData>();
                AssetDatabase.CreateAsset(item, assetPath);
            }

            item.itemID = itemId;
            item.itemName = itemName;
            item.description = description;
            item.icon = icon;
            item.maxStack = 99;
            item.itemCategory = ItemCategory.Resource;
            item.toolType = ToolType.None;

            var so = new SerializedObject(item);
            so.FindProperty("buyPrice").intValue = buyPrice;
            so.FindProperty("sellPrice").intValue = sellPrice;
            so.FindProperty("cannotSell").boolValue = false;
            so.FindProperty("isQuestItem").boolValue = false;
            so.FindProperty("isUnique").boolValue = false;
            so.FindProperty("shopGroup").enumValueIndex = (int)group;
            so.FindProperty("isEdible").boolValue = isEdible;
            so.FindProperty("restoreHealth").intValue = restoreHp;
            so.FindProperty("restoreEnergy").intValue = restoreEnergy;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(item);
            return item;
        }

        private static void RegisterItemsInDungeonContent(DungeonContent content, List<ItemData> items)
        {
            var list = content.itemCatalog != null ? content.itemCatalog.Where(x => x != null).ToList() : new List<ItemData>();
            foreach (var item in items)
            {
                if (item == null) continue;
                if (!list.Any(x => x == item || x.itemID == item.itemID))
                    list.Add(item);
            }
            content.itemCatalog = list.ToArray();
            EditorUtility.SetDirty(content);
        }
    }
}
