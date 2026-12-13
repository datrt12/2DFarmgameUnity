using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarmDungeon;
using FarmGame.Farmhouse;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

/// <summary>
/// Comprehensive Stardew Valley-style Farm Environment, Soil Tilemap, Four-Season Vegetation,
/// Farm Layout, and Greenhouse Rework Builder for Assets/Vung1.unity.
/// Never modifies original PNG files under Assets/Titemap/Stardew valley/.
/// </summary>
public static class FarmEnvironmentReworkBuilder
{
    private const string ScenePath = "Assets/Vung1.unity";
    private const string RootArtDir = "Assets/Art/FarmRework";
    private const string SoilDir = RootArtDir + "/Soil";
    private const string SoilTileDir = RootArtDir + "/SoilTiles";
    private const string EnvTileDir = RootArtDir + "/EnvTiles";
    private const string PropDir = RootArtDir + "/Props";
    private const string BuildingDir = RootArtDir + "/Buildings";
    private const string GreenhouseArtDir = RootArtDir + "/Greenhouse";
    private const string SeasonLibraryPath = "Assets/Data/FarmSeasonLibrary.asset";

    private const string StardewRoot = "Assets/Titemap/Stardew valley";
    private const string DirtTreeGrass = StardewRoot + "/LooseSprites/Dirt, Tree, Grass";
    private const string HoeDirtDrySrc = DirtTreeGrass + "/hoeDirt..png";
    private const string HoeDirtWetSrc = DirtTreeGrass + "/hoeDirtDark..png";
    private const string HoeDirtSnowSrc = DirtTreeGrass + "/hoeDirtSnow..png";
    private const string GrassSrc = DirtTreeGrass + "/grass..png";
    private static readonly string[] SeasonOutdoorsSrc =
    {
        DirtTreeGrass + "/spring_outdoorsTileSheet..png",
        DirtTreeGrass + "/summer_outdoorsTileSheet..png",
        DirtTreeGrass + "/fall_outdoorsTileSheet..png",
        DirtTreeGrass + "/winter_outdoorsTileSheet..png"
    };

    private const string HousesSrc = StardewRoot + "/Buildings/houses..png";
    private const string BarnSrc = StardewRoot + "/Buildings/Barn..png";
    private const string CoopSrc = StardewRoot + "/Buildings/Coop..png";
    private const string WellSrc = StardewRoot + "/Buildings/Well..png";
    private const string GreenhouseIntSrc = StardewRoot + "/Maps/GreenHouseInterior..png";
    private const string FlooringSrc = StardewRoot + "/TerrainFeatures/Flooring..png";
    private const string FruitTreesSrc = StardewRoot + "/TileSheets/fruitTrees..png";
    private const string BushesSrc = StardewRoot + "/TileSheets/bushes..png";
    private const string CraftablesSrc = StardewRoot + "/TileSheets/Craftables..png";
    private const string FurnitureSrc = StardewRoot + "/TileSheets/furniture..png";
    private const string FenceSrc = StardewRoot + "/LooseSprites/Fence1..png";

    private static readonly Dictionary<string, Texture2D> RawTexCache = new();
    private static readonly Dictionary<string, Sprite> ExtractedSprites = new();
    private static readonly Dictionary<string, Tile> CreatedTiles = new();

    private static readonly Vector3 GreenhouseOrigin = new Vector3(320f, 0f, 0f);
    private const int GhOriginX = 320;
    private const int GhOriginY = 0;

    // 4-cardinal mask (N=1, E=2, S=4, W=8) -> Stardew hoeDirt 4x4 grid (col, topRow)
    private static readonly (int col, int row)[] HoeDirtCardinalCoords =
    {
        (0, 0), // 0: isolated
        (0, 3), // 1: N
        (1, 3), // 2: E
        (1, 2), // 3: N|E (BL corner)
        (0, 1), // 4: S
        (0, 2), // 5: N|S
        (1, 0), // 6: E|S (TL corner)
        (1, 1), // 7: N|E|S (left edge)
        (3, 3), // 8: W
        (3, 2), // 9: N|W (BR corner)
        (2, 3), // 10: W|E
        (2, 2), // 11: N|W|E (bottom edge)
        (3, 0), // 12: W|S (TR corner)
        (3, 1), // 13: N|W|S (right edge)
        (2, 0), // 14: W|E|S (top edge)
        (2, 1), // 15: N|E|S|W (center)
    };

    [MenuItem("FarmGame/Season/Preview Spring")] public static void PreviewSpring() => PreviewSeason(SeasonType.Spring);
    [MenuItem("FarmGame/Season/Preview Summer")] public static void PreviewSummer() => PreviewSeason(SeasonType.Summer);
    [MenuItem("FarmGame/Season/Preview Autumn")] public static void PreviewAutumn() => PreviewSeason(SeasonType.Autumn);
    [MenuItem("FarmGame/Season/Preview Winter")] public static void PreviewWinter() => PreviewSeason(SeasonType.Winter);

    private static void PreviewSeason(SeasonType season)
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("Stop Play Mode before using Edit Mode season preview.");
            return;
        }
        var ctrl = Object.FindFirstObjectByType<FarmSeasonController>();
        if (ctrl == null)
        {
            Debug.LogError("No FarmSeasonController found in active scene.");
            return;
        }
        ctrl.ApplySeason(season);
        EditorUtility.SetDirty(ctrl);
        EditorSceneManager.MarkSceneDirty(ctrl.gameObject.scene);
        SceneView.RepaintAll();
        Debug.Log($"[FarmSeasonController] Preview applied: {season}");
    }

    [MenuItem("FarmGame/Map/Run Complete Farm Environment Rework")]
    public static void RunCompleteRework()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Exit Play Mode before running Farm Environment Rework.");

        RawTexCache.Clear();
        ExtractedSprites.Clear();
        CreatedTiles.Clear();

        Directory.CreateDirectory(SoilDir);
        Directory.CreateDirectory(SoilTileDir);
        Directory.CreateDirectory(EnvTileDir);
        Directory.CreateDirectory(PropDir);
        Directory.CreateDirectory(BuildingDir);
        Directory.CreateDirectory(GreenhouseArtDir);

        try
        {
            // 1. Build 3 Stardew Soil States (hoeDirt, hoeDirtDark, hoeDirtSnow) & assign FarmingSettings
            var settings = BuildStardewSoilSettings();

            // 2. Configure all 11 CropData seasonal flags & Player cropCatalog
            ConfigureSeasonalCropData();

            // 3. Build FarmSeasonLibrary (4-season tilemaps + 4-season trees, fruit trees, bushes, grass, props)
            var seasonLib = BuildFarmSeasonLibrary();

            // 4. Extract Buildings, Animals, Greenhouse interior assets
            var extraSprites = ExtractBuildingsAndExtras();

            // 5. Open Vung1.unity and rebuild Farm Layout + Greenhouse Exterior & Interior
            RebuildVung1Scene(settings, seasonLib, extraSprites);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[FarmEnvironmentRework] COMPLETE! Soil states, seasonal vegetation, Greenhouse, and Vung1 farm layout rebuilt cleanly.");
        }
        finally
        {
            foreach (var tex in RawTexCache.Values)
                if (tex != null) Object.DestroyImmediate(tex);
            RawTexCache.Clear();
        }
    }

    // =========================================================================
    // 1. SOIL TILES (hoeDirt..png, hoeDirtDark..png, hoeDirtSnow..png)
    // =========================================================================

    private static FarmingSettings BuildStardewSoilSettings()
    {
        var settings = AssetDatabase.LoadAssetAtPath<FarmingSettings>("Assets/Resources/FarmingSettings.asset");
        if (settings == null)
            throw new InvalidOperationException("Missing Assets/Resources/FarmingSettings.asset");

        settings.dryTiles = BuildHoeDirtTileArray(HoeDirtDrySrc, "HoeDirtDry");
        settings.wetTiles = BuildHoeDirtTileArray(HoeDirtWetSrc, "HoeDirtWet");
        settings.snowTiles = BuildHoeDirtTileArray(HoeDirtSnowSrc, "HoeDirtSnow");
        EditorUtility.SetDirty(settings);
        return settings;
    }

    private static TileBase[] BuildHoeDirtTileArray(string sourcePngPath, string label)
    {
        var src = LoadRaw(sourcePngPath);
        // Left 64x64 of Stardew's 128x64 hoeDirt sheet contains the exact 4x4 (16-tile) auto-tile layout.
        var copyTex = CropTopLeft(src, 0, 0, 64, 64);
        string pngPath = $"{SoilDir}/{label}.png";
        File.WriteAllBytes(pngPath, copyTex.EncodeToPNG());
        Object.DestroyImmediate(copyTex);
        AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);

        var importer = (TextureImporter)AssetImporter.GetAtPath(pngPath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = 16;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;

        var factories = new SpriteDataProviderFactories();
        factories.Init();
        var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();
        var oldRects = provider.GetSpriteRects();

        var newRects = new SpriteRect[16];
        for (int mask = 0; mask < 16; mask++)
        {
            var (col, topRow) = HoeDirtCardinalCoords[mask];
            int blY = 64 - (topRow + 1) * 16;
            string sName = $"{label}_{mask}";
            newRects[mask] = new SpriteRect
            {
                name = sName,
                rect = new Rect(col * 16, blY, 16, 16),
                pivot = new Vector2(0.5f, 0.5f),
                alignment = SpriteAlignment.Center,
                spriteID = oldRects.FirstOrDefault(r => r.name == sName)?.spriteID ?? GUID.Generate()
            };
        }
        provider.SetSpriteRects(newRects);
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>()
            ?.SetNameFileIdPairs(newRects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
        provider.Apply();
        importer.SaveAndReimport();

        var sprites = AssetDatabase.LoadAllAssetsAtPath(pngPath).OfType<Sprite>().ToDictionary(s => s.name);
        var tiles16 = new TileBase[16];
        for (int mask = 0; mask < 16; mask++)
        {
            string sName = $"{label}_{mask}";
            string tilePath = $"{SoilTileDir}/{sName}.asset";
            var tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
            if (tile == null)
            {
                tile = ScriptableObject.CreateInstance<Tile>();
                AssetDatabase.CreateAsset(tile, tilePath);
            }
            tile.sprite = sprites[sName];
            tile.colliderType = Tile.ColliderType.None;
            tile.color = Color.white;
            EditorUtility.SetDirty(tile);
            tiles16[mask] = tile;
        }
        return tiles16;
    }

    // =========================================================================
    // 2. SEASONAL CROP DATA CONFIGURATION
    // =========================================================================

    private static void ConfigureSeasonalCropData()
    {
        var seasonMap = new Dictionary<string, (bool sp, bool su, bool au, bool wi)>(StringComparer.OrdinalIgnoreCase)
        {
            ["ParsnipCrop"] = (true, false, false, false),
            ["PotatoCrop"] = (true, false, false, false),
            ["CauliflowerCrop"] = (true, false, false, false),
            ["KaleCrop"] = (true, false, false, false),
            ["CarrotCrop"] = (true, false, true, false),
            ["RadishCrop"] = (false, true, false, false),
            ["CabbageCrop"] = (false, true, false, false),
            ["WheatCrop"] = (false, true, true, false),
            ["SunflowerCrop"] = (false, true, true, false),
            ["PumpkinCrop"] = (false, false, true, false),
            ["beetrootCrop"] = (false, false, true, false),
        };

        var allCrops = new List<CropData>();
        foreach (var guid in AssetDatabase.FindAssets("t:CropData", new[] { "Assets/Data/Crop" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var crop = AssetDatabase.LoadAssetAtPath<CropData>(path);
            if (crop == null) continue;
            if (seasonMap.TryGetValue(crop.name, out var s))
            {
                crop.growInSpring = s.sp;
                crop.growInSummer = s.su;
                crop.growInAutumn = s.au;
                crop.growInWinter = s.wi;
            }
            else
            {
                crop.growInWinter = false;
            }
            EditorUtility.SetDirty(crop);
            allCrops.Add(crop);
        }

        allCrops.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        var cropArray = allCrops.ToArray();

        // Update Player prefab so all 11 seeds are always resolvable
        string playerPrefabPath = "Assets/Prefabs/Player.prefab";
        if (File.Exists(playerPrefabPath))
        {
            var pf = PrefabUtility.LoadPrefabContents(playerPrefabPath);
            var fit = pf.GetComponent<FarmInteractionTarget>();
            if (fit != null)
            {
                fit.cropCatalog = cropArray;
                EditorUtility.SetDirty(fit);
            }
            PrefabUtility.SaveAsPrefabAsset(pf, playerPrefabPath);
            PrefabUtility.UnloadPrefabContents(pf);
        }
    }

    // =========================================================================
    // 3. FOUR-SEASON LIBRARY (TILEMAPS + VEGETATION + PROPS)
    // =========================================================================

    private static FarmSeasonLibrary BuildFarmSeasonLibrary()
    {
        var lib = AssetDatabase.LoadAssetAtPath<FarmSeasonLibrary>(SeasonLibraryPath);
        if (lib == null)
        {
            lib = ScriptableObject.CreateInstance<FarmSeasonLibrary>();
            AssetDatabase.CreateAsset(lib, SeasonLibraryPath);
        }

        lib.spriteStyles.Clear();
        lib.backgroundSwaps.Clear();
        lib.outdoorGroundSwaps.Clear();
        lib.detailSwaps.Clear();

        // --- A. Background grass & meadow swaps (from 4-season outdoorsTileSheet) ---
        AddOutdoorsTileSwap(lib.backgroundSwaps, "grass_a", 0, 11);
        AddOutdoorsTileSwap(lib.backgroundSwaps, "grass_b", 1, 11);
        AddOutdoorsTileSwap(lib.backgroundSwaps, "grass_c", 2, 11);
        AddOutdoorsTileSwap(lib.backgroundSwaps, "grass_d", 3, 11);
        AddOutdoorsTileSwap(lib.backgroundSwaps, "grass_flower_a", 0, 6);
        AddOutdoorsTileSwap(lib.backgroundSwaps, "grass_flower_b", 1, 6);
        AddOutdoorsTileSwap(lib.backgroundSwaps, "grass_flower_c", 2, 6);

        // --- B. Outdoor cultivable bed swaps (pure seamless flat dirt in Sp/Su/Fa, pure snow in Wi) ---
        AddOutdoorsTileSwap(lib.outdoorGroundSwaps, "bed_dirt_a", 1, 9, forceOverwrite: true);
        AddOutdoorsTileSwap(lib.outdoorGroundSwaps, "bed_dirt_b", 2, 9, forceOverwrite: true);
        AddOutdoorsTileSwap(lib.outdoorGroundSwaps, "bed_dirt_c", 1, 9, forceOverwrite: true);
        AddOutdoorsTileSwap(lib.outdoorGroundSwaps, "bed_dirt_d", 2, 9, forceOverwrite: true);

        // --- C. Ground decoration detail swaps ---
        AddOutdoorsTileSwap(lib.detailSwaps, "detail_tuft_a", 4, 12);
        AddOutdoorsTileSwap(lib.detailSwaps, "detail_tuft_b", 5, 12);
        AddOutdoorsTileSwap(lib.detailSwaps, "detail_flower_a", 7, 10);
        AddOutdoorsTileSwap(lib.detailSwaps, "detail_flower_b", 7, 12);
        AddOutdoorsTileSwap(lib.detailSwaps, "detail_pebble", 7, 9);
        AddOutdoorsTileSwap(lib.detailSwaps, "detail_lilypad", 10, 11);

        // --- D. Four-season Tree, Fruit Tree, Bush, Grass, and Prop Sprite Styles ---
        // Trees from outdoorsTileSheet (native 16 PPU, bottom-anchored pivot!)
        AddOutdoorsStyle(lib, "tree_oak", 0, 0, 48, 96, 16f, new Vector2(0.5f, 0.08f));
        AddOutdoorsStyle(lib, "tree_maple", 48, 0, 48, 96, 16f, new Vector2(0.5f, 0.08f));
        AddOutdoorsStyle(lib, "tree_broadleaf", 96, 0, 64, 112, 16f, new Vector2(0.5f, 0.08f));
        AddOutdoorsStyle(lib, "tree_pine", 160, 0, 48, 96, 16f, new Vector2(0.5f, 0.08f));
        AddGiantBlossomTreeStyle(lib, "tree_blossom_giant");

        // Additional crisp standalone TerrainFeatures trees (tree1=Oak, tree2=Maple, tree3=Pine)
        AddCustomStyle(lib, "tf_oak", new[]
        {
            (StardewRoot + "/TerrainFeatures/tree1_spring..png", 0, 0, 48, 96),
            (StardewRoot + "/TerrainFeatures/tree1_summer..png", 0, 0, 48, 96),
            (StardewRoot + "/TerrainFeatures/tree1_fall..png", 0, 0, 48, 96),
            (StardewRoot + "/TerrainFeatures/tree1_winter..png", 0, 0, 48, 96),
        }, 16f, new Vector2(0.5f, 0.06f));

        AddCustomStyle(lib, "tf_maple", new[]
        {
            (StardewRoot + "/TerrainFeatures/tree2_spring..png", 0, 0, 48, 96),
            (StardewRoot + "/TerrainFeatures/tree2_summer..png", 0, 0, 48, 96),
            (StardewRoot + "/TerrainFeatures/tree2_fall..png", 0, 0, 48, 96),
            (StardewRoot + "/TerrainFeatures/tree2_winter..png", 0, 0, 48, 96),
        }, 16f, new Vector2(0.5f, 0.06f));

        AddCustomStyle(lib, "tf_pine", new[]
        {
            (StardewRoot + "/TerrainFeatures/tree3_spring..png", 0, 0, 48, 96),
            (StardewRoot + "/TerrainFeatures/tree3_spring..png", 0, 0, 48, 96),
            (StardewRoot + "/TerrainFeatures/tree3_fall..png", 0, 0, 48, 96),
            (StardewRoot + "/TerrainFeatures/tree3_winter..png", 0, 0, 48, 96),
        }, 16f, new Vector2(0.5f, 0.06f));

        // 5 Fruit Trees from TileSheets/fruitTrees..png (48x80 each, cols 4,5,6,7 = Spring,Summer,Fall,Winter)
        AddFruitTreeStyle(lib, "fruit_cherry", 0);
        AddFruitTreeStyle(lib, "fruit_apricot", 1);
        AddFruitTreeStyle(lib, "fruit_orange", 2);
        AddFruitTreeStyle(lib, "fruit_peach", 3);
        AddFruitTreeStyle(lib, "fruit_apple", 5);

        // Seasonal Bushes from TileSheets/bushes..png
        AddCustomStyle(lib, "bush_flower", new[]
        {
            (BushesSrc, 32, 96, 32, 32),  // Spring pink flower bush
            (BushesSrc, 64, 96, 32, 32),  // Summer yellow berry bush
            (BushesSrc, 32, 48, 32, 32),  // Fall autumn berry bush
            (BushesSrc, 96, 96, 32, 32),  // Winter frosted berry bush
        }, 16f, new Vector2(0.5f, 0.14f));

        AddCustomStyle(lib, "bush_medium", new[]
        {
            (BushesSrc, 0, 96, 32, 32),   // Spring green
            (BushesSrc, 0, 0, 32, 32),    // Summer lush green
            (BushesSrc, 0, 48, 32, 32),   // Fall amber
            (BushesSrc, 64, 48, 32, 32),  // Winter icy blue
        }, 16f, new Vector2(0.5f, 0.14f));

        AddCustomStyle(lib, "bush_large", new[]
        {
            (BushesSrc, 0, 128, 48, 48),  // Spring green large
            (BushesSrc, 48, 176, 48, 48), // Summer dense green large
            (BushesSrc, 48, 128, 48, 48), // Fall crimson large
            (BushesSrc, 0, 176, 48, 48),  // Winter icy blue large
        }, 16f, new Vector2(0.5f, 0.12f));

        // Seasonal Grass Tufts from LooseSprites/Dirt, Tree, Grass/grass..png (15x20 each)
        AddCustomStyle(lib, "grass_flower_tuft", new[]
        {
            (GrassSrc, 0, 0, 15, 20),     // Spring pink flower grass
            (GrassSrc, 0, 20, 15, 20),    // Summer orange flower grass
            (GrassSrc, 0, 40, 15, 20),    // Fall amber grass
            (GrassSrc, 0, 80, 15, 20),    // Winter frost grass
        }, 16f, new Vector2(0.5f, 0.12f));

        AddCustomStyle(lib, "grass_plain_tuft", new[]
        {
            (GrassSrc, 15, 0, 15, 20),
            (GrassSrc, 15, 20, 15, 20),
            (GrassSrc, 15, 40, 15, 20),
            (GrassSrc, 15, 80, 15, 20),
        }, 16f, new Vector2(0.5f, 0.12f));

        // Seasonal Farm Props & Structures from outdoorsTileSheet
        AddOutdoorsStyle(lib, "silo_seasonal", 352, 0, 48, 64, 16f, new Vector2(0.5f, 0.08f));
        AddOutdoorsStyle(lib, "shipping_bin", 192, 224, 32, 32, 16f, new Vector2(0.5f, 0.14f));
        AddOutdoorsStyle(lib, "flower_planter", 368, 64, 16, 32, 16f, new Vector2(0.5f, 0.14f));
        AddOutdoorsStyle(lib, "wood_log_seat", 208, 176, 32, 16, 16f, new Vector2(0.5f, 0.25f));

        // Seasonal tints for paths & water
        lib.pathColors = new[]
        {
            new Color(1.00f, 0.99f, 0.95f, 1f),
            new Color(1.00f, 0.98f, 0.92f, 1f),
            new Color(0.96f, 0.85f, 0.72f, 1f),
            new Color(0.84f, 0.91f, 0.97f, 1f)
        };
        lib.waterColors = new[]
        {
            new Color(0.86f, 0.96f, 1.00f, 1f),
            new Color(0.80f, 0.95f, 1.00f, 1f),
            new Color(0.80f, 0.90f, 0.96f, 1f),
            new Color(0.88f, 0.95f, 1.00f, 1f)
        };

        EditorUtility.SetDirty(lib);
        return lib;
    }

    private static void AddOutdoorsTileSwap(List<FarmSeasonTileSwap> targetList, string key, int col, int topRow, bool forceOverwrite = false)
    {
        var swap = new FarmSeasonTileSwap { key = key, tiles = new TileBase[4] };
        for (int s = 0; s < 4; s++)
        {
            string sKey = $"{key}_s{s}";
            var sp = ExtractSprite(SeasonOutdoorsSrc[s], EnvTileDir, sKey, col * 16, topRow * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f), forceOverwrite);
            swap.tiles[s] = EnsureTile(EnvTileDir, sKey, sp);
        }
        targetList.Add(swap);
    }

    private static void AddOutdoorsStyle(FarmSeasonLibrary lib, string key, int x, int topY, int w, int h, float ppu, Vector2 pivot)
    {
        var style = new FarmSeasonSpriteStyle { key = key, sprites = new Sprite[4] };
        for (int s = 0; s < 4; s++)
            style.sprites[s] = ExtractSprite(SeasonOutdoorsSrc[s], PropDir, $"{key}_s{s}", x, topY, w, h, ppu, pivot);
        lib.spriteStyles.Add(style);
    }

    private static void AddGiantBlossomTreeStyle(FarmSeasonLibrary lib, string key)
    {
        var style = new FarmSeasonSpriteStyle { key = key, sprites = new Sprite[4] };
        for (int s = 0; s < 4; s++)
        {
            var src = LoadRaw(SeasonOutdoorsSrc[s]);
            var tex = CropTopLeft(src, 256, 0, 80, 112);
            // Cleanly mask out neighboring tilesheet props beside the trunk (left door x<26 & right arch x>=62 below canopy)
            for (int ty = 64; ty < 112; ty++)
            {
                int blY = 112 - 1 - ty;
                for (int px = 0; px < 80; px++)
                {
                    if (px < 33 || px >= 60)
                        tex.SetPixel(px, blY, Color.clear);
                }
            }
            tex.Apply();
            string pngPath = $"{PropDir}/{key}_s{s}.png";
            File.WriteAllBytes(pngPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);
            ConfigureSingleSpriteImporter(pngPath, 16f, new Vector2(0.5f, 0.09f), FilterMode.Point);
            style.sprites[s] = AssetDatabase.LoadAssetAtPath<Sprite>(pngPath);
        }
        lib.spriteStyles.Add(style);
    }

    private static void AddCustomStyle(FarmSeasonLibrary lib, string key, (string src, int x, int topY, int w, int h)[] specs, float ppu, Vector2 pivot)
    {
        var style = new FarmSeasonSpriteStyle { key = key, sprites = new Sprite[4] };
        for (int s = 0; s < 4; s++)
            style.sprites[s] = ExtractSprite(specs[s].src, PropDir, $"{key}_s{s}", specs[s].x, specs[s].topY, specs[s].w, specs[s].h, ppu, pivot);
        lib.spriteStyles.Add(style);
    }

    private static void AddFruitTreeStyle(FarmSeasonLibrary lib, string key, int rowIndex)
    {
        var style = new FarmSeasonSpriteStyle { key = key, sprites = new Sprite[4] };
        int topY = rowIndex * 80;
        for (int s = 0; s < 4; s++)
        {
            int x = (4 + s) * 48;
            style.sprites[s] = ExtractSprite(FruitTreesSrc, PropDir, $"{key}_s{s}", x, topY, 48, 80, 16f, new Vector2(0.5f, 0.08f));
        }
        lib.spriteStyles.Add(style);
    }

    // =========================================================================
    // 4. EXTRACT BUILDINGS, ANIMALS, FENCES & GREENHOUSE INTERIOR ASSETS
    // =========================================================================

    private static Dictionary<string, Sprite> ExtractBuildingsAndExtras()
    {
        var dict = new Dictionary<string, Sprite>();

        // Buildings (bottom-anchored pivot, authentic Stardew scale matching Farmhouse 22 PPU)
        dict["greenhouse_ext"] = ExtractSprite(HousesSrc, BuildingDir, "greenhouse_ext", 160, 160, 112, 160, 18f, new Vector2(0.5f, 0.08f));
        dict["barn_ext"] = ExtractBuildingClean(BarnSrc, "barn_ext", 0, 0, 112, 112, 18f, new Vector2(0.5f, 0.08f), new RectInt(44, 72, 36, 40));
        dict["coop_ext"] = ExtractBuildingClean(CoopSrc, "coop_ext", 0, 0, 96, 112, 18f, new Vector2(0.5f, 0.08f), new RectInt(32, 84, 18, 28));
        dict["well_ext"] = ExtractSprite(WellSrc, BuildingDir, "well_ext", 0, 0, 48, 80, 16f, new Vector2(0.5f, 0.14f));

        // Fences (Stardew Fence1..png)
        dict["fence_h"] = ExtractSprite(FenceSrc, PropDir, "fence_h", 16, 64, 16, 32, 16f, new Vector2(0.5f, 0.22f));
        dict["fence_v"] = ExtractSprite(FenceSrc, PropDir, "fence_v", 0, 32, 16, 32, 16f, new Vector2(0.5f, 0.22f));
        dict["fence_post"] = ExtractSprite(FenceSrc, PropDir, "fence_post", 32, 32, 16, 32, 16f, new Vector2(0.5f, 0.22f));

        // Cute Farm Animals for the Animal Pasture
        dict["cow_brown"] = ExtractSprite(StardewRoot + "/Animals/Brown Cow..png", PropDir, "cow_brown", 0, 32, 32, 32, 16f, new Vector2(0.5f, 0.15f));
        dict["cow_white"] = ExtractSprite(StardewRoot + "/Animals/White Cow..png", PropDir, "cow_white", 0, 32, 32, 32, 16f, new Vector2(0.5f, 0.15f));
        dict["chicken_white"] = ExtractSprite(StardewRoot + "/Animals/White Chicken..png", PropDir, "chicken_white", 0, 0, 16, 16, 16f, new Vector2(0.5f, 0.15f));
        dict["chicken_brown"] = ExtractSprite(StardewRoot + "/Animals/Brown Chicken..png", PropDir, "chicken_brown", 0, 0, 16, 16, 16f, new Vector2(0.5f, 0.15f));
        dict["duck"] = ExtractSprite(StardewRoot + "/Animals/Duck..png", PropDir, "duck", 0, 0, 16, 16, 16f, new Vector2(0.5f, 0.15f));
        dict["sheep"] = ExtractSprite(StardewRoot + "/Animals/Sheep..png", PropDir, "sheep", 0, 32, 32, 32, 16f, new Vector2(0.5f, 0.15f));

        // Craftables & Interior Potted Plants for Greenhouse
        dict["potted_1"] = ExtractSprite(FurnitureSrc, GreenhouseArtDir, "potted_1", 0, 688, 16, 32, 16f, new Vector2(0.5f, 0.18f));
        dict["potted_2"] = ExtractSprite(FurnitureSrc, GreenhouseArtDir, "potted_2", 32, 688, 16, 32, 16f, new Vector2(0.5f, 0.18f));
        dict["potted_3"] = ExtractSprite(FurnitureSrc, GreenhouseArtDir, "potted_3", 48, 688, 16, 32, 16f, new Vector2(0.5f, 0.18f));
        dict["lamp_post"] = ExtractSprite(CraftablesSrc, PropDir, "lamp_post", 0, 608, 16, 32, 16f, new Vector2(0.5f, 0.14f));
        dict["barrel"] = ExtractSprite(CraftablesSrc, PropDir, "barrel", 80, 416, 16, 32, 16f, new Vector2(0.5f, 0.20f));
        dict["flower_barrel"] = ExtractSprite(CraftablesSrc, PropDir, "flower_barrel", 64, 416, 16, 32, 16f, new Vector2(0.5f, 0.20f));
        dict["keg"] = ExtractSprite(CraftablesSrc, GreenhouseArtDir, "keg", 64, 32, 16, 32, 16f, new Vector2(0.5f, 0.18f));
        dict["preserve_jar"] = ExtractSprite(CraftablesSrc, GreenhouseArtDir, "preserve_jar", 112, 32, 16, 32, 16f, new Vector2(0.5f, 0.18f));
        dict["doormat"] = ExtractSprite(FurnitureSrc, GreenhouseArtDir, "doormat", 480, 800, 16, 32, 16f, new Vector2(0.5f, 0.5f));

        // Greenhouse interior wall glass panel (cols 0..15, rows 2..7 -> 256x96 glass skylight wall!)
        dict["gh_glass_panel"] = ExtractSprite(GreenhouseIntSrc, GreenhouseArtDir, "gh_glass_panel", 0, 32, 96, 96, 16f, new Vector2(0.5f, 0f));
        dict["gh_glass_center"] = ExtractSprite(GreenhouseIntSrc, GreenhouseArtDir, "gh_glass_center", 80, 0, 96, 128, 16f, new Vector2(0.5f, 0f));

        // Greenhouse interior floor, bed border, and distinct year-round fertile dirt tile
        dict["gh_wood_floor"] = ExtractSprite(GreenhouseIntSrc, GreenhouseArtDir, "gh_wood_floor", 0, 304, 16, 16, 16f, new Vector2(0.5f, 0.5f));
        dict["gh_tile_floor"] = ExtractSprite(FlooringSrc, GreenhouseArtDir, "gh_tile_floor", 144, 16, 16, 16, 16f, new Vector2(0.5f, 0.5f));
        dict["gh_bed_dirt"] = ExtractSprite(GreenhouseIntSrc, GreenhouseArtDir, "gh_bed_dirt", 128, 384, 16, 16, 16f, new Vector2(0.5f, 0.5f));
        dict["gh_border_tl"] = ExtractSprite(GreenhouseIntSrc, GreenhouseArtDir, "gh_border_tl", 80, 352, 32, 32, 32f, new Vector2(0.5f, 0.5f));
        dict["gh_border_h"] = ExtractSprite(GreenhouseIntSrc, GreenhouseArtDir, "gh_border_h", 128, 352, 16, 16, 16f, new Vector2(0.5f, 0.5f), forceOverwrite: true);
        dict["gh_border_v"] = ExtractSprite(GreenhouseIntSrc, GreenhouseArtDir, "gh_border_v", 96, 384, 16, 16, 16f, new Vector2(0.5f, 0.5f));

        // Stardew Path, Water, Bridge, Dock tiles
        dict["path_cobble"] = ExtractSprite(FlooringSrc, EnvTileDir, "path_cobble", 144, 16, 16, 16, 16f, new Vector2(0.5f, 0.5f));
        dict["path_wood"] = ExtractSprite(FlooringSrc, EnvTileDir, "path_wood", 16, 16, 16, 16, 16f, new Vector2(0.5f, 0.5f));
        dict["path_stone"] = ExtractSprite(FlooringSrc, EnvTileDir, "path_stone", 80, 16, 16, 16, 16f, new Vector2(0.5f, 0.5f));
        dict["water_a"] = ExtractSprite(SeasonOutdoorsSrc[0], EnvTileDir, "water_a", 8 * 16, 13 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f));
        dict["water_b"] = ExtractSprite(SeasonOutdoorsSrc[0], EnvTileDir, "water_b", 9 * 16, 13 * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f));

        // Soft shadow sprite
        dict["soft_shadow"] = CreateSoftShadowSprite();

        // Dark frame sprite for Greenhouse room exterior mask
        dict["dark_frame"] = CreateSolidSprite(GreenhouseArtDir, "gh_dark_frame", 16, 16, new Color(0.08f, 0.07f, 0.06f, 1f));
        dict["warm_wall_trim"] = CreateSolidSprite(GreenhouseArtDir, "gh_warm_trim", 16, 16, new Color(0.38f, 0.23f, 0.12f, 1f));

        return dict;
    }

    private static Sprite ExtractBuildingClean(string srcPath, string name, int x, int topY, int w, int h, float ppu, Vector2 pivot, RectInt darkFillDoor)
    {
        var raw = LoadRaw(srcPath);
        var tex = CropTopLeft(raw, x, topY, w, h);
        // Fill transparent interior doorway cutout with cozy dark wood interior so grass doesn't bleed through
        Color interior = new Color(0.16f, 0.10f, 0.07f, 1f);
        for (int ty = darkFillDoor.y; ty < darkFillDoor.yMax; ty++)
        {
            int blY = h - 1 - ty;
            if (blY < 0 || blY >= h) continue;
            for (int px = darkFillDoor.x; px < darkFillDoor.xMax; px++)
            {
                if (px < 0 || px >= w) continue;
                if (tex.GetPixel(px, blY).a < 0.2f)
                    tex.SetPixel(px, blY, interior);
            }
        }
        tex.Apply();
        string outPath = $"{BuildingDir}/{name}.png";
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
        ConfigureSingleSpriteImporter(outPath, ppu, pivot, FilterMode.Point);
        return AssetDatabase.LoadAssetAtPath<Sprite>(outPath);
    }

    // =========================================================================
    // 5. REBUILD VUNG1.UNITY SCENE
    // =========================================================================

    private static void RebuildVung1Scene(FarmingSettings settings, FarmSeasonLibrary lib, Dictionary<string, Sprite> sp)
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
            throw new InvalidOperationException("Could not open Assets/Vung1.unity");

        var rng = new System.Random(202604);

        // Preserve Collectables & NPC_WanderArea before rebuilding Farm Landscape
        foreach (var pickup in Object.FindObjectsByType<Collectable>(FindObjectsSortMode.None))
            pickup.transform.SetParent(null, true);
        var existingWander = GameObject.Find("NPC_WanderArea");
        if (existingWander != null) existingWander.transform.SetParent(null, true);

        // Remove previous Farm Landscape & Greenhouse root cleanly
        DestroyIfExists("Farm Landscape");
        DestroyIfExists("FarmGreenhouse");

        // --- Setup Tilemaps & Sorting Layers cleanly ---
        var gridGo = GameObject.Find("Grid");
        if (gridGo == null) throw new InvalidOperationException("Missing Grid in Vung1.unity");

        foreach (var tm in gridGo.GetComponentsInChildren<Tilemap>(true))
        {
            tm.ClearAllTiles();
            tm.transform.position = Vector3.zero;
        }

        var background = FindOrCreateTilemap(gridGo.transform, "Background", "Default", 0);
        var pathMap = FindOrCreateTilemap(gridGo.transform, "Ground2", "MatDat", 1);
        var waterMap = FindOrCreateTilemap(gridGo.transform, "Pond and stream", "MatDat", 2);
        var groundMap = FindOrCreateTilemap(gridGo.transform, "Ground", "MatDat", 3);
        var dirtSoilMap = FindOrCreateTilemap(gridGo.transform, "DirtSoil", "MatDat", 4);
        var detailMap = FindOrCreateTilemap(gridGo.transform, "Meadow details", "MatDat", 5);
        var cursorMap = FindOrCreateTilemap(gridGo.transform, "FarmCursor", "Cursor", 10);

        var oldCol = GameObject.Find("Collision")?.GetComponent<TilemapCollider2D>();
        if (oldCol != null) oldCol.enabled = false;

        // Build scene organization hierarchy
        var landscapeRoot = new GameObject("Farm Landscape").transform;
        var scenery = Child(landscapeRoot, "01 Seasonal Trees & Woodland");
        var buildings = Child(landscapeRoot, "02 Farm Buildings & Animal Ranch");
        var props = Child(landscapeRoot, "03 Fences, Flowers & Props");
        var obstacles = Child(landscapeRoot, "04 Physical Boundaries");

        // Prepare Tiles
        var grassTiles = new[]
        {
            lib.backgroundSwaps[0].tiles[0],
            lib.backgroundSwaps[1].tiles[0],
            lib.backgroundSwaps[2].tiles[0],
            lib.backgroundSwaps[3].tiles[0],
        };
        var flowerGrassTiles = new[]
        {
            lib.backgroundSwaps[4].tiles[0],
            lib.backgroundSwaps[5].tiles[0],
            lib.backgroundSwaps[6].tiles[0],
        };
        var outdoorBedTiles = new[]
        {
            lib.outdoorGroundSwaps[0].tiles[0],
            lib.outdoorGroundSwaps[1].tiles[0],
            lib.outdoorGroundSwaps[2].tiles[0],
            lib.outdoorGroundSwaps[3].tiles[0],
        };
        var detailTufts = new[] { lib.detailSwaps[0].tiles[0], lib.detailSwaps[1].tiles[0] };
        var detailFlowers = new[] { lib.detailSwaps[2].tiles[0], lib.detailSwaps[3].tiles[0] };
        var detailPebble = lib.detailSwaps[4].tiles[0];
        var detailLily = lib.detailSwaps[5].tiles[0];

        var pathCobble = EnsureTile(EnvTileDir, "tile_path_cobble", sp["path_cobble"]);
        var pathWood = EnsureTile(EnvTileDir, "tile_path_wood", sp["path_wood"]);
        var pathStone = EnsureTile(EnvTileDir, "tile_path_stone", sp["path_stone"]);
        var waterTileA = EnsureTile(EnvTileDir, "tile_water_a", sp["water_a"]);
        var waterTileB = EnsureTile(EnvTileDir, "tile_water_b", sp["water_b"]);

        var reserved = new HashSet<Vector2Int>();
        var pathCells = new HashSet<Vector2Int>();
        var waterCells = new HashSet<Vector2Int>();
        var seasonBindings = new List<FarmSeasonSpriteBinding>();

        // ---------------------------------------------------------------------
        // A. FILL OUTDOOR BACKGROUND MEADOW (-16..47, -40..11)
        // ---------------------------------------------------------------------
        for (int y = -40; y < 12; y++)
        {
            for (int x = -16; x < 48; x++)
            {
                int roll = rng.Next(100);
                TileBase tile = roll < 14
                    ? flowerGrassTiles[rng.Next(flowerGrassTiles.Length)]
                    : grassTiles[rng.Next(grassTiles.Length)];
                background.SetTile(new Vector3Int(x, y, 0), tile);
            }
        }

        // ---------------------------------------------------------------------
        // B. WALKWAYS & CONNECTED ROADS (Wide, clean Stardew stone/cobble paths)
        // ---------------------------------------------------------------------
        void PaintPath(int x, int y, int w, int h, TileBase tile)
        {
            for (int ix = x; ix < x + w; ix++)
                for (int iy = y; iy < y + h; iy++)
                {
                    pathMap.SetTile(new Vector3Int(ix, iy, 0), tile);
                    pathCells.Add(new Vector2Int(ix, iy));
                }
        }

        // Zone 1: Farmhouse Courtyard & Main West-East Avenue (y = -1..0)
        PaintPath(-11, 1, 10, 3, pathCobble);       // Farmhouse front courtyard
        PaintPath(-12, -1, 55, 2, pathCobble);      // Main East-West farm avenue
        // Zone 3: Greenhouse Approach (North-Center)
        PaintPath(5, 1, 5, 3, pathStone);           // Greenhouse entrance plaza
        // Mine Entrance Path (North)
        PaintPath(16, 1, 3, 6, pathStone);          // Path to Deep Mine Entrance
        // Zone 2: Crop Field Service Lanes (2-tile wide walkways!)
        PaintPath(-4, -17, 3, 16, pathCobble);      // Center vertical lane between W & E beds
        PaintPath(-12, -9, 27, 2, pathCobble);      // Horizontal lane between N & S beds
        PaintPath(7, -17, 3, 16, pathCobble);       // East lane separating Crop Zone & Workshop
        PaintPath(-12, -17, 29, 2, pathCobble);     // South crop perimeter road
        // Zone 4: Animal Farm Gate Approach (North-East)
        PaintPath(31, 0, 3, 3, pathStone);          // Entrance into Animal Pasture
        // Central-East: SnowHex Workshop & Merchant Plaza
        PaintPath(17, -11, 13, 10, pathCobble);     // Workshop & NPC Market square
        PaintPath(26, -10, 3, 2, pathWood);         // Approach to Pond Dock
        // Main North-South Highway to Southern Woods, Bridge & Town Gate
        PaintPath(16, -39, 3, 39, pathCobble);      // Main highway south to Vung2Teleport
        PaintPath(18, -32, 16, 2, pathCobble);      // Branch to Town Gate safe return (32, -31)
        PaintPath(-10, -21, 27, 2, pathCobble);     // Orchard promenade

        // ---------------------------------------------------------------------
        // C. ZONE 2 – CROP FARMING PLOTS (5 neat rectangular beds = 184 tiles)
        // ---------------------------------------------------------------------
        void PaintCropBed(int x, int y, int w, int h)
        {
            for (int ix = x; ix < x + w; ix++)
                for (int iy = y; iy < y + h; iy++)
                {
                    var tile = outdoorBedTiles[((ix & 1) + ((iy & 1) << 1)) & 3];
                    groundMap.SetTile(new Vector3Int(ix, iy, 0), tile);
                    reserved.Add(new Vector2Int(ix, iy));
                }
        }

        PaintCropBed(-12, -7, 8, 5);   // Plot A (NW): 40 tiles
        PaintCropBed(-1, -7, 8, 5);    // Plot B (NE): 40 tiles
        PaintCropBed(-12, -15, 8, 5);  // Plot C (SW): 40 tiles
        PaintCropBed(-1, -15, 8, 5);   // Plot D (SE): 40 tiles
        PaintCropBed(10, -15, 5, 6);   // Plot E (East Garden): 30 tiles

        // Timber fence framing Crop Zone (with wide gates on every avenue!)
        void BuildFenceLine(int startX, int startY, int len, bool horizontal, HashSet<int> openIndices)
        {
            for (int i = 0; i < len; i++)
            {
                if (openIndices != null && openIndices.Contains(i)) continue;
                int fx = startX + (horizontal ? i : 0);
                int fy = startY + (horizontal ? 0 : i);
                var sprite = horizontal ? sp["fence_h"] : sp["fence_v"];
                var go = PlaceStaticProp("WoodFence", sprite, new Vector3(fx + 0.5f, fy + 0.25f, 0f), props, solid: true, colSize: new Vector2(0.88f, 0.45f), colOffset: new Vector2(0f, 0.22f));
                reserved.Add(new Vector2Int(fx, fy));
            }
        }

        // West & South border around Crop Fields (leaving North open to main road and East open to Workshop)
        BuildFenceLine(-13, -16, 15, horizontal: false, openIndices: new HashSet<int> { 7, 8 });
        BuildFenceLine(-13, -16, 29, horizontal: true, openIndices: new HashSet<int> { 9, 10, 11, 20, 21, 22 });

        // ---------------------------------------------------------------------
        // D. SCENIC POND, STREAM, BRIDGE & WOODEN DOCK
        // ---------------------------------------------------------------------
        // East Pond (x: 31..44, y: -14..-5)
        for (int y = -14; y <= -5; y++)
            for (int x = 31; x <= 44; x++)
            {
                float dx = (x - 37.5f) / 6.5f;
                float dy = (y + 9.5f) / 4.4f;
                if (dx * dx + dy * dy < 1f + 0.06f * Mathf.Sin(x * 1.8f + y))
                    waterCells.Add(new Vector2Int(x, y));
            }
        // Small scenic islet in pond
        waterCells.Remove(new Vector2Int(39, -9));
        waterCells.Remove(new Vector2Int(39, -10));

        // Southern Stream (y ≈ -25)
        for (int x = -16; x < 48; x++)
        {
            int cy = -25 + Mathf.RoundToInt(1.2f * Mathf.Sin(x * 0.14f));
            for (int y = cy - 1; y <= cy + 1; y++)
                waterCells.Add(new Vector2Int(x, y));
        }

        bool IsOnBridge(int x, int y) => x >= 16 && x <= 18 && y >= -28 && y <= -22;
        bool IsOnDock(int x, int y) => x >= 29 && x <= 33 && y >= -10 && y <= -9;

        foreach (var p in waterCells)
        {
            if (IsOnBridge(p.x, p.y) || IsOnDock(p.x, p.y)) continue;
            waterMap.SetTile(new Vector3Int(p.x, p.y, 0), ((p.x + p.y) & 1) == 0 ? waterTileA : waterTileB);
            reserved.Add(p);
            // Scatter a few lily pads on the pond
            if (p.y > -15 && rng.Next(14) == 0)
                detailMap.SetTile(new Vector3Int(p.x, p.y, 0), detailLily);
        }

        // Paint Bridge over Stream (x=16..18, y=-28..-22)
        for (int y = -28; y <= -22; y++)
            for (int x = 16; x <= 18; x++)
            {
                pathMap.SetTile(new Vector3Int(x, y, 0), pathWood);
                waterMap.SetTile(new Vector3Int(x, y, 0), null);
            }
        AddBoundary(obstacles, "Bridge West Rail", 15.85f, -25f, 0.25f, 7f);
        AddBoundary(obstacles, "Bridge East Rail", 19.15f, -25f, 0.25f, 7f);

        // Paint Wooden Dock extending into Pond (x=29..33, y=-10..-9)
        for (int x = 29; x <= 33; x++)
            for (int y = -10; y <= -9; y++)
            {
                pathMap.SetTile(new Vector3Int(x, y, 0), pathWood);
                waterMap.SetTile(new Vector3Int(x, y, 0), null);
            }
        AddBoundary(obstacles, "Dock End Stop", 34.05f, -9f, 0.12f, 2f);

        // Water bank colliders (merged horizontal runs, skipping bridge & dock!)
        for (int y = -39; y <= 11; y++)
        {
            int start = int.MinValue;
            for (int x = -16; x <= 48; x++)
            {
                bool blocked = x < 48 && waterCells.Contains(new Vector2Int(x, y)) && !IsOnBridge(x, y) && !IsOnDock(x, y);
                if (blocked && start == int.MinValue) start = x;
                if (!blocked && start != int.MinValue)
                {
                    AddBoundary(obstacles, "Water bank", (start + x) * 0.5f, y + 0.5f, x - start, 1f);
                    start = int.MinValue;
                }
            }
        }

        // ---------------------------------------------------------------------
        // E. ZONE 1 (FARMHOUSE), ZONE 3 (GREENHOUSE), ZONE 4 (ANIMAL FARM)
        // ---------------------------------------------------------------------
        // 1. Reposition existing interactive PlayerFarmhouse Exterior cleanly to Zone 1 (-6.5, 5.5)
        var farmhouseGo = GameObject.Find("PlayerFarmhouse");
        if (farmhouseGo != null)
        {
            var ext = farmhouseGo.transform.Find("Exterior");
            if (ext != null)
            {
                ext.position = new Vector3(-6.5f, 5.5f, 0f);
                EditorUtility.SetDirty(ext);
            }
            MarkFootprint(reserved, -11, 3, 10, 7);
        }

        // Farmhouse courtyard props (Shipping Bin, Flower Planters, Lanterns, Supply Barrels)
        PlaceSeasonalProp("ShippingBin", lib, "shipping_bin", new Vector3(-1.2f, 3.3f, 0f), props, seasonBindings, solid: true, colSize: new Vector2(1.7f, 0.9f), colOffset: new Vector2(0f, 0.45f));
        PlaceSeasonalProp("CourtyardPlanter_L", lib, "flower_planter", new Vector3(-10.8f, 3.2f, 0f), props, seasonBindings, solid: false);
        PlaceSeasonalProp("CourtyardPlanter_R", lib, "flower_planter", new Vector3(-2.6f, 3.2f, 0f), props, seasonBindings, solid: false);
        PlaceStaticProp("CourtyardLamp_L", sp["lamp_post"], new Vector3(-10.5f, 0.8f, 0f), props, solid: true, colSize: new Vector2(0.45f, 0.35f), colOffset: new Vector2(0f, 0.2f));
        PlaceStaticProp("CourtyardLamp_R", sp["lamp_post"], new Vector3(-2.5f, 0.8f, 0f), props, solid: true, colSize: new Vector2(0.45f, 0.35f), colOffset: new Vector2(0f, 0.2f));
        PlaceStaticProp("CourtyardBarrel", sp["flower_barrel"], new Vector3(-10.2f, 4.2f, 0f), props, solid: true, colSize: new Vector2(0.7f, 0.5f), colOffset: new Vector2(0f, 0.25f));
        MarkFootprint(reserved, -12, 0, 12, 4);

        // 2. Build Zone 3: Greenhouse Exterior at (7.5, 4.2) + Complete Greenhouse Interior at (320, 0, 0)!
        var greenhouseController = BuildGreenhouseSystem(sp, lib, groundMap, pathMap, background, waterMap, detailMap, reserved, seasonBindings);

        // Stone Well beside Greenhouse (13.2, 3.2)
        PlaceStaticProp("FarmWell", sp["well_ext"], new Vector3(13.2f, 3.2f, 0f), buildings, solid: true, colSize: new Vector2(2.4f, 1.5f), colOffset: new Vector2(0f, 0.8f));
        MarkFootprint(reserved, 11, 2, 4, 5);

        // Reposition Deep Mine Entrance cleanly to rocky North cliff (17.5, 7.6)
        var mineEntrance = GameObject.Find("Deep Mine Entrance");
        if (mineEntrance != null)
        {
            mineEntrance.transform.position = new Vector3(17.5f, 7.6f, 0f);
            EditorUtility.SetDirty(mineEntrance);
        }
        var dungeonReturn = GameObject.Find("Dungeon Return Spawn");
        if (dungeonReturn != null)
        {
            dungeonReturn.transform.position = new Vector3(17.5f, 5.6f, 0f);
            EditorUtility.SetDirty(dungeonReturn);
        }
        MarkFootprint(reserved, 15, 4, 6, 6);

        // 3. Build Zone 4: Animal Farm (North-East: x 22..44, y 1..10)
        PlaceSeasonalProp("FarmSilo", lib, "silo_seasonal", new Vector3(23.5f, 6.2f, 0f), buildings, seasonBindings, solid: true, colSize: new Vector2(2.5f, 1.4f), colOffset: new Vector2(0f, 0.7f));
        PlaceStaticProp("AnimalBarn", sp["barn_ext"], new Vector3(28.8f, 6.2f, 0f), buildings, solid: true, colSize: new Vector2(5.6f, 2.4f), colOffset: new Vector2(0f, 1.2f));
        PlaceStaticProp("AnimalCoop", sp["coop_ext"], new Vector3(36.8f, 6.2f, 0f), buildings, solid: true, colSize: new Vector2(4.8f, 2.2f), colOffset: new Vector2(0f, 1.1f));
        MarkFootprint(reserved, 22, 1, 22, 10);

        // Fenced Animal Pasture (x: 24..41, y: 1..5, wide 3-tile south gate at x=31..33!)
        BuildFenceLine(24, 1, 18, horizontal: true, openIndices: new HashSet<int> { 7, 8, 9 });
        BuildFenceLine(24, 2, 5, horizontal: false, openIndices: null);
        BuildFenceLine(41, 2, 5, horizontal: false, openIndices: null);

        // Cute Farm Animals inside the pasture (soft small colliders so player can walk freely around them)
        PlaceStaticProp("Pasture_BrownCow_1", sp["cow_brown"], new Vector3(27.2f, 3.6f, 0f), buildings, solid: true, colSize: new Vector2(1.1f, 0.6f), colOffset: new Vector2(0f, 0.3f));
        PlaceStaticProp("Pasture_WhiteCow_1", sp["cow_white"], new Vector3(30.4f, 4.4f, 0f), buildings, solid: true, colSize: new Vector2(1.1f, 0.6f), colOffset: new Vector2(0f, 0.3f));
        PlaceStaticProp("Pasture_Sheep_1", sp["sheep"], new Vector3(28.5f, 2.5f, 0f), buildings, solid: true, colSize: new Vector2(1.0f, 0.55f), colOffset: new Vector2(0f, 0.28f));
        PlaceStaticProp("Pasture_WhiteChicken_1", sp["chicken_white"], new Vector3(35.8f, 4.1f, 0f), buildings, solid: false);
        PlaceStaticProp("Pasture_BrownChicken_1", sp["chicken_brown"], new Vector3(37.6f, 3.3f, 0f), buildings, solid: false);
        PlaceStaticProp("Pasture_Duck_1", sp["duck"], new Vector3(39.0f, 4.4f, 0f), buildings, solid: false);

        // Seasonal grass tufts in the Animal Pasture
        for (int gx = 25; gx <= 40; gx += 2)
            for (int gy = 2; gy <= 5; gy += 2)
                if (rng.Next(100) < 55)
                    PlaceSeasonalProp("PastureGrass", lib, rng.Next(2) == 0 ? "grass_flower_tuft" : "grass_plain_tuft",
                        new Vector3(gx + 0.5f, gy + 0.3f, 0f), props, seasonBindings, solid: false);

        // Reserve SnowHex Workshop & NPC Market Plaza (17..30, -10..-1)
        MarkFootprint(reserved, 17, -11, 14, 10);

        // ---------------------------------------------------------------------
        // F. ZONE 5 – SEASONAL TREES, FRUIT ORCHARD, BUSHES, FLOWERS & WOODLAND
        // ---------------------------------------------------------------------
        var placedTrees = new List<Vector2>();

        void PlaceTree(string styleKey, Vector2 feetPos, bool withShadow = true)
        {
            var go = PlaceSeasonalProp($"Tree_{styleKey}", lib, styleKey, new Vector3(feetPos.x, feetPos.y, 0f),
                scenery, seasonBindings, solid: true, colSize: new Vector2(0.75f, 0.45f), colOffset: new Vector2(0f, 0.22f));

            // Add canopy transparency trigger so walking behind trees never hides the player!
            var sr = go.GetComponent<SpriteRenderer>();
            var canopyTrigger = new GameObject("CanopyFadeTrigger");
            canopyTrigger.transform.SetParent(go.transform, false);
            canopyTrigger.transform.localPosition = new Vector3(0f, 2.3f, 0f);
            var triggerCol = canopyTrigger.AddComponent<BoxCollider2D>();
            triggerCol.isTrigger = true;
            triggerCol.size = new Vector2(2.4f, 2.8f);
            var fader = canopyTrigger.AddComponent<TreeCanopyFader>();
            fader.Configure(sr, 0.48f);

            if (withShadow)
            {
                var sh = new GameObject("Shadow", typeof(SpriteRenderer));
                sh.transform.SetParent(go.transform, false);
                sh.transform.localPosition = new Vector3(0f, 0.1f, 0f);
                sh.transform.localScale = new Vector3(2.2f, 0.85f, 1f);
                var shSr = sh.GetComponent<SpriteRenderer>();
                shSr.sprite = sp["soft_shadow"];
                shSr.color = new Color(0.08f, 0.14f, 0.06f, 0.24f);
                shSr.sortingLayerName = "MatDat";
                shSr.sortingOrder = 6;
            }
            placedTrees.Add(feetPos);
        }

        // 1. Iconic Blossom / Accent Trees framing Farmhouse & Greenhouse
        PlaceTree("tree_blossom_giant", new Vector2(-12.5f, 7.2f));
        PlaceTree("fruit_cherry", new Vector2(1.8f, 7.6f));
        PlaceTree("tree_blossom_giant", new Vector2(13.8f, 8.2f));
        PlaceTree("fruit_cherry", new Vector2(43.2f, 7.5f));
        PlaceTree("tf_maple", new Vector2(43.5f, 1.5f));

        // 2. South-West Fruit Tree Orchard (neat rows of Cherry, Apricot, Orange, Peach, Apple!)
        string[] orchardTypes = { "fruit_cherry", "fruit_apricot", "fruit_orange", "fruit_peach", "fruit_apple" };
        for (int col = 0; col < 5; col++)
            PlaceTree(orchardTypes[col], new Vector2(-10.5f + col * 5.0f, -19.5f));
        for (int col = 0; col < 4; col++)
            PlaceTree(orchardTypes[(col + 2) % orchardTypes.Length], new Vector2(-9.0f + col * 5.5f, -31.5f));
        for (int col = 0; col < 4; col++)
            PlaceTree(orchardTypes[(col + 1) % orchardTypes.Length], new Vector2(-9.0f + col * 5.5f, -36.0f));

        // 3. Scenic Pond & Woodland Trees (Perimeter & South-East Forest)
        for (int x = -14; x <= 46; x += 4)
        {
            // North border line
            if (x < -10 || (x > 0 && x < 4) || (x > 12 && x < 16) || x > 42)
                PlaceTree((x & 4) == 0 ? "tf_pine" : "tf_oak", new Vector2(x, 10.2f));
            // South border line (leaving clear opening for Vung2Teleport x=15..20)
            if (x < 14 || x > 21)
                PlaceTree((x % 8 == 0) ? "tree_blossom_giant" : (x % 4 == 0 ? "tf_pine" : "tf_maple"), new Vector2(x, -38.8f));
        }
        for (int y = -35; y <= 7; y += 5)
        {
            PlaceTree(y % 10 == 0 ? "tf_pine" : "tf_oak", new Vector2(-14.8f, y));
            PlaceTree(y % 10 == 0 ? "tf_maple" : "tf_pine", new Vector2(46.2f, y));
        }

        // South-East Woodland Groves (avoiding roads, water, and Town Gate safe return at (32, -31))
        string[] forestTypes = { "tf_oak", "tf_maple", "tf_pine", "tree_oak", "tree_maple", "tree_pine" };
        for (int i = 0; i < 42; i++)
        {
            float tx = rng.Next(21, 45) + 0.5f;
            float ty = rng.Next(-37, -17) + 0.5f;
            if (IsNearSet(pathCells, (int)tx, (int)ty, 2) || IsNearSet(waterCells, (int)tx, (int)ty, 2)) continue;
            if (Vector2.Distance(new Vector2(tx, ty), new Vector2(32f, -31f)) < 4.5f) continue;
            if (placedTrees.Any(p => Vector2.Distance(p, new Vector2(tx, ty)) < 3.4f)) continue;
            PlaceTree(forestTypes[rng.Next(forestTypes.Length)], new Vector2(tx, ty));
        }

        // 4. Seasonal Bushes & Flower Clumps around Homestead, Greenhouse, Pond & Paths
        var bushPoints = new (Vector2 pos, string style)[]
        {
            (new Vector2(-11.5f, 4.5f), "bush_flower"),
            (new Vector2(-1.5f, 5.2f), "bush_flower"),
            (new Vector2(3.6f, 4.2f), "bush_flower"),
            (new Vector2(11.4f, 4.2f), "bush_flower"),
            (new Vector2(14.8f, 1.8f), "bush_medium"),
            (new Vector2(21.6f, 2.2f), "bush_flower"),
            (new Vector2(42.5f, 4.2f), "bush_large"),
            (new Vector2(30.5f, -3.5f), "bush_flower"),
            (new Vector2(36.0f, -3.6f), "bush_medium"),
            (new Vector2(42.5f, -4.0f), "bush_flower"),
            (new Vector2(31.5f, -15.5f), "bush_flower"),
            (new Vector2(40.5f, -15.8f), "bush_large"),
            (new Vector2(-13.2f, -2.5f), "bush_flower"),
            (new Vector2(-13.2f, -13.5f), "bush_medium"),
            (new Vector2(14.5f, -19.5f), "bush_flower"),
            (new Vector2(20.5f, -19.5f), "bush_flower"),
            (new Vector2(14.5f, -36.2f), "bush_medium"),
            (new Vector2(20.5f, -36.2f), "bush_medium"),
        };
        foreach (var bp in bushPoints)
        {
            bool large = bp.style == "bush_large";
            PlaceSeasonalProp($"Bush_{bp.style}", lib, bp.style, new Vector3(bp.pos.x, bp.pos.y, 0f),
                props, seasonBindings, solid: true,
                colSize: large ? new Vector2(2.0f, 0.8f) : new Vector2(1.2f, 0.55f),
                colOffset: new Vector2(0f, 0.35f));
        }

        // Decorative wildflowers & grass tufts along paths and meadows (NO colliders!)
        for (int i = 0; i < 420; i++)
        {
            int dx = rng.Next(-14, 46);
            int dy = rng.Next(-38, 10);
            var cell2 = new Vector2Int(dx, dy);
            if (pathCells.Contains(cell2) || waterCells.Contains(cell2) || reserved.Contains(cell2)) continue;
            if (groundMap.HasTile(new Vector3Int(dx, dy, 0))) continue;
            int roll = rng.Next(100);
            TileBase dTile = roll < 50 ? detailTufts[rng.Next(detailTufts.Length)]
                : roll < 88 ? detailFlowers[rng.Next(detailFlowers.Length)]
                : detailPebble;
            detailMap.SetTile(new Vector3Int(dx, dy, 0), dTile);
        }

        // Flower border lining the Farmhouse & Greenhouse front walkways
        for (int fx = -10; fx <= 13; fx += 2)
        {
            if (pathCells.Contains(new Vector2Int(fx, 1)) || reserved.Contains(new Vector2Int(fx, 1))) continue;
            PlaceSeasonalProp("WalkwayFlowerTuft", lib, "grass_flower_tuft", new Vector3(fx + 0.5f, 1.3f, 0f), props, seasonBindings, solid: false);
        }

        // ---------------------------------------------------------------------
        // G. WORLD BOUNDARIES, ACTORS, FARM SYSTEM & CAMERAS
        // ---------------------------------------------------------------------
        AddBoundary(obstacles, "West Boundary", -16.5f, -14f, 1f, 54f);
        AddBoundary(obstacles, "East Boundary", 48.5f, -14f, 1f, 54f);
        AddBoundary(obstacles, "North Boundary", 16f, 12.5f, 66f, 1f);
        AddBoundary(obstacles, "South Boundary West", -0.5f, -40.5f, 33f, 1f);
        AddBoundary(obstacles, "South Boundary East", 34.5f, -40.5f, 29f, 1f);
        AddBoundary(obstacles, "South Exit Backstop", 17.5f, -40.5f, 4f, 1f);

        // Configure Player, NPC, Collectables, Teleports
        ConfigureSceneActors(props, groundMap);

        // Configure FarmSystem (SoilManager, CropManager, StartingCrops, SeasonController)
        ConfigureFarmSystem(settings, lib, groundMap, dirtSoilMap, background, pathMap, detailMap, waterMap, greenhouseController, seasonBindings, props);

        // Configure WaterSourceDetector on Pond and stream (includes outdoor pond/stream + Greenhouse trough!)
        ConfigureWaterSource(waterMap, obstacles);

        // Re-verify Cameras (Area1/2/3 confiners intact)
        ConfigureCameras();

        // Compress tilemaps & apply Spring baseline
        foreach (var t in gridGo.GetComponentsInChildren<Tilemap>(true))
        {
            t.CompressBounds();
            EditorUtility.SetDirty(t);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // =========================================================================
    // GREENHOUSE EXTERIOR + STARDEW INTERIOR (AT 320, 0, 0)
    // =========================================================================

    private static GreenhouseController BuildGreenhouseSystem(
        Dictionary<string, Sprite> sp,
        FarmSeasonLibrary lib,
        Tilemap groundMap,
        Tilemap pathMap,
        Tilemap backgroundMap,
        Tilemap waterMap,
        Tilemap detailMap,
        HashSet<Vector2Int> reserved,
        List<FarmSeasonSpriteBinding> seasonBindings)
    {
        var ghRoot = new GameObject("FarmGreenhouse");
        var controller = ghRoot.AddComponent<GreenhouseController>();
        controller.fillScreenInterior = true;
        controller.matchOutdoorZoom = false;
        controller.interiorCameraZoom = 5.62f;

        // --- 1. EXTERIOR GREENHOUSE (Zone 3: x=7.5, y=4.2) ---
        var extRoot = Child(ghRoot.transform, "Exterior");
        extRoot.position = new Vector3(7.5f, 4.2f, 0f);
        MarkFootprint(reserved, 4, 2, 7, 8);

        var shadowGo = new GameObject("GreenhouseShadow", typeof(SpriteRenderer));
        shadowGo.transform.SetParent(extRoot, false);
        shadowGo.transform.localPosition = new Vector3(0f, 0.2f, 0f);
        shadowGo.transform.localScale = new Vector3(5.8f, 1.8f, 1f);
        var shSr = shadowGo.GetComponent<SpriteRenderer>();
        shSr.sprite = sp["soft_shadow"];
        shSr.color = new Color(0.05f, 0.08f, 0.04f, 0.30f);
        shSr.sortingLayerName = "MatDat";
        shSr.sortingOrder = 2;

        var bldg = new GameObject("GreenhouseBuilding", typeof(SpriteRenderer));
        bldg.transform.SetParent(extRoot, false);
        bldg.transform.localPosition = Vector3.zero;
        var bSr = bldg.GetComponent<SpriteRenderer>();
        bSr.sprite = sp["greenhouse_ext"];
        bSr.sortingLayerName = "NguoiChoi";
        bldg.AddComponent<SortingGroup>();
        bldg.AddComponent<WorldDepthSorting>();

        // Solid footprint collider covering left, right, and rear walls — leaving front door recess open!
        var leftCol = bldg.AddComponent<BoxCollider2D>();
        leftCol.size = new Vector2(2.15f, 3.0f);
        leftCol.offset = new Vector2(-1.95f, 2.0f);
        var rightCol = bldg.AddComponent<BoxCollider2D>();
        rightCol.size = new Vector2(2.15f, 3.0f);
        rightCol.offset = new Vector2(1.95f, 2.0f);
        var backCol = bldg.AddComponent<BoxCollider2D>();
        backCol.size = new Vector2(6.0f, 1.8f);
        backCol.offset = new Vector2(0f, 2.8f);

        var extDoor = Child(extRoot, "ExteriorDoorPoint");
        extDoor.localPosition = new Vector3(0f, -0.35f, 0f);
        var extExitSpawn = Child(extRoot, "ExteriorExitSpawn");
        extExitSpawn.localPosition = new Vector3(0f, -1.25f, 0f);

        controller.exteriorDoorPoint = extDoor;
        controller.exteriorExitSpawn = extExitSpawn;

        // Decorative flower planters flanking the Greenhouse entrance
        PlaceSeasonalProp("GH_Planter_L", lib, "flower_planter", extRoot.position + new Vector3(-2.6f, -0.4f, 0f), extRoot, seasonBindings, solid: false);
        PlaceSeasonalProp("GH_Planter_R", lib, "flower_planter", extRoot.position + new Vector3(2.6f, -0.4f, 0f), extRoot, seasonBindings, solid: false);

        // --- 2. INTERIOR GREENHOUSE (at x=320, y=0) ---
        var intRoot = Child(ghRoot.transform, "Interior");
        intRoot.position = GreenhouseOrigin;

        var ghWoodFloor = EnsureTile(GreenhouseArtDir, "tile_gh_wood_floor", sp["gh_wood_floor"]);
        var ghTileFloor = EnsureTile(GreenhouseArtDir, "tile_gh_tile_floor", sp["gh_tile_floor"]);
        var ghBedDirt = EnsureTile(GreenhouseArtDir, "tile_gh_bed_dirt", sp["gh_bed_dirt"]);
        var ghBorderH = EnsureTile(GreenhouseArtDir, "tile_gh_border_h", sp["gh_border_h"]);
        var ghBorderV = EnsureTile(GreenhouseArtDir, "tile_gh_border_v", sp["gh_border_v"]);
        var ghWater = EnsureTile(EnvTileDir, "tile_water_a", sp["water_a"]);

        // Dark outer backdrop so camera edges are cozy Stardew black/dark-wood
        var backdrop = new GameObject("InteriorBackdrop", typeof(SpriteRenderer));
        backdrop.transform.SetParent(intRoot, false);
        backdrop.transform.localPosition = Vector3.zero;
        backdrop.transform.localScale = new Vector3(36f, 28f, 1f);
        var bdSr = backdrop.GetComponent<SpriteRenderer>();
        bdSr.sprite = sp["dark_frame"];
        bdSr.sortingLayerName = "Default";
        bdSr.sortingOrder = -5;

        // Paint cozy Greenhouse interior floor (x: -10..9 => 20 tiles wide, y: -7..6 => 14 tiles tall)
        for (int y = -7; y <= 6; y++)
        {
            for (int x = -10; x <= 9; x++)
            {
                bool outerBorder = x <= -8 || x >= 7 || y <= -6 || y >= 5;
                pathMap.SetTile(new Vector3Int(GhOriginX + x, GhOriginY + y, 0), outerBorder ? ghTileFloor : ghWoodFloor);
            }
        }
        // Entrance vestibule alcove at south center (x: -1..0, y: -8..-7)
        for (int x = -1; x <= 0; x++)
            pathMap.SetTile(new Vector3Int(GhOriginX + x, GhOriginY - 8, 0), ghWoodFloor);

        // Central Fertile Planting Bed: 12 x 8 = 96 tiles! (x: -6..5, y: -4..3)
        // Uses ghBedDirt (distinct from outdoor dirt tiles so winter never turns it to snow!)
        for (int y = -4; y <= 3; y++)
            for (int x = -6; x <= 5; x++)
                groundMap.SetTile(new Vector3Int(GhOriginX + x, GhOriginY + y, 0), ghBedDirt);

        // Wooden raised bed trim around the 12x8 planting plot (with crisp corner posts)
        var ghCorner = EnsureTile(GreenhouseArtDir, "tile_gh_corner", sp["gh_border_tl"]);
        for (int x = -6; x <= 5; x++)
        {
            detailMap.SetTile(new Vector3Int(GhOriginX + x, GhOriginY + 4, 0), ghBorderH);
            detailMap.SetTile(new Vector3Int(GhOriginX + x, GhOriginY - 5, 0), ghBorderH);
        }
        for (int y = -4; y <= 3; y++)
        {
            detailMap.SetTile(new Vector3Int(GhOriginX - 7, GhOriginY + y, 0), ghBorderV);
            detailMap.SetTile(new Vector3Int(GhOriginX + 6, GhOriginY + y, 0), ghBorderV);
        }
        detailMap.SetTile(new Vector3Int(GhOriginX - 7, GhOriginY + 4, 0), ghCorner);
        detailMap.SetTile(new Vector3Int(GhOriginX + 6, GhOriginY + 4, 0), ghCorner);
        detailMap.SetTile(new Vector3Int(GhOriginX - 7, GhOriginY - 5, 0), ghCorner);
        detailMap.SetTile(new Vector3Int(GhOriginX + 6, GhOriginY - 5, 0), ghCorner);

        // Indoor Water Trough at north-center wall (x: -2..1, y: 6) -> Refill watering can inside in Winter!
        for (int x = -2; x <= 1; x++)
            waterMap.SetTile(new Vector3Int(GhOriginX + x, GhOriginY + 6, 0), ghWater);

        // Glass Greenhouse North Wall & Skylight Panels
        for (int i = -1; i <= 1; i++)
        {
            var wall = new GameObject($"GlassWall_{i + 1}", typeof(SpriteRenderer));
            wall.transform.SetParent(intRoot, false);
            wall.transform.localPosition = new Vector3(i * 6f, 6.8f, 0f);
            var wSr = wall.GetComponent<SpriteRenderer>();
            wSr.sprite = i == 0 ? sp["gh_glass_center"] : sp["gh_glass_panel"];
            wSr.sortingLayerName = "MatDat";
            wSr.sortingOrder = 2;
        }

        // Decorative Interior Fruit Trees along Left & Right perimeter (year-round lush Summer sprites, never blocking crop bed!)
        var fruitSprites = new[]
        {
            lib.spriteStyles[lib.FindStyleIndex("fruit_cherry")].sprites[0], // Blossom cherry
            lib.spriteStyles[lib.FindStyleIndex("fruit_orange")].sprites[1], // Lush orange
            lib.spriteStyles[lib.FindStyleIndex("fruit_peach")].sprites[1],  // Lush peach
            lib.spriteStyles[lib.FindStyleIndex("fruit_apple")].sprites[1],  // Lush apple
        };
        PlaceStaticProp("GH_FruitTree_NW", fruitSprites[0], GreenhouseOrigin + new Vector3(-8.8f, 2.2f, 0f), intRoot, solid: true, colSize: new Vector2(0.8f, 0.5f), colOffset: new Vector2(0f, 0.25f));
        PlaceStaticProp("GH_FruitTree_SW", fruitSprites[1], GreenhouseOrigin + new Vector3(-8.8f, -3.2f, 0f), intRoot, solid: true, colSize: new Vector2(0.8f, 0.5f), colOffset: new Vector2(0f, 0.25f));
        PlaceStaticProp("GH_FruitTree_NE", fruitSprites[2], GreenhouseOrigin + new Vector3(7.8f, 2.2f, 0f), intRoot, solid: true, colSize: new Vector2(0.8f, 0.5f), colOffset: new Vector2(0f, 0.25f));
        PlaceStaticProp("GH_FruitTree_SE", fruitSprites[3], GreenhouseOrigin + new Vector3(7.8f, -3.2f, 0f), intRoot, solid: true, colSize: new Vector2(0.8f, 0.5f), colOffset: new Vector2(0f, 0.25f));

        // Cozy Greenhouse Props along south wall (leaving wide center walkway to exit door!)
        PlaceStaticProp("GH_Plant_L1", sp["potted_1"], GreenhouseOrigin + new Vector3(-9.0f, -6.4f, 0f), intRoot, solid: false);
        PlaceStaticProp("GH_Plant_L2", sp["potted_2"], GreenhouseOrigin + new Vector3(-7.4f, -6.4f, 0f), intRoot, solid: false);
        PlaceStaticProp("GH_Keg_L1", sp["keg"], GreenhouseOrigin + new Vector3(-5.2f, -6.4f, 0f), intRoot, solid: true, colSize: new Vector2(0.75f, 0.5f), colOffset: new Vector2(0f, 0.25f));
        PlaceStaticProp("GH_Jar_L2", sp["preserve_jar"], GreenhouseOrigin + new Vector3(-3.8f, -6.4f, 0f), intRoot, solid: true, colSize: new Vector2(0.75f, 0.5f), colOffset: new Vector2(0f, 0.25f));
        PlaceStaticProp("GH_Jar_R1", sp["preserve_jar"], GreenhouseOrigin + new Vector3(2.8f, -6.4f, 0f), intRoot, solid: true, colSize: new Vector2(0.75f, 0.5f), colOffset: new Vector2(0f, 0.25f));
        PlaceStaticProp("GH_Keg_R2", sp["keg"], GreenhouseOrigin + new Vector3(4.2f, -6.4f, 0f), intRoot, solid: true, colSize: new Vector2(0.75f, 0.5f), colOffset: new Vector2(0f, 0.25f));
        PlaceStaticProp("GH_Plant_R1", sp["potted_3"], GreenhouseOrigin + new Vector3(6.4f, -6.4f, 0f), intRoot, solid: false);
        PlaceStaticProp("GH_Plant_R2", sp["potted_1"], GreenhouseOrigin + new Vector3(8.0f, -6.4f, 0f), intRoot, solid: false);

        // Exit Doormat
        var matGo = new GameObject("ExitDoormat", typeof(SpriteRenderer));
        matGo.transform.SetParent(intRoot, false);
        matGo.transform.localPosition = new Vector3(-0.5f, -7.2f, 0f);
        var matSr = matGo.GetComponent<SpriteRenderer>();
        matSr.sprite = sp["doormat"];
        matSr.sortingLayerName = "MatDat";
        matSr.sortingOrder = 5;

        // Interior Room Colliders (perimeter walls + south alcove walls)
        var intCols = Child(intRoot, "Walls");
        AddBoundary(intCols, "GH_NorthWall", GhOriginX - 0.5f, GhOriginY + 6.9f, 22f, 1.0f);
        AddBoundary(intCols, "GH_WestWall", GhOriginX - 10.5f, GhOriginY - 0.5f, 1.0f, 16f);
        AddBoundary(intCols, "GH_EastWall", GhOriginX + 9.5f, GhOriginY - 0.5f, 1.0f, 16f);
        AddBoundary(intCols, "GH_SouthWall_L", GhOriginX - 6.0f, GhOriginY - 7.5f, 9.0f, 1.0f);
        AddBoundary(intCols, "GH_SouthWall_R", GhOriginX + 5.0f, GhOriginY - 7.5f, 9.0f, 1.0f);
        AddBoundary(intCols, "GH_SouthDoorStop", GhOriginX - 0.5f, GhOriginY - 8.6f, 4.0f, 0.8f);

        // Interior Door & Spawn Points
        var intDoor = Child(intRoot, "InteriorDoorPoint");
        intDoor.localPosition = new Vector3(-0.5f, -7.2f, 0f);
        var intEntrySpawn = Child(intRoot, "InteriorEntrySpawn");
        intEntrySpawn.localPosition = new Vector3(-0.5f, -6.2f, 0f);
        controller.interiorDoorPoint = intDoor;
        controller.interiorEntrySpawn = intEntrySpawn;

        // Authoritative FarmZoneArea (Greenhouse) + IndoorEnvironmentArea
        var zoneGo = new GameObject("GreenhouseFarmZone");
        zoneGo.transform.SetParent(intRoot, false);
        zoneGo.transform.localPosition = new Vector3(-0.5f, -0.5f, 0f);
        var zoneBox = zoneGo.AddComponent<BoxCollider2D>();
        zoneBox.isTrigger = true;
        zoneBox.size = new Vector2(26f, 22f);
        var zoneArea = zoneGo.AddComponent<FarmZoneArea>();
        zoneArea.Configure(FarmZoneType.Greenhouse, zoneBox, new Bounds(Vector3.zero, new Vector3(26f, 22f, 4f)));
        zoneGo.AddComponent<IndoorEnvironmentArea>();
        controller.greenhouseZone = zoneArea;

        // Interior Camera Confiner
        var camBoundsGo = new GameObject("GreenhouseCameraBounds");
        camBoundsGo.transform.SetParent(intRoot, false);
        camBoundsGo.transform.localPosition = Vector3.zero;
        var poly = camBoundsGo.AddComponent<PolygonCollider2D>();
        poly.isTrigger = true;
        poly.points = new[]
        {
            new Vector2(-10f, -7f),
            new Vector2(10f, -7f),
            new Vector2(10f, 7f),
            new Vector2(-10f, 7f),
        };
        controller.interiorCameraBounds = poly;

        EditorUtility.SetDirty(controller);
        return controller;
    }

    // =========================================================================
    // CONFIGURE ACTORS, FARM SYSTEM, WATER & CAMERAS
    // =========================================================================

    private static void ConfigureSceneActors(Transform props, Tilemap groundMap)
    {
        var player = GameObject.Find("Player");
        if (player != null)
        {
            // Place Player cleanly on the Farmhouse front porch courtyard
            player.transform.position = new Vector3(-6.35f, 2.8f, 0f);
            var fit = player.GetComponent<FarmInteractionTarget>();
            if (fit != null)
            {
                var allCrops = AssetDatabase.FindAssets("t:CropData", new[] { "Assets/Data/Crop" })
                    .Select(g => AssetDatabase.LoadAssetAtPath<CropData>(AssetDatabase.GUIDToAssetPath(g)))
                    .Where(c => c != null)
                    .OrderBy(c => c.name, StringComparer.Ordinal)
                    .ToArray();
                fit.cropCatalog = allCrops;
                EditorUtility.SetDirty(fit);
            }
            EditorUtility.SetDirty(player);
        }

        // Preserve NPC & Wander Area right at the Market/Workshop plaza
        var npc = GameObject.Find("NPC");
        if (npc != null)
        {
            npc.transform.position = new Vector3(23f, -3.5f, 0f);
            EditorUtility.SetDirty(npc);
        }
        var wander = GameObject.Find("NPC_WanderArea");
        if (wander != null)
        {
            wander.transform.SetParent(props, true);
            wander.transform.position = new Vector3(23.5f, -4f, 0f);
            wander.transform.localScale = Vector3.one;
            var wc = wander.GetComponent<BoxCollider2D>();
            if (wc != null) { wc.offset = Vector2.zero; wc.size = new Vector2(4f, 2.5f); wc.isTrigger = true; }
        }

        // Arrange any scene starting Collectable pickups cleanly along the courtyard / lanes
        var itemRoot = Child(props, "Starting Pickups");
        var roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
        int carrot = 0, beet = 0, wheat = 0, seed = 0;
        foreach (var go in roots)
        {
            Vector3? pos = null;
            if (go.name == "Hoe") pos = new Vector3(-4.2f, 2.2f, 0f);
            else if (go.name.StartsWith("CarrotCollectable")) pos = new Vector3(-11f + (carrot++) * 1.2f, -8.3f, 0f);
            else if (go.name.StartsWith("BettrootCollectable")) pos = new Vector3(-0.5f + (beet++) * 1.2f, -8.3f, 0f);
            else if (go.name.StartsWith("WheatCollectable")) pos = new Vector3(21.5f + (wheat++) * 0.9f, -6.4f, 0f);
            else if (go.name.Contains("SeedCollectable")) pos = new Vector3(1.5f + (seed % 3) * 1.1f, 0.2f - (seed++ / 3) * 1.1f, 0f);
            if (pos.HasValue)
            {
                go.transform.position = pos.Value;
                go.transform.SetParent(itemRoot, true);
            }
        }

        var teleport = GameObject.Find("Vung2Teleport");
        if (teleport != null)
        {
            teleport.transform.position = new Vector3(17.5f, -38.5f, 0f);
            var tc = teleport.GetComponent<BoxCollider2D>();
            if (tc != null) { tc.offset = Vector2.zero; tc.size = new Vector2(3f, 0.8f); }
            var sr = teleport.GetComponent<SpriteRenderer>();
            if (sr != null) sr.enabled = false;
        }
    }

    private static void ConfigureFarmSystem(
        FarmingSettings settings,
        FarmSeasonLibrary lib,
        Tilemap groundMap,
        Tilemap dirtSoilMap,
        Tilemap backgroundMap,
        Tilemap pathMap,
        Tilemap detailMap,
        Tilemap waterMap,
        GreenhouseController greenhouse,
        List<FarmSeasonSpriteBinding> seasonBindings,
        Transform props)
    {
        var fs = GameObject.Find("FarmSystem");
        if (fs == null) throw new InvalidOperationException("Missing FarmSystem in Vung1.unity");

        var soil = fs.GetComponent<FarmSoilManager>();
        var crops = fs.GetComponent<FarmCropManager>();
        var starter = fs.GetComponent<FarmStartingCrops>() ?? fs.AddComponent<FarmStartingCrops>();

        soil.settings = settings;
        soil.outdoors = true;
        soil.farmZones = greenhouse.greenhouseZone != null ? new[] { greenhouse.greenhouseZone } : Array.Empty<FarmZoneArea>();
        soil.blockedTilemaps = new[] { waterMap };

        var soilSo = new SerializedObject(soil);
        soilSo.FindProperty("farmableTilemap").objectReferenceValue = groundMap;
        soilSo.FindProperty("soilStateTilemap").objectReferenceValue = dirtSoilMap;
        soilSo.FindProperty("tilledSoilTile").objectReferenceValue = settings.dryTiles != null && settings.dryTiles.Length > 0 ? settings.dryTiles[0] : null;
        soilSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(soil);

        var cropSo = new SerializedObject(crops);
        cropSo.FindProperty("farmableTilemap").objectReferenceValue = groundMap;
        cropSo.FindProperty("farmSoilManager").objectReferenceValue = soil;
        cropSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(crops);

        // Configure starting preview garden in Plot A (-11..-7, -5..-4)
        starter.crop = AssetDatabase.LoadAssetAtPath<CropData>("Assets/Data/Crop/CarrotCrop.asset");
        starter.soil = soil;
        starter.crops = crops;
        var previewRoot = Child(props, "Starting Garden Preview");
        starter.editorPreview = previewRoot.gameObject;
        var cells = new List<Vector3Int>();
        for (int x = -11; x <= -7; x += 2)
        {
            for (int y = -5; y <= -4; y++)
            {
                var cell = new Vector3Int(x, y, 0);
                cells.Add(cell);
                if (starter.crop != null && starter.crop.growthSprites != null && starter.crop.growthSprites.Length > 4)
                {
                    var go = Child(previewRoot, "CarrotPreview").gameObject;
                    go.transform.position = groundMap.GetCellCenterWorld(cell);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = starter.crop.growthSprites[4];
                    sr.sortingLayerName = "NguoiChoi";
                    go.AddComponent<WorldDepthSorting>();
                }
            }
        }
        starter.cells = cells.ToArray();
        EditorUtility.SetDirty(starter);

        // Attach & wire FarmSeasonController
        var seasonCtrl = fs.GetComponent<FarmSeasonController>() ?? fs.AddComponent<FarmSeasonController>();
        seasonCtrl.library = lib;
        seasonCtrl.backgroundMap = backgroundMap;
        seasonCtrl.outdoorGroundMap = groundMap;
        seasonCtrl.pathMap = pathMap;
        seasonCtrl.detailMap = detailMap;
        seasonCtrl.waterMap = waterMap;
        seasonCtrl.soilManager = soil;
        seasonCtrl.bindings = seasonBindings;
        seasonCtrl.ApplySeason(SeasonType.Spring);
        EditorUtility.SetDirty(seasonCtrl);
    }

    private static void ConfigureWaterSource(Tilemap waterMap, Transform obstacles)
    {
        var detector = waterMap.GetComponent<WaterSourceDetector>() ?? waterMap.gameObject.AddComponent<WaterSourceDetector>();
        detector.waterMap = waterMap;
        int count = waterMap.GetUsedTilesCount();
        var used = new TileBase[count];
        waterMap.GetUsedTilesNonAlloc(used);
        detector.validWaterTiles = used;
        detector.bankColliders = obstacles.GetComponentsInChildren<Collider2D>(true)
            .Where(c => !c.isTrigger && c.name == "Water bank")
            .ToArray();
        EditorUtility.SetDirty(detector);
    }

    private static void ConfigureCameras()
    {
        var main = Camera.main;
        if (main != null)
            main.backgroundColor = new Color(0.14f, 0.22f, 0.14f, 1f);
        foreach (var cam in Object.FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None))
        {
            var conf = cam.GetComponent<CinemachineConfiner2D>();
            if (conf != null) conf.InvalidateBoundingShapeCache();
        }
    }

    // =========================================================================
    // HELPERS
    // =========================================================================

    private static GameObject PlaceSeasonalProp(
        string name,
        FarmSeasonLibrary lib,
        string styleKey,
        Vector3 feetPosition,
        Transform parent,
        List<FarmSeasonSpriteBinding> bindings,
        bool solid,
        Vector2 colSize = default,
        Vector2 colOffset = default)
    {
        int styleIdx = lib.FindStyleIndex(styleKey);
        if (styleIdx < 0) throw new InvalidOperationException($"Missing seasonal style: {styleKey}");
        var sprite = lib.spriteStyles[styleIdx].sprites[0];
        var go = PlaceStaticProp(name, sprite, feetPosition, parent, solid, colSize, colOffset);
        bindings.Add(new FarmSeasonSpriteBinding
        {
            renderer = go.GetComponent<SpriteRenderer>(),
            styleIndex = styleIdx
        });
        return go;
    }

    private static GameObject PlaceStaticProp(
        string name,
        Sprite sprite,
        Vector3 feetPosition,
        Transform parent,
        bool solid,
        Vector2 colSize = default,
        Vector2 colOffset = default)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = PixelArtGeometry.Snap(new Vector2(feetPosition.x, feetPosition.y));
        go.transform.localScale = Vector3.one;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerName = "NguoiChoi";
        go.AddComponent<SortingGroup>();
        go.AddComponent<WorldDepthSorting>();

        if (solid)
        {
            var box = go.AddComponent<BoxCollider2D>();
            box.size = colSize.sqrMagnitude > 0.001f ? colSize : new Vector2(0.8f, 0.5f);
            box.offset = colOffset;
        }
        return go;
    }

    private static void MarkFootprint(HashSet<Vector2Int> set, int x, int y, int w, int h)
    {
        for (int ix = x; ix < x + w; ix++)
            for (int iy = y; iy < y + h; iy++)
                set.Add(new Vector2Int(ix, iy));
    }

    private static bool IsNearSet(HashSet<Vector2Int> set, int x, int y, int radius)
    {
        for (int dx = -radius; dx <= radius; dx++)
            for (int dy = -radius; dy <= radius; dy++)
                if (set.Contains(new Vector2Int(x + dx, y + dy)))
                    return true;
        return false;
    }

    private static BoxCollider2D AddBoundary(Transform parent, string name, float x, float y, float w, float h)
    {
        var go = Child(parent, name).gameObject;
        go.transform.position = new Vector3(x, y, 0f);
        var c = go.AddComponent<BoxCollider2D>();
        c.size = new Vector2(w, h);
        return c;
    }

    private static Transform Child(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static void DestroyIfExists(string rootName)
    {
        var go = GameObject.Find(rootName);
        if (go != null) Object.DestroyImmediate(go);
    }

    private static Tilemap FindOrCreateTilemap(Transform grid, string name, string sortingLayer, int order)
    {
        var tr = grid.Find(name);
        GameObject go;
        if (tr == null)
        {
            go = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
            go.transform.SetParent(grid, false);
        }
        else
        {
            go = tr.gameObject;
        }
        var tm = go.GetComponent<Tilemap>() ?? go.AddComponent<Tilemap>();
        var r = go.GetComponent<TilemapRenderer>() ?? go.AddComponent<TilemapRenderer>();
        r.sortingLayerName = sortingLayer;
        r.sortingOrder = order;
        return tm;
    }

    private static Tile EnsureTile(string folder, string key, Sprite sprite)
    {
        string tileKey = $"{folder}/{key}";
        if (CreatedTiles.TryGetValue(tileKey, out var cached)) return cached;
        string path = $"{folder}/{key}.asset";
        var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
        if (tile == null)
        {
            tile = ScriptableObject.CreateInstance<Tile>();
            AssetDatabase.CreateAsset(tile, path);
        }
        tile.sprite = sprite;
        tile.colliderType = Tile.ColliderType.None;
        tile.color = Color.white;
        EditorUtility.SetDirty(tile);
        CreatedTiles[tileKey] = tile;
        return tile;
    }

    private static Sprite ExtractSprite(string sourcePath, string outFolder, string name, int x, int topY, int w, int h, float ppu, Vector2 pivot, bool forceOverwrite = false)
    {
        string key = $"{outFolder}/{name}";
        if (ExtractedSprites.TryGetValue(key, out var cached)) return cached;

        string pngPath = $"{outFolder}/{name}.png";
        if (!forceOverwrite && File.Exists(pngPath))
        {
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(pngPath);
            if (existing != null)
            {
                ExtractedSprites[key] = existing;
                return existing;
            }
        }

        var src = LoadRaw(sourcePath);
        var cropped = CropTopLeft(src, x, topY, w, h);
        File.WriteAllBytes(pngPath, cropped.EncodeToPNG());
        Object.DestroyImmediate(cropped);
        AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);
        ConfigureSingleSpriteImporter(pngPath, ppu, pivot, FilterMode.Point);

        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(pngPath);
        ExtractedSprites[key] = sp;
        return sp;
    }

    private static Sprite CreateSoftShadowSprite()
    {
        string path = $"{PropDir}/soft_shadow.png";
        const int size = 32;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half, dy = (y - half) / half;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        ConfigureSingleSpriteImporter(path, 32f, new Vector2(0.5f, 0.5f), FilterMode.Bilinear);
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Sprite CreateSolidSprite(string folder, string name, int w, int h, Color color)
    {
        string path = $"{folder}/{name}.png";
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var cols = new Color[w * h];
        for (int i = 0; i < cols.Length; i++) cols[i] = color;
        tex.SetPixels(cols);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        ConfigureSingleSpriteImporter(path, 16f, new Vector2(0.5f, 0.5f), FilterMode.Point);
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static void ConfigureSingleSpriteImporter(string path, float ppu, Vector2 pivot, FilterMode filter)
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = ppu;
        imp.filterMode = filter;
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
    }

    private static Texture2D LoadRaw(string assetPath)
    {
        if (RawTexCache.TryGetValue(assetPath, out var tex)) return tex;
        if (!File.Exists(assetPath))
            throw new FileNotFoundException($"Missing source Stardew PNG: {assetPath}");
        tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(assetPath));
        tex.filterMode = FilterMode.Point;
        RawTexCache[assetPath] = tex;
        return tex;
    }

    private static Texture2D CropTopLeft(Texture2D src, int x, int topY, int w, int h)
    {
        int blY = Mathf.Clamp(src.height - topY - h, 0, src.height - h);
        int blX = Mathf.Clamp(x, 0, src.width - w);
        var dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
        dst.SetPixels(src.GetPixels(blX, blY, w, h));
        dst.Apply();
        return dst;
    }
}
