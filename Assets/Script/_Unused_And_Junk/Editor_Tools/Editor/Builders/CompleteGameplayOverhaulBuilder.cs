using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarmDungeon;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

/// <summary>
/// Complete Stardew Valley Gameplay & Visual Overhaul Builder:
/// 1. Crops (Assets/Crops/crops..png) + 4 multi-harvest regrow crops + balanced economy
/// 2. Tools (Assets/Tools/tools..png) + Scythe & Weapons (Assets/Weapon/weapons..png)
/// 3. Debris & Mining Drop Tables (Assets/Debris/debris..png, DiggableWall, Quartz)
/// 4. Player 4-Direction Animator (Idle, Walk, Hoe, Water, Axe, Pickaxe, Scythe, Attack, Plant, Harvest)
/// 5. 4-Biome Stardew Dungeon Tilemap & Visual Upgrade (TerrainFeatures/Dugeon + mine*.png)
/// Never mutates original PNGs or breaks existing asset GUIDs / Save compatibility.
/// </summary>
public static class CompleteGameplayOverhaulBuilder
{
    private const string OutRoot = "Assets/Art/Overhaul";
    private const string CropArtDir = OutRoot + "/Crops";
    private const string ToolArtDir = OutRoot + "/Tools";
    private const string WeaponArtDir = OutRoot + "/Weapons";
    private const string DebrisArtDir = OutRoot + "/Debris";
    private const string DungeonArtDir = OutRoot + "/Dungeon";
    private const string DungeonTileDir = OutRoot + "/DungeonTiles";

    private const string CropsSrc = "Assets/Crops/crops..png";
    private const string ToolsSrc = "Assets/Tools/tools..png";
    private const string DebrisSrc = "Assets/Debris/debris..png";
    private const string WeaponsSrc = "Assets/Weapon/weapons..png";

    private const string DugDir = "Assets/Titemap/Stardew valley/TerrainFeatures/Dugeon";
    private const string MineBasicSrc = "Assets/Titemap/Stardew valley/mine..png";
    private const string MineDarkSrc = "Assets/Titemap/Stardew valley/mine_dark..png";
    private const string MineLavaSrc = "Assets/Titemap/Stardew valley/mine_lava..png";
    private const string DigWallBasicSrc = DugDir + "/DiggableWall_basic..png";
    private const string DigWallFrostSrc = DugDir + "/DiggableWall_frost..png";
    private const string DigWallLavaSrc = DugDir + "/DiggableWall_lava..png";
    private const string DigWallDarkSrc = DugDir + "/DiggableWall_basic_dark..png";
    private const string QuartzSrc = DugDir + "/Quartz..png";
    private const string StalagmiteSrc = DugDir + "/Stalagmite..png";
    private const string StalagmiteFrostSrc = DugDir + "/Stalagmite_Frost..png";
    private const string StalagmiteLavaSrc = DugDir + "/Stalagmite_Lava..png";

    private static readonly Dictionary<string, Texture2D> TexCache = new();
    private static readonly Dictionary<string, Sprite> SpriteCache = new();

    [MenuItem("FarmGame/Overhaul/Fix Crops, Tight-Trim Icons & Starter Stone Tools")]
    public static void FixCropsToolsAndStarterKit()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Stop Play Mode before running FixCropsToolsAndStarterKit.");

        TexCache.Clear();
        SpriteCache.Clear();
        Directory.CreateDirectory(CropArtDir);
        Directory.CreateDirectory(ToolArtDir);
        Directory.CreateDirectory(WeaponArtDir);
        Directory.CreateDirectory(DebrisArtDir);
        Directory.CreateDirectory("Assets/Data/Crop");
        Directory.CreateDirectory("Assets/Data/Item");
        Directory.CreateDirectory("Assets/Data/Equipment");
        Directory.CreateDirectory("Assets/Data/Trading/Offers");
        Directory.CreateDirectory("Assets/Prefabs/Items");

        var prevSetup = EditorSceneManager.GetSceneManagerSetup();

        try
        {
            // 0. Purge all leftover legacy crop PNGs from Assets/Data/FinalHarvest/
            PurgeLegacyCropAssets();

            var content = AssetDatabase.LoadAssetAtPath<DungeonContent>("Assets/Resources/DungeonContent.asset");
            var db = AssetDatabase.LoadAssetAtPath<ToolUpgradeDatabase>("Assets/Resources/ToolUpgradeDatabase.asset");
            var settings = AssetDatabase.LoadAssetAtPath<FarmingSettings>("Assets/Resources/FarmingSettings.asset");
            if (content == null || db == null || settings == null)
                throw new InvalidOperationException("Missing DungeonContent, ToolUpgradeDatabase, or FarmingSettings.");

            // 1. Rebuild all 15 crops + 30 seed/harvest items strictly from Assets/Crops/crops..png with tight-trimmed square icons
            var allCrops = OverhaulCropsAndEconomy(content);

            // 2. Rebuild all tools, weapons, Basic Stone starter tools & Basic Bamboo Fishing Rod with tight-trimmed square icons
            OverhaulToolsAndWeapons(content, db, settings);

            // 3. Refresh catalogs and assert ZERO missing icons and ZERO legacy crop textures
            RefreshCatalogsAndValidate(content, db, allCrops);

            // 4. Clean legacy pickups/previews & Hand transform in Player.prefab and Vung1.unity
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animation/Player/Farming/PlayerFarm.controller");
            IntegratePlayerAndVung1(controller, allCrops, db, content);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[FixCropsToolsAndStarterKit] SUCCESS! Purged legacy crop assets, tight-trimmed all Crop/Tool/Weapon/FishingRod icons, cleaned Vung1 & Player hand rig.");
        }
        finally
        {
            foreach (var t in TexCache.Values)
                if (t != null) Object.DestroyImmediate(t);
            TexCache.Clear();
            if (prevSetup != null && prevSetup.Length > 0)
                EditorSceneManager.RestoreSceneManagerSetup(prevSetup);
        }
    }

    private static void PurgeLegacyCropAssets()
    {
        string[] legacyCropPngs =
        {
            "Assets/Data/FinalHarvest/beetroot_05.png",
            "Assets/Data/FinalHarvest/cabbage_05.png",
            "Assets/Data/FinalHarvest/carrot_05.png",
            "Assets/Data/FinalHarvest/cauliflower_05.png",
            "Assets/Data/FinalHarvest/kale_05.png",
            "Assets/Data/FinalHarvest/parsnip_05.png",
            "Assets/Data/FinalHarvest/potato_05.png",
            "Assets/Data/FinalHarvest/pumpkin_05.png",
            "Assets/Data/FinalHarvest/radish_05.png",
            "Assets/Data/FinalHarvest/sunflower_05.png",
            "Assets/Data/FinalHarvest/wheat_05.png",
            "Assets/Data/FinalHarvest/seeds_generic.png",
        };
        int deleted = 0;
        foreach (string path in legacyCropPngs)
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(path) != null || File.Exists(path))
            {
                if (AssetDatabase.DeleteAsset(path))
                    deleted++;
            }
        }
        Debug.Log($"[PurgeLegacyCropAssets] Deleted {deleted} legacy crop PNG files from Assets/Data/FinalHarvest/.");
    }

    [MenuItem("FarmGame/Overhaul/Run Complete Gameplay & Dungeon Overhaul")]
    public static void RunAll()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Stop Play Mode before running the Overhaul Builder.");

        TexCache.Clear();
        SpriteCache.Clear();
        Directory.CreateDirectory(CropArtDir);
        Directory.CreateDirectory(ToolArtDir);
        Directory.CreateDirectory(WeaponArtDir);
        Directory.CreateDirectory(DebrisArtDir);
        Directory.CreateDirectory(DungeonArtDir);
        Directory.CreateDirectory(DungeonTileDir);
        Directory.CreateDirectory("Assets/Data/Crop");
        Directory.CreateDirectory("Assets/Data/Item");
        Directory.CreateDirectory("Assets/Data/Equipment");
        Directory.CreateDirectory("Assets/Data/Trading/Offers");
        Directory.CreateDirectory("Assets/Prefabs/Items");

        var prevSetup = EditorSceneManager.GetSceneManagerSetup();

        try
        {
            var content = AssetDatabase.LoadAssetAtPath<DungeonContent>("Assets/Resources/DungeonContent.asset");
            var db = AssetDatabase.LoadAssetAtPath<ToolUpgradeDatabase>("Assets/Resources/ToolUpgradeDatabase.asset");
            var settings = AssetDatabase.LoadAssetAtPath<FarmingSettings>("Assets/Resources/FarmingSettings.asset");
            if (content == null || db == null || settings == null)
                throw new InvalidOperationException("Missing DungeonContent, ToolUpgradeDatabase, or FarmingSettings.");

            // Phase 1: Overhaul Crops & Economy
            var allCrops = OverhaulCropsAndEconomy(content);

            // Phase 2: Overhaul Tools & Weapons with real Stardew sprites & balanced stats
            OverhaulToolsAndWeapons(content, db, settings);

            // Phase 3: Overhaul Debris, Ores, Minerals & Mining Drop Tables
            OverhaulDebrisAndMining(content, db);

            // Phase 4: Rebuild Player 4-Direction Animator (40 clips, 10 states, synced events)
            var controller = BuildExpandedPlayerAnimator();

            // Phase 5: Overhaul 4-Biome Stardew Dungeon Tilemap & Visuals
            OverhaulDungeonVisuals(content);

            // Phase 6: Refresh Catalogs, Validate Unique IDs, Update Prefabs, Vung1 & Dungeon Scenes
            RefreshCatalogsAndValidate(content, db, allCrops);
            IntegratePlayerAndVung1(controller, allCrops, db, content);
            IntegrateDungeonScene(content);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CompleteGameplayOverhaul] SUCCESS! Crops, Tools, Debris, Weapons, 40-Clip Animator, and 4-Biome Dungeon Overhaul completed cleanly.");
        }
        finally
        {
            foreach (var t in TexCache.Values)
                if (t != null) Object.DestroyImmediate(t);
            TexCache.Clear();
            if (prevSetup != null && prevSetup.Length > 0)
                EditorSceneManager.RestoreSceneManagerSetup(prevSetup);
        }
    }

    // =========================================================================
    // PHASE 1: CROPS & BALANCED ECONOMY (Assets/Crops/crops..png)
    // =========================================================================

    private readonly struct CropSpec
    {
        public readonly string assetName, cropId, vnName, enName, seedId, harvestId;
        public readonly int row, colOffset, stageCount, regrowCol; // regrowCol < 0 if non-regrowing
        public readonly int totalDays, regrowDays, seedBuy, harvestSell, harvestAmt;
        public readonly bool sp, su, au, useExistingSprites;

        public CropSpec(string assetName, string cropId, string vnName, string enName, string seedId, string harvestId,
            int row, int colOffset, int stageCount, int regrowCol, int totalDays, int regrowDays,
            int seedBuy, int harvestSell, int harvestAmt, bool sp, bool su, bool au, bool useExistingSprites = false)
        {
            this.assetName = assetName; this.cropId = cropId; this.vnName = vnName; this.enName = enName;
            this.seedId = seedId; this.harvestId = harvestId; this.row = row; this.colOffset = colOffset;
            this.stageCount = stageCount; this.regrowCol = regrowCol; this.totalDays = totalDays;
            this.regrowDays = regrowDays; this.seedBuy = seedBuy; this.harvestSell = harvestSell;
            this.harvestAmt = harvestAmt; this.sp = sp; this.su = su; this.au = au;
            this.useExistingSprites = useExistingSprites;
        }
    }

    private static CropData[] OverhaulCropsAndEconomy(DungeonContent content)
    {
        // All 11 existing crops upgraded + 4 iconic multi-harvest Stardew crops!
        var specs = new[]
        {
            // SPRING CROPS (100% strictly from Assets/Crops/crops..png!)
            new CropSpec("ParsnipCrop", "crop_parsnip", "Củ cải vàng", "Parsnip", "parsnipseed", "parsnip",
                0, 0, 5, -1, 4, 0, 20, 45, 1, true, false, false),
            new CropSpec("CarrotCrop", "crop_carrot", "Cà rốt", "Carrot", "carrotseed", "carrot",
                16, 0, 6, -1, 4, 0, 25, 65, 1, true, false, true, useExistingSprites: false),
            new CropSpec("PotatoCrop", "crop_potato", "Khoai tây", "Potato", "potatoseed", "potato",
                1, 8, 6, -1, 6, 0, 50, 90, 2, true, false, false),
            new CropSpec("KaleCrop", "crop_kale", "Cải xoăn", "Kale", "kaleseed", "kale",
                2, 8, 5, -1, 6, 0, 70, 145, 1, true, false, false),
            new CropSpec("CauliflowerCrop", "crop_cauliflower", "Súp lơ trắng", "Cauliflower", "cauliflowerseed", "cauliflower",
                1, 0, 6, -1, 10, 0, 80, 215, 1, true, false, false),
            new CropSpec("StrawberryCrop", "crop_strawberry", "Dâu tây", "Strawberry", "strawberryseed", "strawberry",
                18, 0, 6, 7, 8, 4, 100, 135, 1, true, false, false),

            // SUMMER CROPS
            new CropSpec("WheatCrop", "crop_wheat", "Lúa mì", "Wheat", "wheatseed", "wheat",
                5, 8, 5, -1, 4, 0, 15, 38, 1, false, true, true),
            new CropSpec("RadishCrop", "crop_radish", "Củ cải đỏ", "Radish", "radishseed", "radish",
                6, 0, 5, -1, 6, 0, 40, 105, 1, false, true, false),
            new CropSpec("TomatoCrop", "crop_tomato", "Cà chua", "Tomato", "tomatoseed", "tomato",
                4, 0, 6, 7, 9, 3, 60, 75, 1, false, true, false),
            new CropSpec("BlueberryCrop", "crop_blueberry", "Việt quất", "Blueberry", "blueberryseed", "blueberry",
                4, 8, 6, 15, 10, 4, 90, 55, 3, false, true, false),
            new CropSpec("CabbageCrop", "crop_cabbage", "Bắp cải tím", "Red Cabbage", "cabbageseed", "cabbage",
                6, 8, 6, -1, 9, 0, 100, 260, 1, false, true, false),
            new CropSpec("SunflowerCrop", "crop_sunflower", "Hoa hướng dương", "Sunflower", "sunflowerseed", "sunflower",
                15, 0, 5, -1, 8, 0, 100, 210, 1, false, true, true),

            // AUTUMN CROPS
            new CropSpec("beetrootCrop", "crop_beetroot", "Củ dền", "Beet", "beetrootseed", "beetroot",
                11, 0, 5, -1, 6, 0, 35, 105, 1, false, false, true),
            new CropSpec("PumpkinCrop", "crop_pumpkin", "Bí ngô", "Pumpkin", "pumpkinseed", "pumpkin",
                9, 0, 6, -1, 12, 0, 100, 340, 1, false, false, true),
            new CropSpec("CranberryCrop", "crop_cranberry", "Nam việt quất", "Cranberry", "cranberryseed", "cranberry",
                10, 8, 6, 15, 7, 4, 120, 85, 2, false, false, true),
        };

        var result = new List<CropData>(specs.Length);

        foreach (var s in specs)
        {
            string cropPath = $"Assets/Data/Crop/{s.assetName}.asset";
            var crop = LoadOrCreate<CropData>(cropPath);
            crop.cropID = s.cropId;
            crop.cropName = s.vnName;
            crop.englishName = s.enName;
            crop.growInSpring = s.sp;
            crop.growInSummer = s.su;
            crop.growInAutumn = s.au;
            crop.growInWinter = false;
            crop.allowInGreenhouse = true;
            crop.requireWaterToGrow = true;
            crop.harvestAmount = s.harvestAmt;
            crop.matureDropDelay = 0f;

            // Extract Stardew growth stages (skip duplicate seed col 1 -> use col 0, 2, 3, 4, 5, [6])
            if (!s.useExistingSprites || crop.growthSprites == null || crop.growthSprites.Length < 4 || crop.growthSprites[0] == null)
            {
                var stageList = new List<Sprite>(s.stageCount);
                for (int i = 0; i < s.stageCount; i++)
                {
                    int col = s.colOffset + (i == 0 ? 0 : i + 1);
                    var sp = ExtractSprite(CropsSrc, CropArtDir, $"{s.cropId}_stage{i}", col * 16, s.row * 32, 16, 32, 16f, new Vector2(0.5f, 0.16f));
                    stageList.Add(sp);
                }
                crop.growthSprites = stageList.ToArray();
            }

            int intervals = Mathf.Max(1, crop.growthSprites.Length - 1);
            crop.stageDuration = Mathf.Max(240f, (s.totalDays * 1440f) / intervals);

            if (s.regrowCol >= 0)
            {
                crop.regrowsAfterHarvest = true;
                crop.regrowDurationMinutes = s.regrowDays * 1440f;
                crop.regrowSprite = ExtractSprite(CropsSrc, CropArtDir, $"{s.cropId}_regrow", s.regrowCol * 16, s.row * 32, 16, 32, 16f, new Vector2(0.5f, 0.16f));
            }
            else
            {
                crop.regrowsAfterHarvest = false;
                crop.regrowSprite = null;
            }

            // ALWAYS assign tight-trimmed Seed & Harvest icons strictly from Assets/Crops/crops..png!
            var seedIcon = ExtractTightSquareSprite(CropsSrc, CropArtDir, $"{s.cropId}_seed_icon", s.colOffset * 16, s.row * 32, 16, 32, 16f, new Vector2(0.5f, 0.5f));
            int matureCol = s.colOffset + s.stageCount;
            var harvestIcon = ExtractTightSquareSprite(CropsSrc, CropArtDir, $"{s.cropId}_harvest_icon", matureCol * 16, s.row * 32, 16, 32, 16f, new Vector2(0.5f, 0.5f));

            ItemData seed = crop.seedItem ?? FindItemById(s.seedId);
            if (seed == null)
                seed = LoadOrCreate<ItemData>($"Assets/Data/Item/{s.enName.Replace(" ", "")}Seed.asset");
            seed.itemID = s.seedId;
            seed.icon = seedIcon;
            seed.itemName = $"Hạt {s.vnName}";
            seed.itemCategory = ItemCategory.Seed;
            seed.toolType = ToolType.None;
            seed.maxStack = 99;
            string regrowNote = s.regrowCol >= 0 ? $" Thu hoạch nhiều lần (mọc lại mỗi {s.regrowDays} ngày)." : "";
            seed.description = $"Trồng vào mùa: {crop.GetAllowedSeasonsLabel()} (hoặc quanh năm trong Nhà kính). Chín sau {s.totalDays} ngày tưới nước.{regrowNote}";
            SetItemPrices(seed, s.seedBuy, Mathf.Max(5, s.seedBuy / 2));
            EnsureCollectablePrefab(seed, $"Assets/Prefabs/Items/{s.seedId}.prefab", updateExistingSprite: true);
            crop.seedItem = seed;

            ItemData harvest = crop.harvestItem ?? FindItemById(s.harvestId);
            if (harvest == null)
                harvest = LoadOrCreate<ItemData>($"Assets/Data/Item/{s.enName.Replace(" ", "")}.asset");
            harvest.itemID = s.harvestId;
            harvest.icon = harvestIcon;
            harvest.itemName = s.vnName;
            harvest.itemCategory = ItemCategory.Resource;
            harvest.toolType = ToolType.None;
            harvest.maxStack = 99;
            harvest.description = $"Nông sản {s.vnName} ({s.enName}) tươi ngon. Giá bán: {s.harvestSell} xu.";
            SetItemPrices(harvest, s.harvestSell * 2, s.harvestSell);
            EnsureCollectablePrefab(harvest, $"Assets/Prefabs/Items/{s.harvestId}.prefab", updateExistingSprite: true);
            crop.harvestItem = harvest;

            EditorUtility.SetDirty(seed);
            EditorUtility.SetDirty(harvest);
            EditorUtility.SetDirty(crop);
            result.Add(crop);
        }

        return result.ToArray();
    }

    // =========================================================================
    // PHASE 2: TOOLS (tools..png) & WEAPONS (weapons..png)
    // =========================================================================

    private static void OverhaulToolsAndWeapons(DungeonContent content, ToolUpgradeDatabase db, FarmingSettings settings)
    {
        // Stardew tools..png (16x32 cells):
        // Hoe icons: Basic(5,1), Copper(12,1), Silver(19,1), Gold(5,2), Iridium(12,2)
        // Pickaxe icons: Basic(5,3), Copper(12,3), Silver(19,3), Gold(5,4), Iridium(12,4)
        // Axe icons: Basic(5,5), Copper(12,5), Silver(19,5), Gold(5,6), Iridium(12,6)
        // Watering Can: Basic front(0,7), side(2,7), pour(3,7); Copper(9,7)/(10,7); Silver(16,7)/(17,7); Gold(2,8)/(3,8); Iridium(9,8)/(10,8)
        var hoeCoords = new[] { (5, 1), (12, 1), (19, 1), (5, 2), (12, 2), (12, 2) };
        var pickCoords = new[] { (5, 3), (12, 3), (19, 3), (5, 4), (12, 4), (12, 4) };
        var axeCoords = new[] { (5, 5), (12, 5), (19, 5), (5, 6), (12, 6), (12, 6) };

        // Stardew weapons..png (16x16 cells):
        // Swords: Wood(4,1), Copper(0,0), Silver(1,0), Gold(3,0), Diamond(6,1), Crimson/Galaxy(4,0)
        // Daggers: Wood(0,2), Copper(1,2), Silver(2,2), Gold(4,2), Diamond(5,2), Crimson(7,2)
        // Scythe: (7,5)
        var swordCoords = new[] { (4, 1), (0, 0), (1, 0), (3, 0), (6, 1), (4, 0) };
        var daggerCoords = new[] { (0, 2), (1, 2), (2, 2), (4, 2), (5, 2), (7, 2) };

        // Extract tight-trimmed square Watering Can sprites (full, mid, low + pouring sprite!)
        var canSideBasic = ExtractTightSquareSprite(ToolsSrc, ToolArtDir, "watering_can_basic", 2 * 16, 7 * 32, 16, 32, 16f, new Vector2(0.5f, 0.5f));
        var canPourBasic = ExtractTightSquareSprite(ToolsSrc, ToolArtDir, "watering_can_pour", 3 * 16, 7 * 32, 16, 32, 16f, new Vector2(0.5f, 0.5f));
        var canSideCopper = ExtractTightSquareSprite(ToolsSrc, ToolArtDir, "watering_can_copper", 9 * 16, 7 * 32, 16, 32, 16f, new Vector2(0.5f, 0.5f));
        var canSideGold = ExtractTightSquareSprite(ToolsSrc, ToolArtDir, "watering_can_gold", 2 * 16, 8 * 32, 16, 32, 16f, new Vector2(0.5f, 0.5f));
        if (settings.wateringCan != null)
        {
            settings.wateringCan.icon = canSideBasic;
            settings.wateringCan.itemName = "Bình tưới đá cơ bản";
            settings.wateringCan.toolType = ToolType.WateringCan;
            settings.wateringCan.maxStack = 1;
            EditorUtility.SetDirty(settings.wateringCan);
        }
        settings.canLevels = new[] { canSideBasic, canSideCopper, canSideGold };
        settings.pouringCanSprite = canPourBasic;
        EditorUtility.SetDirty(settings);

        // Extract Basic Fishing Rod (Bamboo Pole at row 0, col 8 of Assets/Tools/tools..png)
        var rodSprite = ExtractTightSquareSprite(ToolsSrc, ToolArtDir, "fishing_rod_basic", 8 * 16, 0, 16, 32, 16f, new Vector2(0.22f, 0.22f));
        var fishingRod = LoadOrCreate<ItemData>("Assets/Data/Item/FishingRodBasic.asset");
        fishingRod.itemID = "fishing_rod_basic";
        fishingRod.itemName = "Cần câu tre cơ bản";
        fishingRod.description = "Cần câu cơ bản dùng để câu cá tại ao hồ và sông suối.";
        fishingRod.icon = rodSprite;
        fishingRod.itemCategory = ItemCategory.Tool;
        fishingRod.toolType = ToolType.FishingRod;
        fishingRod.maxStack = 1;
        SetItemPrices(fishingRod, 100, 30);
        EnsureCollectablePrefab(fishingRod, "Assets/Prefabs/Items/fishing_rod_basic.prefab", updateExistingSprite: true);
        db.fishingRod = fishingRod;
        EditorUtility.SetDirty(fishingRod);

        // Legacy Starter Hoe icon -> Basic Stone Hoe from tools..png
        var legacyHoe = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Item/Hoe.asset");
        var basicHoeSprite = ExtractToolSprite("hoe_wood", hoeCoords[0].Item1, hoeCoords[0].Item2, Color.white);
        if (legacyHoe != null)
        {
            legacyHoe.icon = basicHoeSprite;
            legacyHoe.itemName = "Cuốc đá cơ bản";
            legacyHoe.toolType = ToolType.Hoe;
            legacyHoe.maxStack = 1;
            EditorUtility.SetDirty(legacyHoe);
        }

        // Update all 42 SnowHex ToolDefinitions with tight-trimmed Stardew sprites + crisp balanced stats
        Color[] crimsonTint = { Color.white, Color.white, Color.white, Color.white, Color.white, new Color(1.0f, 0.55f, 0.62f, 1f) };
        Color[] shovelTints =
        {
            Color.white,                             // Wood/Basic Stone (neutral stone grey from (14,1)!)
            new Color(1.00f, 0.72f, 0.50f, 1f),      // Copper
            new Color(0.88f, 0.96f, 1.00f, 1f),      // Silver
            new Color(1.00f, 0.90f, 0.45f, 1f),      // Gold
            new Color(0.62f, 0.96f, 1.00f, 1f),      // Diamond
            new Color(1.00f, 0.58f, 0.72f, 1f),      // Crimson
        };
        Color[] scytheTints =
        {
            new Color(0.95f, 0.90f, 0.84f, 1f), // Basic Stone
            new Color(1.00f, 0.78f, 0.58f, 1f), // Copper
            new Color(0.90f, 0.96f, 1.00f, 1f), // Silver
            new Color(1.00f, 0.92f, 0.55f, 1f), // Gold
            new Color(0.68f, 0.96f, 1.00f, 1f), // Diamond
            new Color(1.00f, 0.62f, 0.78f, 1f), // Crimson
        };

        if (db.tools != null)
        {
            foreach (var def in db.tools)
            {
                if (def == null || def.item == null) continue;
                int t = Mathf.Clamp((int)def.tier, 0, 5);
                Sprite icon = null;
                switch (def.kind)
                {
                    case EquipmentKind.Hoe:
                        icon = ExtractToolSprite($"hoe_{def.tier}", hoeCoords[t].Item1, hoeCoords[t].Item2, crimsonTint[t]);
                        if (t == 0) def.item.itemName = "Cuốc đá cơ bản";
                        def.item.toolType = ToolType.Hoe;
                        def.power = new[] { 2, 4, 6, 9, 13, 18 }[t];
                        def.stamina = 2;
                        def.duration = 0.68f - t * 0.04f;
                        def.reach = 1.55f + t * 0.14f;
                        def.areaRadius = t < 2 ? 0 : t < 4 ? 1 : 2;
                        def.visualLength = 0.76f;
                        break;
                    case EquipmentKind.Pickaxe:
                        icon = ExtractToolSprite($"pickaxe_{def.tier}", pickCoords[t].Item1, pickCoords[t].Item2, crimsonTint[t]);
                        if (t == 0) def.item.itemName = "Cúp đá cơ bản";
                        def.item.toolType = ToolType.Pickaxe;
                        def.power = new[] { 2, 4, 7, 11, 16, 24 }[t];
                        def.stamina = 2 + t / 3;
                        def.duration = 0.64f - t * 0.035f;
                        def.reach = 1.50f + t * 0.10f;
                        def.visualLength = 0.76f;
                        break;
                    case EquipmentKind.Axe:
                        icon = ExtractToolSprite($"axe_{def.tier}", axeCoords[t].Item1, axeCoords[t].Item2, crimsonTint[t]);
                        if (t == 0) def.item.itemName = "Rìu đá cơ bản";
                        def.item.toolType = ToolType.Axe;
                        def.power = new[] { 2, 4, 7, 11, 16, 22 }[t];
                        def.stamina = 2 + t / 3;
                        def.duration = 0.66f - t * 0.035f;
                        def.reach = 1.50f + t * 0.10f;
                        def.visualLength = 0.76f;
                        break;
                    case EquipmentKind.Shovel:
                        // Pointed spade at col 14, row 1 extends 8px upward into row 0 (y=20..63); use centered handle pivot (0.5, 0.22)
                        icon = ExtractTightSquareSprite(ToolsSrc, ToolArtDir, $"shovel_{def.tier}", 14 * 16, 20, 16, 44, 16f, new Vector2(0.50f, 0.22f), shovelTints[t]);
                        if (t == 0) def.item.itemName = "Xẻng đá cơ bản";
                        def.item.toolType = ToolType.Shovel;
                        def.power = new[] { 2, 4, 6, 9, 13, 18 }[t];
                        def.stamina = 2;
                        def.duration = 0.62f - t * 0.035f;
                        def.reach = 1.50f + t * 0.10f;
                        def.visualLength = 0.78f;
                        break;
                    case EquipmentKind.Scythe:
                        icon = ExtractWeaponSprite($"scythe_{def.tier}", 7, 5, scytheTints[t], ToolArtDir);
                        def.item.toolType = ToolType.Scythe;
                        def.power = new[] { 2, 4, 6, 9, 12, 16 }[t];
                        def.stamina = 1;
                        def.duration = 0.44f - t * 0.02f;
                        def.reach = 1.65f + t * 0.12f;
                        def.areaRadius = t / 2;
                        def.visualLength = 0.78f;
                        break;
                    case EquipmentKind.Sword:
                        icon = ExtractWeaponSprite($"sword_{def.tier}", swordCoords[t].Item1, swordCoords[t].Item2, Color.white, WeaponArtDir);
                        def.power = new[] { 6, 11, 18, 28, 40, 56 }[t];
                        def.stamina = 1 + t / 3;
                        def.duration = 0.48f - t * 0.02f;
                        def.reach = 1.32f + t * 0.06f;
                        def.visualLength = 0.78f;
                        break;
                    case EquipmentKind.Dagger:
                        icon = ExtractWeaponSprite($"dagger_{def.tier}", daggerCoords[t].Item1, daggerCoords[t].Item2, Color.white, WeaponArtDir);
                        def.power = new[] { 4, 8, 13, 20, 29, 40 }[t];
                        def.stamina = 1;
                        def.duration = 0.28f - t * 0.012f;
                        def.reach = 0.92f + t * 0.04f;
                        def.visualLength = 0.54f;
                        break;
                }

                if (icon != null)
                {
                    def.item.icon = icon;
                    if (def.item.collectablePrefab != null)
                    {
                        var sr = def.item.collectablePrefab.GetComponent<SpriteRenderer>();
                        if (sr != null) { sr.sprite = icon; EditorUtility.SetDirty(def.item.collectablePrefab); }
                    }
                }
                def.item.maxStack = 1;

                if (def.item is WeaponData wd)
                {
                    wd.damage = def.power;
                    wd.attackDuration = def.duration;
                    wd.range = def.reach;
                    wd.knockback = def.kind == EquipmentKind.Dagger ? 1.5f : 3.2f + t * 0.3f;
                    wd.criticalChance = def.kind == EquipmentKind.Dagger ? 0.14f + t * 0.028f : 0.08f + t * 0.02f;
                    wd.criticalMultiplier = def.kind == EquipmentKind.Dagger ? 2.25f : 2.0f;
                }

                EditorUtility.SetDirty(def.item);
                EditorUtility.SetDirty(def);
            }
        }

        // Update 20 Dungeon Milestone Weapons (Sword01..Sword20) with authentic Stardew blades from weapons..png
        var milestoneCoords = new[]
        {
            (4,1), (0,0), (6,0), (3,1), (7,1),
            (1,0), (2,0), (2,1), (0,6), (1,6),
            (5,0), (7,0), (3,5), (4,5), (6,1),
            (0,1), (3,0), (1,1), (4,6), (4,0)
        };
        if (content.weapons != null)
        {
            for (int i = 0; i < content.weapons.Length && i < milestoneCoords.Length; i++)
            {
                var w = content.weapons[i];
                if (w == null) continue;
                var c = milestoneCoords[i];
                w.icon = ExtractWeaponSprite($"dungeon_sword_{i + 1:00}", c.Item1, c.Item2, Color.white, WeaponArtDir);
                w.maxStack = 1;
                SetItemPrices(w, (i + 1) * 200, (i + 1) * 75);
                EditorUtility.SetDirty(w);
            }
        }
    }

    // =========================================================================
    // PHASE 3: DEBRIS, ORES, QUARTZ & MINING DROP TABLES
    // =========================================================================

    private static void OverhaulDebrisAndMining(DungeonContent content, ToolUpgradeDatabase db)
    {
        // Real Stardew stone boulders from Assets/Debris/debris..png (0,16) and (1,16)
        var stoneA = ExtractSprite(DebrisSrc, DebrisArtDir, "node_stone_a", 0, 16 * 16, 16, 16, 16f, new Vector2(0.5f, 0.35f));
        var stoneB = ExtractSprite(DebrisSrc, DebrisArtDir, "node_stone_b", 16, 16 * 16, 16, 16, 16f, new Vector2(0.5f, 0.35f));
        var woodLog = ExtractSprite(DebrisSrc, DebrisArtDir, "debris_wood_log", 0, 17 * 16, 16, 16, 16f, new Vector2(0.5f, 0.35f));
        var woodBranch = ExtractSprite(DebrisSrc, DebrisArtDir, "debris_wood_branch", 16, 17 * 16, 16, 16, 16f, new Vector2(0.5f, 0.35f));

        // Real Stardew Ore Vein Nodes from DiggableWall_basic..png (top-right cols 16..19!)
        var nodeCopper = ExtractSprite(DigWallBasicSrc, DebrisArtDir, "node_copper", 16 * 16, 2 * 16, 24, 24, 24f, new Vector2(0.5f, 0.35f));
        var nodeCopperDmg = ExtractSprite(DigWallBasicSrc, DebrisArtDir, "node_copper_dmg", 18 * 16, 2 * 16, 24, 24, 24f, new Vector2(0.5f, 0.35f));
        var nodeSilver = ExtractSprite(DigWallBasicSrc, DebrisArtDir, "node_silver", 16 * 16, 6 * 16, 24, 24, 24f, new Vector2(0.5f, 0.35f));
        var nodeSilverDmg = ExtractSprite(DigWallBasicSrc, DebrisArtDir, "node_silver_dmg", 18 * 16, 6 * 16, 24, 24, 24f, new Vector2(0.5f, 0.35f));
        var nodeCoal = ExtractSprite(DigWallBasicSrc, DebrisArtDir, "node_coal", 16 * 16, 10 * 16, 24, 24, 24f, new Vector2(0.5f, 0.35f));
        var nodeGold = ExtractSprite(DigWallBasicSrc, DebrisArtDir, "node_gold", 16 * 16, 12 * 16, 24, 24, 24f, new Vector2(0.5f, 0.35f));
        var nodeGoldDmg = ExtractSprite(DigWallBasicSrc, DebrisArtDir, "node_gold_dmg", 18 * 16, 14 * 16, 24, 24, 24f, new Vector2(0.5f, 0.35f));
        var nodeIridium = ExtractSprite(DigWallBasicSrc, DebrisArtDir, "node_iridium", 16 * 16, 18 * 16, 24, 24, 24f, new Vector2(0.5f, 0.35f));
        var nodeIridiumDmg = ExtractSprite(DigWallBasicSrc, DebrisArtDir, "node_iridium_dmg", 18 * 16, 16 * 16, 24, 24, 24f, new Vector2(0.5f, 0.35f));

        // 4-stage cracking Quartz crystals from Quartz..png (512x320 -> top-left 4 tall crystals 64x128 each)
        var quartzStages = new Sprite[4];
        for (int i = 0; i < 4; i++)
            quartzStages[i] = ExtractSprite(QuartzSrc, DebrisArtDir, $"node_quartz_{i}", i * 64, 0, 64, 128, 64f, new Vector2(0.5f, 0.20f));
        db.quartzNodeSprites = quartzStages;
        db.stoneNodeSprites = new[] { stoneA, stoneB };

        // Replace DungeonContent crab-shell rock/ore icons with real Stardew boulders & copper vein!
        content.rock = stoneA;
        content.ore = nodeCopper;
        if (content.stone != null)
        {
            content.stone.icon = stoneA;
            content.stone.itemName = "Đá hang";
            SetItemPrices(content.stone, 12, 5);
            EditorUtility.SetDirty(content.stone);
        }

        // Real Stardew debris icons for Wood & 5 Ores + balanced sell prices!
        if (db.wood != null) { db.wood.icon = woodLog; SetItemPrices(db.wood, 10, 4); EditorUtility.SetDirty(db.wood); }
        if (db.fibre != null) { SetItemPrices(db.fibre, 8, 3); EditorUtility.SetDirty(db.fibre); }
        if (db.soil != null) { SetItemPrices(db.soil, 6, 2); EditorUtility.SetDirty(db.soil); }
        if (db.sand != null) { SetItemPrices(db.sand, 8, 3); EditorUtility.SetDirty(db.sand); }

        var iconQuartz = ExtractSprite(DebrisSrc, DebrisArtDir, "icon_quartz", 0, 15 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f));
        var iconGoldNugget = ExtractSprite(DebrisSrc, DebrisArtDir, "icon_gold_nugget", 0, 4 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f));
        var iconDiamondGem = ExtractSprite(DebrisSrc, DebrisArtDir, "icon_diamond_gem", 16, 12 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f));
        var iconCrimsonCrystal = ExtractSprite(DebrisSrc, DebrisArtDir, "icon_crimson_gem", 0, 8 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f));

        // Create / update Coal, Quartz, and Prism Gem bonus mineral items
        db.coal = EnsureMineralItem("Assets/Data/Equipment/material_coal.asset", "overhaul_coal", "Than đá", "Nhiên liệu luyện kim khai thác từ mỏ đá.", nodeCoal, 22);
        db.quartz = EnsureMineralItem("Assets/Data/Equipment/material_quartz.asset", "overhaul_quartz", "Thạch anh", "Tinh thể thạch anh sáng lấp lánh trong hang sâu.", iconQuartz, 48);
        db.gem = EnsureMineralItem("Assets/Data/Equipment/material_gem.asset", "overhaul_gem", "Đá quý hồng ngọc", "Khoáng sản quý hiếm ở tầng hầm ngục sâu.", iconCrimsonCrystal, 220);

        // Update existing 5 Ore ItemData with real icons & balanced sell prices
        var oreIcons = new[] { nodeCopper, nodeSilver, iconGoldNugget, iconDiamondGem, nodeIridium };
        var oreNames = new[] { "Quặng Đồng", "Quặng Bạc", "Quặng Vàng", "Quặng Kim Cương", "Quặng Huyết Thạch" };
        var orePrices = new[] { 18, 35, 70, 160, 260 };
        if (db.ores != null)
        {
            for (int i = 0; i < db.ores.Length && i < oreIcons.Length; i++)
            {
                if (db.ores[i] == null) continue;
                db.ores[i].icon = oreIcons[i];
                db.ores[i].itemName = oreNames[i];
                SetItemPrices(db.ores[i], orePrices[i] * 2, orePrices[i]);
                EditorUtility.SetDirty(db.ores[i]);
            }
        }

        // Configure 6 progressive Mining Bands across all 100 Floors with Hardness & Drop Tables!
        db.miningBands = new[]
        {
            new EquipmentMiningBand
            {
                mineralId = "vein_copper", displayName = "Mạch Đồng",
                firstFloor = 1, lastFloor = 20, health = 8, hardness = 1,
                minimumPickaxe = EquipmentTier.Wood, ore = db.ores[0], dropAmount = 1,
                tint = Color.white, nodeSprite = nodeCopper, damagedSprite = nodeCopperDmg,
                bonusDrops = new[] { new MineralDropEntry { item = db.coal, minAmount = 1, maxAmount = 1, chance = 0.25f } }
            },
            new EquipmentMiningBand
            {
                mineralId = "vein_silver", displayName = "Mạch Bạc",
                firstFloor = 21, lastFloor = 35, health = 14, hardness = 2,
                minimumPickaxe = EquipmentTier.Copper, ore = db.ores[1], dropAmount = 1,
                tint = Color.white, nodeSprite = nodeSilver, damagedSprite = nodeSilverDmg,
                bonusDrops = new[]
                {
                    new MineralDropEntry { item = db.coal, minAmount = 1, maxAmount = 2, chance = 0.30f },
                    new MineralDropEntry { item = db.quartz, minAmount = 1, maxAmount = 1, chance = 0.20f }
                }
            },
            new EquipmentMiningBand
            {
                mineralId = "vein_gold_mid", displayName = "Mạch Vàng",
                firstFloor = 36, lastFloor = 50, health = 20, hardness = 3,
                minimumPickaxe = EquipmentTier.Copper, ore = db.ores[2], dropAmount = 2,
                tint = Color.white, nodeSprite = nodeGold, damagedSprite = nodeGoldDmg,
                bonusDrops = new[] { new MineralDropEntry { item = db.quartz, minAmount = 1, maxAmount = 2, chance = 0.30f } }
            },
            new EquipmentMiningBand
            {
                mineralId = "vein_gold_deep", displayName = "Mạch Vàng Đậm",
                firstFloor = 51, lastFloor = 65, health = 26, hardness = 4,
                minimumPickaxe = EquipmentTier.Silver, ore = db.ores[2], dropAmount = 2,
                tint = Color.white, nodeSprite = nodeGold, damagedSprite = nodeGoldDmg,
                bonusDrops = new[]
                {
                    new MineralDropEntry { item = db.coal, minAmount = 1, maxAmount = 2, chance = 0.35f },
                    new MineralDropEntry { item = db.gem, minAmount = 1, maxAmount = 1, chance = 0.14f }
                }
            },
            new EquipmentMiningBand
            {
                mineralId = "vein_diamond", displayName = "Mạch Kim Cương",
                firstFloor = 66, lastFloor = 94, health = 34, hardness = 5,
                minimumPickaxe = EquipmentTier.Gold, ore = db.ores[3], dropAmount = 2,
                tint = Color.white, nodeSprite = quartzStages[0], damagedSprite = quartzStages[2],
                bonusDrops = new[] { new MineralDropEntry { item = db.gem, minAmount = 1, maxAmount = 1, chance = 0.25f } }
            },
            new EquipmentMiningBand
            {
                mineralId = "vein_crimson", displayName = "Mạch Huyết Thạch",
                firstFloor = 95, lastFloor = 100, health = 46, hardness = 6,
                minimumPickaxe = EquipmentTier.Diamond, ore = db.ores[4], dropAmount = 3,
                tint = Color.white, nodeSprite = nodeIridium, damagedSprite = nodeIridiumDmg,
                bonusDrops = new[] { new MineralDropEntry { item = db.gem, minAmount = 1, maxAmount = 2, chance = 0.45f } }
            }
        };

        EditorUtility.SetDirty(db);
        EditorUtility.SetDirty(content);
    }

    private static ItemData EnsureMineralItem(string path, string id, string name, string desc, Sprite icon, int sellPrice)
    {
        var item = LoadOrCreate<ItemData>(path);
        item.itemID = id;
        item.itemName = name;
        item.description = desc;
        item.icon = icon;
        item.maxStack = 99;
        item.itemCategory = ItemCategory.Resource;
        item.toolType = ToolType.None;
        SetItemPrices(item, sellPrice * 2, sellPrice);
        EnsureCollectablePrefab(item, $"Assets/Prefabs/Items/{id}.prefab");
        EditorUtility.SetDirty(item);
        return item;
    }

    // =========================================================================
    // PHASE 4: PLAYER 4-DIRECTION ANIMATOR (10 STATES x 4 DIRS = 40 CLIPS)
    // =========================================================================

    private static AnimatorController BuildExpandedPlayerAnimator()
    {
        const string Folder = "Assets/Animation/Player/Farming";
        string[] Directions = { "Down", "Left", "Right", "Up" };
        Vector2[] Faces = { Vector2.down, Vector2.left, Vector2.right, Vector2.up };
        const string Body = "Visual/Body", Pivot = "Visual/ToolReach/ToolPivot";

        var idleSprites = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprite/male_01_hat_idle_32x32.png")
            .OfType<Sprite>().OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1))).ToArray();
        var walkSprites = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprite/male_01_hat_walk_32x32_3frames.png")
            .OfType<Sprite>().OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1))).ToArray();

        string[] allKinds = { "Idle", "Walk", "Hoe", "Water", "Axe", "Pickaxe", "Scythe", "Attack", "Plant", "Harvest" };
        var motions = new Dictionary<string, Motion[]>();

        foreach (string kind in allKinds)
        {
            motions[kind] = new Motion[4];
            for (int dir = 0; dir < 4; dir++)
            {
                string clipPath = $"{Folder}/{kind}_{Directions[dir]}.anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, clipPath); }
                clip.ClearCurves();
                clip.name = $"{kind}_{Directions[dir]}";
                clip.frameRate = 60;

                bool isAction = kind != "Idle" && kind != "Walk";
                float length = kind switch
                {
                    "Idle" => 0.60f,
                    "Walk" => 0.48f,
                    "Hoe" => PlayerFarmActions.HoeDuration,
                    "Water" => 0.58f,
                    "Axe" => 0.66f,
                    "Pickaxe" => 0.64f,
                    "Scythe" => 0.44f,
                    "Attack" => 0.45f,
                    "Plant" => PlayerFarmActions.PlantDuration,
                    _ => PlayerFarmActions.HarvestDuration
                };

                var times = new[] { 0f, .18f, .36f, .52f, .74f, 1f };
                var face = Faces[dir];

                // Body Sprite frames (using real player 4-dir sprites)
                var frames = new ObjectReferenceKeyframe[times.Length];
                for (int i = 0; i < times.Length; i++)
                {
                    Sprite frame = kind == "Walk"
                        ? walkSprites[dir * 3 + (i % 3)]
                        : isAction && i > 0 && i < 5
                            ? walkSprites[dir * 3 + (i == 2 || i == 3 ? 1 : 0)]
                            : idleSprites[dir];
                    frames[i] = new ObjectReferenceKeyframe { time = times[i] * length, value = frame };
                }
                AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve(Body, typeof(SpriteRenderer), "m_Sprite"), frames);

                // Body squash/stretch & lunge curves per action type
                float[] bx = new float[6], by = new float[6], bsx = Enumerable.Repeat(1f, 6).ToArray(), bsy = Enumerable.Repeat(1f, 6).ToArray(), bang = new float[6];
                if (isAction)
                {
                    by = kind switch
                    {
                        "Hoe" or "Pickaxe" => new[] { 0f, .03f, .07f, -.08f, -.02f, 0f },
                        "Axe" => new[] { 0f, .02f, .05f, -.06f, -.02f, 0f },
                        "Water" => new[] { 0f, -.02f, -.04f, -.04f, -.02f, 0f },
                        "Scythe" or "Attack" => new[] { 0f, -.01f, .02f, -.03f, -.01f, 0f },
                        "Plant" => new[] { 0f, -.02f, -.06f, -.09f, -.05f, 0f },
                        _ => new[] { 0f, -.02f, -.07f, -.08f, .08f, 0f }
                    };
                    bsy = kind switch
                    {
                        "Hoe" or "Pickaxe" or "Axe" => new[] { 1f, 1.03f, 1.06f, .86f, .96f, 1f },
                        "Water" => new[] { 1f, .97f, .93f, .93f, .97f, 1f },
                        "Scythe" or "Attack" => new[] { 1f, .96f, 1.04f, .92f, .98f, 1f },
                        _ => new[] { 1f, .95f, .82f, .78f, .92f, 1f }
                    };
                    for (int i = 0; i < 6; i++)
                    {
                        float lunge = (kind == "Attack" || kind == "Scythe") ? (i == 3 ? .11f : i == 2 ? -.04f : 0f) : (i == 3 ? .07f : i == 2 ? -.02f : 0f);
                        bx[i] = face.x * lunge;
                        bsx[i] = 1f + (1f - bsy[i]) * .25f;
                        bang[i] = face.x * (i == 2 ? -9f : i == 3 ? 13f : i == 4 ? 4f : 0f);
                    }
                }
                WriteTransformCurves(clip, Body, length, times, bx, by, bsx, bsy, bang);

                // Tool Pivot curves uniquely choreographed per tool!
                float restAngle = face.x < 0 ? 110f : face.y > 0 ? 35f : -65f;
                float[] tx = Enumerable.Repeat(face.y > 0 ? .13f : face.y < 0 ? .14f : face.x * .17f, 6).ToArray();
                float[] ty = Enumerable.Repeat(face.y > 0 ? .10f : face.y < 0 ? -.13f : -.08f, 6).ToArray();
                float[] trot = Enumerable.Repeat(restAngle, 6).ToArray();

                if (isAction)
                {
                    for (int i = 0; i < 6; i++)
                    {
                        float reach = i == 3 ? .32f : i == 2 ? .14f : i == 4 ? .20f : 0f;
                        tx[i] += face.x * reach;
                        ty[i] += face.y * reach;
                    }

                    if (kind == "Hoe" || kind == "Pickaxe")
                    {
                        trot = dir == 0 ? new[] { -65f, 45f, 108f, -138f, -118f, -65f }
                             : dir == 1 ? new[] { 110f, -25f, -45f, 138f, 152f, 110f }
                             : dir == 2 ? new[] { -65f, 82f, 115f, -48f, -65f, -65f }
                             : new[] { 35f, -95f, -110f, 48f, 32f, 35f };
                    }
                    else if (kind == "Axe")
                    {
                        // Strong side-to-down wood chop arc
                        trot = dir == 0 ? new[] { -50f, 65f, 125f, -145f, -125f, -50f }
                             : dir == 1 ? new[] { 110f, 10f, -60f, 150f, 160f, 110f }
                             : dir == 2 ? new[] { -65f, 95f, 135f, -60f, -72f, -65f }
                             : new[] { 35f, -110f, -130f, 55f, 35f, 35f };
                    }
                    else if (kind == "Water")
                    {
                        // Gentle watering can forward tilt & pour hold
                        float tilt = face.x < 0 ? 32f : -32f;
                        trot = new[] { 0f, tilt * .5f, tilt, tilt * 1.1f, tilt * .4f, 0f };
                        ty[2] -= .05f; ty[3] -= .08f;
                    }
                    else if (kind == "Scythe")
                    {
                        // Wide horizontal grass-cutting sweep
                        float baseDeg = Mathf.Atan2(face.y, face.x) * Mathf.Rad2Deg;
                        trot = new[] { baseDeg - 85f, baseDeg - 105f, baseDeg - 45f, baseDeg + 65f, baseDeg + 90f, baseDeg };
                    }
                    else if (kind == "Attack")
                    {
                        trot = new[] { restAngle, restAngle - 40f, restAngle + 70f, restAngle + 110f, restAngle + 30f, restAngle };
                    }
                    else
                    {
                        trot = new[] { 0f, -10f * face.x, -20f * face.x, 0f, 10f * face.x, 0f };
                        ty[2] -= .12f; ty[3] -= .18f;
                        if (kind == "Harvest") { ty[4] = .32f; tx[4] = face.x * .12f; }
                    }
                }
                WriteTransformCurves(clip, Pivot, length, times, tx, ty, Enumerable.Repeat(1f, 6).ToArray(), Enumerable.Repeat(1f, 6).ToArray(), trot);

                // Synchronized Animation Events at exact contact frame!
                if (isAction)
                {
                    string evtName = kind switch
                    {
                        "Axe" or "Pickaxe" or "Scythe" => "ApplyToolImpact",
                        "Attack" => "ApplyWeaponHit",
                        _ => "ApplyFarmAction"
                    };
                    float evtFrac = kind == "Scythe" ? 0.45f : kind == "Attack" ? 0.42f : kind == "Water" ? 0.48f : 0.52f;
                    AnimationUtility.SetAnimationEvents(clip, new[] { new AnimationEvent { time = length * evtFrac, functionName = evtName } });
                }
                else
                {
                    AnimationUtility.SetAnimationEvents(clip, Array.Empty<AnimationEvent>());
                }

                var cs = AnimationUtility.GetAnimationClipSettings(clip);
                cs.loopTime = !isAction;
                AnimationUtility.SetAnimationClipSettings(clip, cs);
                EditorUtility.SetDirty(clip);
                motions[kind][dir] = clip;
            }
        }

        // Rebuild PlayerFarm.controller in place (preserving GUID and all original locomotion params!)
        string ctrlPath = $"{Folder}/PlayerFarm.controller";
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) ?? AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
        foreach (var layer in ctrl.layers) Object.DestroyImmediate(layer.stateMachine, true);
        ctrl.layers = Array.Empty<AnimatorControllerLayer>();
        ctrl.parameters = Array.Empty<AnimatorControllerParameter>();

        ctrl.AddLayer("Locomotion, Tools and Combat");
        ctrl.AddParameter("isWalking", AnimatorControllerParameterType.Bool);
        foreach (string p in new[] { "InputX", "InputY", "LastInputX", "LastInputY" })
            ctrl.AddParameter(p, AnimatorControllerParameterType.Float);

        string[] actionTriggers = { "Hoe", "Water", "Axe", "Pickaxe", "Scythe", "Attack", "Plant", "Harvest" };
        foreach (string t in actionTriggers)
            ctrl.AddParameter(t, AnimatorControllerParameterType.Trigger);

        var paramList = ctrl.parameters;
        foreach (var p in paramList) if (p.name == "LastInputY") p.defaultFloat = -1f;
        ctrl.parameters = paramList;

        var sm = ctrl.layers[0].stateMachine;
        var states = new Dictionary<string, AnimatorState>();
        int idx = 0;
        foreach (var pair in motions)
        {
            var bt = new BlendTree
            {
                name = pair.Key + " - 4 Directions",
                blendType = BlendTreeType.SimpleDirectional2D,
                blendParameter = "LastInputX",
                blendParameterY = "LastInputY",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(bt, ctrl);
            for (int d = 0; d < 4; d++) bt.AddChild(pair.Value[d], Faces[d]);

            Vector3 pos = pair.Key == "Idle" ? new Vector3(260, 20)
                : pair.Key == "Walk" ? new Vector3(520, 20)
                : new Vector3(160 + ((idx - 2) % 4) * 220, 180 + ((idx - 2) / 4) * 110);

            var st = sm.AddState(pair.Key, pos);
            st.motion = bt;
            st.writeDefaultValues = false;
            states[pair.Key] = st;
            idx++;
        }

        sm.defaultState = states["Idle"];
        var toWalk = states["Idle"].AddTransition(states["Walk"]);
        toWalk.hasExitTime = false; toWalk.duration = 0.04f; toWalk.AddCondition(AnimatorConditionMode.If, 0, "isWalking");
        var toIdle = states["Walk"].AddTransition(states["Idle"]);
        toIdle.hasExitTime = false; toIdle.duration = 0.04f; toIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "isWalking");

        foreach (string trig in actionTriggers)
        {
            var enter = sm.AddAnyStateTransition(states[trig]);
            enter.hasExitTime = false; enter.duration = 0.015f; enter.hasFixedDuration = true; enter.canTransitionToSelf = false;
            enter.AddCondition(AnimatorConditionMode.If, 0, trig);

            var exit = states[trig].AddTransition(states["Idle"]);
            exit.hasExitTime = true; exit.exitTime = 1f; exit.duration = 0f;
        }

        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    private static void WriteTransformCurves(AnimationClip clip, string path, float duration, float[] times,
        float[] x, float[] y, float[] sx, float[] sy, float[] rot)
    {
        WriteCurve(clip, path, "m_LocalPosition.x", duration, times, x);
        WriteCurve(clip, path, "m_LocalPosition.y", duration, times, y);
        WriteCurve(clip, path, "m_LocalPosition.z", duration, times, new float[6]);
        WriteCurve(clip, path, "m_LocalScale.x", duration, times, sx);
        WriteCurve(clip, path, "m_LocalScale.y", duration, times, sy);
        WriteCurve(clip, path, "m_LocalScale.z", duration, times, Enumerable.Repeat(1f, 6).ToArray());
        WriteCurve(clip, path, "localEulerAnglesRaw.z", duration, times, rot);
    }

    private static void WriteCurve(AnimationClip clip, string path, string prop, float duration, float[] times, float[] vals)
    {
        var keys = times.Select((t, i) => new Keyframe(t * duration, vals[i])).ToArray();
        var curve = new AnimationCurve(keys);
        for (int i = 0; i < keys.Length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
        }
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), prop), curve);
    }

    // =========================================================================
    // PHASE 5: 4-BIOME STARDEW DUNGEON TILEMAP UPGRADE
    // =========================================================================

    private static void OverhaulDungeonVisuals(DungeonContent content)
    {
        // Biome 0 (Floors 1-20): Earth Cavern (mine..png + DiggableWall_basic..png + Stalagmite..png)
        // Biome 1 (Floors 21-50): Frost Caverns (mine_dark..png + DiggableWall_frost..png + Stalagmite_Frost..png)
        // Biome 2 (Floors 51-80): Volcanic Lava Depths (mine_lava..png + DiggableWall_lava..png + Stalagmite_Lava..png)
        // Biome 3 (Floors 81-100): Abyssal Brick Stronghold (mine_lava..png + DiggableWall_basic_dark..png + Stalagmite_Lava..png)

        content.themes = new DungeonTiles[4];
        content.themes[0] = BuildDungeonTheme("Earth", MineBasicSrc, DigWallBasicSrc, StalagmiteSrc, useBrickWalls: false, floorTint: Color.white);
        content.themes[1] = BuildDungeonTheme("Frost", MineDarkSrc, DigWallFrostSrc, StalagmiteFrostSrc, useBrickWalls: false, floorTint: new Color(0.84f, 0.94f, 1.0f, 1f));
        content.themes[2] = BuildDungeonTheme("Lava", MineLavaSrc, DigWallLavaSrc, StalagmiteLavaSrc, useBrickWalls: false, floorTint: Color.white);
        content.themes[3] = BuildDungeonTheme("Abyss", MineLavaSrc, DigWallDarkSrc, StalagmiteLavaSrc, useBrickWalls: true, floorTint: new Color(0.85f, 0.78f, 0.90f, 1f));

        // Crisp Red Room tiles for milestone Floors 25/50/75/100
        var redFloorSp = ExtractSprite(MineLavaSrc, DungeonArtDir, "red_floor", 9 * 16, 10 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f), new Color(1.0f, 0.52f, 0.48f, 1f));
        var redWallSp = ExtractSprite(DigWallLavaSrc, DungeonArtDir, "red_wall", 8 * 16, 7 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f), new Color(1.0f, 0.65f, 0.60f, 1f));
        content.redFloor = MakeTile("RedFloor_Overhaul", redFloorSp, solid: false);
        content.redWall = MakeTile("RedWall_Overhaul", redWallSp, solid: true);

        EditorUtility.SetDirty(content);
    }

    private static DungeonTiles BuildDungeonTheme(string name, string mineSheet, string digWallSheet, string stalagmiteSheet, bool useBrickWalls, Color floorTint)
    {
        var t = new DungeonTiles();

        // 5 varied crisp cave floor tiles from mine*.png (cols 9..11, rows 9..11 + cobble 1..2, 1)
        t.floors = new TileBase[]
        {
            MakeTile($"{name}_Floor0", ExtractSprite(mineSheet, DungeonArtDir, $"{name}_fl0", 9 * 16, 10 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f), floorTint), false),
            MakeTile($"{name}_Floor1", ExtractSprite(mineSheet, DungeonArtDir, $"{name}_fl1", 10 * 16, 10 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f), floorTint), false),
            MakeTile($"{name}_Floor2", ExtractSprite(mineSheet, DungeonArtDir, $"{name}_fl2", 11 * 16, 10 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f), floorTint), false),
            MakeTile($"{name}_Floor3", ExtractSprite(mineSheet, DungeonArtDir, $"{name}_fl3", 10 * 16, 11 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f), floorTint), false),
            MakeTile($"{name}_Floor4", ExtractSprite(mineSheet, DungeonArtDir, $"{name}_fl4", 2 * 16, 1 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f), floorTint), false),
        };

        if (!useBrickWalls)
        {
            // Organic cavern rock walls directly from DiggableWall_{basic/frost/lava}..png!
            t.wall = MakeTile($"{name}_WallFill", ExtractSprite(digWallSheet, DungeonArtDir, $"{name}_wall_fill", 8 * 16, 2 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f)), true);
            t.wallBottom = MakeTile($"{name}_WallFace", ExtractSprite(digWallSheet, DungeonArtDir, $"{name}_wall_face", 8 * 16, 8 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f)), true);
            t.wallTop = t.wallBottom;
            t.wallCap = MakeTile($"{name}_WallCap", ExtractSprite(digWallSheet, DungeonArtDir, $"{name}_wall_cap", 8 * 16, 5 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f)), true);
            t.wallLeft = MakeTile($"{name}_WallLeft", ExtractSprite(digWallSheet, DungeonArtDir, $"{name}_wall_left", 14 * 16, 7 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f)), true);
            t.wallRight = MakeTile($"{name}_WallRight", ExtractSprite(digWallSheet, DungeonArtDir, $"{name}_wall_right", 5 * 16, 7 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f)), true);
        }
        else
        {
            // Deep Stone Brick Dungeon walls from bottom section of DiggableWall_basic..png (y=1536..2304 -> brick stronghold!)
            string brickSheet = DigWallBasicSrc;
            t.wall = MakeTile($"{name}_BrickFill", ExtractSprite(brickSheet, DungeonArtDir, $"{name}_brick_fill", 8 * 16, 1536 + 10 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f)), true);
            t.wallBottom = MakeTile($"{name}_BrickFace", ExtractSprite(brickSheet, DungeonArtDir, $"{name}_brick_face", 8 * 16, 1536 + 29 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f)), true);
            t.wallTop = t.wallBottom;
            t.wallCap = MakeTile($"{name}_BrickCap", ExtractSprite(brickSheet, DungeonArtDir, $"{name}_brick_cap", 8 * 16, 1536 + 27 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f)), true);
            t.wallLeft = MakeTile($"{name}_BrickLeft", ExtractSprite(brickSheet, DungeonArtDir, $"{name}_brick_left", 15 * 16, 1536 + 10 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f)), true);
            t.wallRight = MakeTile($"{name}_BrickRight", ExtractSprite(brickSheet, DungeonArtDir, $"{name}_brick_right", 4 * 16, 1536 + 10 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f)), true);
        }

        // Floor & Wall Decorations (pebbles, cracks, glowing torches, vines)
        t.decorPebble = MakeTile($"{name}_Pebble", ExtractSprite(mineSheet, DungeonArtDir, $"{name}_pebble", 9 * 16, 9 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f), floorTint), false);
        t.decorCrack = MakeTile($"{name}_Crack", ExtractSprite(mineSheet, DungeonArtDir, $"{name}_crack", 12 * 16, 10 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f), floorTint), false);
        t.wallTorch = MakeTile($"{name}_Torch", ExtractSprite(mineSheet, DungeonArtDir, $"{name}_torch", 1 * 16, 6 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f)), false);
        t.wallVine = MakeTile($"{name}_Vine", ExtractSprite(mineSheet, DungeonArtDir, $"{name}_vine", 8 * 16, 1 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f)), false);
        t.stalagmiteSprite = ExtractSprite(stalagmiteSheet, DungeonArtDir, $"{name}_stalagmite", 0, 128, 64, 128, 64f, new Vector2(0.5f, 0.15f));

        return t;
    }

    // =========================================================================
    // PHASE 6: CATALOGS, PREFAB, VUNG1 & DUNGEON SCENE INTEGRATION
    // =========================================================================

    private static void RefreshCatalogsAndValidate(DungeonContent content, ToolUpgradeDatabase db, CropData[] allCrops)
    {
        content.cropCatalog = allCrops;
        var allItems = AssetDatabase.FindAssets("t:ItemData", new[] { "Assets" })
            .Select(g => AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(i => i != null && !string.IsNullOrWhiteSpace(i.itemID))
            .ToArray();

        var dupes = allItems.GroupBy(i => i.itemID).Where(g => g.Count() > 1).ToArray();
        if (dupes.Length > 0)
            throw new InvalidOperationException("Duplicate ItemData IDs detected: " + string.Join(", ", dupes.Select(g => g.Key)));

        var missingIcons = allItems.Where(i => i.icon == null).Select(i => $"{i.itemID} ({AssetDatabase.GetAssetPath(i)})").ToArray();
        if (missingIcons.Length > 0)
            throw new InvalidOperationException("ItemData assets with missing icons: " + string.Join(", ", missingIcons));

        foreach (var crop in allCrops)
        {
            if (crop == null) continue;
            if (crop.seedItem == null || crop.seedItem.icon == null || !AssetDatabase.GetAssetPath(crop.seedItem.icon).StartsWith(CropArtDir))
                throw new InvalidOperationException($"Crop {crop.cropID} seed icon is not from {CropArtDir}!");
            if (crop.harvestItem == null || crop.harvestItem.icon == null || !AssetDatabase.GetAssetPath(crop.harvestItem.icon).StartsWith(CropArtDir))
                throw new InvalidOperationException($"Crop {crop.cropID} harvest icon is not from {CropArtDir}!");
            if (crop.growthSprites == null || crop.growthSprites.Any(sp => sp == null || !AssetDatabase.GetAssetPath(sp).StartsWith(CropArtDir)))
                throw new InvalidOperationException($"Crop {crop.cropID} has a growth sprite outside {CropArtDir}!");
        }

        content.itemCatalog = allItems;
        EditorUtility.SetDirty(content);
        EditorUtility.SetDirty(db);
    }

    private static void ResetPlayerHandTransform(GameObject playerRoot)
    {
        if (playerRoot == null) return;
        var hand = playerRoot.transform.Find("Visual/ToolReach/ToolPivot/Hand");
        if (hand != null)
        {
            hand.localPosition = Vector3.zero;
            hand.localRotation = Quaternion.identity;
            hand.localScale = Vector3.one;
            EditorUtility.SetDirty(hand);
        }
    }

    private static void IntegratePlayerAndVung1(AnimatorController controller, CropData[] allCrops, ToolUpgradeDatabase db, DungeonContent content)
    {
        // Update Player.prefab
        const string playerPrefabPath = "Assets/Prefabs/Player.prefab";
        if (File.Exists(playerPrefabPath))
        {
            var pf = PrefabUtility.LoadPrefabContents(playerPrefabPath);
            try
            {
                var anim = pf.GetComponent<Animator>();
                if (anim != null && controller != null) anim.runtimeAnimatorController = controller;
                var fit = pf.GetComponent<FarmInteractionTarget>();
                if (fit != null) fit.cropCatalog = allCrops;
                ResetPlayerHandTransform(pf);
                PrefabUtility.SaveAsPrefabAsset(pf, playerPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(pf); }
        }

        // Update Vung1.unity Player, NPC Seed Merchant, Legacy Pickups, and SnowHex Harvest Nodes
        var scene = EditorSceneManager.OpenScene("Assets/Vung1.unity", OpenSceneMode.Single);
        var player = GameObject.Find("Player");
        if (player != null)
        {
            var anim = player.GetComponent<Animator>();
            if (anim != null && controller != null) { anim.runtimeAnimatorController = controller; EditorUtility.SetDirty(anim); }
            var fit = player.GetComponent<FarmInteractionTarget>();
            if (fit != null) { fit.cropCatalog = allCrops; EditorUtility.SetDirty(fit); }
            ResetPlayerHandTransform(player);
        }

        // Remove legacy ground Starting Pickups in Vung1 that had broken/old crop & tool sprites
        var oldPickups = GameObject.Find("Farm Landscape/03 Fences, Flowers & Props/Starting Pickups");
        if (oldPickups != null)
        {
            Object.DestroyImmediate(oldPickups);
            Debug.Log("[IntegratePlayerAndVung1] Removed legacy 'Starting Pickups' group from Vung1.");
        }

        // Refresh Starting Garden Preview sprites in Vung1 to use new Assets/Crops carrot sprite
        var carrotCrop = allCrops.FirstOrDefault(c => c != null && c.cropID == "crop_carrot");
        var gardenPreview = GameObject.Find("Farm Landscape/03 Fences, Flowers & Props/Starting Garden Preview");
        if (gardenPreview != null && carrotCrop != null && carrotCrop.growthSprites != null && carrotCrop.growthSprites.Length > 0)
        {
            Sprite matureCarrot = carrotCrop.growthSprites[carrotCrop.growthSprites.Length - 1];
            foreach (var sr in gardenPreview.GetComponentsInChildren<SpriteRenderer>(true))
            {
                sr.sprite = matureCarrot;
                EditorUtility.SetDirty(sr);
            }
        }

        // Refresh Fallen branches sprites in SnowHex workshop to use new Debris wood log sprite
        var woodLogSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{DebrisArtDir}/debris_wood_log.png");
        var fallenBranches = GameObject.Find("SnowHex workshop/Fallen branches");
        if (fallenBranches != null && woodLogSprite != null)
        {
            foreach (var sr in fallenBranches.GetComponentsInChildren<SpriteRenderer>(true))
            {
                sr.sprite = woodLogSprite;
                EditorUtility.SetDirty(sr);
            }
        }

        // Upgrade Vung1 NPC Merchant with balanced seed-buying offers for ALL 15 seasonal crops!
        var npc = GameObject.Find("NPC");
        if (npc != null)
        {
            var merch = npc.GetComponent<NPCMerchant>();
            if (merch != null)
            {
                merch.offers ??= new List<TradeOffer>();
                foreach (var crop in allCrops)
                {
                    if (crop == null || crop.seedItem == null) continue;
                    string offerId = $"buy_{crop.seedItem.itemID}";
                    if (merch.offers.Exists(o => o != null && o.id == offerId)) continue;
                    var offer = LoadOrCreate<TradeOffer>($"Assets/Data/Trading/Offers/{offerId}.asset");
                    offer.id = offerId;
                    offer.displayName = $"Mua {crop.seedItem.itemName}";
                    offer.description = crop.seedItem.description;
                    offer.active = true;
                    offer.useLimit = 0;
                    offer.moneyCost = Mathf.Max(10, crop.seedItem.BuyPrice);
                    offer.inputs.Clear();
                    offer.outputs.Clear();
                    offer.outputs.Add(new TradeIngredient(crop.seedItem, 1));
                    EditorUtility.SetDirty(offer);
                    merch.offers.Add(offer);
                }
                EditorUtility.SetDirty(merch);
            }
        }

        // Upgrade SnowHex workshop ToolResourceNode visuals & differentiated HP (Trees=14, Stumps=8, Grass=2)
        var woodLog = AssetDatabase.LoadAssetAtPath<Sprite>($"{DebrisArtDir}/debris_wood_log.png");
        var grassSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/FarmRework/Props/grass_plain_tuft_s0.png");
        var treeSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/FarmRework/Props/tf_oak_s0.png");
        foreach (var node in Object.FindObjectsByType<ToolResourceNode>(FindObjectsSortMode.None))
        {
            var sr = node.GetComponent<SpriteRenderer>();
            if (node.kind == ResourceNodeKind.Tree)
            {
                node.health = 14;
                if (sr != null && treeSprite != null) { sr.sprite = treeSprite; node.transform.localScale = Vector3.one * 0.55f; }
            }
            else if (node.kind == ResourceNodeKind.Stump)
            {
                node.health = 8;
                if (sr != null && woodLog != null) { sr.sprite = woodLog; node.transform.localScale = Vector3.one; }
            }
            else if (node.kind == ResourceNodeKind.Grass)
            {
                node.health = 2;
                if (sr != null && grassSprite != null) { sr.sprite = grassSprite; node.transform.localScale = Vector3.one; }
            }
            EditorUtility.SetDirty(node);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static void IntegrateDungeonScene(DungeonContent content)
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Dungeon.unity", OpenSceneMode.Single);
        var mgr = Object.FindFirstObjectByType<DungeonManager>();
        if (mgr != null)
        {
            mgr.content = content;
            if (mgr.ground != null)
            {
                var gR = mgr.ground.GetComponent<TilemapRenderer>();
                gR.sortingLayerName = "MatDat";
                gR.sortingOrder = 0;

                var parent = mgr.ground.transform.parent;
                if (mgr.walls != null)
                {
                    var wR = mgr.walls.GetComponent<TilemapRenderer>();
                    wR.sortingLayerName = "MatDat";
                    wR.sortingOrder = 1;
                }

                var decorTr = parent.Find("FloorDecor");
                GameObject decorGo;
                if (decorTr == null)
                {
                    decorGo = new GameObject("FloorDecor", typeof(Tilemap), typeof(TilemapRenderer));
                    decorGo.transform.SetParent(parent, false);
                }
                else decorGo = decorTr.gameObject;

                mgr.floorDecor = decorGo.GetComponent<Tilemap>();
                var dR = decorGo.GetComponent<TilemapRenderer>();
                dR.sortingLayerName = "MatDat";
                dR.sortingOrder = 2;
                EditorUtility.SetDirty(mgr);
            }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // =========================================================================
    // HELPERS
    // =========================================================================

    private static Sprite ExtractToolSprite(string name, int col, int row, Color tint)
    {
        return ExtractTightSquareSprite(ToolsSrc, ToolArtDir, name, col * 16, row * 32, 16, 32, 16f, new Vector2(0.24f, 0.24f), tint);
    }

    private static Sprite ExtractWeaponSprite(string name, int col, int row, Color tint, string folder)
    {
        return ExtractTightSquareSprite(WeaponsSrc, folder, name, col * 16, row * 16, 16, 16, 16f, new Vector2(0.22f, 0.22f), tint);
    }

    /// <summary>
    /// Tight-trims transparent margins and centers the pixel art inside a clean square canvas (+1px safe border)
    /// so Inventory/Hotbar icons fill their slots crisply and world-held tools sit tightly in the player's hand.
    /// </summary>
    private static Sprite ExtractTightSquareSprite(string srcPath, string folder, string name, int x, int topY, int w, int h, float ppu, Vector2 pivot, Color? tint = null)
    {
        string key = $"{folder}/{name}";
        if (SpriteCache.TryGetValue(key, out var cached)) return cached;

        var src = LoadRaw(srcPath);
        int blY = Mathf.Clamp(src.height - topY - h, 0, src.height - h);
        int blX = Mathf.Clamp(x, 0, src.width - w);
        var pixels = src.GetPixels(blX, blY, w, h);

        int minX = w, minY = h, maxX = -1, maxY = -1;
        for (int py = 0; py < h; py++)
            for (int px = 0; px < w; px++)
            {
                var c = pixels[py * w + px];
                if (c.a > 0.1f)
                {
                    if (px < minX) minX = px;
                    if (px > maxX) maxX = px;
                    if (py < minY) minY = py;
                    if (py > maxY) maxY = py;
                }
            }

        int trimW = maxX >= minX ? (maxX - minX + 1) : w;
        int trimH = maxY >= minY ? (maxY - minY + 1) : h;
        int side = Mathf.Max(trimW, trimH) + 2; // +1px clean breathing border all around
        int offX = (side - trimW) / 2;
        int offY = (side - trimH) / 2;

        var dst = new Texture2D(side, side, TextureFormat.RGBA32, false);
        var clear = new Color[side * side];
        dst.SetPixels(clear);
        Color tColor = tint ?? Color.white;
        for (int py = 0; py < trimH; py++)
            for (int px = 0; px < trimW; px++)
            {
                var c = pixels[(minY + py) * w + (minX + px)];
                if (c.a > 0.05f && tColor != Color.white)
                    c = new Color(c.r * tColor.r, c.g * tColor.g, c.b * tColor.b, c.a);
                dst.SetPixel(offX + px, offY + py, c);
            }
        dst.Apply();

        string outPath = $"{folder}/{name}.png";
        File.WriteAllBytes(outPath, dst.EncodeToPNG());
        Object.DestroyImmediate(dst);
        AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);

        var imp = (TextureImporter)AssetImporter.GetAtPath(outPath);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = ppu;
        imp.filterMode = FilterMode.Point;
        imp.mipmapEnabled = false;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.alphaIsTransparency = true;
        var s = new TextureImporterSettings();
        imp.ReadTextureSettings(s);
        s.spriteAlignment = (int)SpriteAlignment.Custom;
        s.spritePivot = pivot;
        s.spriteMeshType = SpriteMeshType.FullRect;
        imp.SetTextureSettings(s);
        imp.SaveAndReimport();

        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(outPath);
        SpriteCache[key] = sp;
        return sp;
    }

    private static Sprite ExtractSprite(string srcPath, string folder, string name, int x, int topY, int w, int h, float ppu, Vector2 pivot, Color? tint = null)
    {
        string key = $"{folder}/{name}";
        if (SpriteCache.TryGetValue(key, out var cached)) return cached;

        var src = LoadRaw(srcPath);
        int blY = Mathf.Clamp(src.height - topY - h, 0, src.height - h);
        int blX = Mathf.Clamp(x, 0, src.width - w);
        var pixels = src.GetPixels(blX, blY, w, h);
        if (tint.HasValue && tint.Value != Color.white)
        {
            Color t = tint.Value;
            for (int i = 0; i < pixels.Length; i++)
                if (pixels[i].a > 0.05f)
                    pixels[i] = new Color(pixels[i].r * t.r, pixels[i].g * t.g, pixels[i].b * t.b, pixels[i].a);
        }

        var dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
        dst.SetPixels(pixels);
        dst.Apply();
        string outPath = $"{folder}/{name}.png";
        File.WriteAllBytes(outPath, dst.EncodeToPNG());
        Object.DestroyImmediate(dst);
        AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);

        var imp = (TextureImporter)AssetImporter.GetAtPath(outPath);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = ppu;
        imp.filterMode = FilterMode.Point;
        imp.mipmapEnabled = false;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.alphaIsTransparency = true;
        var s = new TextureImporterSettings();
        imp.ReadTextureSettings(s);
        s.spriteAlignment = (int)SpriteAlignment.Custom;
        s.spritePivot = pivot;
        s.spriteMeshType = SpriteMeshType.FullRect;
        imp.SetTextureSettings(s);
        imp.SaveAndReimport();

        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(outPath);
        SpriteCache[key] = sp;
        return sp;
    }

    private static Tile MakeTile(string name, Sprite sprite, bool solid)
    {
        string path = $"{DungeonTileDir}/{name}.asset";
        var tile = LoadOrCreate<Tile>(path);
        tile.sprite = sprite;
        tile.colliderType = solid ? Tile.ColliderType.Grid : Tile.ColliderType.None;
        tile.color = Color.white;
        EditorUtility.SetDirty(tile);
        return tile;
    }

    private static Texture2D LoadRaw(string path)
    {
        if (TexCache.TryGetValue(path, out var tex)) return tex;
        if (!File.Exists(path)) throw new FileNotFoundException($"Missing source PNG: {path}");
        tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(path));
        tex.filterMode = FilterMode.Point;
        TexCache[path] = tex;
        return tex;
    }

    private static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) { asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset, path); }
        return asset;
    }

    private static ItemData FindItemById(string id)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:ItemData", new[] { "Assets/Data" }))
        {
            var item = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
            if (item != null && string.Equals(item.itemID, id, StringComparison.OrdinalIgnoreCase))
                return item;
        }
        return null;
    }

    private static void SetItemPrices(ItemData item, int buy, int sell)
    {
        var so = new SerializedObject(item);
        so.FindProperty("buyPrice").intValue = Mathf.Max(0, buy);
        so.FindProperty("sellPrice").intValue = Mathf.Max(0, sell);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void EnsureCollectablePrefab(ItemData item, string prefabPath, bool updateExistingSprite = false)
    {
        if (item.collectablePrefab != null)
        {
            if (updateExistingSprite && item.icon != null)
            {
                var pPath = AssetDatabase.GetAssetPath(item.collectablePrefab);
                if (!string.IsNullOrEmpty(pPath))
                {
                    var pf = PrefabUtility.LoadPrefabContents(pPath);
                    try
                    {
                        var sr0 = pf.GetComponent<SpriteRenderer>();
                        if (sr0 != null) { sr0.sprite = item.icon; sr0.enabled = true; }
                        PrefabUtility.SaveAsPrefabAsset(pf, pPath);
                    }
                    finally { PrefabUtility.UnloadPrefabContents(pf); }
                }
            }
            return;
        }
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (existing != null) { item.collectablePrefab = existing; return; }

        var go = new GameObject(item.itemID, typeof(SpriteRenderer), typeof(CircleCollider2D), typeof(Collectable));
        var sr = go.GetComponent<SpriteRenderer>();
        sr.sprite = item.icon;
        sr.sortingLayerName = "NguoiChoi";
        var col = go.GetComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.28f;
        go.transform.localScale = Vector3.one * 0.65f;
        var cs = new SerializedObject(go.GetComponent<Collectable>());
        cs.FindProperty("itemData").objectReferenceValue = item;
        cs.ApplyModifiedPropertiesWithoutUndo();
        item.collectablePrefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        Object.DestroyImmediate(go);
    }
}
