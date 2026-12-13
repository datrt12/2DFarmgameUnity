// ============================================================================
// [CHỨC NĂNG]: Trình Dựng Scene Hướng dẫn Mở đầu (TutorialIntro.unity)
// [MODULE]:    Assets/Script/Core/Tutorial/Editor/
// [MÔ TẢ]:     Tạo tự động Scene TutorialIntro.unity với đầy đủ 8 khu vực hướng dẫn,
//              tilemap đồng bộ Vung1, cây Sồi, mỏ quặng, hồ câu cá, slime và cổng hoàn thành.
// ============================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarmDungeon;
using FarmGame.MenuSystem;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace FarmGame.Tutorial.Editor
{
    [InitializeOnLoad]
    public static class TutorialIntroSceneBuilder
    {
        private const string ScenePath = TutorialConstants.TutorialScenePath;
        private const string FlagPath = "Temp/AutoBuildTutorial.flag";

        static TutorialIntroSceneBuilder()
        {
            EditorApplication.delayCall += TryRunAutoFlag;
        }

        private static void TryRunAutoFlag()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isUpdating) return;
            if (!File.Exists(FlagPath)) return;

            try
            {
                File.Delete(FlagPath);
                BuildScene();
                TutorialAndFertilizerVerifier.RunAllEditModeChecks();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        [MenuItem("Tools/Farm Game/Build Tutorial Intro Scene")]
        public static void BuildScene()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Stop Play Mode before building TutorialIntro.unity.");

            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Grid & Tilemaps
            var gridGo = new GameObject("Grid", typeof(Grid));
            var grid = gridGo.GetComponent<Grid>();
            grid.cellSize = Vector3.one;

            var bgMap = CreateTilemap("Background", gridGo.transform, "MatDat", 0);
            var pathMap = CreateTilemap("Paths", gridGo.transform, "MatDat", 1);
            var groundMap = CreateTilemap("Ground", gridGo.transform, "MatDat", 2);
            var dirtSoilMap = CreateTilemap("DirtSoil", gridGo.transform, "MatDat", 3);
            var detailMap = CreateTilemap("MeadowDetails", gridGo.transform, "MatDat", 4);
            var pondMap = CreateTilemap("PondWater", gridGo.transform, "MatDat", 2);
            pondMap.color = new Color(0.82f, 0.95f, 1f, 1f);
            var cursorMap = CreateTilemap("CursorTilemap", gridGo.transform, "Cursor", 10);

            // Load existing Stardew / FarmDesign tiles with safe fallbacks
            var grassTiles = LoadTiles(
                "Assets/Art/Environment/Ground_And_Farm/FarmRework/EnvTiles/grass_a_s0.asset",
                "Assets/Art/Environment/Ground_And_Farm/FarmRework/EnvTiles/grass_b_s0.asset",
                "Assets/Art/Environment/Ground_And_Farm/FarmRework/EnvTiles/grass_c_s0.asset",
                "Assets/Art/Environment/Ground_And_Farm/FarmRework/EnvTiles/grass_d_s0.asset");
            var fallbackGrass = LoadTile("Assets/Art/Environment/Ground_And_Farm/FarmDesign/Tiles/TilesetFloor_0_12.asset");

            var bedTiles = LoadTiles(
                "Assets/Art/Environment/Ground_And_Farm/FarmRework/EnvTiles/bed_dirt_a_s0.asset",
                "Assets/Art/Environment/Ground_And_Farm/FarmRework/EnvTiles/bed_dirt_b_s0.asset",
                "Assets/Art/Environment/Ground_And_Farm/FarmRework/EnvTiles/bed_dirt_c_s0.asset",
                "Assets/Art/Environment/Ground_And_Farm/FarmRework/EnvTiles/bed_dirt_d_s0.asset");

            var flowerA = LoadTile("Assets/Art/Environment/Ground_And_Farm/FarmRework/EnvTiles/detail_flower_a_s0.asset");
            var flowerB = LoadTile("Assets/Art/Environment/Ground_And_Farm/FarmRework/EnvTiles/detail_flower_b_s0.asset");
            var pebble = LoadTile("Assets/Art/Environment/Ground_And_Farm/FarmRework/EnvTiles/detail_pebble_s0.asset");
            var lilypad = LoadTile("Assets/Art/Environment/Ground_And_Farm/FarmRework/EnvTiles/detail_lilypad_s0.asset");

            // Paint meadow background (x: -6..78, y: -13..11)
            var rng = new System.Random(1024);
            for (int y = -13; y <= 11; y++)
            {
                for (int x = -6; x <= 78; x++)
                {
                    TileBase t = grassTiles.Length > 0 ? grassTiles[rng.Next(grassTiles.Length)] : fallbackGrass;
                    if (t != null) bgMap.SetTile(new Vector3Int(x, y, 0), t);
                }
            }

            // Paint continuous stone/earth path connecting all 8 stations
            var pathCells = new HashSet<Vector2Int>();
            AddRect(pathCells, -2, -1, 76, 3);     // Main eastbound training lane (x:-2..73, y:-1..1)
            AddRect(pathCells, 27, 0, 6, 5);       // Farming plaza expansion north around bed
            AddRect(pathCells, 39, -3, 3, 3);      // Pier walkway down to fishing pond
            AddRect(pathCells, 64, -3, 7, 7);      // Combat & recovery arena pad
            AddRect(pathCells, 71, -2, 5, 5);      // Ceremonial Portal Courtyard
            Paint9SlicePaths(pathMap, pathCells);

            // Paint 4x3 farm bed on Ground tilemap (x: 28..31, y: 1..3)
            for (int y = 1; y <= 3; y++)
            {
                for (int x = 28; x <= 31; x++)
                {
                    TileBase bedTile = bedTiles.Length > 0 ? bedTiles[Mathf.Abs(x + y) % bedTiles.Length] : fallbackGrass;
                    if (bedTile != null) groundMap.SetTile(new Vector3Int(x, y, 0), bedTile);
                }
            }

            // Paint fishing pond (x: 37..44, y: -8..-3)
            var waterTiles = PaintPondWater(pondMap, 37, -8, 44, -3);
            // Wooden pier tiles sticking onto pond edge at x:40..41, y:-3
            var centerPathTile = LoadTile("Assets/Art/Environment/Ground_And_Farm/FarmDesign/Tiles/TilesetFloor_1_8.asset");
            if (centerPathTile != null)
            {
                pathMap.SetTile(new Vector3Int(40, -3, 0), centerPathTile);
                pathMap.SetTile(new Vector3Int(41, -3, 0), centerPathTile);
                pondMap.SetTile(new Vector3Int(40, -3, 0), null);
                pondMap.SetTile(new Vector3Int(41, -3, 0), null);
            }

            // WaterSourceDetector & Pond Bank Colliders
            var detector = pondMap.gameObject.AddComponent<WaterSourceDetector>();
            detector.waterMap = pondMap;
            detector.validWaterTiles = waterTiles;

            var bankColliders = new List<Collider2D>();
            var pondColRoot = new GameObject("PondBoundaryColliders");
            pondColRoot.transform.SetParent(pondMap.transform, false);
            // West, East, South pond water colliders leaving pier at (40..41, -3) reachable
            bankColliders.Add(AddBoxCollider(pondColRoot, "PondWaterLeft", new Vector2(38.5f, -5.5f), new Vector2(3.0f, 5.6f)));
            bankColliders.Add(AddBoxCollider(pondColRoot, "PondWaterRight", new Vector2(43.5f, -5.5f), new Vector2(3.0f, 5.6f)));
            bankColliders.Add(AddBoxCollider(pondColRoot, "PondWaterCenterDeep", new Vector2(41.0f, -6.2f), new Vector2(2.0f, 4.2f)));
            detector.bankColliders = bankColliders.ToArray();

            // Scatter meadow flowers, pebbles, and pond lilypads
            for (int x = -3; x <= 74; x += 2)
            {
                for (int y = -10; y <= 8; y += 3)
                {
                    if (pathCells.Contains(new Vector2Int(x, y))) continue;
                    if (x >= 27 && x <= 32 && y >= 0 && y <= 4) continue;
                    if (x >= 36 && x <= 45 && y >= -9 && y <= -2) continue;
                    if (rng.Next(3) == 0)
                    {
                        var deco = rng.Next(3) == 0 ? flowerA : (rng.Next(2) == 0 ? flowerB : pebble);
                        if (deco != null) detailMap.SetTile(new Vector3Int(x, y, 0), deco);
                    }
                }
            }
            if (lilypad != null)
            {
                detailMap.SetTile(new Vector3Int(38, -5, 0), lilypad);
                detailMap.SetTile(new Vector3Int(43, -6, 0), lilypad);
            }

            // 2. Perimeter Solid Walls & Decorative Stardew Props
            var envRoot = new GameObject("TutorialEnvironment");
            AddBoxCollider(envRoot, "NorthBoundary", new Vector2(36f, 9.5f), new Vector2(84f, 1f));
            AddBoxCollider(envRoot, "SouthBoundary", new Vector2(36f, -11.5f), new Vector2(84f, 1f));
            AddBoxCollider(envRoot, "WestBoundary", new Vector2(-4.5f, -1f), new Vector2(1f, 22f));
            AddBoxCollider(envRoot, "EastBoundary", new Vector2(76.5f, -1f), new Vector2(1f, 22f));

            DecorateScenery(envRoot.transform, rng);
            CreateStationSigns(envRoot.transform);

            // 3. Farming Managers & FarmCursor
            var farmSystems = new GameObject("FarmSystems");
            var soilMgr = farmSystems.AddComponent<FarmSoilManager>();
            var cropMgr = farmSystems.AddComponent<FarmCropManager>();
            var cursor = farmSystems.AddComponent<FarmCursor>();

            var farmSettings = Resources.Load<FarmingSettings>("FarmingSettings");
            var cropPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Crops/CropPlant.prefab");
            var targetTile = AssetDatabase.LoadAssetAtPath<TileBase>("Assets/Animation/Player/Farming/TargetCell.asset");

            SetPrivateField(soilMgr, "farmableTilemap", groundMap);
            SetPrivateField(soilMgr, "soilStateTilemap", dirtSoilMap);
            soilMgr.settings = farmSettings;
            soilMgr.blockedTilemaps = new[] { pondMap };
            soilMgr.outdoors = true;

            SetPrivateField(cropMgr, "farmableTilemap", groundMap);
            SetPrivateField(cropMgr, "farmSoilManager", soilMgr);
            SetPrivateField(cropMgr, "cropPrefab", cropPrefab);

            cursor.cursorTilemap = cursorMap;
            cursor.cursorTile = targetTile;

            // 4. Tutorial Oak ForestTree (Step 3)
            var treePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/ForestTrees/ForestTree_Oak.prefab");
            ForestTree tutorialTree = null;
            if (treePrefab != null)
            {
                var treeGo = (GameObject)PrefabUtility.InstantiatePrefab(treePrefab);
                treeGo.name = "TutorialOakTree";
                treeGo.transform.position = new Vector3(21.5f, 1.8f, 0f);
                tutorialTree = treeGo.GetComponent<ForestTree>();
                if (tutorialTree != null)
                {
                    tutorialTree.persistentID = "tutorial_oak_01";
                    tutorialTree.skipSavePersistence = true;
                    tutorialTree.matureMaxHp = 4;
                    tutorialTree.initialStage = ForestTreeStage.Mature;
                }
            }

            // 5. Standalone Copper Ore Rocks (Step 7)
            var content = Resources.Load<DungeonContent>("DungeonContent");
            Sprite oreSprite = content != null && content.equipment != null && content.equipment.MiningAt(1)?.nodeSprite != null
                ? content.equipment.MiningAt(1).nodeSprite
                : content != null ? content.ore : null;
            var rock1 = CreateTutorialOreRock("TutorialOreRock_1", new Vector3(57.5f, 1.8f, 0f), oreSprite);
            var rock2 = CreateTutorialOreRock("TutorialOreRock_2", new Vector3(59.5f, -1.6f, 0f), oreSprite);

            // 6. Tutorial Combat Slime (Step 8)
            var enemyGo = new GameObject("TutorialSlime");
            enemyGo.transform.position = new Vector3(67.5f, 0.5f, 0f);
            var tutorialEnemy = enemyGo.AddComponent<TutorialCombatEnemy>();
            tutorialEnemy.SetArenaCenter(new Vector3(67.5f, 0.5f, 0f));

            // 7. Spawn Point & Exit Portal
            var spawnGo = new GameObject("TutorialSpawnPoint");
            spawnGo.transform.position = new Vector3(-1f, 0f, 0f);
            var spawnMgr = new GameObject("SceneSpawnManager").AddComponent<SceneSpawnManager>();
            spawnMgr.Configure(TutorialConstants.TutorialSpawnID, spawnGo.transform);

            var exitGo = new GameObject("TutorialExitPortal");
            exitGo.transform.position = new Vector3(73.5f, 0.2f, 0f);
            var exitPortal = BuildTeleportPortalObject(exitGo);
            var exitCol = exitGo.GetComponent<BoxCollider2D>();

            // 8. Cinemachine Camera (with Confiner2D + TargetSetup) + Fallback MainCamera
            var vcamGo = new GameObject("CinemachineCamera");
            var vcam = vcamGo.AddComponent<CinemachineCamera>();
            var lens = vcam.Lens;
            lens.OrthographicSize = 5.4f;
            vcam.Lens = lens;
            vcam.Priority = 30;
            vcamGo.AddComponent<CinemachineTargetSetup>();
            var follow = vcamGo.AddComponent<CinemachinePositionComposer>();
            follow.Damping = new Vector3(0.45f, 0.45f, 0f);
            follow.TargetOffset = new Vector3(0f, 0.8f, 0f);

            var boundsGo = new GameObject("TutorialCameraBounds");
            boundsGo.transform.position = new Vector3(36f, -1f, 0f);
            var boundsCol = boundsGo.AddComponent<BoxCollider2D>();
            boundsCol.isTrigger = true;
            boundsCol.size = new Vector2(82f, 22f);
            var confiner = vcamGo.AddComponent<CinemachineConfiner2D>();
            confiner.BoundingShape2D = boundsCol;
            confiner.Damping = 0.25f;
            confiner.InvalidateBoundingShapeCache();

            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(-1f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            cam.backgroundColor = new Color(0.18f, 0.25f, 0.14f, 1f);
            camGo.AddComponent<AudioListener>();

            // 9. DirectStart + TutorialIntroManager
            new GameObject("TutorialDirectStart").AddComponent<TutorialDirectStart>();

            var mgrGo = new GameObject("TutorialIntroManager");
            var mgr = mgrGo.AddComponent<TutorialIntroManager>();
            mgr.soilManager = soilMgr;
            mgr.cropManager = cropMgr;
            mgr.tutorialTree = tutorialTree;
            mgr.tutorialRocks = new[] { rock1, rock2 };
            mgr.tutorialEnemy = tutorialEnemy;
            mgr.exitPortalPoint = exitGo.transform;
            mgr.exitPortalTrigger = exitCol;
            mgr.exitPortal = exitPortal;
            mgr.zoneTargets = new[]
            {
                new Vector3(6f, 0f, 0f),
                new Vector3(13f, 0f, 0f),
                new Vector3(21.5f, 1.8f, 0f),
                new Vector3(29.5f, 2.0f, 0f),
                new Vector3(40.5f, -2.5f, 0f),
                new Vector3(49f, 0f, 0f),
                new Vector3(58.5f, 0f, 0f),
                new Vector3(67.5f, 0.5f, 0f)
            };

            // Save Scene & Update Build Settings + GameFlowConfig
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);

            var builds = EditorBuildSettings.scenes.ToList();
            if (!builds.Exists(s => string.Equals(s.path, ScenePath, StringComparison.OrdinalIgnoreCase)))
            {
                builds.Add(new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = builds.ToArray();
            }

            var cfg = AssetDatabase.LoadAssetAtPath<GameFlowConfig>("Assets/Resources/MenuSystem/GameFlowConfig.asset");
            if (cfg != null)
            {
                cfg.tutorialScenePath = ScenePath;
                EditorUtility.SetDirty(cfg);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[TutorialIntroSceneBuilder] Built Assets/Scenes/TutorialIntro.unity successfully!");
        }

        private static Tilemap CreateTilemap(string name, Transform parent, string sortingLayer, int order)
        {
            var go = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
            go.transform.SetParent(parent, false);
            var map = go.GetComponent<Tilemap>();
            var r = go.GetComponent<TilemapRenderer>();
            r.sortingLayerName = sortingLayer;
            r.sortingOrder = order;
            return map;
        }

        private static TileBase LoadTile(string path) => AssetDatabase.LoadAssetAtPath<TileBase>(path);

        private static TileBase[] LoadTiles(params string[] paths)
        {
            var list = new List<TileBase>();
            foreach (var p in paths)
            {
                var t = LoadTile(p);
                if (t != null) list.Add(t);
            }
            return list.ToArray();
        }

        private static void AddRect(HashSet<Vector2Int> set, int x, int y, int width, int height)
        {
            for (int i = x; i < x + width; i++)
                for (int j = y; j < y + height; j++)
                    set.Add(new Vector2Int(i, j));
        }

        private static void Paint9SlicePaths(Tilemap pathMap, HashSet<Vector2Int> cells)
        {
            const string dir = "Assets/Art/Environment/Ground_And_Farm/FarmDesign/Tiles/";
            var grid = new TileBase[3, 3];
            for (int gx = 0; gx < 3; gx++)
                for (int gy = 0; gy < 3; gy++)
                    grid[gx, gy] = LoadTile($"{dir}TilesetFloor_{gx}_{7 + gy}.asset");

            foreach (var p in cells)
            {
                bool left = cells.Contains(p + Vector2Int.left);
                bool right = cells.Contains(p + Vector2Int.right);
                bool up = cells.Contains(p + Vector2Int.up);
                bool down = cells.Contains(p + Vector2Int.down);
                int tx = !left ? 0 : !right ? 2 : 1;
                int ty = !up ? 0 : !down ? 2 : 1;
                var tile = grid[tx, ty] ?? grid[1, 1];
                if (tile != null) pathMap.SetTile(new Vector3Int(p.x, p.y, 0), tile);
            }
        }

        private static TileBase[] PaintPondWater(Tilemap pondMap, int minX, int minY, int maxX, int maxY)
        {
            const string dir = "Assets/Art/Environment/Ground_And_Farm/FarmDesign/Tiles/";
            var waterSet = new List<TileBase>();
            var grid = new TileBase[3, 3];
            for (int gx = 0; gx < 3; gx++)
            {
                for (int gy = 0; gy < 3; gy++)
                {
                    var t = LoadTile($"{dir}TilesetWater_{gx}_{6 + gy}.asset");
                    grid[gx, gy] = t;
                    if (t != null && !waterSet.Contains(t)) waterSet.Add(t);
                }
            }

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    int tx = x == minX ? 0 : x == maxX ? 2 : 1;
                    int ty = y == maxY ? 0 : y == minY ? 2 : 1;
                    var tile = grid[tx, ty] ?? grid[1, 1];
                    if (tile != null) pondMap.SetTile(new Vector3Int(x, y, 0), tile);
                }
            }
            return waterSet.ToArray();
        }

        private static BoxCollider2D AddBoxCollider(GameObject host, string childName, Vector2 offset, Vector2 size)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(host.transform, false);
            go.transform.localPosition = offset;
            var col = go.AddComponent<BoxCollider2D>();
            col.size = size;
            col.isTrigger = false;
            return col;
        }

        private static DungeonRock CreateTutorialOreRock(string name, Vector3 pos, Sprite oreSprite)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = oreSprite;
            sr.sortingLayerName = "NguoiChoi";
            sr.sortingOrder = Mathf.RoundToInt(-pos.y * 100);

            var solid = go.AddComponent<BoxCollider2D>();
            solid.size = new Vector2(0.85f, 0.72f);
            solid.isTrigger = false;

            var hitTrig = go.AddComponent<CircleCollider2D>();
            hitTrig.radius = 0.62f;
            hitTrig.isTrigger = true;

            var rock = go.AddComponent<DungeonRock>();
            return rock;
        }

        private static void DecorateScenery(Transform parent, System.Random rng)
        {
            const string propsDir = "Assets/Art/Environment/Ground_And_Farm/FarmRework/Props/";
            var fenceH = AssetDatabase.LoadAssetAtPath<Sprite>(propsDir + "fence_h.png");
            var fencePost = AssetDatabase.LoadAssetAtPath<Sprite>(propsDir + "fence_post.png");
            var lamp = AssetDatabase.LoadAssetAtPath<Sprite>(propsDir + "lamp_post.png");
            var bush = AssetDatabase.LoadAssetAtPath<Sprite>(propsDir + "bush_flower_s0.png");
            var tree = AssetDatabase.LoadAssetAtPath<Sprite>(propsDir + "tree_oak_s0.png");
            var planter = AssetDatabase.LoadAssetAtPath<Sprite>(propsDir + "flower_planter_s0.png");

            // North & South border trees & bushes framing the lane
            for (int x = -2; x <= 74; x += 6)
            {
                if (tree != null)
                {
                    SpawnProp(parent, $"BorderTreeN_{x}", tree, new Vector3(x + (rng.Next(2) - 0.5f), 7.4f, 0f), "NguoiChoi", 2.8f, false);
                    if (x < 35 || x > 47)
                        SpawnProp(parent, $"BorderTreeS_{x}", tree, new Vector3(x + 1.5f, -9.2f, 0f), "NguoiChoi", 2.8f, false);
                }
                if (bush != null && (x < 26 || x > 33))
                    SpawnProp(parent, $"BushN_{x}", bush, new Vector3(x + 2.5f, 4.6f, 0f), "NguoiChoi", 1.1f, false);
            }

            // Wooden fence framing the 4x3 farming bed (x: 27..32, y: 0..4)
            if (fenceH != null && fencePost != null)
            {
                for (int x = 28; x <= 31; x++)
                    SpawnProp(parent, $"BedFenceTop_{x}", fenceH, new Vector3(x + 0.5f, 4.35f, 0f), "NguoiChoi", 1.0f, true);
                SpawnProp(parent, "BedPostTL", fencePost, new Vector3(27.5f, 4.35f, 0f), "NguoiChoi", 1.0f, true);
                SpawnProp(parent, "BedPostTR", fencePost, new Vector3(32.2f, 4.35f, 0f), "NguoiChoi", 1.0f, true);
            }

            // Warm lamp posts at key junctions
            if (lamp != null)
            {
                foreach (float lx in new[] { 0.5f, 12.5f, 26.5f, 38.5f, 49.5f, 62.5f, 72.5f })
                    SpawnProp(parent, $"Lamp_{lx}", lamp, new Vector3(lx, 2.2f, 0f), "NguoiChoi", 1.7f, true);
            }

            if (planter != null)
            {
                SpawnProp(parent, "StartPlanter", planter, new Vector3(-2.2f, 1.8f, 0f), "NguoiChoi", 1.0f, true);
                SpawnProp(parent, "PortalPlanterN", planter, new Vector3(71.6f, 2.3f, 0f), "NguoiChoi", 1.0f, true);
                SpawnProp(parent, "PortalPlanterS", planter, new Vector3(71.6f, -2.1f, 0f), "NguoiChoi", 1.0f, true);
            }
            if (lamp != null)
            {
                SpawnProp(parent, "PortalLampS", lamp, new Vector3(72.5f, -2.0f, 0f), "NguoiChoi", 1.7f, true);
            }
        }

        private static void SpawnProp(Transform parent, string name, Sprite sprite, Vector3 pos, string layer, float targetHeight, bool addCollider)
        {
            if (sprite == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = layer;
            sr.sortingOrder = Mathf.RoundToInt(-pos.y * 100);
            float h = Mathf.Max(0.05f, sprite.bounds.size.y);
            float scale = targetHeight / h;
            go.transform.localScale = new Vector3(scale, scale, 1f);
            if (addCollider)
            {
                var col = go.AddComponent<BoxCollider2D>();
                col.size = new Vector2(sprite.bounds.size.x * 0.7f, sprite.bounds.size.y * 0.35f);
            }
        }

        private static void CreateStationSigns(Transform parent)
        {
            var labels = new (float x, float y, string text)[]
            {
                (2.5f, 2.5f, "1. DI CHUYỂN"),
                (13.0f, 2.5f, "2. VẬT PHẨM"),
                (21.5f, 3.8f, "3. CHẶT CÂY"),
                (29.5f, 5.2f, "4. TRỒNG TRỌT"),
                (40.5f, 2.5f, "5. CÂU CÁ"),
                (49.0f, 2.5f, "6. MAP & TÚI ĐỒ"),
                (58.5f, 3.2f, "7. ĐÀO QUẶNG"),
                (67.5f, 3.6f, "8. CHIẾN ĐẤU")
            };

            var font = Resources.Load<Font>("FarmPixel");
            foreach (var (x, y, text) in labels)
            {
                var go = new GameObject("Sign_" + text);
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(x, y, 0f);
                var tm = go.AddComponent<TextMesh>();
                tm.text = text;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.alignment = TextAlignment.Center;
                tm.fontSize = 40;
                tm.characterSize = 0.07f;
                tm.fontStyle = FontStyle.Bold;
                tm.color = new Color(1f, 0.96f, 0.78f, 1f);
                if (font != null)
                {
                    tm.font = font;
                    var mr = tm.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = font.material;
                    mr.sortingLayerName = "NguoiChoi";
                    mr.sortingOrder = 29000;
                }
            }
        }

        private static TutorialTeleportPortal BuildTeleportPortalObject(GameObject exitGo)
        {
            const string artDir = "Assets/Art/Tutorial";
            TutorialTeleportPortal.GeneratePortalPngAssets(artDir);
            AssetDatabase.Refresh();

            var archway = ImportPortalSprite($"{artDir}/PortalArchway.png", new Vector2(0.5f, 0.14f));
            var vortex = ImportPortalSprite($"{artDir}/PortalVortex.png", new Vector2(0.5f, 0.5f));
            var runeRing = ImportPortalSprite($"{artDir}/PortalRuneRing.png", new Vector2(0.5f, 0.5f));
            var coreGlow = ImportPortalSprite($"{artDir}/PortalCoreGlow.png", new Vector2(0.5f, 0.5f));
            var shadow = ImportPortalSprite($"{artDir}/PortalShadow.png", new Vector2(0.5f, 0.5f));
            var mote = ImportPortalSprite($"{artDir}/PortalMote.png", new Vector2(0.5f, 0.5f));

            var portal = exitGo.AddComponent<TutorialTeleportPortal>();
            portal.archwaySprite = archway;
            portal.vortexSprite = vortex;
            portal.runeRingSprite = runeRing;
            portal.coreGlowSprite = coreGlow;
            portal.shadowSprite = shadow;
            portal.moteSprite = mote;
            portal.EnsureSpritesAndChildren();
            portal.SetUnlocked(false);
            return portal;
        }

        private static Sprite ImportPortalSprite(string assetPath, Vector2 pivot)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 16f;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = pivot;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            var field = target.GetType().GetField(fieldName,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            field?.SetValue(target, value);
        }
    }
}
