using System;
using System.IO;
using System.Linq;
using FarmGame.Farmhouse;
using FarmGame.MenuSystem;
using FarmGame.NPCShop;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmGame.EditorTools
{
    /// <summary>
    /// Idempotent upgrade pass for Player & NPC proportions, Chest/Enemy scale alignment,
    /// clean non-bouncy PlayerFarm AnimationClips (preserving all Animation Events),
    /// and Vung1 / Prefab integration.
    /// </summary>
    public static class PlayerVisualAndScaleUpgradeBuilder
    {
        private const string Vung1Path = "Assets/Vung1.unity";
        private const string PlayerPrefabPath = "Assets/Prefabs/Player.prefab";
        private const string AbigailSheet = "Assets/Titemap/Stardew valley/Characters/Abigail..png";
        private const string SandySheet = "Assets/Titemap/Stardew valley/Characters/Sandy..png";
        private const string ChestArt = "Assets/Art/Farmhouse/chest_wood.png";
        private const string AnimFolder = "Assets/Animation/Player/Farming";

        [MenuItem("FarmGame/Player/Upgrade Character Scales and Action Animations")]
        public static void ApplyAll()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Exit Play Mode before running Upgrade Character Scales and Action Animations.");

            // 1. Align NPC Sprite Sheets (Abigail & Sandy) to authentic Stardew 16 PPU (matching 16-PPU Player & 16x16 world tiles)
            SetTexturePpu(AbigailSheet, 16f);
            SetTexturePpu(SandySheet, 16f);

            // 2. Refine Farmhouse wooden chest PPU to 20 (waist/chest-high ~1.25 units, never taller than the 1.69-unit Player!)
            SetTexturePpu(ChestArt, 20f);

            // 3. Align Dungeon enemy sprites to proportional PPU against the 16-PPU Player
            UpgradeDungeonEnemyPpus();

            // 4. Clean up PlayerFarm AnimationClips: remove bouncy jelly squash-and-stretch on Visual/Body
            //    while preserving 100% of Animator transitions and Animation Events (ApplyFarmAction / ApplyToolImpact / ApplyWeaponHit)
            CleanPlayerAnimationClips();

            // 5. Update Player.prefab & NPC Prefabs
            UpdatePlayerPrefab();
            UpdateNpcPrefabs();

            // 6. Update Vung1.unity scene objects (Player, NPCs, Cinemachine framing, Farmhouse camera zoom)
            UpdateVung1Scene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PlayerVisualAndScaleUpgrade] SUCCESS: Upgraded Player/NPC/Chest/Enemy proportions, cleaned PlayerFarm clips, and saved Player.prefab & Vung1.unity.");
        }

        private static void SetTexturePpu(string assetPath, float ppu)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[PlayerVisualAndScaleUpgrade] Missing TextureImporter at {assetPath}");
                return;
            }
            if (!Mathf.Approximately(importer.spritePixelsPerUnit, ppu))
            {
                importer.spritePixelsPerUnit = ppu;
                importer.filterMode = FilterMode.Point;
                importer.SaveAndReimport();
            }
        }

        private static void UpgradeDungeonEnemyPpus()
        {
            const string dir = "Assets/Art/DungeonGenerated/Repaired";
            if (!AssetDatabase.IsValidFolder(dir)) return;

            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { dir });
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string file = Path.GetFileNameWithoutExtension(path);
                float targetPpu = 0f;
                if (file.StartsWith("Skeleton", StringComparison.OrdinalIgnoreCase) ||
                    file.StartsWith("Shadow", StringComparison.OrdinalIgnoreCase))
                    targetPpu = 18f; // 16x32 @ 18 PPU -> 1.78 tall
                else if (file.StartsWith("Bat", StringComparison.OrdinalIgnoreCase))
                    targetPpu = 20f; // 16x28 @ 20 PPU -> 1.40 tall
                else if (file.StartsWith("Slime", StringComparison.OrdinalIgnoreCase))
                    targetPpu = 24f; // 32x32 @ 24 PPU -> 1.33 tall
                else if (file.StartsWith("Insect", StringComparison.OrdinalIgnoreCase))
                    targetPpu = 22f; // 16x16 @ 22 PPU -> 0.73 tall

                if (targetPpu > 0f)
                    SetTexturePpu(path, targetPpu);
            }
        }

        private static void CleanPlayerAnimationClips()
        {
            if (!AssetDatabase.IsValidFolder(AnimFolder)) return;

            const string BodyPath = "Visual/Body";
            string[] dirs = { "Down", "Left", "Right", "Up" };
            string[] kinds = { "Idle", "Walk", "Hoe", "Water", "Axe", "Pickaxe", "Scythe", "Attack", "Plant", "Harvest" };

            int updated = 0;
            foreach (string kind in kinds)
            {
                foreach (string d in dirs)
                {
                    string path = $"{AnimFolder}/{kind}_{d}.anim";
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                    if (clip == null) continue;

                    var existingEvents = AnimationUtility.GetAnimationEvents(clip);
                    float len = Mathf.Max(0.25f, clip.length);

                    // Remove legacy Visual/Body bouncy position/scale/rotation curves and ToolPivot override curves
                    // so CharacterAppearanceApplier + PlayerHeldItem drive crisp pixel-art animations without fighting Animator.
                    var bindings = AnimationUtility.GetCurveBindings(clip);
                    foreach (var b in bindings)
                    {
                        if (b.path == BodyPath || b.path == "Visual/ToolReach/ToolPivot")
                            AnimationUtility.SetEditorCurve(clip, b, null);
                    }

                    // Write neutral identity Transform curves on Visual/Body to keep clip duration exact for StateMachine exit times!
                    var zeroCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(len, 0f));
                    var oneCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(len, 1f));
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(BodyPath, typeof(Transform), "m_LocalPosition.x"), zeroCurve);
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(BodyPath, typeof(Transform), "m_LocalPosition.y"), zeroCurve);
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(BodyPath, typeof(Transform), "m_LocalPosition.z"), zeroCurve);
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(BodyPath, typeof(Transform), "m_LocalScale.x"), oneCurve);
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(BodyPath, typeof(Transform), "m_LocalScale.y"), oneCurve);
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(BodyPath, typeof(Transform), "m_LocalScale.z"), oneCurve);
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(BodyPath, typeof(Transform), "localEulerAnglesRaw.z"), zeroCurve);

                    // Re-apply preserved Animation Events untouched
                    AnimationUtility.SetAnimationEvents(clip, existingEvents);
                    EditorUtility.SetDirty(clip);
                    updated++;
                }
            }
            Debug.Log($"[PlayerVisualAndScaleUpgrade] Cleaned {updated} AnimationClips (removed jelly squash/stretch, preserved all Animation Events).");
        }

        private static void ConfigurePlayerRig(GameObject player)
        {
            if (player == null) return;

            if (player.GetComponent<CharacterAppearanceApplier>() == null)
                player.AddComponent<CharacterAppearanceApplier>();

            // Compact foot-grounded BoxCollider2D for smooth 16-PPU doorway/furniture navigation
            var col = player.GetComponent<BoxCollider2D>();
            if (col != null)
            {
                col.size = new Vector2(0.48f, 0.36f);
                col.offset = new Vector2(0f, 0.20f);
                EditorUtility.SetDirty(col);
            }

            // Permanently disable legacy brown Square.png placeholder arm & grip dot
            var gripTr = player.transform.Find("Visual/ToolReach/ToolPivot/Grip");
            if (gripTr != null)
            {
                var sr = gripTr.GetComponent<SpriteRenderer>();
                if (sr != null) { sr.enabled = false; EditorUtility.SetDirty(sr); }
            }
            var armTr = player.transform.Find("Visual/ActionArm");
            if (armTr != null)
            {
                var sr = armTr.GetComponent<SpriteRenderer>();
                if (sr != null) { sr.enabled = false; EditorUtility.SetDirty(sr); }
            }

            var handTr = player.transform.Find("Visual/ToolReach/ToolPivot/Hand");
            if (handTr != null)
            {
                handTr.localPosition = Vector3.zero;
                handTr.localRotation = Quaternion.identity;
                handTr.localScale = Vector3.one;
                EditorUtility.SetDirty(handTr);
            }

            // Ensure Visual/Body has clean scale 1,1,1
            var bodyTr = player.transform.Find("Visual/Body");
            if (bodyTr != null)
            {
                bodyTr.localPosition = Vector3.zero;
                bodyTr.localRotation = Quaternion.identity;
                bodyTr.localScale = Vector3.one;
                EditorUtility.SetDirty(bodyTr);
            }

            EditorUtility.SetDirty(player);
        }

        private static void UpdatePlayerPrefab()
        {
            if (!File.Exists(PlayerPrefabPath)) return;
            var pf = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                ConfigurePlayerRig(pf);
                PrefabUtility.SaveAsPrefabAsset(pf, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(pf);
            }
        }

        private static void ConfigureNpcPrompts(GameObject go)
        {
            if (go == null) return;

            var merchant = go.GetComponent<MerchantNPCController>();
            if (merchant != null)
            {
                merchant.promptOffset = new Vector3(0f, 2.05f, 0f);
                EditorUtility.SetDirty(merchant);
            }

            var blacksmith = go.GetComponent<BlacksmithNPCController>();
            if (blacksmith != null)
            {
                blacksmith.promptOffset = new Vector3(0f, 2.05f, 0f);
                blacksmith.readyBadgeOffset = new Vector3(0f, 2.48f, 0f);
                EditorUtility.SetDirty(blacksmith);
            }

            var label = go.transform.Find("Blacksmith name");
            if (label != null)
            {
                label.localPosition = new Vector3(0f, 2.25f, 0f);
                EditorUtility.SetDirty(label);
            }

            var prompt = go.transform.Find("InteractPrompt");
            if (prompt != null)
            {
                prompt.localPosition = new Vector3(0f, 2.05f, 0f);
                EditorUtility.SetDirty(prompt);
            }

            // Update foot BoxCollider2D to match 16-PPU NPC
            var box = go.GetComponent<BoxCollider2D>();
            if (box != null)
            {
                box.size = new Vector2(0.62f, 0.42f);
                box.offset = new Vector2(0f, 0.22f);
                EditorUtility.SetDirty(box);
            }
        }

        private static void UpdateNpcPrefabs()
        {
            string[] npcPrefabs =
            {
                "Assets/Prefabs/NPC/GeneralMerchant_Abigail.prefab",
                "Assets/Prefabs/NPC/Blacksmith_Sandy.prefab"
            };
            foreach (string path in npcPrefabs)
            {
                if (!File.Exists(path)) continue;
                var pf = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    ConfigureNpcPrompts(pf);
                    PrefabUtility.SaveAsPrefabAsset(pf, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(pf);
                }
            }
        }

        private static void UpdateVung1Scene()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != Vung1Path)
                scene = EditorSceneManager.OpenScene(Vung1Path, OpenSceneMode.Single);

            // Player
            var player = GameObject.Find("Player");
            ConfigurePlayerRig(player);

            // NPCs
            foreach (var m in UnityEngine.Object.FindObjectsByType<MerchantNPCController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                ConfigureNpcPrompts(m.gameObject);
            foreach (var b in UnityEngine.Object.FindObjectsByType<BlacksmithNPCController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                ConfigureNpcPrompts(b.gameObject);

            // Cinemachine Cameras (comfortable Stardew framing at 16 PPU)
            foreach (var cam in UnityEngine.Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (cam.name == "Area1" || cam.name == "Area2" || cam.name == "Area3")
                {
                    var lens = cam.Lens;
                    lens.OrthographicSize = 6.8f;
                    cam.Lens = lens;
                    EditorUtility.SetDirty(cam);
                }
            }

            var mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.orthographicSize = 6.8f;
                EditorUtility.SetDirty(mainCam);
            }

            var fh = UnityEngine.Object.FindFirstObjectByType<FarmhouseController>(FindObjectsInactive.Include);
            if (fh != null)
            {
                fh.interiorCameraZoom = 6.3f;
                EditorUtility.SetDirty(fh);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
