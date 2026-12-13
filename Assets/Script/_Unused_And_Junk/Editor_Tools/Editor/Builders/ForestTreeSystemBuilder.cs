using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarmDungeon;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Extracts 4-season Stardew Valley forest tree sprites (canopy, stump, seed, sprout, sapling, young tree, leaves)
/// and drop icons (wood, sap, acorn, maple seed, pine cone) strictly from Assets/Titemap/Stardew valley,
/// builds ForestTreeLibrary.asset + prefabs, and upgrades all forest trees in Assets/Vung1.unity.
/// </summary>
public static class ForestTreeSystemBuilder
{
    private const string StardewRoot = "Assets/Titemap/Stardew valley";
    private const string TerrainDir = StardewRoot + "/TerrainFeatures";
    private const string SpringObjectsPath = StardewRoot + "/Maps/springobjects..png";

    private const string ArtDir = "Assets/Art/ForestTrees";
    private const string ItemArtDir = ArtDir + "/Items";
    private const string DataDir = "Assets/Data/Equipment";
    private const string PrefabDir = "Assets/Prefabs/ForestTrees";
    private const string LibraryPath = "Assets/Resources/ForestTreeLibrary.asset";
    private const string DungeonContentPath = "Assets/Resources/DungeonContent.asset";
    private const string Vung1ScenePath = "Assets/Vung1.unity";

    private static readonly Dictionary<string, Texture2D> RawCache = new();

    [MenuItem("Tools/Farm Game/Build Forest Tree Chopping System")]
    public static void BuildAll()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Run Build Forest Tree Chopping System in Edit Mode.");

        RawCache.Clear();
        try
        {
            Directory.CreateDirectory(ArtDir);
            Directory.CreateDirectory(ItemArtDir);
            Directory.CreateDirectory(DataDir);
            Directory.CreateDirectory(PrefabDir);
            Directory.CreateDirectory("Assets/Resources");

            // 1. Extract authentic Stardew drop icons & create/update ItemData assets
            var woodItem = ConfigureWoodItem();
            var sapItem = ConfigureResourceItem("material_sap", "forest_sap", "Nhựa cây",
                "Nhựa cây vàng óng thu được khi chặt cây rừng.", 92, buyPrice: 10, sellPrice: 2, ShopItemGroup.Resource);
            var acornItem = ConfigureResourceItem("seed_acorn", "forest_seed_oak", "Hạt sồi",
                "Hạt giống cây sồi rơi ra khi chặt cây sồi trong rừng.", 309, buyPrice: 50, sellPrice: 20, ShopItemGroup.Sapling);
            var mapleSeedItem = ConfigureResourceItem("seed_maple", "forest_seed_maple", "Hạt phong",
                "Hạt giống cây phong rơi ra khi chặt cây phong trong rừng.", 310, buyPrice: 50, sellPrice: 20, ShopItemGroup.Sapling);
            var pineConeItem = ConfigureResourceItem("seed_pine", "forest_seed_pine", "Quả thông",
                "Quả thông rơi ra khi chặt cây thông trong rừng.", 311, buyPrice: 50, sellPrice: 20, ShopItemGroup.Sapling);

            RegisterItemsInDungeonContent(woodItem, sapItem, acornItem, mapleSeedItem, pineConeItem);

            // 2. Build ForestTreeLibrary with 4-season sprites from Assets/Titemap/Stardew valley/TerrainFeatures
            var library = BuildLibrary(woodItem, sapItem, acornItem, mapleSeedItem, pineConeItem);

            // 3. Build reusable prefabs
            BuildSpeciesPrefabs(library);

            // 4. Upgrade all forest trees & workshop trees/stumps in Vung1.unity
            int convertedCount = UpgradeVung1Scene(library);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[ForestTreeSystemBuilder] PASS: Built ForestTreeLibrary, 4 new drop items, 3 prefabs, and upgraded {convertedCount} forest trees in {Vung1ScenePath}.");
        }
        finally
        {
            foreach (var kv in RawCache)
                if (kv.Value != null) Object.DestroyImmediate(kv.Value);
            RawCache.Clear();
        }
    }

    private static ItemData ConfigureWoodItem()
    {
        var woodSprite = ExtractSpringObjectSprite("wood", 388);
        var item = AssetDatabase.LoadAssetAtPath<ItemData>($"{DataDir}/material_wood.asset");
        if (item == null)
        {
            item = ScriptableObject.CreateInstance<ItemData>();
            AssetDatabase.CreateAsset(item, $"{DataDir}/material_wood.asset");
            item.itemID = "snowhex_wood";
            item.itemName = "Gỗ";
            item.maxStack = 99;
            item.itemCategory = ItemCategory.Resource;
        }

        if (woodSprite != null) item.icon = woodSprite;
        if (string.IsNullOrEmpty(item.itemName) || item.itemName == "Go") item.itemName = "Gỗ";
        item.description = "Gỗ thu được khi chặt cây rừng. Dùng để chế tạo và nâng cấp công cụ.";
        EditorUtility.SetDirty(item);
        return item;
    }

    private static ItemData ConfigureResourceItem(
        string assetFileName,
        string itemId,
        string displayName,
        string description,
        int springObjectId,
        int buyPrice,
        int sellPrice,
        ShopItemGroup shopGroup)
    {
        var sprite = ExtractSpringObjectSprite(assetFileName, springObjectId);
        string assetPath = $"{DataDir}/{assetFileName}.asset";
        var item = AssetDatabase.LoadAssetAtPath<ItemData>(assetPath);
        if (item == null)
        {
            item = ScriptableObject.CreateInstance<ItemData>();
            AssetDatabase.CreateAsset(item, assetPath);
        }

        item.itemID = itemId;
        item.itemName = displayName;
        item.description = description;
        item.icon = sprite;
        item.maxStack = 99;
        item.itemCategory = ItemCategory.Resource;
        item.toolType = ToolType.None;

        var so = new SerializedObject(item);
        so.FindProperty("buyPrice").intValue = buyPrice;
        so.FindProperty("sellPrice").intValue = sellPrice;
        so.FindProperty("cannotSell").boolValue = false;
        so.FindProperty("shopGroup").enumValueIndex = (int)shopGroup;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(item);
        return item;
    }

    private static Sprite ExtractSpringObjectSprite(string name, int objectId)
    {
        int col = objectId % 24;
        int row = objectId / 24;
        return ExtractSprite(SpringObjectsPath, ItemArtDir, name, col * 16, row * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f));
    }

    private static void RegisterItemsInDungeonContent(params ItemData[] items)
    {
        var content = AssetDatabase.LoadAssetAtPath<DungeonContent>(DungeonContentPath);
        if (content == null) return;

        var list = content.itemCatalog != null ? content.itemCatalog.Where(i => i != null).ToList() : new List<ItemData>();
        foreach (var item in items)
        {
            if (item == null) continue;
            if (!list.Any(existing => existing == item || string.Equals(existing.itemID, item.itemID, StringComparison.Ordinal)))
                list.Add(item);
        }

        content.itemCatalog = list.ToArray();
        EditorUtility.SetDirty(content);
    }

    private static ForestTreeLibrary BuildLibrary(
        ItemData woodItem,
        ItemData sapItem,
        ItemData acornItem,
        ItemData mapleSeedItem,
        ItemData pineConeItem)
    {
        var lib = AssetDatabase.LoadAssetAtPath<ForestTreeLibrary>(LibraryPath);
        if (lib == null)
        {
            lib = ScriptableObject.CreateInstance<ForestTreeLibrary>();
            AssetDatabase.CreateAsset(lib, LibraryPath);
        }

        lib.species = new[]
        {
            BuildSpeciesSprites(ForestTreeSpecies.Oak, "Cây sồi", "oak", new[]
            {
                $"{TerrainDir}/tree1_spring..png",
                $"{TerrainDir}/tree1_summer..png",
                $"{TerrainDir}/tree1_fall..png",
                $"{TerrainDir}/tree1_winter..png",
            }, acornItem),
            BuildSpeciesSprites(ForestTreeSpecies.Maple, "Cây phong", "maple", new[]
            {
                $"{TerrainDir}/tree2_spring..png",
                $"{TerrainDir}/tree2_summer..png",
                $"{TerrainDir}/tree2_fall..png",
                $"{TerrainDir}/tree2_winter..png",
            }, mapleSeedItem),
            BuildSpeciesSprites(ForestTreeSpecies.Pine, "Cây thông", "pine", new[]
            {
                $"{TerrainDir}/tree3_spring..png",
                $"{TerrainDir}/tree3_spring..png",
                $"{TerrainDir}/tree3_fall..png",
                $"{TerrainDir}/tree3_winter..png",
            }, pineConeItem),
        };

        var content = AssetDatabase.LoadAssetAtPath<DungeonContent>(DungeonContentPath);
        lib.woodItem = woodItem;
        lib.sapItem = sapItem;
        lib.shadowSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/FarmRework/Props/soft_shadow.png");
        lib.chopSound = content != null ? content.hit : null;
        lib.fallImpactSound = content != null ? content.hit : null;

        lib.matureWoodMin = 6;
        lib.matureWoodMax = 10;
        lib.matureSapMin = 2;
        lib.matureSapMax = 4;
        lib.matureSeedChance = 0.85f;
        lib.matureSeedMin = 1;
        lib.matureSeedMax = 2;

        lib.stumpWoodMin = 3;
        lib.stumpWoodMax = 5;
        lib.stumpSapMin = 1;
        lib.stumpSapMax = 2;

        lib.youngWoodMin = 1;
        lib.youngWoodMax = 2;
        lib.youngSapMin = 0;
        lib.youngSapMax = 1;

        lib.clearedToSeedDays = 1;
        lib.daysPerGrowthStage = 1;
        lib.stumpToYoungDays = 3;
        lib.growInWinter = true;

        EditorUtility.SetDirty(lib);
        return lib;
    }

    private static ForestTreeSpeciesSprites BuildSpeciesSprites(
        ForestTreeSpecies species,
        string displayName,
        string prefix,
        string[] seasonSheets,
        ItemData seedItem)
    {
        var data = new ForestTreeSpeciesSprites
        {
            species = species,
            displayName = displayName,
            seedItem = seedItem
        };

        for (int s = 0; s < 4; s++)
        {
            string sheet = seasonSheets[s];
            // Canopy (48x96): pivot at y=12/96 (0.125) -> exact cut-line rotation hinge with Canopy localY=0.625 (zero seam over Stump!)
            data.canopy[s] = ExtractSprite(sheet, ArtDir, $"{prefix}_canopy_s{s}", 0, 0, 48, 96, 16f, new Vector2(0.5f, 12f / 96f));
            // Stump (16x32): pivot at y=2/32 (0.0625) -> bottom aligns with Canopy bottom (-0.125 units)
            data.stump[s] = ExtractSprite(sheet, ArtDir, $"{prefix}_stump_s{s}", 32, 96, 16, 32, 16f, new Vector2(0.5f, 2f / 32f));
            // Growth stages
            data.seed[s] = ExtractSprite(sheet, ArtDir, $"{prefix}_seed_s{s}", 32, 128, 16, 16, 16f, new Vector2(0.5f, 0.15f));
            data.sprout[s] = ExtractSprite(sheet, ArtDir, $"{prefix}_sprout_s{s}", 0, 128, 16, 16, 16f, new Vector2(0.5f, 0.15f));
            data.sapling[s] = ExtractSprite(sheet, ArtDir, $"{prefix}_sapling_s{s}", 16, 128, 16, 16, 16f, new Vector2(0.5f, 0.15f));
            data.youngTree[s] = ExtractSprite(sheet, ArtDir, $"{prefix}_young_s{s}", 0, 96, 16, 32, 16f, new Vector2(0.5f, 0.08f));
            // Falling leaf sprites (top-left & top-right 8x8 tiles inside the 16x16 leaf block at x=16, y=112)
            data.leafA[s] = ExtractSprite(sheet, ArtDir, $"{prefix}_leafA_s{s}", 16, 112, 8, 8, 16f, new Vector2(0.5f, 0.5f));
            data.leafB[s] = ExtractSprite(sheet, ArtDir, $"{prefix}_leafB_s{s}", 24, 112, 8, 8, 16f, new Vector2(0.5f, 0.5f));
        }

        return data;
    }

    private static void BuildSpeciesPrefabs(ForestTreeLibrary library)
    {
        foreach (ForestTreeSpecies sp in Enum.GetValues(typeof(ForestTreeSpecies)))
        {
            var go = new GameObject($"ForestTree_{sp}");
            ConfigureForestTreeObject(go, library, sp, ForestTreeStage.Mature, $"prefab_{sp.ToString().ToLowerInvariant()}");
            PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/ForestTree_{sp}.prefab");
            Object.DestroyImmediate(go);
        }
    }

    private static int UpgradeVung1Scene(ForestTreeLibrary library)
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.path != Vung1ScenePath)
            scene = EditorSceneManager.OpenScene(Vung1ScenePath, OpenSceneMode.Single);

        var seasonController = Object.FindFirstObjectByType<FarmSeasonController>(FindObjectsInactive.Include);
        var convertedRenderers = new HashSet<SpriteRenderer>();
        var targets = new List<(GameObject go, ForestTreeSpecies species, ForestTreeStage stage)>();

        // 1. Collect all forest trees across the entire Vung1 scene (both existing ForestTree & original Tree_* objects)
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
            {
                var go = tr.gameObject;

                // Already converted ForestTree -> re-sync cleanly
                var existingTree = go.GetComponent<ForestTree>();
                if (existingTree != null)
                {
                    targets.Add((go, existingTree.species, existingTree.initialStage));
                    continue;
                }

                // Forest trees placed by FarmEnvironmentReworkBuilder
                if (TryClassifyForestTreeName(go.name, out var sp))
                {
                    targets.Add((go, sp, ForestTreeStage.Mature));
                    continue;
                }

                // SnowHex workshop Tree & Stump ToolResourceNodes -> upgrade to unified ForestTree
                var node = go.GetComponent<ToolResourceNode>();
                if (node != null && (node.kind == ResourceNodeKind.Tree || node.kind == ResourceNodeKind.Stump))
                {
                    int hash = Mathf.Abs((node.persistentID ?? go.name).GetHashCode());
                    var workshopSpecies = (ForestTreeSpecies)(hash % 3);
                    var stage = node.kind == ResourceNodeKind.Stump ? ForestTreeStage.Stump : ForestTreeStage.Mature;
                    targets.Add((go, workshopSpecies, stage));
                }
            }
        }

        // Deterministic sort by position (x then y) so persistent IDs stay stable across rebuilds
        targets.Sort((a, b) =>
        {
            int cmpX = a.go.transform.position.x.CompareTo(b.go.transform.position.x);
            if (cmpX != 0) return cmpX;
            return a.go.transform.position.y.CompareTo(b.go.transform.position.y);
        });

        int index = 0;
        foreach (var entry in targets)
        {
            var go = entry.go;
            var rootSr = go.GetComponent<SpriteRenderer>();
            if (rootSr != null) convertedRenderers.Add(rootSr);

            // Remove legacy ToolResourceNode if converting from workshop node
            var legacyNode = go.GetComponent<ToolResourceNode>();
            if (legacyNode != null)
                Object.DestroyImmediate(legacyNode);

            // Preserve existing persistentID if already a valid vung1_forest_tree_* ID, else assign deterministic one
            var existing = go.GetComponent<ForestTree>();
            string id = existing != null && !string.IsNullOrEmpty(existing.persistentID) && existing.persistentID.StartsWith("vung1_forest_tree_")
                ? existing.persistentID
                : $"vung1_forest_tree_{index:D3}";
            index++;

            // Normalize scale (workshop nodes had 0.55 scale; Stardew trees are native 16 PPU at scale 1,1,1)
            go.transform.localScale = Vector3.one;
            go.name = entry.stage == ForestTreeStage.Stump
                ? $"ForestStump_{entry.species}_{index - 1:D2}"
                : $"ForestTree_{entry.species}_{index - 1:D2}";

            ConfigureForestTreeObject(go, library, entry.species, entry.stage, id);
        }

        // Remove converted renderers from FarmSeasonController.bindings so it never overwrites ForestTree sprites
        if (seasonController != null && seasonController.bindings != null)
        {
            seasonController.bindings.RemoveAll(b => b == null || b.renderer == null || convertedRenderers.Contains(b.renderer));
            EditorUtility.SetDirty(seasonController);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return targets.Count;
    }

    private static bool TryClassifyForestTreeName(string name, out ForestTreeSpecies species)
    {
        species = ForestTreeSpecies.Oak;
        if (string.IsNullOrEmpty(name)) return false;

        // Explicitly exclude fruit orchard trees and accent giant blossom trees
        if (name.StartsWith("Tree_fruit_", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("Tree_tree_blossom", StringComparison.OrdinalIgnoreCase))
            return false;

        if (name.Equals("Tree_tf_oak", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Tree_tree_oak", StringComparison.OrdinalIgnoreCase))
        {
            species = ForestTreeSpecies.Oak;
            return true;
        }
        if (name.Equals("Tree_tf_maple", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Tree_tree_maple", StringComparison.OrdinalIgnoreCase))
        {
            species = ForestTreeSpecies.Maple;
            return true;
        }
        if (name.Equals("Tree_tf_pine", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Tree_tree_pine", StringComparison.OrdinalIgnoreCase))
        {
            species = ForestTreeSpecies.Pine;
            return true;
        }
        return false;
    }

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        var comp = go.GetComponent<T>();
        return comp != null ? comp : go.AddComponent<T>();
    }

    private static void ConfigureForestTreeObject(
        GameObject go,
        ForestTreeLibrary library,
        ForestTreeSpecies species,
        ForestTreeStage initialStage,
        string persistentID)
    {
        // Remove old root SpriteRenderer if present (visuals now live on Stump, Canopy, Growth children)
        var oldRootSr = go.GetComponent<SpriteRenderer>();
        if (oldRootSr != null)
            Object.DestroyImmediate(oldRootSr);

        // Ensure SortingGroup & WorldDepthSorting on root
        var sg = GetOrAdd<SortingGroup>(go);
        sg.sortingLayerName = "NguoiChoi";
        GetOrAdd<WorldDepthSorting>(go);

        // Ensure solid trunk BoxCollider2D on root
        BoxCollider2D trunkCol = null;
        foreach (var c in go.GetComponents<BoxCollider2D>())
        {
            if (!c.isTrigger && trunkCol == null) trunkCol = c;
            else Object.DestroyImmediate(c);
        }
        if (trunkCol == null) trunkCol = go.AddComponent<BoxCollider2D>();
        trunkCol.isTrigger = false;
        trunkCol.size = new Vector2(0.75f, 0.45f);
        trunkCol.offset = new Vector2(0f, 0.22f);

        // Shadow child
        var shadowTr = go.transform.Find("Shadow");
        GameObject shadowGo = shadowTr != null ? shadowTr.gameObject : new GameObject("Shadow");
        shadowGo.transform.SetParent(go.transform, false);
        shadowGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
        shadowGo.transform.localScale = new Vector3(2.2f, 0.85f, 1f);
        var shadowSr = GetOrAdd<SpriteRenderer>(shadowGo);
        if (library.shadowSprite != null) shadowSr.sprite = library.shadowSprite;
        shadowSr.color = new Color(0.08f, 0.14f, 0.06f, 0.24f);
        shadowSr.sortingLayerName = "NguoiChoi";
        shadowSr.sortingOrder = -2;

        // Stump child (localPos 0,0,0 -> base at -0.125 units)
        var stumpTr = go.transform.Find("Stump");
        GameObject stumpGo = stumpTr != null ? stumpTr.gameObject : new GameObject("Stump");
        stumpGo.transform.SetParent(go.transform, false);
        stumpGo.transform.localPosition = Vector3.zero;
        stumpGo.transform.localRotation = Quaternion.identity;
        stumpGo.transform.localScale = Vector3.one;
        var stumpSr = GetOrAdd<SpriteRenderer>(stumpGo);
        stumpSr.sortingLayerName = "NguoiChoi";
        stumpSr.sortingOrder = 0;

        // Growth child (Seed / Sprout / Sapling / YoungTree)
        var growthTr = go.transform.Find("Growth");
        GameObject growthGo = growthTr != null ? growthTr.gameObject : new GameObject("Growth");
        growthGo.transform.SetParent(go.transform, false);
        growthGo.transform.localPosition = Vector3.zero;
        growthGo.transform.localRotation = Quaternion.identity;
        growthGo.transform.localScale = Vector3.one;
        var growthSr = GetOrAdd<SpriteRenderer>(growthGo);
        growthSr.sortingLayerName = "NguoiChoi";
        growthSr.sortingOrder = 0;

        // Canopy child (localPos 0, 0.625, 0 -> exact zero-seam overlay & natural cut-line rotation hinge!)
        var canopyTr = go.transform.Find("Canopy");
        GameObject canopyGo = canopyTr != null ? canopyTr.gameObject : new GameObject("Canopy");
        canopyGo.transform.SetParent(go.transform, false);
        canopyGo.transform.localPosition = new Vector3(0f, ForestTree.CanopyPivotLocalY, 0f);
        canopyGo.transform.localRotation = Quaternion.identity;
        canopyGo.transform.localScale = Vector3.one;
        var canopySr = GetOrAdd<SpriteRenderer>(canopyGo);
        canopySr.sortingLayerName = "NguoiChoi";
        canopySr.sortingOrder = 1;

        // ChopHitbox trigger child (generous click/overlap target around trunk & stump)
        var hitTr = go.transform.Find("ChopHitbox");
        GameObject hitGo = hitTr != null ? hitTr.gameObject : new GameObject("ChopHitbox");
        hitGo.transform.SetParent(go.transform, false);
        hitGo.transform.localPosition = Vector3.zero;
        var hitCol = GetOrAdd<BoxCollider2D>(hitGo);
        hitCol.isTrigger = true;
        hitCol.size = new Vector2(1.15f, 1.35f);
        hitCol.offset = new Vector2(0f, 0.65f);

        // CanopyFadeTrigger child (fades Canopy when player walks behind the tree)
        var fadeTr = go.transform.Find("CanopyFadeTrigger");
        GameObject fadeGo = fadeTr != null ? fadeTr.gameObject : new GameObject("CanopyFadeTrigger");
        fadeGo.transform.SetParent(go.transform, false);
        fadeGo.transform.localPosition = new Vector3(0f, 2.3f, 0f);
        var fadeCol = GetOrAdd<BoxCollider2D>(fadeGo);
        fadeCol.isTrigger = true;
        fadeCol.size = new Vector2(2.4f, 2.8f);
        var fader = GetOrAdd<TreeCanopyFader>(fadeGo);
        fader.Configure(canopySr, 0.48f);

        // ForestTree main component
        var tree = GetOrAdd<ForestTree>(go);
        tree.persistentID = persistentID;
        tree.species = species;
        tree.library = library;
        tree.initialStage = initialStage;
        tree.matureMaxHp = 10;
        tree.stumpMaxHp = 6;
        tree.youngMaxHp = 4;
        tree.minimumTier = 0;

        tree.stumpRenderer = stumpSr;
        tree.canopyRenderer = canopySr;
        tree.growthRenderer = growthSr;
        tree.shadowRenderer = shadowSr;
        tree.trunkCollider = trunkCol;
        tree.hitCollider = hitCol;
        tree.canopyFadeCollider = fadeCol;
        tree.canopyFader = fader;

        tree.SetStageImmediate(initialStage);
        EditorUtility.SetDirty(tree);
        EditorUtility.SetDirty(go);
    }

    private static Texture2D LoadRaw(string assetPath)
    {
        if (RawCache.TryGetValue(assetPath, out var cached) && cached != null)
            return cached;

        string fullPath = Path.GetFullPath(assetPath);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"Missing Stardew source asset: {assetPath}", fullPath);

        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(fullPath));
        RawCache[assetPath] = tex;
        return tex;
    }

    private static Sprite ExtractSprite(string srcPath, string outDir, string name, int x, int topY, int w, int h, float ppu, Vector2 pivot)
    {
        var src = LoadRaw(srcPath);
        int blY = src.height - topY - h;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var pixels = src.GetPixels(x, blY, w, h);
        tex.SetPixels(pixels);
        tex.Apply();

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
