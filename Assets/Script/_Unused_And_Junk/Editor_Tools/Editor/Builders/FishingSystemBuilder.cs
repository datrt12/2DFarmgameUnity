using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarmDungeon;
using FarmGame.Fishing;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Extracts 24 Stardew Valley fish/seafood/algae icons from Maps/springobjects..png
/// and 7 authentic fishing minigame UI sprites from LooseSprites/Cursors..png,
/// builds FishingDatabase.asset + ItemData assets, registers them in DungeonContent,
/// and wires PlayerFishingController into Vung1.unity and Player.prefab.
/// </summary>
public static class FishingSystemBuilder
{
    private const string SpringObjectsPath = "Assets/Titemap/Stardew valley/Maps/springobjects..png";
    private const string CursorsPath = "Assets/Titemap/Stardew valley/LooseSprites/Cursors..png";

    private const string FishArtDir = "Assets/Art/Fishing/Fish";
    private const string UiArtDir = "Assets/Art/Fishing/UI";
    private const string ManiaSkinDir = "Assets/Art/Fishing/ManiaSkin";
    private const string OsuBeatmapsDir = "Assets/OsuBeatmaps";
    private const string ManiaDatabasePath = "Assets/Resources/FishingManiaDatabase.asset";
    private const string ManiaHitSoundPath = "Assets/Audio/FishingMania/hit_normal.ogg";
    private const string ManiaMissSoundPath = "Assets/Audio/UI/ui_error.wav";
    private const string DataDir = "Assets/Data/Fishing";
    private const string DatabasePath = "Assets/Resources/FishingDatabase.asset";
    private const string DungeonContentPath = "Assets/Resources/DungeonContent.asset";
    private const string ToolUpgradeDbPath = "Assets/Resources/ToolUpgradeDatabase.asset";
    private const string FishingRodPath = "Assets/Data/Item/FishingRodBasic.asset";
    private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
    private const string Vung1ScenePath = "Assets/Vung1.unity";

    private readonly struct FishSpec
    {
        public readonly string id, name, desc;
        public readonly int spriteId, sellPrice, difficulty, minCm, maxCm, minHour, maxHour;
        public readonly FishRarity rarity;
        public readonly FishBehaviorType behavior;
        public readonly bool sp, su, au, wi, rain, skipMinigame;
        public readonly float weight;

        public FishSpec(
            string id, string name, string desc, int spriteId, int sellPrice,
            FishRarity rarity, FishBehaviorType behavior, int difficulty, int minCm, int maxCm,
            bool sp, bool su, bool au, bool wi, bool rain, int minHour, int maxHour, float weight, bool skipMinigame = false)
        {
            this.id = id; this.name = name; this.desc = desc; this.spriteId = spriteId; this.sellPrice = sellPrice;
            this.rarity = rarity; this.behavior = behavior; this.difficulty = difficulty; this.minCm = minCm; this.maxCm = maxCm;
            this.sp = sp; this.su = su; this.au = au; this.wi = wi; this.rain = rain;
            this.minHour = minHour; this.maxHour = maxHour; this.weight = weight; this.skipMinigame = skipMinigame;
        }
    }

    private static readonly FishSpec[] Specs =
    {
        // --- Freshwater & River/Pond Fish ---
        new("fish_carp", "Cá chép", "Loài cá nước ngọt phổ biến, bơi hiền hòa và rất dễ câu.", 142, 30,
            FishRarity.Common, FishBehaviorType.Smooth, 15, 25, 85, true, true, true, true, false, 0, 24, 3.0f),
        new("fish_sunfish", "Cá thái dương", "Loài cá sông rực rỡ sắc vàng cam, ưa nắng ban ngày.", 145, 35,
            FishRarity.Common, FishBehaviorType.Mixed, 25, 15, 38, true, true, false, false, false, 6, 19, 2.6f),
        new("fish_chub", "Cá chub", "Cá nước ngọt khỏe khoắn, hay giật bất ngờ khi cắn câu.", 702, 50,
            FishRarity.Common, FishBehaviorType.Dart, 30, 20, 48, true, true, true, true, false, 0, 24, 2.2f),
        new("fish_bream", "Cá vền", "Cá sông sống về đêm, thường cắn câu mạnh từ chiều tối.", 132, 45,
            FishRarity.Common, FishBehaviorType.Smooth, 30, 25, 60, true, true, true, true, false, 18, 24, 2.4f),
        new("fish_perch", "Cá rô", "Loài cá chịu lạnh tốt, xuất hiện nhiều vào mùa Thu và Đông.", 141, 55,
            FishRarity.Common, FishBehaviorType.Dart, 32, 22, 50, false, false, true, true, false, 0, 24, 2.4f),
        new("fish_smallmouth_bass", "Cá vược nhỏ", "Cá sông nhanh nhẹn, phổ biến vào mùa Xuân và Thu.", 137, 50,
            FishRarity.Common, FishBehaviorType.Mixed, 28, 24, 58, true, false, true, false, false, 0, 24, 2.3f),
        new("fish_largemouth_bass", "Cá vược lớn", "Con mồi ưa thích của cần thủ, thịt ngon và giá trị cao.", 136, 100,
            FishRarity.Uncommon, FishBehaviorType.Mixed, 45, 28, 75, true, true, true, true, false, 6, 19, 1.5f),
        new("fish_rainbow_trout", "Cá hồi vân", "Cá nước ngọt sặc sỡ chỉ xuất hiện trong những ngày Hè.", 138, 65,
            FishRarity.Uncommon, FishBehaviorType.Mixed, 42, 25, 62, false, true, false, false, false, 6, 19, 1.8f),
        new("fish_salmon", "Cá hồi", "Cá bơi ngược dòng vào mùa Thu để sinh sản.", 139, 75,
            FishRarity.Uncommon, FishBehaviorType.Mixed, 46, 45, 105, false, false, true, false, false, 6, 19, 1.8f),
        new("fish_pike", "Cá chó", "Cá săn mồi hung dữ với những cú lao rất nhanh.", 144, 100,
            FishRarity.Uncommon, FishBehaviorType.Dart, 55, 40, 120, false, true, false, true, false, 0, 24, 1.4f),
        new("fish_tuna", "Cá ngừ", "Loài cá lớn thịt săn chắc, rất được thương nhân ưa chuộng.", 130, 100,
            FishRarity.Uncommon, FishBehaviorType.Smooth, 52, 50, 140, false, true, false, true, false, 6, 19, 1.3f),
        new("fish_catfish", "Cá trê", "Cá da trơn quý hiếm, thường chỉ xuất hiện khi trời mưa.", 143, 200,
            FishRarity.Rare, FishBehaviorType.Mixed, 66, 40, 125, true, false, true, false, true, 6, 24, 1.1f),
        new("fish_walleye", "Cá Walleye", "Loài cá sông quý săn mồi trong những buổi chiều mưa mùa Thu.", 140, 105,
            FishRarity.Rare, FishBehaviorType.Smooth, 45, 30, 82, false, false, true, false, true, 12, 24, 1.2f),
        new("fish_sturgeon", "Cá tầm", "Loài cá cổ đại hiếm gặp, chống cự vô cùng dữ dội.", 698, 200,
            FishRarity.Rare, FishBehaviorType.Mixed, 70, 55, 150, false, true, false, true, false, 6, 19, 0.75f),
        new("fish_tiger_trout", "Cá hồi hổ", "Loài cá lai hiếm với hoa văn vằn đẹp mắt.", 699, 150,
            FishRarity.Rare, FishBehaviorType.Dart, 58, 25, 60, false, false, true, true, false, 6, 20, 0.9f),
        new("fish_pufferfish", "Cá nóc", "Phồng tròn khi gặp nguy hiểm, xuất hiện giữa trưa mùa Hè.", 128, 200,
            FishRarity.Rare, FishBehaviorType.Floater, 72, 18, 55, false, true, false, false, false, 12, 16, 0.85f),
        new("fish_legend", "Cá Huyền Thoại", "Vua của các loài cá — vô cùng hiếm và cực kỳ khó chinh phục!", 163, 500,
            FishRarity.Legendary, FishBehaviorType.Dart, 82, 95, 145, true, true, true, true, false, 0, 24, 0.18f),

        // --- Seafood & Shellfish (Hải sản) ---
        new("seafood_oyster", "Hàu tươi", "Hải sản vỏ bám ven bờ nước, ngọt thịt và dễ kéo.", 723, 40,
            FishRarity.Seafood, FishBehaviorType.Smooth, 22, 8, 18, true, true, true, true, false, 0, 24, 1.4f),
        new("seafood_shrimp", "Tôm tươi", "Tôm tươi ngọt thịt, thường sống gần đáy nước.", 720, 60,
            FishRarity.Seafood, FishBehaviorType.Smooth, 28, 10, 22, true, true, true, true, false, 0, 24, 1.3f),
        new("seafood_crab", "Cua", "Hải sản giáp xác có cặp càng cứng, hay chìm sát đáy.", 717, 100,
            FishRarity.Seafood, FishBehaviorType.Sinker, 38, 12, 28, true, true, true, true, false, 0, 24, 1.0f),
        new("seafood_lobster", "Tôm hùm", "Hải sản cao cấp cực kỳ đắt giá.", 715, 150,
            FishRarity.Seafood, FishBehaviorType.Mixed, 56, 25, 55, true, true, true, true, false, 0, 24, 0.65f),
        new("seafood_squid", "Mực ống", "Hải sản hoạt động mạnh vào ban đêm mùa Thu và Đông.", 151, 120,
            FishRarity.Seafood, FishBehaviorType.Sinker, 60, 25, 80, false, false, true, true, false, 18, 24, 0.9f),

        // --- Aquatic Plants (Instant Catch, Skip Minigame) ---
        new("fish_seaweed", "Rong biển", "Rong nước có thể dùng làm nguyên liệu hoặc bán lẻ.", 152, 20,
            FishRarity.Trash, FishBehaviorType.Smooth, 10, 10, 25, true, true, true, true, false, 0, 24, 0.65f, skipMinigame: true),
        new("fish_green_algae", "Tảo xanh", "Tảo nước ngọt thường mắc vào lưỡi câu.", 153, 15,
            FishRarity.Trash, FishBehaviorType.Smooth, 10, 8, 20, true, true, true, true, false, 0, 24, 0.65f, skipMinigame: true),
    };

    [MenuItem("Tools/Farm Game/Build Fishing System")]
    public static void BuildAll()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Run Build Fishing System in Edit Mode.");

        Directory.CreateDirectory(FishArtDir);
        Directory.CreateDirectory(UiArtDir);
        Directory.CreateDirectory(DataDir);
        Directory.CreateDirectory("Assets/Resources");

        var springObjectsTex = LoadRaw(SpringObjectsPath);
        var cursorsTex = LoadRaw(CursorsPath);

        try
        {
            // 1. Build FishingDatabase + 24 Fish/Seafood ItemData assets
            var db = AssetDatabase.LoadAssetAtPath<FishingDatabase>(DatabasePath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<FishingDatabase>();
                AssetDatabase.CreateAsset(db, DatabasePath);
            }

            db.entries.Clear();
            var createdItems = new List<ItemData>();

            for (int i = 0; i < Specs.Length; i++)
            {
                var spec = Specs[i];
                int col = spec.spriteId % 24;
                int row = spec.spriteId / 24;
                var icon = ExtractSprite(springObjectsTex, FishArtDir, spec.id, col * 16, row * 16, 16, 16, 16f, new Vector2(0.5f, 0.5f));

                string itemPath = $"{DataDir}/{spec.id}.asset";
                var item = AssetDatabase.LoadAssetAtPath<ItemData>(itemPath);
                if (item == null)
                {
                    item = ScriptableObject.CreateInstance<ItemData>();
                    AssetDatabase.CreateAsset(item, itemPath);
                }

                item.itemID = spec.id;
                item.itemName = spec.name;
                item.description = spec.desc;
                item.icon = icon;
                item.maxStack = 99;
                item.itemCategory = ItemCategory.Resource;
                item.toolType = ToolType.None;

                var so = new SerializedObject(item);
                so.FindProperty("buyPrice").intValue = Mathf.Max(20, spec.sellPrice * 2);
                so.FindProperty("sellPrice").intValue = spec.sellPrice;
                so.FindProperty("cannotSell").boolValue = false;
                so.FindProperty("shopGroup").enumValueIndex = (int)ShopItemGroup.Food;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(item);
                createdItems.Add(item);

                db.entries.Add(new FishEntry
                {
                    fishId = spec.id,
                    displayName = spec.name,
                    item = item,
                    rarity = spec.rarity,
                    behavior = spec.behavior,
                    difficulty = spec.difficulty,
                    minSizeCm = spec.minCm,
                    maxSizeCm = spec.maxCm,
                    spring = spec.sp,
                    summer = spec.su,
                    autumn = spec.au,
                    winter = spec.wi,
                    requireRain = spec.rain,
                    minHour = spec.minHour,
                    maxHour = spec.maxHour,
                    weight = spec.weight,
                    skipMinigame = spec.skipMinigame
                });
            }

            // 2. Extract 7 authentic Stardew Fishing UI sprites from LooseSprites/Cursors..png
            db.bambooBarFrame = ExtractSprite(cursorsTex, UiArtDir, "bamboo_bar_frame", 644, 1999, 38, 150, 16f, new Vector2(0.5f, 0.5f));
            db.greenCatchBar = ExtractSprite(cursorsTex, UiArtDir, "green_catch_bar", 682, 2078, 9, 9, 16f, new Vector2(0.5f, 0.5f), new Vector4(3, 3, 3, 3));
            db.fishIcon = ExtractSprite(cursorsTex, UiArtDir, "fish_icon", 615, 1841, 18, 19, 16f, new Vector2(0.5f, 0.5f));
            db.rareFishIcon = ExtractSprite(cursorsTex, UiArtDir, "rare_fish_icon", 633, 1840, 21, 20, 16f, new Vector2(0.5f, 0.5f));
            db.bobberSprite = ExtractSprite(cursorsTex, UiArtDir, "bobber", 615, 1863, 18, 17, 16f, new Vector2(0.5f, 0.5f));
            db.treasureChestSprite = ExtractSprite(cursorsTex, UiArtDir, "treasure_chest", 639, 1865, 20, 24, 16f, new Vector2(0.5f, 0.5f));
            db.hitBannerSprite = ExtractSprite(cursorsTex, UiArtDir, "hit_banner", 612, 1913, 74, 30, 16f, new Vector2(0.5f, 0.5f));

            // 3. Assign audio clips from existing DungeonContent & FarmingSettings
            var content = AssetDatabase.LoadAssetAtPath<DungeonContent>(DungeonContentPath);
            var farmSettings = AssetDatabase.FindAssets("t:FarmingSettings")
                .Select(g => AssetDatabase.LoadAssetAtPath<FarmingSettings>(AssetDatabase.GUIDToAssetPath(g)))
                .FirstOrDefault(s => s != null);

            if (content != null)
            {
                db.castClip = content.swing;
                db.biteClip = content.critical != null ? content.critical : content.hit;
                db.catchSuccessClip = content.chestSound != null ? content.chestSound : content.hit;
                db.escapeClip = content.hit;
            }
            if (farmSettings != null && farmSettings.refillSound != null)
                db.splashClip = farmSettings.refillSound;
            else if (content != null)
                db.splashClip = content.hit;

            // 3b. Build Osu!mania 4K Skin & Beatmap Database and link into FishingDatabase
            db.maniaDatabase = BuildManiaDatabase();

            EditorUtility.SetDirty(db);

            // 4. Register all 24 Fish/Seafood + FishingRodBasic in DungeonContent.itemCatalog & ToolUpgradeDatabase
            var rodItem = AssetDatabase.LoadAssetAtPath<ItemData>(FishingRodPath);
            if (rodItem != null)
            {
                createdItems.Add(rodItem);
                var toolDb = AssetDatabase.LoadAssetAtPath<ToolUpgradeDatabase>(ToolUpgradeDbPath);
                if (toolDb != null && toolDb.fishingRod == null)
                {
                    toolDb.fishingRod = rodItem;
                    EditorUtility.SetDirty(toolDb);
                }
            }

            if (content != null)
            {
                var catalog = content.itemCatalog != null ? content.itemCatalog.Where(x => x != null).ToList() : new List<ItemData>();
                foreach (var it in createdItems)
                {
                    if (it == null) continue;
                    if (!catalog.Any(x => x == it || string.Equals(x.itemID, it.itemID, StringComparison.Ordinal)))
                        catalog.Add(it);
                }
                content.itemCatalog = catalog.ToArray();
                EditorUtility.SetDirty(content);
            }

            // 5. Wire PlayerFishingController onto Player.prefab and Vung1.unity Player
            WirePlayerPrefab(db);
            WireVung1Scene(db);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[FishingSystemBuilder] PASS: Built FishingDatabase with {db.entries.Count} Stardew fish/seafood entries, 7 UI sprites, and wired Vung1 + Player.prefab.");
        }
        finally
        {
            if (springObjectsTex != null) Object.DestroyImmediate(springObjectsTex);
            if (cursorsTex != null) Object.DestroyImmediate(cursorsTex);
        }
    }

    private static void WirePlayerPrefab(FishingDatabase db)
    {
        if (!File.Exists(PlayerPrefabPath)) return;
        var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            var fc = root.GetComponent<PlayerFishingController>();
            if (fc == null) fc = root.AddComponent<PlayerFishingController>();
            fc.database = db;
            EditorUtility.SetDirty(fc);
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void WireVung1Scene(FishingDatabase db)
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.path != Vung1ScenePath)
            scene = EditorSceneManager.OpenScene(Vung1ScenePath, OpenSceneMode.Single);

        var player = Object.FindFirstObjectByType<DungeonPlayer>(FindObjectsInactive.Include);
        if (player != null)
        {
            var fc = player.GetComponent<PlayerFishingController>();
            if (fc == null) fc = player.gameObject.AddComponent<PlayerFishingController>();
            fc.database = db;
            EditorUtility.SetDirty(fc);
            EditorUtility.SetDirty(player.gameObject);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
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

    private static Sprite ExtractSprite(
        Texture2D src,
        string outDir,
        string name,
        int x,
        int topY,
        int w,
        int h,
        float ppu,
        Vector2 pivot,
        Vector4? sliceBorder = null)
    {
        int blY = src.height - topY - h;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels(src.GetPixels(x, blY, w, h));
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
        if (sliceBorder.HasValue)
            importer.spriteBorder = sliceBorder.Value;

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = pivot;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(pngPath);
    }

    [MenuItem("Tools/Farm Game/Build Fishing Mania 4K Assets")]
    public static void BuildManiaAssetsMenu()
    {
        if (EditorApplication.isPlaying)
            throw new InvalidOperationException("Run Build Fishing Mania 4K Assets in Edit Mode.");

        var maniaDb = BuildManiaDatabase();
        var db = AssetDatabase.LoadAssetAtPath<FishingDatabase>(DatabasePath);
        if (db != null)
        {
            db.maniaDatabase = maniaDb;
            EditorUtility.SetDirty(db);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[FishingSystemBuilder] PASS: Built FishingManiaDatabase with {maniaDb.charts.Count} 4K charts.");
    }

    private static FishingManiaDatabase BuildManiaDatabase()
    {
        Directory.CreateDirectory("Assets/Resources");
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        var maniaDb = AssetDatabase.LoadAssetAtPath<FishingManiaDatabase>(ManiaDatabasePath);
        if (maniaDb == null)
        {
            maniaDb = ScriptableObject.CreateInstance<FishingManiaDatabase>();
            AssetDatabase.CreateAsset(maniaDb, ManiaDatabasePath);
        }

        // 1. Configure & assign VASD 4K Skin sprites
        maniaDb.noteOuter = ConfigureManiaSprite($"{ManiaSkinDir}/note_outer.png");
        maniaDb.noteInner = ConfigureManiaSprite($"{ManiaSkinDir}/note_inner.png");
        maniaDb.noteHoldHead = ConfigureManiaSprite($"{ManiaSkinDir}/note_ln_head.png");
        maniaDb.noteHoldBody = ConfigureManiaSprite($"{ManiaSkinDir}/note_ln_body.png", new Vector4(0f, 16f, 0f, 70f));
        maniaDb.receptorIdle = ConfigureManiaSprite($"{ManiaSkinDir}/receptor_idle.png");
        maniaDb.receptorPressed = ConfigureManiaSprite($"{ManiaSkinDir}/receptor_pressed.png");

        maniaDb.judge300g = ConfigureManiaSprite($"{ManiaSkinDir}/judge_300g.png");
        maniaDb.judge300 = ConfigureManiaSprite($"{ManiaSkinDir}/judge_300.png");
        maniaDb.judge200 = ConfigureManiaSprite($"{ManiaSkinDir}/judge_200.png");
        maniaDb.judge100 = ConfigureManiaSprite($"{ManiaSkinDir}/judge_100.png");
        maniaDb.judge50 = ConfigureManiaSprite($"{ManiaSkinDir}/judge_50.png");
        maniaDb.judgeMiss = ConfigureManiaSprite($"{ManiaSkinDir}/judge_miss.png");

        maniaDb.comboDigits = new Sprite[10];
        for (int d = 0; d < 10; d++)
            maniaDb.comboDigits[d] = ConfigureManiaSprite($"{ManiaSkinDir}/combo_{d}.png");

        // 2. Assign hitsound & miss SFX
        maniaDb.hitNormalClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ManiaHitSoundPath);
        maniaDb.missClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ManiaMissSoundPath);

        // 3. Parse all .osu files in Assets/OsuBeatmaps (Native 4K Mania + Auto-Converted Standard -> 4K)
        maniaDb.charts = new List<ManiaChartEntry>();
        string fullBeatmapRoot = Path.GetFullPath(OsuBeatmapsDir);
        if (Directory.Exists(fullBeatmapRoot))
        {
            var osuFiles = Directory.GetFiles(fullBeatmapRoot, "*.osu", SearchOption.AllDirectories)
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            int nativeCount = 0;
            int convertedCount = 0;

            for (int i = 0; i < osuFiles.Length; i++)
            {
                string osuFull = osuFiles[i];
                string text = File.ReadAllText(osuFull);
                string chartId = Path.GetFileNameWithoutExtension(osuFull);

                if (!OsuFileParser.TryParse(text, chartId, out var chart, out string audioFilename, out string reason))
                {
                    Debug.Log($"[FishingSystemBuilder] Skipped beatmap '{chartId}': {reason}");
                    continue;
                }

                string folderFull = Path.GetDirectoryName(osuFull);
                string audioAssetPath = ResolveAudioAssetPath(folderFull, audioFilename);
                if (string.IsNullOrEmpty(audioAssetPath))
                {
                    Debug.LogWarning($"[FishingSystemBuilder] Missing audio '{audioFilename}' for '{chartId}', skipping.");
                    continue;
                }

                ConfigureBeatmapAudioImporter(audioAssetPath);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(audioAssetPath);
                if (clip == null)
                {
                    Debug.LogWarning($"[FishingSystemBuilder] Could not load AudioClip at '{audioAssetPath}', skipping '{chartId}'.");
                    continue;
                }

                chart.audioClip = clip;
                maniaDb.charts.Add(chart);
                if (chart.isNativeMania4K) nativeCount++;
                else convertedCount++;
            }

            maniaDb.charts.Sort((a, b) => a.averageNps.CompareTo(b.averageNps));
            Debug.Log($"[FishingSystemBuilder] Parsed {maniaDb.charts.Count} 4K beatmaps ({nativeCount} native 4K Mania, {convertedCount} converted Standard->4K).");
        }
        else
        {
            Debug.LogWarning($"[FishingSystemBuilder] Beatmap folder not found: {OsuBeatmapsDir}");
        }

        EditorUtility.SetDirty(maniaDb);
        return maniaDb;
    }

    private static Sprite ConfigureManiaSprite(string assetPath, Vector4? sliceBorder = null)
    {
        if (!File.Exists(Path.GetFullPath(assetPath)))
        {
            Debug.LogWarning($"[FishingSystemBuilder] Missing Mania skin sprite: {assetPath}");
            return null;
        }

        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            if (sliceBorder.HasValue)
                importer.spriteBorder = sliceBorder.Value;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
    }

    private static string ResolveAudioAssetPath(string folderFull, string audioFilename)
    {
        if (string.IsNullOrEmpty(folderFull) || string.IsNullOrEmpty(audioFilename)) return null;
        string direct = Path.Combine(folderFull, audioFilename);
        if (!File.Exists(direct))
        {
            var match = Directory.GetFiles(folderFull)
                .FirstOrDefault(f => string.Equals(Path.GetFileName(f), audioFilename, StringComparison.OrdinalIgnoreCase));
            if (string.IsNullOrEmpty(match)) return null;
            direct = match;
        }

        string projectRoot = Path.GetFullPath("Assets");
        if (!direct.StartsWith(projectRoot, StringComparison.OrdinalIgnoreCase)) return null;
        string rel = "Assets" + direct.Substring(projectRoot.Length).Replace('\\', '/');
        return rel;
    }

    private static void ConfigureBeatmapAudioImporter(string assetPath)
    {
        var importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
        if (importer == null) return;
        var sampleSettings = importer.defaultSampleSettings;
        if (sampleSettings.loadType != AudioClipLoadType.CompressedInMemory)
        {
            sampleSettings.loadType = AudioClipLoadType.CompressedInMemory;
            sampleSettings.compressionFormat = AudioCompressionFormat.Vorbis;
            sampleSettings.quality = 0.7f;
            importer.defaultSampleSettings = sampleSettings;
            importer.SaveAndReimport();
        }
    }
}
