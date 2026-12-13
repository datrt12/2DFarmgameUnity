using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarmDungeon;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FarmGame.EditorTools
{
    /// <summary>
    /// Comprehensive automated verification suite for the Forest Tree Chopping, Falling Canopy,
    /// Stump, Multi-Day Regrowth, Seed/Sap Drops, 4-Season Visuals, and Save/Load System.
    /// </summary>
    public static class ForestTreeVerifier
    {
        [MenuItem("Tools/Farm Game/Verify Forest Tree System")]
        public static void RunAllEditModeChecks()
        {
            int pass = 0;
            int fail = 0;
            var failures = new List<string>();

            void Assert(string name, bool condition, string detail = "")
            {
                if (condition)
                {
                    pass++;
                }
                else
                {
                    fail++;
                    string msg = string.IsNullOrEmpty(detail) ? name : $"{name} -> {detail}";
                    failures.Add(msg);
                    Debug.LogError($"[ForestTreeVerifier] FAIL: {msg}");
                }
            }

            // ------------------------------------------------------------------
            // 1. LIBRARY, STARDEW SPRITES & DROP ITEMS
            // ------------------------------------------------------------------
            var lib = Resources.Load<ForestTreeLibrary>(ForestTreeLibrary.ResourcePath);
            Assert("ForestTreeLibrary loads via Resources", lib != null);

            var content = AssetDatabase.LoadAssetAtPath<DungeonContent>("Assets/Resources/DungeonContent.asset");
            Assert("DungeonContent asset exists", content != null);

            if (lib != null)
            {
                Assert("Library woodItem assigned with icon", lib.woodItem != null && lib.woodItem.icon != null);
                Assert("Library sapItem assigned with icon", lib.sapItem != null && lib.sapItem.icon != null && lib.sapItem.itemID == "forest_sap");
                Assert("Library shadowSprite assigned", lib.shadowSprite != null);

                if (content != null)
                {
                    Assert("Wood registered in DungeonContent.itemCatalog", content.FindItem(lib.woodItem.itemID) != null);
                    Assert("Sap registered in DungeonContent.itemCatalog", content.FindItem("forest_sap") != null);
                    Assert("Acorn registered in DungeonContent.itemCatalog", content.FindItem("forest_seed_oak") != null);
                    Assert("Maple Seed registered in DungeonContent.itemCatalog", content.FindItem("forest_seed_maple") != null);
                    Assert("Pine Cone registered in DungeonContent.itemCatalog", content.FindItem("forest_seed_pine") != null);
                }

                foreach (ForestTreeSpecies sp in Enum.GetValues(typeof(ForestTreeSpecies)))
                {
                    var data = lib.GetSpecies(sp);
                    Assert($"Species {sp} config exists", data != null);
                    if (data == null) continue;

                    Assert($"Species {sp} has seedItem with icon", data.seedItem != null && data.seedItem.icon != null);
                    for (int s = 0; s < 4; s++)
                    {
                        bool allPresent =
                            data.canopy != null && data.canopy.Length == 4 && data.canopy[s] != null &&
                            data.stump != null && data.stump.Length == 4 && data.stump[s] != null &&
                            data.seed != null && data.seed.Length == 4 && data.seed[s] != null &&
                            data.sprout != null && data.sprout.Length == 4 && data.sprout[s] != null &&
                            data.sapling != null && data.sapling.Length == 4 && data.sapling[s] != null &&
                            data.youngTree != null && data.youngTree.Length == 4 && data.youngTree[s] != null &&
                            data.leafA != null && data.leafA.Length == 4 && data.leafA[s] != null &&
                            data.leafB != null && data.leafB.Length == 4 && data.leafB[s] != null;
                        Assert($"Species {sp} season {s} has all 8 Stardew sprites", allPresent);
                    }
                }
            }

            // Prefabs check
            foreach (ForestTreeSpecies sp in Enum.GetValues(typeof(ForestTreeSpecies)))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/ForestTrees/ForestTree_{sp}.prefab");
                Assert($"Prefab ForestTree_{sp} exists", prefab != null && prefab.GetComponent<ForestTree>() != null);
            }

            // ------------------------------------------------------------------
            // 2. SCENE VUNG1 INTEGRITY
            // ------------------------------------------------------------------
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != "Assets/Vung1.unity")
                scene = EditorSceneManager.OpenScene("Assets/Vung1.unity", OpenSceneMode.Single);

            int missingScripts = 0;
            int unconvertedForestTrees = 0;
            int fruitTrees = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                {
                    var comps = tr.GetComponents<Component>();
                    for (int i = 0; i < comps.Length; i++)
                        if (comps[i] == null) missingScripts++;

                    string n = tr.name;
                    if (n == "Tree_tf_oak" || n == "Tree_tf_maple" || n == "Tree_tf_pine" ||
                        n == "Tree_tree_oak" || n == "Tree_tree_maple" || n == "Tree_tree_pine")
                        unconvertedForestTrees++;
                    if (n.StartsWith("Tree_fruit_", StringComparison.OrdinalIgnoreCase))
                        fruitTrees++;
                }
            }

            Assert("Vung1 has 0 missing scripts", missingScripts == 0, $"missing={missingScripts}");
            Assert("Vung1 has 0 unconverted forest trees", unconvertedForestTrees == 0, $"leftover={unconvertedForestTrees}");
            Assert("Vung1 preserved all 15 fruit orchard trees", fruitTrees == 15, $"count={fruitTrees}");

            var sceneTrees = Object.FindObjectsByType<ForestTree>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert("Vung1 has >= 50 ForestTree components", sceneTrees.Length >= 50, $"count={sceneTrees.Length}");

            var uniqueIds = new HashSet<string>();
            int brokenTrees = 0;
            foreach (var t in sceneTrees)
            {
                bool ok = !string.IsNullOrEmpty(t.persistentID) &&
                          uniqueIds.Add(t.persistentID) &&
                          t.library != null &&
                          t.stumpRenderer != null &&
                          t.canopyRenderer != null &&
                          t.growthRenderer != null &&
                          t.trunkCollider != null &&
                          t.hitCollider != null &&
                          t.canopyFadeCollider != null &&
                          t.canopyFader != null &&
                          t.GetComponent<WorldDepthSorting>() != null;
                if (!ok) brokenTrees++;
            }
            Assert("All ForestTree instances in Vung1 have unique IDs and valid children", brokenTrees == 0, $"broken={brokenTrees}");

            var seasonCtrl = Object.FindFirstObjectByType<FarmSeasonController>(FindObjectsInactive.Include);
            Assert("FarmSeasonController exists", seasonCtrl != null);
            if (seasonCtrl != null)
            {
                int nullBindings = seasonCtrl.bindings.Count(b => b == null || b.renderer == null);
                int forestBindings = seasonCtrl.bindings.Count(b => b != null && b.renderer != null && b.renderer.GetComponentInParent<ForestTree>() != null);
                Assert("FarmSeasonController has 0 null bindings", nullBindings == 0, $"nulls={nullBindings}");
                Assert("FarmSeasonController has 0 conflicting ForestTree bindings", forestBindings == 0, $"conflicts={forestBindings}");
            }

            // ------------------------------------------------------------------
            // 3. DETERMINISTIC CHOP, STUMP, REGROWTH & SEASON LOGIC (ISOLATED TEMP TREE)
            // ------------------------------------------------------------------
            var oakPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/ForestTrees/ForestTree_Oak.prefab");
            var woodAxe = AssetDatabase.LoadAssetAtPath<ToolDefinition>("Assets/Data/Equipment/snowhex_wood_axe_definition.asset");
            var copperAxe = AssetDatabase.LoadAssetAtPath<ToolDefinition>("Assets/Data/Equipment/snowhex_copper_axe_definition.asset");
            var woodHoe = AssetDatabase.LoadAssetAtPath<ToolDefinition>("Assets/Data/Equipment/snowhex_wood_hoe_definition.asset");
            var woodPick = AssetDatabase.LoadAssetAtPath<ToolDefinition>("Assets/Data/Equipment/snowhex_wood_pickaxe_definition.asset");

            Assert("Wood Axe ToolDefinition exists", woodAxe != null && woodAxe.kind == EquipmentKind.Axe);

            if (oakPrefab != null && woodAxe != null)
            {
                var tempGo = Object.Instantiate(oakPrefab);
                tempGo.hideFlags = HideFlags.DontSave;
                try
                {
                    var tree = tempGo.GetComponent<ForestTree>();
                    tree.persistentID = "test_temp_oak";
                    tree.SetStageImmediate(ForestTreeStage.Mature);

                    // Tool separation
                    Assert("ForestTree accepts Wood Axe", tree.Accepts(woodAxe));
                    Assert("ForestTree rejects Hoe", !tree.Accepts(woodHoe));
                    Assert("ForestTree rejects Pickaxe", !tree.Accepts(woodPick));

                    tree.minimumTier = (int)EquipmentTier.Copper;
                    Assert("ForestTree rejects under-tier Wood Axe when minimumTier=Copper", !tree.Accepts(woodAxe));
                    Assert("ForestTree accepts Copper Axe when minimumTier=Copper", copperAxe != null && tree.Accepts(copperAxe));
                    tree.minimumTier = 0;

                    // Mature -> Stump chopping (HP 10, Wood Axe power=2 -> 5 hits)
                    for (int h = 0; h < 4; h++)
                        Assert($"Mature hit {h + 1} succeeds", tree.Hit(woodAxe, Vector3.left));
                    Assert("After 4 hits, tree is still Mature with HP=2", tree.Stage == ForestTreeStage.Mature && tree.CurrentHp == 2, $"stage={tree.Stage}, hp={tree.CurrentHp}");

                    Assert("5th hit fells Mature tree", tree.Hit(woodAxe, Vector3.left));
                    Assert("Felled tree transitions to Stump", tree.Stage == ForestTreeStage.Stump);
                    Assert("Stump resets HP to stumpMaxHp", tree.CurrentHp == tree.stumpMaxHp);
                    Assert("Stump hides Canopy and keeps Stump visible", !tree.canopyRenderer.enabled && tree.stumpRenderer.enabled);
                    Assert("Stump disables CanopyFadeCollider", !tree.canopyFadeCollider.enabled);
                    Assert("Stump remains solid & choppable", tree.trunkCollider.enabled && tree.hitCollider.enabled && tree.IsChoppable);

                    // Stump -> Cleared chopping (HP 6, Wood Axe power=2 -> 3 hits)
                    for (int h = 0; h < 3; h++)
                        Assert($"Stump hit {h + 1} succeeds", tree.Hit(woodAxe, Vector3.left));
                    Assert("Chopped stump transitions to Cleared", tree.Stage == ForestTreeStage.Cleared && tree.CurrentHp == 0);
                    Assert("Cleared tree disables colliders & visuals", !tree.stumpRenderer.enabled && !tree.canopyRenderer.enabled && !tree.growthRenderer.enabled && !tree.trunkCollider.enabled && !tree.hitCollider.enabled);
                    Assert("Cleared tree is not choppable", !tree.Accepts(woodAxe));

                    // Multi-day Regrowth from Cleared: Cleared -> Seed -> Sprout -> Sapling -> YoungTree -> Mature
                    tree.AdvanceDays(1);
                    Assert("Day +1: Cleared -> Seed", tree.Stage == ForestTreeStage.Seed && tree.growthRenderer.enabled && !tree.trunkCollider.enabled);
                    tree.AdvanceDays(1);
                    Assert("Day +2: Seed -> Sprout", tree.Stage == ForestTreeStage.Sprout && tree.growthRenderer.enabled && !tree.trunkCollider.enabled);
                    tree.AdvanceDays(1);
                    Assert("Day +3: Sprout -> Sapling", tree.Stage == ForestTreeStage.Sapling && tree.growthRenderer.enabled && !tree.trunkCollider.enabled);
                    tree.AdvanceDays(1);
                    Assert("Day +4: Sapling -> YoungTree", tree.Stage == ForestTreeStage.YoungTree && tree.growthRenderer.enabled && tree.trunkCollider.enabled && tree.IsChoppable);
                    tree.AdvanceDays(1);
                    Assert("Day +5: YoungTree -> Mature", tree.Stage == ForestTreeStage.Mature && tree.canopyRenderer.enabled && tree.stumpRenderer.enabled && !tree.growthRenderer.enabled && tree.canopyFadeCollider.enabled);

                    // Regrowth from unchopped Stump: Stump -> (3 days) YoungTree -> (1 day) Mature
                    tree.SetStageImmediate(ForestTreeStage.Stump);
                    tree.AdvanceDays(2);
                    Assert("Stump after 2 days is still Stump", tree.Stage == ForestTreeStage.Stump);
                    tree.AdvanceDays(1);
                    Assert("Stump after 3 days regrows to YoungTree", tree.Stage == ForestTreeStage.YoungTree);
                    tree.AdvanceDays(1);
                    Assert("YoungTree from stump after 4th day becomes Mature", tree.Stage == ForestTreeStage.Mature);

                    // YoungTree chopping
                    tree.SetStageImmediate(ForestTreeStage.YoungTree);
                    Assert("YoungTree hit 1", tree.Hit(woodAxe, Vector3.right));
                    Assert("YoungTree hit 2 clears it", tree.Hit(woodAxe, Vector3.right) && tree.Stage == ForestTreeStage.Cleared);

                    // 4-Season Sprite Switching
                    tree.SetStageImmediate(ForestTreeStage.Mature);
                    tree.ApplySeason(SeasonType.Spring);
                    var spCanopy = tree.canopyRenderer.sprite;
                    tree.ApplySeason(SeasonType.Autumn);
                    var auCanopy = tree.canopyRenderer.sprite;
                    tree.ApplySeason(SeasonType.Winter);
                    var wiCanopy = tree.canopyRenderer.sprite;
                    var wiStump = tree.stumpRenderer.sprite;
                    Assert("Seasonal switch updates canopy sprites (Spring != Autumn != Winter)",
                        spCanopy != null && auCanopy != null && wiCanopy != null && spCanopy != auCanopy && auCanopy != wiCanopy);
                    Assert("Winter stump sprite is valid", wiStump != null);
                }
                finally
                {
                    Object.DestroyImmediate(tempGo);
                }
            }

            // ------------------------------------------------------------------
            // 4. SAVE / LOAD ROUNDTRIP & CHECKSUM VALIDATION
            // ------------------------------------------------------------------
            string tempSavePath = Path.Combine(Path.GetTempPath(), $"farm_forest_tree_test_{Guid.NewGuid():N}.json");
            string prevOverride = DungeonSaveStore.PathOverride;
            try
            {
                DungeonSaveStore.PathOverride = tempSavePath;
                var saveData = new DungeonSaveData
                {
                    hasForestTrees = true,
                    forestTrees = new List<ForestTreeRecord>
                    {
                        new ForestTreeRecord { id = "vung1_forest_tree_000", stage = (int)ForestTreeStage.Stump, hp = 4, daysInStage = 1, lastProcessedDaySerial = 739675 },
                        new ForestTreeRecord { id = "vung1_forest_tree_001", stage = (int)ForestTreeStage.Sapling, hp = 0, daysInStage = 0, lastProcessedDaySerial = 739675 },
                    }
                };
                Assert("DungeonSaveStore.Write succeeds with forestTrees", DungeonSaveStore.Write(saveData, out string writeErr), writeErr);

                var loaded = DungeonSaveStore.Read(out string readErr);
                Assert("DungeonSaveStore.Read succeeds & preserves 2 tree records",
                    loaded != null && loaded.hasForestTrees && loaded.forestTrees != null && loaded.forestTrees.Count == 2 &&
                    loaded.forestTrees[0].stage == (int)ForestTreeStage.Stump && loaded.forestTrees[0].hp == 4 &&
                    loaded.forestTrees[1].stage == (int)ForestTreeStage.Sapling,
                    readErr);

                // Validate rejects invalid stage
                bool rejectedInvalid = false;
                try
                {
                    var bad = new DungeonSaveData
                    {
                        hasForestTrees = true,
                        forestTrees = new List<ForestTreeRecord> { new ForestTreeRecord { id = "bad", stage = 99, hp = 1, daysInStage = 0 } }
                    };
                    DungeonSaveStore.Validate(bad);
                }
                catch (InvalidDataException) { rejectedInvalid = true; }
                Assert("DungeonSaveStore.Validate rejects invalid ForestTreeStage", rejectedInvalid);
            }
            finally
            {
                DungeonSaveStore.PathOverride = prevOverride;
                if (File.Exists(tempSavePath)) File.Delete(tempSavePath);
                if (File.Exists(tempSavePath + ".bak")) File.Delete(tempSavePath + ".bak");
            }

            if (fail == 0)
                Debug.Log($"[ForestTreeVerifier] ALL {pass} CHECKS PASSED (0 failures).");
            else
                Debug.LogError($"[ForestTreeVerifier] COMPLETED WITH {fail} FAILURES ({pass} passed):\n - " + string.Join("\n - ", failures));
        }

        /// <summary>
        /// Runs a live Play Mode end-to-end test inside Vung1.unity using real Player + ToolActionController +
        /// ForestTree + ForestTreeFallingCanopy + EquipmentWorldDrops + FarmGameTime, without polluting player save.
        /// </summary>
        [MenuItem("Tools/Farm Game/Run Live PlayMode Forest Tree Test")]
        public static void TriggerPlayModeE2ETest()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogWarning("[ForestTreePlayModeTest] Enter Play Mode first, then execute this menu item.");
                return;
            }
            var host = new GameObject("ForestTreePlayModeTestRunner");
            host.AddComponent<ForestTreePlayModeTestRunner>();
        }
    }

    public sealed class ForestTreePlayModeTestRunner : MonoBehaviour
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
                    Debug.LogError($"[ForestTreePlayModeTest] FAIL: {label}" + (string.IsNullOrEmpty(detail) ? "" : $" -> {detail}"));
                }
            }

            // Isolate save file so test never modifies user's real save!
            string prevOverride = DungeonSaveStore.PathOverride;
            string tempSave = Path.Combine(Path.GetTempPath(), $"farm_tree_playmode_{Guid.NewGuid():N}.json");
            DungeonSaveStore.PathOverride = tempSave;

            try
            {
                float timeout = Time.unscaledTime + 8f;
                while ((DungeonPlayer.Instance == null || !DungeonPlayer.Instance.Ready) && Time.unscaledTime < timeout)
                    yield return null;

                var player = DungeonPlayer.Instance;
                Assert("DungeonPlayer ready in Play Mode", player != null && player.Ready);
                if (player == null || !player.Ready) yield break;

                var toolCtrl = player.GetComponent<ToolActionController>();
                Assert("Player has ToolActionController", toolCtrl != null);

                var woodAxe = player.content?.equipment?.Find(EquipmentKind.Axe, EquipmentTier.Wood);
                Assert("Wood Axe available in Equipment DB", woodAxe != null);

                // Find a Mature Oak tree in Vung1
                ForestTree targetTree = null;
                foreach (var t in ForestTree.AllActive)
                {
                    if (t != null && t.Stage == ForestTreeStage.Mature && t.species == ForestTreeSpecies.Oak)
                    {
                        targetTree = t;
                        break;
                    }
                }
                Assert("Found Mature Oak ForestTree in active Vung1 scene", targetTree != null);
                if (targetTree == null || toolCtrl == null || woodAxe == null) yield break;

                // Ensure player has plenty of energy and stands right next to the tree
                player.Stats.Restore(player.Stats.maxHealth, player.Stats.maxEnergy, player.Stats.maxHealth, player.Stats.maxEnergy);
                player.transform.position = targetTree.transform.position + new Vector3(-1.05f, 0f, 0f);
                Physics2D.SyncTransforms();

                int dropsBefore = FindObjectsByType<Collectable>(FindObjectsSortMode.None).Length;

                // Chop Mature tree using REAL ToolActionController.TryUse + ApplyImpact (5 swings with Wood Axe)
                Vector3 chopPoint = targetTree.transform.position + new Vector3(0f, 0.45f, 0f);
                for (int swing = 0; swing < 5; swing++)
                {
                    bool started = toolCtrl.TryUse(woodAxe, chopPoint, false);
                    Assert($"Swing {swing + 1} started via ToolActionController", started);
                    toolCtrl.ApplyImpact();
                    Assert($"Swing {swing + 1} hit target tree", toolCtrl.LastSucceeded);
                    toolCtrl.Cancel();
                }

                Assert("Tree transitioned to Stump after 5 Axe swings", targetTree.Stage == ForestTreeStage.Stump);

                // Verify Falling Canopy object exists right after felling!
                var falling = FindFirstObjectByType<ForestTreeFallingCanopy>();
                Assert("ForestTreeFallingCanopy spawned on tree fell", falling != null);

                // Wait for canopy to finish falling (~0.85s) and spawn drops on ground impact
                yield return new WaitForSeconds(1.15f);

                var allDrops = FindObjectsByType<Collectable>(FindObjectsSortMode.None);
                bool hasWoodDrop = allDrops.Any(c => c.Item != null && c.Item.itemID == "snowhex_wood");
                bool hasSapDrop = allDrops.Any(c => c.Item != null && c.Item.itemID == "forest_sap");
                Assert("Drops spawned after falling impact (count increased)", allDrops.Length > dropsBefore, $"before={dropsBefore}, after={allDrops.Length}");
                Assert("Wood drop spawned on ground", hasWoodDrop);
                Assert("Sap drop spawned on ground", hasSapDrop);

                // Wait for fade out to destroy temporary FallingCanopy cleanly
                yield return new WaitForSeconds(0.55f);
                Assert("FallingCanopy cleaned up after fade", FindFirstObjectByType<ForestTreeFallingCanopy>() == null);

                // Now chop the Stump via ToolActionController (3 swings)
                for (int swing = 0; swing < 3; swing++)
                {
                    bool started = toolCtrl.TryUse(woodAxe, chopPoint, false);
                    Assert($"Stump swing {swing + 1} started", started);
                    toolCtrl.ApplyImpact();
                    Assert($"Stump swing {swing + 1} hit stump", toolCtrl.LastSucceeded);
                    toolCtrl.Cancel();
                }
                Assert("Stump transitioned to Cleared after 3 swings", targetTree.Stage == ForestTreeStage.Cleared);

                // Advance 5 days via real FarmGameTime.AdvanceToNextMorning() and verify automatic regrowth!
                var clock = FarmGameTime.Instance;
                Assert("FarmGameTime.Instance available", clock != null);
                if (clock != null)
                {
                    clock.AdvanceToNextMorning();
                    Assert("Live Day +1 -> Seed", targetTree.Stage == ForestTreeStage.Seed, $"stage={targetTree.Stage}");
                    clock.AdvanceToNextMorning();
                    Assert("Live Day +2 -> Sprout", targetTree.Stage == ForestTreeStage.Sprout, $"stage={targetTree.Stage}");
                    clock.AdvanceToNextMorning();
                    Assert("Live Day +3 -> Sapling", targetTree.Stage == ForestTreeStage.Sapling, $"stage={targetTree.Stage}");
                    clock.AdvanceToNextMorning();
                    Assert("Live Day +4 -> YoungTree", targetTree.Stage == ForestTreeStage.YoungTree, $"stage={targetTree.Stage}");
                    clock.AdvanceToNextMorning();
                    Assert("Live Day +5 -> Mature", targetTree.Stage == ForestTreeStage.Mature, $"stage={targetTree.Stage}");
                }

                // Verify save data recorded the tree
                Assert("DungeonPlayer.Data recorded hasForestTrees", player.Data != null && player.Data.hasForestTrees && player.Data.forestTrees.Any(r => r.id == targetTree.persistentID));

                if (fail == 0)
                    Debug.Log($"[ForestTreePlayModeTest] ALL {pass} PLAYMODE E2E CHECKS PASSED (0 failures)!");
                else
                    Debug.LogError($"[ForestTreePlayModeTest] FAILED: {fail} failures, {pass} passed.");
            }
            finally
            {
                DungeonSaveStore.PathOverride = prevOverride;
                if (File.Exists(tempSave)) File.Delete(tempSave);
                if (File.Exists(tempSave + ".bak")) File.Delete(tempSave + ".bak");
                Destroy(gameObject);
            }
        }
    }
}
