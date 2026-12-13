using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarmDungeon;
using FarmGame.Animals;
using FarmGame.NPCShop;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Extracts 9 Stardew Valley farm animal species (Adult, Baby & Sheared animation frames) from
/// Assets/Titemap/Stardew valley/Animals and 14 animal products + Hay from Maps/springobjects..png,
/// builds AnimalDatabase.asset, updates NPC Sigma's GeneralMerchantCatalog, and wires Zone 4 Pasture in Vung1.unity.
/// </summary>
public static class AnimalSystemBuilder
{
    private const string AnimalsSrcDir = "Assets/Titemap/Stardew valley/Animals";
    private const string SpringObjectsPath = "Assets/Titemap/Stardew valley/Maps/springobjects..png";

    private const string ArtRoot = "Assets/Art/Animals";
    private const string ProductArtDir = ArtRoot + "/Products";
    private const string SpriteArtDir = ArtRoot + "/Sprites";
    private const string MiscArtDir = ArtRoot + "/Misc";
    private const string DataDir = "Assets/Data/Animals";
    private const string DatabasePath = "Assets/Resources/AnimalDatabase.asset";
    private const string DungeonContentPath = "Assets/Resources/DungeonContent.asset";
    private const string GeneralMerchantPath = "Assets/Resources/NPCShop/GeneralMerchantCatalog.asset";
    private const string Vung1ScenePath = "Assets/Vung1.unity";

    private static readonly string[] LegacyStaticPastureAnimals =
    {
        "Pasture_BrownCow_1",
        "Pasture_WhiteCow_1",
        "Pasture_Sheep_1",
        "Pasture_WhiteChicken_1",
        "Pasture_BrownChicken_1",
        "Pasture_Duck_1"
    };

    [MenuItem("Tools/Farm Game/Build Animal Husbandry System")]
    public static void BuildAll()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Run Build Animal Husbandry System in Edit Mode.");

        Directory.CreateDirectory(ProductArtDir);
        Directory.CreateDirectory(SpriteArtDir);
        Directory.CreateDirectory(MiscArtDir);
        Directory.CreateDirectory(DataDir);
        Directory.CreateDirectory("Assets/Resources");

        var springTex = LoadRaw(SpringObjectsPath);
        try
        {
            // 1. Extract 14 authentic Stardew animal products + Hay
            var hay = MakeProduct(springTex, "animal_hay", "Cỏ khô", "Thức ăn cho gia súc và gia cầm. Đổ vào Máng cỏ hoặc cho ăn trực tiếp.", 178, 25, 10, ShopItemGroup.Resource);
            var eggW = MakeProduct(springTex, "animal_egg_white", "Trứng trắng", "Trứng gà tươi mới đẻ mỗi sáng.", 176, 80, 50, ShopItemGroup.Food);
            var eggWL = MakeProduct(springTex, "animal_egg_white_large", "Trứng trắng lớn", "Trứng gà cỡ lớn chất lượng cao từ gà thân mật.", 174, 150, 95, ShopItemGroup.Food);
            var eggB = MakeProduct(springTex, "animal_egg_brown", "Trứng nâu", "Trứng gà nâu giàu dinh dưỡng.", 180, 80, 50, ShopItemGroup.Food);
            var eggBL = MakeProduct(springTex, "animal_egg_brown_large", "Trứng nâu lớn", "Trứng gà nâu cỡ lớn thơm béo.", 182, 150, 95, ShopItemGroup.Food);
            var duckEgg = MakeProduct(springTex, "animal_duck_egg", "Trứng vịt", "Trứng vịt béo ngậy, rất được ưa chuộng.", 442, 150, 95, ShopItemGroup.Food);
            var duckFeather = MakeProduct(springTex, "animal_duck_feather", "Lông vịt", "Lông vịt óng ánh màu xanh lục quý hiếm.", 444, 380, 250, ShopItemGroup.Resource);
            var rabbitFoot = MakeProduct(springTex, "animal_rabbit_foot", "Chân thỏ may mắn", "Vật phẩm cực kỳ hiếm rơi từ thỏ thân mật.", 446, 800, 565, ShopItemGroup.Resource);
            var milk = MakeProduct(springTex, "animal_milk", "Sữa bò", "Sữa tươi nguyên chất vắt từ bò.", 184, 200, 125, ShopItemGroup.Food);
            var milkL = MakeProduct(springTex, "animal_milk_large", "Sữa bò lớn", "Bình sữa bò lớn chất lượng thượng hạng.", 186, 300, 190, ShopItemGroup.Food);
            var goatMilk = MakeProduct(springTex, "animal_goat_milk", "Sữa dê", "Sữa dê béo ngọt giàu giá trị dinh dưỡng.", 436, 340, 225, ShopItemGroup.Food);
            var goatMilkL = MakeProduct(springTex, "animal_goat_milk_large", "Sữa dê lớn", "Bình sữa dê cỡ lớn cực kỳ đắt giá.", 438, 520, 345, ShopItemGroup.Food);
            var wool = MakeProduct(springTex, "animal_wool", "Len cừu", "Len mềm mịn xén từ cừu hoặc thu từ thỏ.", 440, 500, 340, ShopItemGroup.Resource);
            var truffle = MakeProduct(springTex, "animal_truffle", "Nấm Truffle", "Loại nấm cao cấp do lợn đào được ngoài bãi cỏ.", 430, 900, 625, ShopItemGroup.Food);

            var allProducts = new[]
            {
                hay, eggW, eggWL, eggB, eggBL, duckEgg, duckFeather,
                rabbitFoot, milk, milkL, goatMilk, goatMilkL, wool, truffle
            };

            RegisterInDungeonContent(allProducts);
            AddProductsToSigmaCatalog(hay, eggW, milk, wool);

            // 2. Build AnimalDatabase with 9 Stardew animal species
            var db = AssetDatabase.LoadAssetAtPath<AnimalDatabase>(DatabasePath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<AnimalDatabase>();
                AssetDatabase.CreateAsset(db, DatabasePath);
            }

            db.species.Clear();
            db.species.Add(BuildSpecies(AnimalSpeciesId.WhiteChicken, "Gà trắng", "Gia cầm dễ nuôi, đẻ trứng trắng đều đặn mỗi ngày.", false,
                800, 2, 1, AnimalHarvestMode.GroundDrop, "Nhặt trứng", eggW, eggWL, 0.45f,
                "White Chicken..png", "BabyWhite Chicken..png", null));

            db.species.Add(BuildSpecies(AnimalSpeciesId.BrownChicken, "Gà nâu", "Gia cầm khỏe mạnh, đẻ trứng nâu thơm ngon mỗi ngày.", false,
                800, 2, 1, AnimalHarvestMode.GroundDrop, "Nhặt trứng", eggB, eggBL, 0.45f,
                "Brown Chicken..png", "BabyBrown Chicken..png", null));

            db.species.Add(BuildSpecies(AnimalSpeciesId.Duck, "Vịt", "Đẻ trứng vịt mỗi 2 ngày và có cơ hội rớt Lông vịt quý.", false,
                1200, 3, 2, AnimalHarvestMode.GroundDrop, "Nhặt trứng", duckEgg, duckFeather, 0.35f,
                "Duck..png", null, null));

            db.species.Add(BuildSpecies(AnimalSpeciesId.Rabbit, "Thỏ", "Tạo Len mềm mỗi 2 ngày và có thể rớt Chân thỏ may mắn.", false,
                2000, 3, 2, AnimalHarvestMode.GroundDrop, "Nhặt len", wool, rabbitFoot, 0.28f,
                "Rabbit..png", "BabyRabbit..png", null));

            db.species.Add(BuildSpecies(AnimalSpeciesId.WhiteCow, "Bò trắng", "Cho Sữa bò tươi mỗi ngày. Đến gần nhấn [E] để vắt sữa.", true,
                1500, 3, 1, AnimalHarvestMode.DirectInteract, "Vắt sữa bò", milk, milkL, 0.45f,
                "White Cow..png", "BabyWhite Cow..png", null));

            db.species.Add(BuildSpecies(AnimalSpeciesId.BrownCow, "Bò nâu", "Giống bò sữa hiền lành, cho Sữa bò đều đặn mỗi ngày.", true,
                1500, 3, 1, AnimalHarvestMode.DirectInteract, "Vắt sữa bò", milk, milkL, 0.45f,
                "Brown Cow..png", "BabyBrown Cow..png", null));

            db.species.Add(BuildSpecies(AnimalSpeciesId.Goat, "Dê", "Cho Sữa dê giá trị cao mỗi 2 ngày. Nhấn [E] để vắt sữa.", true,
                2500, 3, 2, AnimalHarvestMode.DirectInteract, "Vắt sữa dê", goatMilk, goatMilkL, 0.42f,
                "Goat..png", "BabyGoat..png", null));

            db.species.Add(BuildSpecies(AnimalSpeciesId.Sheep, "Cừu", "Cho Len cừu mềm mịn mỗi 2 ngày. Nhấn [E] để xén lông!", true,
                3000, 3, 2, AnimalHarvestMode.DirectInteract, "Xén lông cừu", wool, null, 0f,
                "Sheep..png", "BabySheep..png", "ShearedSheep..png"));

            db.species.Add(BuildSpecies(AnimalSpeciesId.Pig, "Lợn", "Đào Nấm Truffle cực kỳ đắt giá ngay ngoài bãi chăn thả!", true,
                4500, 4, 1, AnimalHarvestMode.GroundDrop, "Nhặt nấm", truffle, null, 0f,
                "Pig..png", "BabyPig..png", null));

            // 3. Shared sprites & audio
            db.hayItem = hay;
            db.heartEmoteSprite = CreateHeartEmoteSprite();
            db.hungryEmoteSprite = hay.icon;
            db.troughEmptySprite = CreateTroughSprite(filled: false);
            db.troughFullSprite = CreateTroughSprite(filled: true);
            db.shadowSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/FarmRework/Props/soft_shadow.png");
            db.defaultPastureCapacity = 12;

            var content = AssetDatabase.LoadAssetAtPath<DungeonContent>(DungeonContentPath);
            if (content != null)
            {
                db.petSound = content.chestSound != null ? content.chestSound : content.hit;
                db.harvestSound = content.chestSound != null ? content.chestSound : content.hit;
                db.feedSound = content.hit;
            }
            EditorUtility.SetDirty(db);

            // 4. Upgrade Vung1.unity Zone 4 Animal Pasture
            UpgradeVung1Pasture(db);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[AnimalSystemBuilder] PASS: Built AnimalDatabase with {db.species.Count} species, {allProducts.Length} products/feed, updated NPC Sigma catalog, and upgraded Vung1 Zone 4 pasture.");
        }
        finally
        {
            if (springTex != null) Object.DestroyImmediate(springTex);
        }
    }

    private static ItemData MakeProduct(
        Texture2D springTex, string id, string name, string desc, int spriteId,
        int buyPrice, int sellPrice, ShopItemGroup group)
    {
        int col = spriteId % 24;
        int row = spriteId / 24;
        var icon = ExtractRectSprite(springTex, ProductArtDir, id, col * 16, row * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f));

        string path = $"{DataDir}/{id}.asset";
        var item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
        if (item == null)
        {
            item = ScriptableObject.CreateInstance<ItemData>();
            AssetDatabase.CreateAsset(item, path);
        }

        item.itemID = id;
        item.itemName = name;
        item.description = desc;
        item.icon = icon;
        item.maxStack = 99;
        item.itemCategory = ItemCategory.Resource;
        item.toolType = ToolType.None;

        var so = new SerializedObject(item);
        so.FindProperty("buyPrice").intValue = buyPrice;
        so.FindProperty("sellPrice").intValue = sellPrice;
        so.FindProperty("cannotSell").boolValue = false;
        so.FindProperty("shopGroup").enumValueIndex = (int)group;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(item);
        return item;
    }

    private static AnimalSpeciesConfig BuildSpecies(
        AnimalSpeciesId id, string name, string desc, bool large,
        int buyPrice, int maturityDays, int intervalDays, AnimalHarvestMode mode, string verb,
        ItemData baseProd, ItemData deluxeProd, float maxDeluxe,
        string adultSheet, string babySheet, string shearedSheet)
    {
        string prefix = id.ToString().ToLowerInvariant();
        var adultSet = ExtractAnimalSpriteSet($"{prefix}_adult", $"{AnimalsSrcDir}/{adultSheet}", large);
        var babySet = !string.IsNullOrEmpty(babySheet)
            ? ExtractAnimalSpriteSet($"{prefix}_baby", $"{AnimalsSrcDir}/{babySheet}", large)
            : new AnimalSpriteSet();
        var shearedSet = !string.IsNullOrEmpty(shearedSheet)
            ? ExtractAnimalSpriteSet($"{prefix}_sheared", $"{AnimalsSrcDir}/{shearedSheet}", large)
            : new AnimalSpriteSet();

        return new AnimalSpeciesConfig
        {
            species = id,
            displayName = name,
            description = desc,
            isLargeAnimal = large,
            buyPrice = buyPrice,
            maturityDays = maturityDays,
            produceIntervalDays = intervalDays,
            harvestMode = mode,
            harvestActionVerb = verb,
            baseProduct = baseProd,
            deluxeProduct = deluxeProd,
            maxDeluxeChance = maxDeluxe,
            icon = adultSet.walkSide != null && adultSet.walkSide.Length > 0 && adultSet.walkSide[0] != null
                ? adultSet.walkSide[0]
                : adultSet.walkDown[0],
            adultSprites = adultSet,
            babySprites = babySet,
            shearedSprites = shearedSet
        };
    }

    private static AnimalSpriteSet ExtractAnimalSpriteSet(string prefix, string sheetPath, bool large)
    {
        var tex = LoadRaw(sheetPath);
        try
        {
            int frameSize = large ? 32 : 16;
            float ppu = large ? 22f : 16f;
            Vector2 pivot = new Vector2(0.5f, 0.14f);

            var set = new AnimalSpriteSet();
            for (int c = 0; c < 4; c++)
            {
                set.walkDown[c] = ExtractRectSprite(tex, SpriteArtDir, $"{prefix}_down_{c}", c * frameSize, 0 * frameSize, frameSize, frameSize, ppu, pivot);
                set.walkSide[c] = ExtractRectSprite(tex, SpriteArtDir, $"{prefix}_side_{c}", c * frameSize, 1 * frameSize, frameSize, frameSize, ppu, pivot);
                set.walkUp[c] = ExtractRectSprite(tex, SpriteArtDir, $"{prefix}_up_{c}", c * frameSize, 2 * frameSize, frameSize, frameSize, ppu, pivot);
            }

            int sleepRow = large ? 3 : 4;
            int eatRow = large ? 4 : 6;
            int eatColStart = large ? 2 : 0;
            for (int c = 0; c < 2; c++)
            {
                set.sleep[c] = ExtractRectSprite(tex, SpriteArtDir, $"{prefix}_sleep_{c}", c * frameSize, sleepRow * frameSize, frameSize, frameSize, ppu, pivot);
                set.eat[c] = ExtractRectSprite(tex, SpriteArtDir, $"{prefix}_eat_{c}", (eatColStart + c) * frameSize, eatRow * frameSize, frameSize, frameSize, ppu, pivot);
            }

            return set;
        }
        finally
        {
            Object.DestroyImmediate(tex);
        }
    }

    private static void RegisterInDungeonContent(params ItemData[] items)
    {
        var content = AssetDatabase.LoadAssetAtPath<DungeonContent>(DungeonContentPath);
        if (content == null) return;
        var list = content.itemCatalog != null ? content.itemCatalog.Where(x => x != null).ToList() : new List<ItemData>();
        foreach (var it in items)
        {
            if (it == null) continue;
            if (!list.Any(x => x == it || string.Equals(x.itemID, it.itemID, StringComparison.Ordinal)))
                list.Add(it);
        }
        content.itemCatalog = list.ToArray();
        EditorUtility.SetDirty(content);
    }

    private static void AddProductsToSigmaCatalog(params ItemData[] itemsToSellAtSigma)
    {
        var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalogData>(GeneralMerchantPath);
        if (catalog == null) return;
        catalog.products ??= new List<ShopCatalogEntry>();

        foreach (var item in itemsToSellAtSigma)
        {
            if (item == null) continue;
            bool exists = catalog.products.Any(e => e != null && e.item != null &&
                (e.item == item || string.Equals(e.item.itemID, item.itemID, StringComparison.Ordinal)));
            if (!exists)
            {
                catalog.products.Add(new ShopCatalogEntry
                {
                    item = item,
                    categoryOverride = ShopItemGroup.Auto,
                    buyPriceOverride = 0,
                    seasonRestricted = false,
                    active = true
                });
            }
        }
        EditorUtility.SetDirty(catalog);
    }

    private static void UpgradeVung1Pasture(AnimalDatabase db)
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.path != Vung1ScenePath)
            scene = EditorSceneManager.OpenScene(Vung1ScenePath, OpenSceneMode.Single);

        // 1. Remove old static decorative animal props from Zone 4 Pasture so live animals roam cleanly
        foreach (var staticName in LegacyStaticPastureAnimals)
        {
            var old = GameObject.Find(staticName);
            if (old != null) Object.DestroyImmediate(old);
        }

        // 2. Ensure interactive FarmFeedTrough exists inside Zone 4 Pasture (between Barn & Coop)
        var troughGo = GameObject.Find("PastureFeedTrough");
        if (troughGo == null)
            troughGo = new GameObject("PastureFeedTrough");

        var buildingsRoot = GameObject.Find("FarmLandscape/Buildings");
        if (buildingsRoot != null)
            troughGo.transform.SetParent(buildingsRoot.transform, true);

        troughGo.transform.position = new Vector3(32.6f, 5.25f, 0f);
        troughGo.transform.localScale = Vector3.one;

        var sg = troughGo.GetComponent<SortingGroup>();
        if (sg == null) sg = troughGo.AddComponent<SortingGroup>();
        sg.sortingLayerName = "NguoiChoi";
        if (troughGo.GetComponent<WorldDepthSorting>() == null)
            troughGo.AddComponent<WorldDepthSorting>();

        var col = troughGo.GetComponent<BoxCollider2D>();
        if (col == null) col = troughGo.AddComponent<BoxCollider2D>();
        col.isTrigger = false;
        col.size = new Vector2(1.75f, 0.55f);
        col.offset = new Vector2(0f, 0.25f);

        var visTr = troughGo.transform.Find("Visual");
        GameObject visGo = visTr != null ? visTr.gameObject : new GameObject("Visual");
        visGo.transform.SetParent(troughGo.transform, false);
        visGo.transform.localPosition = Vector3.zero;
        var sr = visGo.GetComponent<SpriteRenderer>();
        if (sr == null) sr = visGo.AddComponent<SpriteRenderer>();
        sr.sprite = db.troughFullSprite;
        sr.sortingLayerName = "NguoiChoi";
        sr.sortingOrder = 0;

        var trough = troughGo.GetComponent<FarmFeedTrough>();
        if (trough == null) trough = troughGo.AddComponent<FarmFeedTrough>();
        trough.visualRenderer = sr;
        trough.database = db;
        EditorUtility.SetDirty(trough);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static Sprite CreateHeartEmoteSprite()
    {
        string[] pattern =
        {
            "..##.##..",
            ".#######.",
            "#########",
            "#########",
            ".#######.",
            "..#####..",
            "...###...",
            "....#...."
        };
        int w = 9, h = 8;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color fill = new Color(0.95f, 0.22f, 0.30f, 1f);
        Color hi = new Color(1f, 0.62f, 0.66f, 1f);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                char ch = pattern[h - 1 - y][x];
                if (ch == '#')
                    tex.SetPixel(x, y, (x == 2 && y == 5) || (x == 3 && y == 6) ? hi : fill);
                else
                    tex.SetPixel(x, y, Color.clear);
            }
        }
        tex.Apply();
        return SaveGeneratedSprite(tex, MiscArtDir, "emote_heart", 16f, new Vector2(0.5f, 0.5f));
    }

    private static Sprite CreateTroughSprite(bool filled)
    {
        int w = 32, h = 16;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color outline = new Color(0.24f, 0.14f, 0.06f, 1f);
        Color woodDark = new Color(0.48f, 0.29f, 0.13f, 1f);
        Color woodMid = new Color(0.66f, 0.42f, 0.20f, 1f);
        Color woodHi = new Color(0.78f, 0.54f, 0.28f, 1f);
        Color insideDark = new Color(0.32f, 0.19f, 0.09f, 1f);
        Color hayGold = new Color(0.92f, 0.74f, 0.22f, 1f);
        Color hayHi = new Color(0.99f, 0.88f, 0.42f, 1f);
        Color hayShade = new Color(0.74f, 0.52f, 0.14f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = Color.clear;
                if (y >= 1 && y <= 11 && x >= 1 && x <= 30)
                {
                    if (y == 1 || y == 11 || x == 1 || x == 30) c = outline;
                    else if (y == 2 || y == 3) c = woodDark;
                    else if (y == 4 || y == 5) c = (x % 6 == 0) ? woodDark : woodMid;
                    else if (y == 6) c = woodHi;
                    else if (y == 7) c = outline;
                    else c = insideDark;
                }
                if (filled && y >= 8 && y <= 13 && x >= 3 && x <= 28)
                {
                    int wave = ((x * 7 + y * 13) % 5);
                    if (y <= 10 || (y == 11 && wave > 0) || (y == 12 && wave > 2) || (y == 13 && wave == 4))
                        c = wave == 4 ? hayHi : (wave == 1 ? hayShade : hayGold);
                }
                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply();
        return SaveGeneratedSprite(tex, MiscArtDir, filled ? "feed_trough_full" : "feed_trough_empty", 16f, new Vector2(0.5f, 0.15f));
    }

    private static Texture2D LoadRaw(string assetPath)
    {
        string full = Path.GetFullPath(assetPath);
        if (!File.Exists(full))
            throw new FileNotFoundException($"Missing Stardew source sheet: {assetPath}", full);
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(full));
        return tex;
    }

    private static Sprite ExtractRectSprite(Texture2D src, string outDir, string name, int x, int topY, int w, int h, float ppu, Vector2 pivot)
    {
        int blY = src.height - topY - h;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels(src.GetPixels(x, blY, w, h));
        tex.Apply();
        return SaveGeneratedSprite(tex, outDir, name, ppu, pivot);
    }

    private static Sprite SaveGeneratedSprite(Texture2D tex, string outDir, string name, float ppu, Vector2 pivot)
    {
        string pngPath = $"{outDir}/{name}.png";
        File.WriteAllBytes(pngPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(pngPath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = ppu;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = pivot;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(pngPath);
    }
}
