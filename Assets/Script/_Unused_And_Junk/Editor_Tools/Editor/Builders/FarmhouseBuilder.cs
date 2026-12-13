using System.Collections.Generic;
using System.IO;
using FarmGame.Farmhouse;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FarmGame.EditorTools
{
    /// <summary>
    /// Extracts pixel-perfect Stardew Valley sprites for the Player Farmhouse and builds/updates
    /// the complete Farmhouse Exterior + 4-Room Cozy Interior idempotently inside Assets/Vung1.unity.
    /// </summary>
    public static class FarmhouseBuilder
    {
        private const string ScenePath = "Assets/Vung1.unity";
        private const string OutputArtDir = "Assets/Art/Farmhouse";

        private const string HousesPath = "Assets/Titemap/Stardew valley/Buildings/houses..png";
        private const string FarmhouseTilesPath = "Assets/Titemap/Stardew valley/Maps/farmhouse_tiles..png";
        private const string WallsFloorsPath = "Assets/Titemap/Stardew valley/Maps/walls_and_floors..png";
        private const string FurniturePath = "Assets/Titemap/Stardew valley/TileSheets/furniture..png";
        private const string CraftablesPath = "Assets/Titemap/Stardew valley/TileSheets/Craftables..png";

        public static readonly Vector3 ExteriorPosition = new Vector3(11.5f, -6.5f, 0f);
        public static readonly Vector3 InteriorOrigin = new Vector3(200f, 0f, 0f);

        private readonly struct SpriteSpec
        {
            public readonly string Name;
            public readonly string SourcePath;
            public readonly int X;
            public readonly int TopY;
            public readonly int W;
            public readonly int H;
            public readonly float Ppu;
            public readonly Vector2 Pivot;

            public SpriteSpec(string name, string sourcePath, int x, int topY, int w, int h, float ppu = 16f, float pivotY = 0.15f)
            {
                Name = name;
                SourcePath = sourcePath;
                X = x;
                TopY = topY;
                W = w;
                H = h;
                Ppu = ppu;
                Pivot = new Vector2(0.5f, pivotY);
            }
        }

        [MenuItem("Tools/Farm Game/Build Player Farmhouse")]
        public static void BuildPlayerFarmhouse()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[FarmhouseBuilder] Stop Play Mode before running Build Player Farmhouse.");
                return;
            }

            Directory.CreateDirectory(OutputArtDir);
            var sprites = ExtractAllSprites();

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                Debug.LogError($"[FarmhouseBuilder] Failed to open {ScenePath}");
                return;
            }

            // Idempotent rebuild: remove previous PlayerFarmhouse root if present
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "PlayerFarmhouse")
                    Object.DestroyImmediate(root);
            }

            var houseRoot = new GameObject("PlayerFarmhouse");
            var controller = houseRoot.AddComponent<FarmhouseController>();
            controller.interiorCameraZoom = 6.3f;

            BuildExterior(houseRoot.transform, controller, sprites);
            BuildInterior(houseRoot.transform, controller, sprites);

            controller.CacheChildren();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log("[FarmhouseBuilder] PlayerFarmhouse (Exterior + 4-Room Interior) built and saved in Assets/Vung1.unity.");
        }

        // =========================================================================
        // 1. SPRITE EXTRACTION (PIXEL-PERFECT, POINT FILTER, UNCOMPRESSED)
        // =========================================================================

        private static Dictionary<string, Sprite> ExtractAllSprites()
        {
            var specs = new List<SpriteSpec>
            {
                // Exterior Farmhouse (Stage 3: red roof, chimney, 4 windows, porch, stairs, wooden door)
                new("farmhouse_ext", HousesPath, 0, 288, 160, 144, ppu: 22f, pivotY: 0.16f),

                // Floors (32x32 seamless patterns)
                new("floor_living", WallsFloorsPath, 160, 336, 32, 32, 16f, 0.5f),
                new("floor_bedroom", WallsFloorsPath, 32, 336, 32, 32, 16f, 0.5f),
                new("floor_kitchen", WallsFloorsPath, 32, 368, 32, 32, 16f, 0.5f),
                new("floor_storage", WallsFloorsPath, 64, 400, 32, 32, 16f, 0.5f),

                // Wallpapers (16x48 tall)
                new("wall_living", WallsFloorsPath, 176, 0, 16, 48, 16f, 0.5f),
                new("wall_bedroom", WallsFloorsPath, 224, 144, 16, 48, 16f, 0.5f),
                new("wall_kitchen", WallsFloorsPath, 128, 288, 16, 48, 16f, 0.5f),
                new("wall_storage", WallsFloorsPath, 240, 144, 16, 48, 16f, 0.5f),

                // Farmhouse Tiles (Kitchen Counter/Stove/Sink/Fridge, CRT TV — Fireplace & Double Bed built cleanly below)
                new("kitchen_unit", FarmhouseTilesPath, 16, 192, 80, 48, 16f, 0.16f),
                new("crt_tv", FarmhouseTilesPath, 96, 192, 32, 48, 16f, 0.18f),

                // Furniture (Living Room, Bedroom, Kitchen, Storage)
                new("sofa_brown_up", FurniturePath, 80, 256, 48, 32, 16f, 0.22f),
                new("sofa_brown_down", FurniturePath, 0, 256, 48, 32, 16f, 0.22f),
                new("armchair_red", FurniturePath, 96, 144, 32, 32, 16f, 0.22f),
                new("chair_wood_down", FurniturePath, 0, 0, 16, 32, 16f, 0.20f),
                new("chair_wood_right", FurniturePath, 16, 0, 16, 32, 16f, 0.20f),
                new("chair_wood_up", FurniturePath, 32, 0, 16, 32, 16f, 0.20f),
                new("table_round_coffee", FurniturePath, 224, 576, 32, 32, 16f, 0.24f),
                new("table_red_dining", FurniturePath, 288, 576, 32, 32, 16f, 0.24f),
                new("desk_books", FurniturePath, 160, 608, 32, 32, 16f, 0.22f),
                new("china_cabinet", FurniturePath, 0, 640, 48, 48, 16f, 0.16f),
                new("bookcase_light", FurniturePath, 48, 640, 32, 48, 16f, 0.16f),
                new("bookcase_dark", FurniturePath, 80, 640, 32, 48, 16f, 0.16f),
                new("dresser_dark", FurniturePath, 0, 352, 32, 32, 16f, 0.22f),
                new("nightstand_wood", FurniturePath, 240, 688, 16, 32, 16f, 0.22f),
                new("lamp_standing", FurniturePath, 48, 736, 16, 32, 16f, 0.16f),
                new("lamp_green", FurniturePath, 144, 736, 16, 32, 16f, 0.16f),

                // Rugs & Floor Decals (pivot center 0.5)
                new("rug_green_h", FurniturePath, 368, 800, 48, 32, 16f, 0.5f),
                new("rug_green_v", FurniturePath, 416, 800, 32, 48, 16f, 0.5f),
                new("rug_brown_h", FurniturePath, 288, 800, 48, 32, 16f, 0.5f),
                new("rug_round", FurniturePath, 224, 864, 32, 32, 16f, 0.5f),
                new("rug_red_oval", FurniturePath, 176, 720, 48, 32, 16f, 0.5f),
                new("wood_doormat", FurniturePath, 480, 800, 16, 32, 16f, 0.5f),

                // Wall Decor (Windows & Paintings)
                new("window_glow", FurniturePath, 224, 800, 16, 32, 16f, 0.5f),
                new("painting_landscape", FurniturePath, 288, 768, 48, 32, 16f, 0.5f),
                new("painting_sunset", FurniturePath, 336, 768, 32, 32, 16f, 0.5f),
                new("painting_flower", FurniturePath, 496, 768, 16, 32, 16f, 0.5f),

                // Indoor Plants & Trees
                new("tree_pine", FurniturePath, 256, 640, 16, 48, 16f, 0.16f),
                new("tree_ficus", FurniturePath, 272, 640, 16, 48, 16f, 0.16f),
                new("plant_potted_1", FurniturePath, 0, 688, 16, 32, 16f, 0.20f),
                new("plant_potted_2", FurniturePath, 32, 688, 16, 32, 16f, 0.20f),
                new("plant_potted_3", FurniturePath, 48, 688, 16, 32, 16f, 0.20f),
                new("plant_potted_4", FurniturePath, 96, 688, 16, 32, 16f, 0.20f),
                new("plant_flowers_table", FurniturePath, 288, 672, 16, 16, 16f, 0.5f),

                // Craftables (Chest at 20 PPU -> waist-high 0.8x1.25 next to 16-PPU 1.69-tall Player)
                new("chest_wood", CraftablesPath, 32, 512, 16, 32, 20f, 0.22f),
                new("keg", CraftablesPath, 64, 32, 16, 32, 16f, 0.20f),
                new("furnace_lit", CraftablesPath, 96, 32, 16, 32, 16f, 0.20f),
                new("preserve_jar", CraftablesPath, 112, 32, 16, 32, 16f, 0.20f),
                new("clock_grandfather", CraftablesPath, 64, 256, 16, 32, 16f, 0.16f),
                new("flower_barrel", CraftablesPath, 64, 416, 16, 32, 16f, 0.22f),
                new("wood_barrel", CraftablesPath, 80, 416, 16, 32, 16f, 0.22f),
                new("storage_crate", CraftablesPath, 112, 448, 16, 32, 16f, 0.22f),
                new("lamp_post", CraftablesPath, 0, 608, 16, 32, 16f, 0.16f),
                new("sunflower_pot", CraftablesPath, 0, 448, 16, 32, 16f, 0.20f),
            };

            var loadedSources = new Dictionary<string, Texture2D>();
            var pendingImports = new List<(string path, float ppu, Vector2 pivot)>();

            try
            {
                foreach (var spec in specs)
                {
                    var srcTex = LoadRawTexture(spec.SourcePath, loadedSources);
                    if (srcTex == null) continue;

                    string outPath = $"{OutputArtDir}/{spec.Name}.png";
                    var cropped = CropTopLeft(srcTex, spec.X, spec.TopY, spec.W, spec.H);
                    File.WriteAllBytes(outPath, cropped.EncodeToPNG());
                    Object.DestroyImmediate(cropped);
                    pendingImports.Add((outPath, spec.Ppu, spec.Pivot));
                }

                // Composite seamless Stardew Double Bed & clean standalone Brick Fireplace
                var fhTex = LoadRawTexture(FarmhouseTilesPath, loadedSources);
                if (fhTex != null)
                {
                    var bedTex = BuildCompositeDoubleBed(fhTex);
                    string bedPath = $"{OutputArtDir}/double_bed.png";
                    File.WriteAllBytes(bedPath, bedTex.EncodeToPNG());
                    Object.DestroyImmediate(bedTex);
                    pendingImports.Add((bedPath, 16f, new Vector2(0.5f, 0.20f)));

                    var fpTex = BuildCleanFireplace(fhTex);
                    string fpPath = $"{OutputArtDir}/fireplace.png";
                    File.WriteAllBytes(fpPath, fpTex.EncodeToPNG());
                    Object.DestroyImmediate(fpTex);
                    pendingImports.Add((fpPath, 16f, new Vector2(0.5f, 0.14f)));
                }

                // Soft circular glow / shadow sprite (for warm lantern/fireplace ambiance & exterior house shadow)
                var glowTex = BuildSoftCircleTexture(64);
                string glowPath = $"{OutputArtDir}/soft_circle.png";
                File.WriteAllBytes(glowPath, glowTex.EncodeToPNG());
                Object.DestroyImmediate(glowTex);
                pendingImports.Add((glowPath, 32f, new Vector2(0.5f, 0.5f)));

                // Solid 16x16 white pixel sprite (for crisp dark interior void & wood frame trim)
                var solidTex = BuildSolidTexture(16, 16, Color.white);
                string solidPath = $"{OutputArtDir}/solid_pixel.png";
                File.WriteAllBytes(solidPath, solidTex.EncodeToPNG());
                Object.DestroyImmediate(solidTex);
                pendingImports.Add((solidPath, 16f, new Vector2(0.5f, 0.5f)));

                // Wooden porch stepping stone tile (cropped from wooden floor planks)
                var wfTex = LoadRawTexture(WallsFloorsPath, loadedSources);
                if (wfTex != null)
                {
                    var stepTex = BuildPorchSteppingPlank(wfTex);
                    string stepPath = $"{OutputArtDir}/porch_plank.png";
                    File.WriteAllBytes(stepPath, stepTex.EncodeToPNG());
                    Object.DestroyImmediate(stepTex);
                    pendingImports.Add((stepPath, 16f, new Vector2(0.5f, 0.5f)));
                }
            }
            finally
            {
                foreach (var tex in loadedSources.Values)
                    if (tex != null) Object.DestroyImmediate(tex);
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var result = new Dictionary<string, Sprite>();
            foreach (var (path, ppu, pivot) in pendingImports)
            {
                ConfigurePixelSpriteImporter(path, ppu, pivot);
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sp != null)
                    result[Path.GetFileNameWithoutExtension(path)] = sp;
            }

            return result;
        }

        private static Texture2D LoadRawTexture(string assetPath, Dictionary<string, Texture2D> cache)
        {
            if (cache.TryGetValue(assetPath, out var existing))
                return existing;

            if (!File.Exists(assetPath))
            {
                Debug.LogError($"[FarmhouseBuilder] Missing source texture: {assetPath}");
                return null;
            }

            byte[] bytes = File.ReadAllBytes(assetPath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(bytes);
            tex.filterMode = FilterMode.Point;
            cache[assetPath] = tex;
            return tex;
        }

        private static Texture2D CropTopLeft(Texture2D src, int x, int topY, int w, int h)
        {
            int blY = Mathf.Clamp(src.height - topY - h, 0, src.height - h);
            int blX = Mathf.Clamp(x, 0, src.width - w);
            var pixels = src.GetPixels(blX, blY, w, h);
            var dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
            dst.SetPixels(pixels);
            dst.Apply();
            return dst;
        }

        /// <summary>
        /// Composites the Stardew Valley Double Bed headboard (row 12..14) and blanket/footboard (row 14..17)
        /// into a single crisp 48x64 sprite with no seam or gap.
        /// </summary>
        private static Texture2D BuildCompositeDoubleBed(Texture2D fhTex)
        {
            const int w = 48;
            const int h = 64;
            var dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var clear = new Color[w * h];
            dst.SetPixels(clear);

            // Top half: headboard + pillows from topY=194, h=30 -> placed at top of dst (dstTopY=0..30)
            BlitAlpha(fhTex, 128, 194, 48, 30, dst, 0, 0);
            // Bottom half: blanket + footboard from topY=228, h=40 -> placed at dstTopY=24..64 (cleanly overlapping pillows)
            BlitAlpha(fhTex, 128, 228, 48, 40, dst, 0, 24);

            dst.Apply();
            return dst;
        }

        private static void BlitAlpha(Texture2D src, int sx, int sTopY, int w, int h, Texture2D dst, int dx, int dTopY)
        {
            for (int y = 0; y < h; y++)
            {
                int srcY = src.height - 1 - (sTopY + y);
                int dstY = dst.height - 1 - (dTopY + y);
                if (srcY < 0 || srcY >= src.height || dstY < 0 || dstY >= dst.height) continue;

                for (int x = 0; x < w; x++)
                {
                    if (sx + x < 0 || sx + x >= src.width || dx + x < 0 || dx + x >= dst.width) continue;
                    Color c = src.GetPixel(sx + x, srcY);
                    if (c.a > 0.05f)
                        dst.SetPixel(dx + x, dstY, c);
                }
            }
        }

        private static Texture2D BuildCleanFireplace(Texture2D fhTex)
        {
            // Brick fireplace spans x=128..164 (36px wide), topY=6..80 (74px tall) in farmhouse_tiles..png
            const int sx = 128;
            const int sTopY = 6;
            const int w = 36;
            const int h = 74;
            var dst = CropTopLeft(fhTex, sx, sTopY, w, h);

            // Strip the upper-left and upper-right yellow wall / black roof pixels beside the narrow chimney
            for (int topY = 0; topY < 20; topY++)
            {
                int blY = h - 1 - topY;
                for (int x = 0; x < w; x++)
                {
                    if (x < 4 || x >= 31)
                        dst.SetPixel(x, blY, Color.clear);
                }
            }
            // Strip any 2px yellow wall edge on the far right of the mantel
            for (int topY = 20; topY < h; topY++)
            {
                int blY = h - 1 - topY;
                for (int x = 33; x < w; x++)
                    dst.SetPixel(x, blY, Color.clear);
            }

            dst.Apply();
            return dst;
        }

        private static Texture2D BuildPorchSteppingPlank(Texture2D wfTex)
        {
            var raw = CropTopLeft(wfTex, 64, 400, 16, 16);
            // Darken 1px outer border and round corners so each stepping plank looks hand-laid on grass
            Color border = new Color(0.28f, 0.16f, 0.08f, 0.95f);
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    bool corner = (x == 0 || x == 15) && (y == 0 || y == 15);
                    bool edge = x == 0 || x == 15 || y == 0 || y == 15;
                    if (corner) raw.SetPixel(x, y, Color.clear);
                    else if (edge) raw.SetPixel(x, y, border);
                }
            }
            raw.Apply();
            return raw;
        }

        private static Texture2D BuildSoftCircleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - dist);
                    a = a * a;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildSolidTexture(int w, int h, Color color)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var cols = new Color[w * h];
            for (int i = 0; i < cols.Length; i++) cols[i] = color;
            tex.SetPixels(cols);
            tex.Apply();
            return tex;
        }

        private static void ConfigurePixelSpriteImporter(string assetPath, float ppu, Vector2 pivot)
        {
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp == null) return;

            bool isSoft = assetPath.EndsWith("soft_circle.png");
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = ppu;
            imp.filterMode = isSoft ? FilterMode.Bilinear : FilterMode.Point;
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

        // =========================================================================
        // 2. EXTERIOR FARMHOUSE (Vung1.unity scenic meadow at (11.5, -6.5))
        // =========================================================================

        private static void BuildExterior(Transform root, FarmhouseController controller, Dictionary<string, Sprite> sp)
        {
            var extRoot = new GameObject("Exterior").transform;
            extRoot.SetParent(root, false);
            extRoot.position = ExteriorPosition;

            // Ground shadow under house
            CreateFlatSprite("HouseShadow", extRoot, sp["soft_circle"],
                new Vector3(0.05f, -0.45f, 0f), new Vector3(4.3f, 1.55f, 1f),
                new Color(0.05f, 0.08f, 0.04f, 0.34f), "MatDat", 2);

            // Clean wooden porch landing stepping right onto the existing farm dirt road
            Vector3[] pathPositions =
            {
                new(-0.3f, -1.6f, 0f), new(0.6f, -1.6f, 0f),
                new(-0.3f, -2.55f, 0f), new(0.6f, -2.55f, 0f),
            };
            var pathGroup = new GameObject("PorchWalkway").transform;
            pathGroup.SetParent(extRoot, false);
            for (int i = 0; i < pathPositions.Length; i++)
            {
                CreateFlatSprite($"Plank_{i}", pathGroup, sp["porch_plank"],
                    pathPositions[i], Vector3.one, new Color(0.95f, 0.90f, 0.84f, 1f), "MatDat", 3);
            }

            // Main Stage-3 Stardew Farmhouse Building (7.27 x 6.55 units at 22 PPU, pivot at bottom porch y=0.16)
            var houseGo = new GameObject("FarmhouseBuilding");
            houseGo.transform.SetParent(extRoot, false);
            houseGo.transform.localPosition = Vector3.zero;
            var houseSr = houseGo.AddComponent<SpriteRenderer>();
            houseSr.sprite = sp["farmhouse_ext"];
            houseSr.sortingLayerName = "NguoiChoi";
            houseGo.AddComponent<SortingGroup>();
            houseGo.AddComponent<WorldDepthSorting>();

            // Solid footprint collider covering house body + porch walls (leaves front stairs walkable!)
            var bodyCol = houseGo.AddComponent<BoxCollider2D>();
            bodyCol.offset = new Vector2(0f, 1.55f);
            bodyCol.size = new Vector2(6.55f, 3.65f);

            // Porch left & right rail colliders (flanking the central stairs at local x in [-0.75..+0.95])
            var leftPorch = new GameObject("PorchLeftCollider");
            leftPorch.transform.SetParent(extRoot, false);
            leftPorch.transform.localPosition = new Vector3(-2.15f, -0.58f, 0f);
            var lpCol = leftPorch.AddComponent<BoxCollider2D>();
            lpCol.size = new Vector2(2.35f, 0.65f);

            var rightPorch = new GameObject("PorchRightCollider");
            rightPorch.transform.SetParent(extRoot, false);
            rightPorch.transform.localPosition = new Vector3(2.35f, -0.58f, 0f);
            var rpCol = rightPorch.AddComponent<BoxCollider2D>();
            rpCol.size = new Vector2(1.95f, 0.65f);

            // Warm exterior lamp posts with soft amber glow flanking the stairs
            PlaceExteriorProp("PorchLamp_Left", extRoot, sp["lamp_post"], new Vector3(-1.85f, -1.75f, 0f), new Vector2(0.45f, 0.35f));
            CreateFlatSprite("PorchLampGlow_Left", extRoot, sp["soft_circle"],
                new Vector3(-1.85f, -0.95f, 0f), new Vector3(1.5f, 1.5f, 1f),
                new Color(1f, 0.80f, 0.36f, 0.28f), "TrangTri", 5);

            PlaceExteriorProp("PorchLamp_Right", extRoot, sp["lamp_post"], new Vector3(2.15f, -1.75f, 0f), new Vector2(0.45f, 0.35f));
            CreateFlatSprite("PorchLampGlow_Right", extRoot, sp["soft_circle"],
                new Vector3(2.15f, -0.95f, 0f), new Vector3(1.5f, 1.5f, 1f),
                new Color(1f, 0.80f, 0.36f, 0.28f), "TrangTri", 5);

            // Cozy flower barrels & potted plants flanking the house
            PlaceExteriorProp("FlowerBarrel_Left", extRoot, sp["flower_barrel"], new Vector3(-3.35f, -1.25f, 0f), new Vector2(0.65f, 0.45f));
            PlaceExteriorProp("FlowerBarrel_Right", extRoot, sp["flower_barrel"], new Vector3(3.45f, -1.25f, 0f), new Vector2(0.65f, 0.45f));
            PlaceExteriorProp("PorchPlant_Left", extRoot, sp["plant_potted_1"], new Vector3(-2.75f, -1.55f, 0f), new Vector2(0.55f, 0.38f));
            PlaceExteriorProp("PorchPlant_Right", extRoot, sp["sunflower_pot"], new Vector3(2.85f, -1.55f, 0f), new Vector2(0.55f, 0.38f));

            // Exterior Front Door Interactable (right at porch stairs / door)
            var doorGo = new GameObject("FrontDoorInteractable");
            doorGo.transform.SetParent(extRoot, false);
            doorGo.transform.localPosition = new Vector3(0.15f, -0.85f, 0f);
            var frontDoor = doorGo.AddComponent<FarmhouseDoorInteractable>();
            frontDoor.isExitDoor = false;
            frontDoor.interactRadius = 2.0f;
            frontDoor.promptLocalizationKey = "house.enter_prompt";
            frontDoor.requiresInside = false;
            frontDoor.requiresOutside = true;

            // Exterior Porch Spawn (where player emerges after exiting house)
            var porchSpawn = new GameObject("ExteriorPorchSpawn").transform;
            porchSpawn.SetParent(extRoot, false);
            porchSpawn.localPosition = new Vector3(0.15f, -1.85f, 0f);
            controller.exteriorPorchSpawn = porchSpawn;
        }

        private static void PlaceExteriorProp(string name, Transform parent, Sprite sprite, Vector3 localPos, Vector2 colSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = "NguoiChoi";
            go.AddComponent<SortingGroup>();
            go.AddComponent<WorldDepthSorting>();

            var col = go.AddComponent<BoxCollider2D>();
            col.size = colSize;
            col.offset = new Vector2(0f, colSize.y * 0.35f);
        }

        // =========================================================================
        // 3. 4-ROOM COZY INTERIOR AT (200, 0, 0)
        //    Top-Left: Kitchen | Top-Right: Bedroom | Bottom-Left: Living Room | Bottom-Right: Storage
        // =========================================================================

        private static void BuildInterior(Transform root, FarmhouseController controller, Dictionary<string, Sprite> sp)
        {
            var intRoot = new GameObject("Interior").transform;
            intRoot.SetParent(root, false);
            intRoot.position = InteriorOrigin;

            // 1) Dark Void Backdrop (surrounds the interior cut-out, Stardew Valley signature look)
            CreateFlatSprite("VoidBackdrop", intRoot, sp["solid_pixel"],
                Vector3.zero, new Vector3(44f, 30f, 1f),
                new Color(0.08f, 0.06f, 0.08f, 1f), "MatDat", -50);

            // Outer warm wooden frame behind the 22x16 house
            CreateFlatSprite("OuterHouseBorderDark", intRoot, sp["solid_pixel"],
                Vector3.zero, new Vector3(22.9f, 16.9f, 1f),
                new Color(0.22f, 0.12f, 0.06f, 1f), "MatDat", -20);
            CreateFlatSprite("OuterHouseBorderTrim", intRoot, sp["solid_pixel"],
                Vector3.zero, new Vector3(22.45f, 16.45f, 1f),
                new Color(0.49f, 0.28f, 0.14f, 1f), "MatDat", -15);

            // 2) Tiled Floors for all 4 rooms + center hallway
            var floorsParent = new GameObject("Floors").transform;
            floorsParent.SetParent(intRoot, false);

            // Top-Left Kitchen floor (x: -11..-1, y: +1..+5)
            TileRegion(floorsParent, "KitchenFloor", sp["floor_kitchen"], -11, -1, 1, 5, 2, 2, "MatDat", 0);
            // Top-Right Bedroom floor (x: +1..+11, y: +1..+5)
            TileRegion(floorsParent, "BedroomFloor", sp["floor_bedroom"], 1, 11, 1, 5, 2, 2, "MatDat", 0);
            // Bottom-Left Living Room floor (x: -11..-1, y: -8..-1)
            TileRegion(floorsParent, "LivingFloor", sp["floor_living"], -11, -1, -8, -1, 2, 2, "MatDat", 0);
            // Bottom-Right Storage floor (x: +1..+11, y: -8..-1)
            TileRegion(floorsParent, "StorageFloor", sp["floor_storage"], 1, 11, -8, -1, 2, 2, "MatDat", 0);
            // Central Hallway + Doorways (x: -1..+1, y: -8..+5, plus doorway thresholds at y=-1..+1)
            TileRegion(floorsParent, "HallwayFloor", sp["floor_living"], -1, 1, -8, 5, 2, 2, "MatDat", 0);
            TileRegion(floorsParent, "KitchenDoorFloor", sp["floor_living"], -7, -4, -1, 1, 2, 2, "MatDat", 0);
            TileRegion(floorsParent, "BedroomDoorFloor", sp["floor_bedroom"], 4, 7, -1, 1, 2, 2, "MatDat", 0);

            // 3) Back Walls & Room Partition Wallpapers
            var wallsParent = new GameObject("Walls").transform;
            wallsParent.SetParent(intRoot, false);

            // North Back Walls (y: +5..+8, 3 units tall)
            TileWallStrip(wallsParent, "KitchenWall", sp["wall_kitchen"], -11, 0, 6.5f, "MatDat", 5);
            TileWallStrip(wallsParent, "BedroomWall", sp["wall_bedroom"], 0, 11, 6.5f, "MatDat", 5);

            // Horizontal Mid-Partition Walls (y: -0.5..+1.0, trimmed wood beam separating upper & lower rooms)
            BuildPartitionWallSegment(wallsParent, "MidWall_West", sp["wall_living"], sp["solid_pixel"], -11f, -7f, 0f);
            BuildPartitionWallSegment(wallsParent, "MidWall_Center", sp["wall_living"], sp["solid_pixel"], -4f, 4f, 0f);
            BuildPartitionWallSegment(wallsParent, "MidWall_East", sp["wall_storage"], sp["solid_pixel"], 7f, 11f, 0f);

            // Vertical Center Pillar Accents (between Kitchen/Bedroom & Living/Storage, leaving wide 3-unit passages!)
            CreateFlatSprite("Pillar_North", wallsParent, sp["solid_pixel"],
                new Vector3(0f, 6.5f, 0f), new Vector3(0.45f, 3.1f, 1f),
                new Color(0.36f, 0.20f, 0.10f, 1f), "MatDat", 8);
            CreateFlatSprite("Pillar_MidTop", wallsParent, sp["solid_pixel"],
                new Vector3(0f, 4.75f, 0f), new Vector3(0.45f, 0.8f, 1f),
                new Color(0.36f, 0.20f, 0.10f, 1f), "MatDat", 8);
            CreateFlatSprite("Pillar_South", wallsParent, sp["solid_pixel"],
                new Vector3(0f, -6.75f, 0f), new Vector3(0.45f, 2.5f, 1f),
                new Color(0.36f, 0.20f, 0.10f, 1f), "MatDat", 8);

            // 4) Perimeter & Partition Solid Wall Colliders
            var colParent = new GameObject("WallColliders").transform;
            colParent.SetParent(intRoot, false);
            AddBoxWall(colParent, "Wall_North", new Vector2(0f, 5.75f), new Vector2(23f, 1.6f));
            AddBoxWall(colParent, "Wall_South_Left", new Vector2(-8.6f, -8.35f), new Vector2(5.4f, 0.8f));
            AddBoxWall(colParent, "Wall_South_Right", new Vector2(3.6f, -8.35f), new Vector2(15.6f, 0.8f));
            AddBoxWall(colParent, "Wall_South_DoorStop", new Vector2(-5.1f, -8.55f), new Vector2(2.0f, 0.4f));
            AddBoxWall(colParent, "Wall_West", new Vector2(-11.45f, 0f), new Vector2(0.9f, 17f));
            AddBoxWall(colParent, "Wall_East", new Vector2(11.45f, 0f), new Vector2(0.9f, 17f));

            // Horizontal Mid-Partition Colliders (leave open walkways at x in [-7..-4] and x in [+4..+7])
            AddBoxWall(colParent, "Partition_MidWest", new Vector2(-9f, 0.35f), new Vector2(4.0f, 0.85f));
            AddBoxWall(colParent, "Partition_MidCenter", new Vector2(0f, 0.35f), new Vector2(8.0f, 0.85f));
            AddBoxWall(colParent, "Partition_MidEast", new Vector2(9f, 0.35f), new Vector2(4.0f, 0.85f));

            // Small vertical post colliders (leaving wide 3-unit horizontal hallways between left & right rooms!)
            AddBoxWall(colParent, "PillarCol_South", new Vector2(0f, -6.8f), new Vector2(0.45f, 2.3f));

            // 5) Camera Confiner Bounds PolygonCollider2D
            var boundsGo = new GameObject("FarmhouseInteriorBounds");
            boundsGo.transform.SetParent(intRoot, false);
            boundsGo.layer = LayerMask.NameToLayer("Ignore Raycast");
            var poly = boundsGo.AddComponent<PolygonCollider2D>();
            poly.isTrigger = true;
            poly.points = new[]
            {
                new Vector2(-13.5f, -10.5f),
                new Vector2(13.5f, -10.5f),
                new Vector2(13.5f, 10.5f),
                new Vector2(-13.5f, 10.5f),
            };
            controller.interiorCameraBounds = poly;

            // 6) ROOM FURNITURE & INTERACTABLES
            BuildKitchenRoom(intRoot, sp);
            BuildBedroomRoom(intRoot, controller, sp);
            BuildLivingRoom(intRoot, controller, sp);
            BuildStorageRoom(intRoot, sp);
        }

        private static void BuildKitchenRoom(Transform intRoot, Dictionary<string, Sprite> sp)
        {
            var room = new GameObject("Room_Kitchen").transform;
            room.SetParent(intRoot, false);

            // Sunlit Kitchen Windows on Back Wall (unobstructed over left corner & stove/sink counter)
            CreateWallDecor("KitchenWindow_L", room, sp["window_glow"], new Vector3(-9.75f, 6.75f, 0f));
            CreateWallDecor("KitchenWindow_R", room, sp["window_glow"], new Vector3(-6.35f, 6.85f, 0f));
            CreateFlatSprite("KitchenSunbeam_L", room, sp["soft_circle"],
                new Vector3(-9.75f, 4.4f, 0f), new Vector3(2.2f, 1.4f, 1f),
                new Color(1f, 0.96f, 0.72f, 0.14f), "MatDat", 12);

            // Complete Stardew Kitchen Unit (Cupboards + Counter + Stove + Sink + Fridge) + KitchenInteractable
            var kitchenGo = PlaceFurniture("KitchenCounterUnit", room, sp["kitchen_unit"],
                new Vector3(-6.2f, 4.45f, 0f), new Vector2(4.7f, 1.15f), new Vector2(0f, 0.55f));
            var kitchenInteract = kitchenGo.AddComponent<KitchenInteractable>();
            kitchenInteract.interactRadius = 2.6f;
            kitchenInteract.promptLocalizationKey = "house.kitchen_prompt";
            kitchenInteract.requiresInside = true;
            kitchenInteract.requiresOutside = false;

            // China Cabinet & Barrel flanking kitchen counter
            PlaceFurniture("KitchenChinaCabinet", room, sp["china_cabinet"],
                new Vector3(-2.1f, 4.45f, 0f), new Vector2(2.6f, 1.15f), new Vector2(0f, 0.55f));
            PlaceFurniture("KitchenBarrel", room, sp["wood_barrel"],
                new Vector3(-9.9f, 4.35f, 0f), new Vector2(0.8f, 0.65f), new Vector2(0f, 0.25f));

            // Round Red Dining Table & Chairs (spacious walkways around it!)
            CreateFlatSprite("KitchenCenterRug", room, sp["rug_round"],
                new Vector3(-6.0f, 2.35f, 0f), new Vector3(1.35f, 1.35f, 1f), Color.white, "MatDat", 10);
            PlaceFurniture("DiningTable", room, sp["table_red_dining"],
                new Vector3(-6.0f, 2.15f, 0f), new Vector2(1.65f, 0.95f), new Vector2(0f, 0.45f));
            PlaceFurniture("DiningChair_Left", room, sp["chair_wood_right"],
                new Vector3(-7.4f, 2.15f, 0f), new Vector2(0.65f, 0.55f), new Vector2(0f, 0.25f));
            var rightChair = PlaceFurniture("DiningChair_Right", room, sp["chair_wood_right"],
                new Vector3(-4.6f, 2.15f, 0f), new Vector2(0.65f, 0.55f), new Vector2(0f, 0.25f));
            rightChair.GetComponent<SpriteRenderer>().flipX = true;

            // Warm Standing Lamp & Herb Plants
            PlaceFurniture("KitchenLamp", room, sp["lamp_standing"],
                new Vector3(-9.9f, 2.55f, 0f), new Vector2(0.55f, 0.45f), new Vector2(0f, 0.22f));
            CreateFlatSprite("KitchenLampGlow", room, sp["soft_circle"],
                new Vector3(-9.9f, 3.35f, 0f), new Vector3(2.2f, 2.2f, 1f),
                new Color(1f, 0.84f, 0.46f, 0.22f), "TrangTri", 4);
            PlaceFurniture("KitchenPlant", room, sp["plant_potted_1"],
                new Vector3(-9.9f, 1.35f, 0f), new Vector2(0.55f, 0.45f), new Vector2(0f, 0.20f));
        }

        private static void BuildBedroomRoom(Transform intRoot, FarmhouseController controller, Dictionary<string, Sprite> sp)
        {
            var room = new GameObject("Room_Bedroom").transform;
            room.SetParent(intRoot, false);

            // Sunlit Bedroom Windows & Sunset Painting on Sage Wainscoting Wall
            CreateWallDecor("BedroomWindow_L", room, sp["window_glow"], new Vector3(4.8f, 6.65f, 0f));
            CreateWallDecor("BedroomWindow_R", room, sp["window_glow"], new Vector3(7.2f, 6.65f, 0f));
            CreateWallDecor("BedroomPainting", room, sp["painting_sunset"], new Vector3(2.0f, 6.65f, 0f));

            // Cozy Green Ornate Rugs flanking the Bed
            CreateFlatSprite("BedroomRug_Left", room, sp["rug_green_v"],
                new Vector3(4.0f, 2.85f, 0f), Vector3.one, Color.white, "MatDat", 10);
            CreateFlatSprite("BedroomRug_Right", room, sp["rug_green_v"],
                new Vector3(8.0f, 2.85f, 0f), Vector3.one, Color.white, "MatDat", 10);

            // Interactive Stardew Double Bed (Centerpiece)
            var bedGo = PlaceFurniture("PlayerBed", room, sp["double_bed"],
                new Vector3(6.0f, 3.05f, 0f), new Vector2(2.65f, 2.1f), new Vector2(0f, 1.05f));
            var bedInteract = bedGo.AddComponent<BedInteractable>();
            bedInteract.interactRadius = 2.65f;
            bedInteract.promptLocalizationKey = "house.bed_prompt";
            bedInteract.requiresInside = true;
            bedInteract.requiresOutside = false;

            // Twin Nightstands beside Bed
            PlaceFurniture("Nightstand_Left", room, sp["nightstand_wood"],
                new Vector3(4.0f, 4.35f, 0f), new Vector2(0.8f, 0.65f), new Vector2(0f, 0.30f));
            PlaceFurniture("Nightstand_Right", room, sp["nightstand_wood"],
                new Vector3(8.0f, 4.35f, 0f), new Vector2(0.8f, 0.65f), new Vector2(0f, 0.30f));

            // Cozy Brick Fireplace with Warm Glow on East Wall
            PlaceFurniture("BedroomFireplace", room, sp["fireplace"],
                new Vector3(9.5f, 4.65f, 0f), new Vector2(2.4f, 1.2f), new Vector2(0f, 0.55f));
            CreateFlatSprite("FireplaceWarmGlow", room, sp["soft_circle"],
                new Vector3(9.5f, 4.45f, 0f), new Vector3(3.4f, 2.6f, 1f),
                new Color(1f, 0.54f, 0.16f, 0.26f), "TrangTri", 4);

            // Red Reading Armchair, Bedside Lamp, Dresser & Plants
            PlaceFurniture("BedroomArmchair", room, sp["armchair_red"],
                new Vector3(2.2f, 3.95f, 0f), new Vector2(1.4f, 0.95f), new Vector2(0f, 0.45f));
            PlaceFurniture("BedroomLamp", room, sp["lamp_standing"],
                new Vector3(1.1f, 4.35f, 0f), new Vector2(0.55f, 0.45f), new Vector2(0f, 0.22f));
            CreateFlatSprite("BedroomLampGlow", room, sp["soft_circle"],
                new Vector3(1.1f, 5.15f, 0f), new Vector3(2.2f, 2.2f, 1f),
                new Color(1f, 0.85f, 0.48f, 0.24f), "TrangTri", 4);

            PlaceFurniture("BedroomDresser", room, sp["dresser_dark"],
                new Vector3(9.6f, 1.75f, 0f), new Vector2(1.75f, 0.90f), new Vector2(0f, 0.42f));
            PlaceFurniture("BedroomPlant", room, sp["plant_potted_3"],
                new Vector3(1.2f, 1.45f, 0f), new Vector2(0.55f, 0.45f), new Vector2(0f, 0.20f));

            // Bedroom Wake Spawn Point (clear open rug directly beside the bed, never colliding with bed or nightstand!)
            var wakeSpawn = new GameObject("BedroomWakeSpawn").transform;
            wakeSpawn.SetParent(room, false);
            wakeSpawn.localPosition = new Vector3(3.9f, 2.15f, 0f);
            controller.bedroomWakeSpawn = wakeSpawn;
        }

        private static void BuildLivingRoom(Transform intRoot, FarmhouseController controller, Dictionary<string, Sprite> sp)
        {
            var room = new GameObject("Room_LivingRoom").transform;
            room.SetParent(intRoot, false);

            // Living Room Rugs & Entry Doormat
            CreateFlatSprite("LivingMainRug", room, sp["rug_green_h"],
                new Vector3(-8.2f, -4.55f, 0f), new Vector3(1.15f, 1.15f, 1f), Color.white, "MatDat", 10);
            CreateFlatSprite("LivingRoundRug", room, sp["rug_round"],
                new Vector3(-3.3f, -3.75f, 0f), Vector3.one, Color.white, "MatDat", 10);
            CreateFlatSprite("HallwayRug_South", room, sp["rug_round"],
                new Vector3(0.0f, -3.4f, 0f), Vector3.one, Color.white, "MatDat", 10);
            CreateFlatSprite("HallwayRug_North", room, sp["rug_round"],
                new Vector3(0.0f, 2.75f, 0f), Vector3.one, Color.white, "MatDat", 10);
            CreateFlatSprite("EntryDoormat", room, sp["rug_brown_h"],
                new Vector3(-5.1f, -7.25f, 0f), new Vector3(0.75f, 0.70f, 1f), Color.white, "MatDat", 11);

            // Entertainment Wall (Upper-Left of Living Room: Bookcase + TV)
            PlaceFurniture("LivingBookcase_L", room, sp["bookcase_light"],
                new Vector3(-9.7f, -1.25f, 0f), new Vector2(1.75f, 0.90f), new Vector2(0f, 0.42f));
            PlaceFurniture("LivingTV", room, sp["crt_tv"],
                new Vector3(-7.9f, -1.25f, 0f), new Vector2(1.70f, 0.90f), new Vector2(0f, 0.42f));

            // Upper-Right of Living Room: Second Bookcase + Tall Indoor Pine
            PlaceFurniture("LivingBookcase_R", room, sp["bookcase_dark"],
                new Vector3(-2.6f, -1.25f, 0f), new Vector2(1.75f, 0.90f), new Vector2(0f, 0.42f));
            PlaceFurniture("LivingPineTree", room, sp["tree_pine"],
                new Vector3(-1.2f, -1.35f, 0f), new Vector2(0.75f, 0.65f), new Vector2(0f, 0.25f));

            // Cozy Seating Group (Coffee Table + Floral Centerpiece + Brown Sofa facing TV)
            var coffeeGo = PlaceFurniture("CoffeeTable", room, sp["table_round_coffee"],
                new Vector3(-8.2f, -4.45f, 0f), new Vector2(1.55f, 0.85f), new Vector2(0f, 0.42f));
            // Floral centerpiece child inside CoffeeTable SortingGroup
            var flowerGo = new GameObject("CoffeeTableFlowers");
            flowerGo.transform.SetParent(coffeeGo.transform, false);
            flowerGo.transform.localPosition = new Vector3(0f, 0.62f, 0f);
            var flowerSr = flowerGo.AddComponent<SpriteRenderer>();
            flowerSr.sprite = sp["plant_flowers_table"];
            flowerSr.sortingLayerName = "NguoiChoi";
            flowerSr.sortingOrder = 5;

            PlaceFurniture("LivingSofa", room, sp["sofa_brown_up"],
                new Vector3(-8.2f, -6.45f, 0f), new Vector2(2.65f, 0.95f), new Vector2(0f, 0.45f));

            // Grandfather Clock, Standing Lamp & Plants
            PlaceFurniture("GrandfatherClock", room, sp["clock_grandfather"],
                new Vector3(-10.2f, -3.55f, 0f), new Vector2(0.75f, 0.65f), new Vector2(0f, 0.25f));
            PlaceFurniture("LivingPlant_SW", room, sp["plant_potted_2"],
                new Vector3(-10.2f, -6.95f, 0f), new Vector2(0.60f, 0.45f), new Vector2(0f, 0.20f));
            PlaceFurniture("LivingPlant_Mid", room, sp["plant_potted_4"],
                new Vector3(-6.3f, -6.95f, 0f), new Vector2(0.60f, 0.45f), new Vector2(0f, 0.20f));

            // Study Desk Corner (Lower-Right of Living Room)
            PlaceFurniture("StudyDesk", room, sp["desk_books"],
                new Vector3(-1.9f, -6.75f, 0f), new Vector2(1.75f, 0.95f), new Vector2(0f, 0.45f));
            PlaceFurniture("StudyChair", room, sp["chair_wood_down"],
                new Vector3(-1.9f, -5.45f, 0f), new Vector2(0.65f, 0.50f), new Vector2(0f, 0.22f));
            PlaceFurniture("LivingLamp", room, sp["lamp_green"],
                new Vector3(-3.3f, -6.85f, 0f), new Vector2(0.55f, 0.45f), new Vector2(0f, 0.22f));
            CreateFlatSprite("LivingLampGlow", room, sp["soft_circle"],
                new Vector3(-3.3f, -6.05f, 0f), new Vector3(2.2f, 2.2f, 1f),
                new Color(0.82f, 1f, 0.66f, 0.18f), "TrangTri", 4);

            // Exit Door Interactable & Interior Entry Spawn (Bottom center of Living Room)
            var exitDoorGo = new GameObject("ExitDoorInteractable");
            exitDoorGo.transform.SetParent(room, false);
            exitDoorGo.transform.localPosition = new Vector3(-5.1f, -7.75f, 0f);
            var exitDoor = exitDoorGo.AddComponent<FarmhouseDoorInteractable>();
            exitDoor.isExitDoor = true;
            exitDoor.interactRadius = 1.9f;
            exitDoor.promptLocalizationKey = "house.exit_prompt";
            exitDoor.requiresInside = true;
            exitDoor.requiresOutside = false;

            var entrySpawn = new GameObject("InteriorEntrySpawn").transform;
            entrySpawn.SetParent(room, false);
            entrySpawn.localPosition = new Vector3(-5.1f, -6.55f, 0f);
            controller.interiorEntrySpawn = entrySpawn;
        }

        private static void BuildStorageRoom(Transform intRoot, Dictionary<string, Sprite> sp)
        {
            var room = new GameObject("Room_Storage").transform;
            room.SetParent(intRoot, false);

            // Center Warm Red Oval Rug
            CreateFlatSprite("StorageCenterRug", room, sp["rug_red_oval"],
                new Vector3(5.6f, -4.45f, 0f), new Vector3(1.15f, 1.15f, 1f), Color.white, "MatDat", 10);

            // 2 Persistent Interactive Wooden Storage Chests (connected to DungeonSaveData!)
            var chest1Go = PlaceFurniture("StorageChest_1", room, sp["chest_wood"],
                new Vector3(2.2f, -1.65f, 0f), new Vector2(0.85f, 0.65f), new Vector2(0f, 0.30f));
            var chest1 = chest1Go.AddComponent<ChestInteractable>();
            chest1.chestId = "farmhouse_chest_1";
            chest1.interactRadius = 1.95f;
            chest1.promptLocalizationKey = "house.chest_prompt";
            chest1.requiresInside = true;
            chest1.requiresOutside = false;

            var chest2Go = PlaceFurniture("StorageChest_2", room, sp["chest_wood"],
                new Vector3(3.4f, -1.65f, 0f), new Vector2(0.85f, 0.65f), new Vector2(0f, 0.30f));
            var chest2 = chest2Go.AddComponent<ChestInteractable>();
            chest2.chestId = "farmhouse_chest_2";
            chest2.interactRadius = 1.95f;
            chest2.promptLocalizationKey = "house.chest_prompt";
            chest2.requiresInside = true;
            chest2.requiresOutside = false;

            // Bookcase & Tall Ficus along Upper-Right Storage Wall
            PlaceFurniture("StorageBookcase", room, sp["bookcase_dark"],
                new Vector3(8.2f, -1.25f, 0f), new Vector2(1.75f, 0.90f), new Vector2(0f, 0.42f));
            PlaceFurniture("StorageFicus", room, sp["tree_ficus"],
                new Vector3(9.9f, -1.35f, 0f), new Vector2(0.75f, 0.65f), new Vector2(0f, 0.25f));

            // Crafting / Processing Props along East Wall (Keg, Preserve Jar, Lit Furnace, Storage Crates)
            PlaceFurniture("StorageKeg", room, sp["keg"],
                new Vector3(9.8f, -2.75f, 0f), new Vector2(0.85f, 0.65f), new Vector2(0f, 0.30f));
            PlaceFurniture("StoragePreserveJar", room, sp["preserve_jar"],
                new Vector3(9.8f, -4.05f, 0f), new Vector2(0.85f, 0.65f), new Vector2(0f, 0.30f));
            PlaceFurniture("StorageFurnace", room, sp["furnace_lit"],
                new Vector3(9.8f, -5.35f, 0f), new Vector2(0.85f, 0.65f), new Vector2(0f, 0.30f));
            CreateFlatSprite("FurnaceGlow", room, sp["soft_circle"],
                new Vector3(9.8f, -5.15f, 0f), new Vector3(2.2f, 1.9f, 1f),
                new Color(1f, 0.42f, 0.14f, 0.25f), "TrangTri", 4);

            PlaceFurniture("StorageCrate_1", room, sp["storage_crate"],
                new Vector3(9.8f, -6.85f, 0f), new Vector2(0.85f, 0.65f), new Vector2(0f, 0.30f));
            PlaceFurniture("StorageCrate_2", room, sp["storage_crate"],
                new Vector3(8.5f, -6.85f, 0f), new Vector2(0.85f, 0.65f), new Vector2(0f, 0.30f));

            // Decorative Lanterns & Sunflowers along South Storage Wall
            PlaceFurniture("StorageSunflower_L", room, sp["sunflower_pot"],
                new Vector3(1.8f, -6.85f, 0f), new Vector2(0.60f, 0.45f), new Vector2(0f, 0.20f));
            PlaceFurniture("StorageLamp", room, sp["lamp_standing"],
                new Vector3(4.5f, -6.85f, 0f), new Vector2(0.55f, 0.45f), new Vector2(0f, 0.22f));
            CreateFlatSprite("StorageLampGlow", room, sp["soft_circle"],
                new Vector3(4.5f, -6.05f, 0f), new Vector3(2.2f, 2.2f, 1f),
                new Color(1f, 0.85f, 0.48f, 0.22f), "TrangTri", 4);
            PlaceFurniture("StorageSunflower_R", room, sp["sunflower_pot"],
                new Vector3(6.8f, -6.85f, 0f), new Vector2(0.60f, 0.45f), new Vector2(0f, 0.20f));
        }

        // =========================================================================
        // HELPERS
        // =========================================================================

        private static void TileRegion(
            Transform parent, string name, Sprite tileSprite,
            int xMin, int xMax, int yMin, int yMax,
            int stepX, int stepY, string sortingLayer, int sortingOrder)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            for (int y = yMin; y < yMax; y += stepY)
            {
                for (int x = xMin; x < xMax; x += stepX)
                {
                    float w = Mathf.Min(stepX, xMax - x);
                    float h = Mathf.Min(stepY, yMax - y);
                    float cx = x + w * 0.5f;
                    float cy = y + h * 0.5f;
                    var go = new GameObject($"T_{x}_{y}");
                    go.transform.SetParent(group, false);
                    go.transform.localPosition = new Vector3(cx, cy, 0f);
                    go.transform.localScale = new Vector3(w / stepX, h / stepY, 1f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = tileSprite;
                    sr.sortingLayerName = sortingLayer;
                    sr.sortingOrder = sortingOrder;
                }
            }
        }

        private static void TileWallStrip(
            Transform parent, string name, Sprite wallSprite,
            int xMin, int xMax, float centerY, string sortingLayer, int sortingOrder)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            for (int x = xMin; x < xMax; x++)
            {
                var go = new GameObject($"W_{x}");
                go.transform.SetParent(group, false);
                go.transform.localPosition = new Vector3(x + 0.5f, centerY, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = wallSprite;
                sr.sortingLayerName = sortingLayer;
                sr.sortingOrder = sortingOrder;
            }
        }

        private static void BuildPartitionWallSegment(
            Transform parent, string name, Sprite wallSprite, Sprite solidSprite,
            float xMin, float xMax, float baseY)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);

            float width = xMax - xMin;
            float cx = (xMin + xMax) * 0.5f;

            // Wallpaper face along the south side of the partition (trimmed cleanly to 1.35 units tall)
            for (int x = Mathf.FloorToInt(xMin); x < Mathf.CeilToInt(xMax); x++)
            {
                var go = new GameObject($"PW_{x}");
                go.transform.SetParent(group, false);
                go.transform.localPosition = new Vector3(x + 0.5f, baseY + 0.25f, 0f);
                go.transform.localScale = new Vector3(1f, 0.45f, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = wallSprite;
                sr.sortingLayerName = "MatDat";
                sr.sortingOrder = 6;
            }

            // Wooden top trim
            CreateFlatSprite("TopTrim", group, solidSprite,
                new Vector3(cx, baseY + 0.92f, 0f), new Vector3(width, 0.28f, 1f),
                new Color(0.32f, 0.17f, 0.08f, 1f), "MatDat", 7);
        }

        private static GameObject CreateFlatSprite(
            string name, Transform parent, Sprite sprite,
            Vector3 localPos, Vector3 localScale, Color color,
            string sortingLayer, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = sortingOrder;
            return go;
        }

        private static GameObject CreateWallDecor(string name, Transform parent, Sprite sprite, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = "KetCau";
            sr.sortingOrder = 10;
            return go;
        }

        private static GameObject PlaceFurniture(
            string name, Transform parent, Sprite sprite,
            Vector3 localPos, Vector2 colliderSize, Vector2 colliderOffset)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = "NguoiChoi";
            go.AddComponent<SortingGroup>();
            go.AddComponent<WorldDepthSorting>();

            if (colliderSize.x > 0.01f && colliderSize.y > 0.01f)
            {
                var col = go.AddComponent<BoxCollider2D>();
                col.size = colliderSize;
                col.offset = colliderOffset;
            }

            return go;
        }

        private static void AddBoxWall(Transform parent, string name, Vector2 localCenter, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(localCenter.x, localCenter.y, 0f);
            var col = go.AddComponent<BoxCollider2D>();
            col.size = size;
        }
    }
}
