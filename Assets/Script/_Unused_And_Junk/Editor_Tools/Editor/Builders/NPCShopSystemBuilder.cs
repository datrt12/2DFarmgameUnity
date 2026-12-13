using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FarmDungeon;
using FarmGame.MenuSystem;
using FarmGame.NPCShop;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmGame.EditorTools
{
    /// <summary>
    /// Idempotent Editor builder for the Stardew Valley General Merchant (Abigail)
    /// and Blacksmith / Tool Upgrade (Sandy) systems:
    /// - Configures pixel-art import settings & slices Abigail..png and Sandy..png (16x32, Point, 24 PPU).
    /// - Generates 4-direction Idle/Walk AnimatorControllers & 8 AnimationClips per NPC.
    /// - Extracts Stardew UI sprites (coin, scroll arrows, row box, gold plaque, trash can tiers) & item sprites
    ///   (Metal Bars, Upgraded Watering Cans, Saplings, Fertilizers).
    /// - Creates & registers ItemData assets into DungeonContent.itemCatalog with zero duplicate IDs.
    /// - Builds GeneralMerchantCatalog, BlacksmithMineralCatalog, ToolUpgradeConfig, and StardewShopSprites.
    /// - Upgrades both NPCs in Assets/Vung1.unity and exports reusable Prefabs.
    /// </summary>
    public static class NPCShopSystemBuilder
    {
        private const string AbigailSheetPath = "Assets/Titemap/Stardew valley/Characters/Abigail..png";
        private const string SandySheetPath = "Assets/Titemap/Stardew valley/Characters/Sandy..png";
        private const string MerchantPortraitPath = "Assets/Sigma.jpg";
        private const string BlacksmithPortraitPath = "Assets/NPC.png";

        private const string CursorsPath = "Assets/Titemap/Stardew valley/LooseSprites/Cursors..png";
        private const string SpringObjectsPath = "Assets/Titemap/Stardew valley/Maps/springobjects..png";
        private const string ToolsSheetPath = "Assets/Tools/tools..png";

        private const string ArtUiDir = "Assets/Art/NPCShop/UI";
        private const string ArtItemsDir = "Assets/Art/NPCShop/Items";
        private const string AnimDir = "Assets/Animation/NPCShop";
        private const string ItemsDataDir = "Assets/Data/NPCShop/Items";
        private const string ResourcesShopDir = "Assets/Resources/NPCShop";
        private const string PrefabsNpcDir = "Assets/Prefabs/NPC";
        private const string Vung1ScenePath = "Assets/Vung1.unity";

        [MenuItem("FarmGame/NPC Shop/Build Complete Merchant & Blacksmith System")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Exit Play Mode before running NPCShopSystemBuilder.");

            Directory.CreateDirectory(ArtUiDir);
            Directory.CreateDirectory(ArtItemsDir);
            Directory.CreateDirectory(AnimDir);
            Directory.CreateDirectory(ItemsDataDir);
            Directory.CreateDirectory(ResourcesShopDir);
            Directory.CreateDirectory(PrefabsNpcDir);

            // 1. Configure Character Sprite Sheets (Point filter, uniform 16x32 frames, bottom-center pivot, 24 PPU)
            var abigailFrames = ConfigureAndSliceCharacterSheet(AbigailSheetPath, "Abigail");
            var sandyFrames = ConfigureAndSliceCharacterSheet(SandySheetPath, "Sandy");

            // 2. Configure Portraits
            var merchantPortrait = ConfigurePortraitSprite(MerchantPortraitPath, isPixelArt: false);
            var blacksmithPortrait = ConfigurePortraitSprite(BlacksmithPortraitPath, isPixelArt: true);

            // 3. Build 4-direction AnimatorControllers (Idle/Walk Down, Up, Left, Right)
            var abigailController = BuildNpcAnimatorController("Abigail_Merchant", abigailFrames);
            var sandyController = BuildNpcAnimatorController("Sandy_Blacksmith", sandyFrames);

            // 4. Extract Pixel-Art UI Sprites, Generate Cozy Rustic Farm 9-Slice UI & Item Sprites
            ExtractShopUiSprites();
            GenerateCozyShopUiSprites();
            ExtractNewItemSprites();
            AssetDatabase.Refresh();
            ConfigureExtractedSpriteImporters();

            // 5. Build StardewShopSprites catalog
            var shopSprites = BuildShopSpritesCatalog(merchantPortrait, blacksmithPortrait);

            // 6. Create / Update Metal Bars, Upgraded Watering Cans, Saplings, Support Items & register in DungeonContent
            var createdItems = BuildNewItemsAndRegisterCatalog();

            // 7. Upgrade ToolDefinition power values so Pickaxe/Axe/Hoe tiers have authentic gameplay progression
            TuneToolDefinitionsForProgression();

            // 8. Build Data Catalogs (GeneralMerchantCatalog, BlacksmithMineralCatalog, ToolUpgradeConfig)
            var merchantCatalog = BuildGeneralMerchantCatalog(merchantPortrait, createdItems);
            var mineralCatalog = BuildBlacksmithMineralCatalog(blacksmithPortrait, createdItems);
            var upgradeConfig = BuildToolUpgradeConfig(blacksmithPortrait, shopSprites, createdItems);

            // 9. Integrate both NPCs cleanly into Assets/Vung1.unity & export Prefabs
            IntegrateNpcsIntoVung1(
                abigailFrames[0], abigailController, merchantCatalog,
                sandyFrames[0], sandyController, upgradeConfig, mineralCatalog);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[NPCShopSystemBuilder] COMPLETE! General Merchant (Sigma) & Blacksmith (Cô gái bán than!) fully built and integrated into Vung1.");
        }

        // =====================================================================
        // 1. CHARACTER SPRITE SHEETS & PORTRAITS
        // =====================================================================

        private static Sprite[] ConfigureAndSliceCharacterSheet(string assetPath, string prefix)
        {
            var raw = LoadRawTexture(assetPath);
            int texW = raw.width;
            int texH = raw.height;
            UnityEngine.Object.DestroyImmediate(raw);

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) throw new FileNotFoundException($"Missing texture importer: {assetPath}");

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 16f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            dataProvider.InitSpriteEditorDataProvider();

            // Standard Stardew character layout: top 4 rows of 4 cols (16x32 each)
            // Row 0 = Down, Row 1 = Right, Row 2 = Up, Row 3 = Left
            string[] dirNames = { "Down", "Right", "Up", "Left" };
            var rects = new List<SpriteRect>(16);
            for (int row = 0; row < 4; row++)
            {
                int y = texH - (row + 1) * 32;
                if (y < 0) continue;
                for (int col = 0; col < 4; col++)
                {
                    int x = col * 16;
                    if (x + 16 > texW) continue;
                    rects.Add(new SpriteRect
                    {
                        name = $"{prefix}_{dirNames[row]}_{col}",
                        rect = new Rect(x, y, 16, 32),
                        alignment = SpriteAlignment.Custom,
                        pivot = new Vector2(0.5f, 0.06f),
                        spriteID = GUID.Generate()
                    });
                }
            }

            dataProvider.SetSpriteRects(rects.ToArray());
            dataProvider.Apply();
            importer.SaveAndReimport();
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            var allSprites = AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<Sprite>().ToDictionary(s => s.name);
            var ordered = new Sprite[16];
            for (int row = 0; row < 4; row++)
                for (int col = 0; col < 4; col++)
                {
                    string key = $"{prefix}_{dirNames[row]}_{col}";
                    allSprites.TryGetValue(key, out ordered[row * 4 + col]);
                }

            return ordered;
        }

        private static Sprite ConfigurePortraitSprite(string assetPath, bool isPixelArt)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[NPCShopSystemBuilder] Portrait not found: {assetPath}");
                return null;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.filterMode = isPixelArt ? FilterMode.Point : FilterMode.Bilinear;
            importer.textureCompression = isPixelArt ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        // =====================================================================
        // 2. 4-DIRECTION ANIMATOR CONTROLLERS (IDLE + WALK DOWN/UP/LEFT/RIGHT)
        // =====================================================================

        private static AnimatorController BuildNpcAnimatorController(string name, Sprite[] frames16)
        {
            // frames16 layout: 0..3 = Down, 4..7 = Right, 8..11 = Up, 12..15 = Left
            var idleDown = CreateSpriteClip($"{name}_IdleDown", new[] { frames16[0] }, 4f, true);
            var idleRight = CreateSpriteClip($"{name}_IdleRight", new[] { frames16[4] }, 4f, true);
            var idleUp = CreateSpriteClip($"{name}_IdleUp", new[] { frames16[8] }, 4f, true);
            var idleLeft = CreateSpriteClip($"{name}_IdleLeft", new[] { frames16[12] }, 4f, true);

            var walkDown = CreateSpriteClip($"{name}_WalkDown", new[] { frames16[0], frames16[1], frames16[2], frames16[3] }, 6f, true);
            var walkRight = CreateSpriteClip($"{name}_WalkRight", new[] { frames16[4], frames16[5], frames16[6], frames16[7] }, 6f, true);
            var walkUp = CreateSpriteClip($"{name}_WalkUp", new[] { frames16[8], frames16[9], frames16[10], frames16[11] }, 6f, true);
            var walkLeft = CreateSpriteClip($"{name}_WalkLeft", new[] { frames16[12], frames16[13], frames16[14], frames16[15] }, 6f, true);

            string ctrlPath = $"{AnimDir}/{name}.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
                AssetDatabase.DeleteAsset(ctrlPath);

            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("isWalking", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("InputX", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("InputY", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("LastInputX", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("LastInputY", AnimatorControllerParameterType.Float);

            var sm = ctrl.layers[0].stateMachine;

            var idleTree = new BlendTree
            {
                name = "IdleBlendTree",
                blendType = BlendTreeType.SimpleDirectional2D,
                blendParameter = "LastInputX",
                blendParameterY = "LastInputY"
            };
            idleTree.AddChild(idleDown, new Vector2(0, -1));
            idleTree.AddChild(idleUp, new Vector2(0, 1));
            idleTree.AddChild(idleLeft, new Vector2(-1, 0));
            idleTree.AddChild(idleRight, new Vector2(1, 0));
            AssetDatabase.AddObjectToAsset(idleTree, ctrl);

            var walkTree = new BlendTree
            {
                name = "WalkBlendTree",
                blendType = BlendTreeType.SimpleDirectional2D,
                blendParameter = "InputX",
                blendParameterY = "InputY"
            };
            walkTree.AddChild(walkDown, new Vector2(0, -1));
            walkTree.AddChild(walkUp, new Vector2(0, 1));
            walkTree.AddChild(walkLeft, new Vector2(-1, 0));
            walkTree.AddChild(walkRight, new Vector2(1, 0));
            AssetDatabase.AddObjectToAsset(walkTree, ctrl);

            var idleState = sm.AddState("Idle");
            idleState.motion = idleTree;
            sm.defaultState = idleState;

            var walkState = sm.AddState("Walk");
            walkState.motion = walkTree;

            var toWalk = idleState.AddTransition(walkState);
            toWalk.hasExitTime = false;
            toWalk.duration = 0f;
            toWalk.AddCondition(AnimatorConditionMode.If, 0f, "isWalking");

            var toIdle = walkState.AddTransition(idleState);
            toIdle.hasExitTime = false;
            toIdle.duration = 0f;
            toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "isWalking");

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static AnimationClip CreateSpriteClip(string clipName, Sprite[] frames, float fps, bool loop)
        {
            string clipPath = $"{AnimDir}/{clipName}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, clipPath);
            }

            clip.frameRate = fps;
            var binding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = "",
                propertyName = "m_Sprite"
            };

            var keyframes = new ObjectReferenceKeyframe[frames.Length + (frames.Length > 1 ? 1 : 0)];
            for (int i = 0; i < frames.Length; i++)
            {
                keyframes[i] = new ObjectReferenceKeyframe
                {
                    time = i / fps,
                    value = frames[i]
                };
            }
            if (frames.Length > 1)
            {
                keyframes[frames.Length] = new ObjectReferenceKeyframe
                {
                    time = frames.Length / fps,
                    value = frames[0]
                };
            }

            AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        // =====================================================================
        // 3. PIXEL-ART UI & ITEM SPRITE EXTRACTION
        // =====================================================================

        private static void ExtractShopUiSprites()
        {
            var cur = LoadRawTexture(CursorsPath);
            try
            {
                ExtractRect(cur, ArtUiDir, "ShopGoldCoin", 193, 373, 9, 10);
                ExtractRect(cur, ArtUiDir, "ShopScrollUp", 421, 459, 11, 12);
                ExtractRect(cur, ArtUiDir, "ShopScrollDown", 421, 472, 11, 12);
                ExtractRect(cur, ArtUiDir, "ShopScrollThumb", 435, 463, 6, 10);
                ExtractRect(cur, ArtUiDir, "ShopScrollTrack", 403, 383, 6, 6);
                ExtractRect(cur, ArtUiDir, "ShopRowBox9Slice", 384, 396, 15, 15);
                ExtractRect(cur, ArtUiDir, "ShopGoldPlaque9Slice", 384, 373, 18, 18);

                // Extract Trash Can base sprite and generate 5 authentic Stardew tier-tinted icons
                var baseTrash = CopyRectToTex(cur, 669, 258, 19, 28);
                SavePng(baseTrash, ArtUiDir, "TrashCan_Basic");
                SaveTintedTrashCan(baseTrash, ArtUiDir, "TrashCan_Copper", new Color(0.95f, 0.54f, 0.28f, 1f));
                SaveTintedTrashCan(baseTrash, ArtUiDir, "TrashCan_Steel", new Color(0.76f, 0.85f, 0.96f, 1f));
                SaveTintedTrashCan(baseTrash, ArtUiDir, "TrashCan_Gold", new Color(1.00f, 0.84f, 0.24f, 1f));
                SaveTintedTrashCan(baseTrash, ArtUiDir, "TrashCan_Iridium", new Color(0.74f, 0.36f, 0.96f, 1f));
                UnityEngine.Object.DestroyImmediate(baseTrash);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(cur);
            }
        }

        private static void GenerateCozyShopUiSprites()
        {
            // Palette (Cozy Pixel Art – Rustic Farm UI)
            Color outlineDark   = Hex("#4A2B16");
            Color woodMid       = Hex("#9C6639");
            Color woodLight     = Hex("#BE8854");
            Color woodShade     = Hex("#764827");
            Color woodInner     = Hex("#5E371C");
            Color creamMain     = Hex("#F4E3C1");
            Color creamPanel    = Hex("#FAF0D8");
            Color creamHi       = Hex("#FFF8E8");
            Color subBorder     = Hex("#B98B5B");
            Color goldTrim      = Hex("#E3B867");
            Color slotFill      = Hex("#F6E7C8");
            Color slotInset     = Hex("#E4CE9E");
            Color slotSelOuter  = Hex("#D8821B");
            Color slotSelInner  = Hex("#FFD96B");

            // 1. CozyWindowFrame (24x24, border 5,5,5,5): Single clean warm-wood pixel rim + warm cream center
            SavePixelTex(ArtUiDir, "CozyWindowFrame", BuildCozyWindowTexture(24, 24, outlineDark, woodLight, woodMid, woodShade, woodInner, creamMain));

            // 2. CozyPortraitFrame (20x20, border 4,4,4,4): Sleeker wood frame for balanced Portrait
            SavePixelTex(ArtUiDir, "CozyPortraitFrame", BuildCozyPortraitFrameTexture(20, 20, outlineDark, woodLight, woodMid, woodShade, creamMain));

            // 3. CozySubPanel (16x16, border 3,3,3,3): Soft cream panel with crisp 1px warm wood border
            SavePixelTex(ArtUiDir, "CozySubPanel", BuildSimpleBorderedBox(16, 16, subBorder, creamHi, Hex("#EAD8B3"), creamPanel, roundCorners: true));

            // 4. CozyCurrencyPill (16x16, border 3,3,3,3): Compact warm gold-trimmed currency pill
            SavePixelTex(ArtUiDir, "CozyCurrencyPill", BuildSimpleBorderedBox(16, 16, woodShade, goldTrim, Hex("#D1A24F"), Hex("#FBF2DB"), roundCorners: true));

            // 5. CozyTooltip (16x16, border 3,3,3,3): Crisp light cream tooltip
            SavePixelTex(ArtUiDir, "CozyTooltip", BuildSimpleBorderedBox(16, 16, Hex("#5A3419"), creamHi, Hex("#DEC290"), Hex("#FCF5E3"), roundCorners: true));

            // 6. CozySlotNormal & CozySlotSelected (16x16, border 3,3,3,3)
            SavePixelTex(ArtUiDir, "CozySlotNormal", BuildSlotNormalTexture(16, 16, subBorder, slotInset, creamHi, slotFill));
            SavePixelTex(ArtUiDir, "CozySlotSelected", BuildSlotSelectedTexture(16, 16, slotSelOuter, slotSelInner));

            // 7. Primary Confirm / Buy / Sell / Upgrade Buttons (Soft Farm Green)
            SavePixelTex(ArtUiDir, "BtnPrimary_Normal",   BuildPixelButton(16, 16, Hex("#2B4F1F"), Hex("#7FC168"), Hex("#5F9E4A"), Hex("#457834"), pressed: false));
            SavePixelTex(ArtUiDir, "BtnPrimary_Hover",    BuildPixelButton(16, 16, Hex("#2B4F1F"), Hex("#96D87F"), Hex("#72B45B"), Hex("#528B3E"), pressed: false));
            SavePixelTex(ArtUiDir, "BtnPrimary_Pressed",  BuildPixelButton(16, 16, Hex("#2B4F1F"), Hex("#3E6E2E"), Hex("#4E863B"), Hex("#5F9E4A"), pressed: true));
            SavePixelTex(ArtUiDir, "BtnPrimary_Disabled", BuildPixelButton(16, 16, Hex("#8E8470"), Hex("#D5CEBB"), Hex("#C7BFA9"), Hex("#ABA28D"), pressed: false));

            // 8. Secondary / Cancel Buttons (Soft Terracotta Red)
            SavePixelTex(ArtUiDir, "BtnSecondary_Normal",   BuildPixelButton(16, 16, Hex("#632A20"), Hex("#E18A78"), Hex("#C66A58"), Hex("#9C4C3D"), pressed: false));
            SavePixelTex(ArtUiDir, "BtnSecondary_Hover",    BuildPixelButton(16, 16, Hex("#632A20"), Hex("#F09D8B"), Hex("#D97E6B"), Hex("#B15B4B"), pressed: false));
            SavePixelTex(ArtUiDir, "BtnSecondary_Pressed",  BuildPixelButton(16, 16, Hex("#632A20"), Hex("#8D4032"), Hex("#A95343"), Hex("#C66A58"), pressed: true));
            SavePixelTex(ArtUiDir, "BtnSecondary_Disabled", BuildPixelButton(16, 16, Hex("#8E8470"), Hex("#D5CEBB"), Hex("#C7BFA9"), Hex("#ABA28D"), pressed: false));

            // 9. Quantity / Neutral Buttons (Earthy Tan -> Honey Gold Hover)
            SavePixelTex(ArtUiDir, "BtnQty_Normal",   BuildPixelButton(16, 16, woodShade, Hex("#EED8AF"), Hex("#DEC190"), Hex("#BF9C65"), pressed: false));
            SavePixelTex(ArtUiDir, "BtnQty_Hover",    BuildPixelButton(16, 16, woodShade, Hex("#FCE29D"), Hex("#F3CD73"), Hex("#D2A84B"), pressed: false));
            SavePixelTex(ArtUiDir, "BtnQty_Pressed",  BuildPixelButton(16, 16, woodShade, Hex("#AE8B55"), Hex("#C7A56E"), Hex("#DEC190"), pressed: true));
            SavePixelTex(ArtUiDir, "BtnQty_Disabled", BuildPixelButton(16, 16, Hex("#9F917A"), Hex("#E2D8C4"), Hex("#D6CAB3"), Hex("#C0B49D"), pressed: false));

            // 10. Top Mode Tabs (flush bottom, rounded pixel top corners)
            SavePixelTex(ArtUiDir, "BtnTab_Active",   BuildTopTabTexture(16, 16, outlineDark, woodLight, creamHi, creamMain, openBottom: true));
            SavePixelTex(ArtUiDir, "BtnTab_Inactive", BuildTopTabTexture(16, 16, woodInner, Hex("#E4C79A"), Hex("#E8CEAA"), Hex("#D5B382"), openBottom: false));
            SavePixelTex(ArtUiDir, "BtnTab_Hover",    BuildTopTabTexture(16, 16, woodInner, Hex("#F9E1AD"), Hex("#FBE8BC"), Hex("#ECCC8B"), openBottom: false));

            // 11. Category Pills (compact flat cozy pills)
            SavePixelTex(ArtUiDir, "BtnCat_Active",   BuildSimpleBorderedBox(16, 16, woodShade, Hex("#FCE5AA"), Hex("#D4A84B"), Hex("#F3CD73"), roundCorners: true));
            SavePixelTex(ArtUiDir, "BtnCat_Inactive", BuildSimpleBorderedBox(16, 16, Hex("#A87E52"), Hex("#F3E4C6"), Hex("#CFAF7E"), Hex("#E8D2AA"), roundCorners: true));
            SavePixelTex(ArtUiDir, "BtnCat_Hover",    BuildSimpleBorderedBox(16, 16, Hex("#8C5D34"), Hex("#FFF1C6"), Hex("#DCBA6E"), Hex("#F7DE9B"), roundCorners: true));

            // 12. Clean Pixel Close Button (20x20 -> renders at exact 2x = 40x40!)
            SavePixelTex(ArtUiDir, "BtnClose_Normal",  BuildCloseButtonTexture(20, Hex("#632A20"), Hex("#E18A78"), Hex("#C66A58"), Hex("#9C4C3D"), Hex("#FFF8EB"), pressed: false));
            SavePixelTex(ArtUiDir, "BtnClose_Hover",   BuildCloseButtonTexture(20, Hex("#632A20"), Hex("#F2A08E"), Hex("#DC816E"), Hex("#B25C4B"), Hex("#FFFFFF"), pressed: false));
            SavePixelTex(ArtUiDir, "BtnClose_Pressed", BuildCloseButtonTexture(20, Hex("#632A20"), Hex("#8D4032"), Hex("#A95343"), Hex("#C66A58"), Hex("#F6EAD4"), pressed: true));
        }

        private static Color Hex(string html)
        {
            return ColorUtility.TryParseHtmlString(html, out var c) ? c : Color.magenta;
        }

        private static void SavePixelTex(string dir, string name, Texture2D tex)
        {
            tex.Apply();
            SavePng(tex, dir, name);
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static Texture2D CreateBlankTex(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var clear = new Color[w * h];
            t.SetPixels(clear);
            return t;
        }

        private static Texture2D BuildCozyWindowTexture(int w, int h, Color outline, Color woodTop, Color woodMid, Color woodBot, Color innerSeam, Color fill)
        {
            var t = CreateBlankTex(w, h);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool cornerCut = (x == 0 || x == w - 1) && (y == 0 || y == h - 1);
                    if (cornerCut) continue;

                    bool outerCornerPixel = ((x == 1 || x == w - 2) && (y == 0 || y == h - 1)) ||
                                            ((x == 0 || x == w - 1) && (y == 1 || y == h - 2)) ||
                                            ((x == 1 || x == w - 2) && (y == 1 || y == h - 2));

                    if (x == 0 || x == w - 1 || y == 0 || y == h - 1 || outerCornerPixel)
                    {
                        t.SetPixel(x, y, outline);
                    }
                    else if (x == 1 || x == w - 2 || y == 1 || y == h - 2)
                    {
                        // Outer wood ring
                        if (y == h - 2) t.SetPixel(x, y, woodTop);
                        else if (y == 1) t.SetPixel(x, y, woodBot);
                        else t.SetPixel(x, y, woodMid);
                    }
                    else if (x == 2 || x == w - 3 || y == 2 || y == h - 3)
                    {
                        // Inner wood body
                        t.SetPixel(x, y, y == 2 ? woodBot : woodMid);
                    }
                    else if (x == 3 || x == w - 4 || y == 3 || y == h - 4)
                    {
                        // Crisp 1px inner dark-wood seam
                        t.SetPixel(x, y, innerSeam);
                    }
                    else
                    {
                        t.SetPixel(x, y, fill);
                    }
                }
            }
            return t;
        }

        private static Texture2D BuildCozyPortraitFrameTexture(int w, int h, Color outline, Color woodTop, Color woodMid, Color woodBot, Color fill)
        {
            var t = CreateBlankTex(w, h);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool cornerCut = (x == 0 || x == w - 1) && (y == 0 || y == h - 1);
                    if (cornerCut) continue;

                    if (x == 0 || x == w - 1 || y == 0 || y == h - 1 ||
                        ((x == 1 || x == w - 2) && (y == 1 || y == h - 2)))
                    {
                        t.SetPixel(x, y, outline);
                    }
                    else if (x == 1 || x == w - 2 || y == 1 || y == h - 2)
                    {
                        t.SetPixel(x, y, y == h - 2 ? woodTop : (y == 1 ? woodBot : woodMid));
                    }
                    else if (x == 2 || x == w - 3 || y == 2 || y == h - 3)
                    {
                        t.SetPixel(x, y, woodBot);
                    }
                    else
                    {
                        t.SetPixel(x, y, fill);
                    }
                }
            }
            return t;
        }

        private static Texture2D BuildSimpleBorderedBox(int w, int h, Color border, Color topHi, Color botShade, Color fill, bool roundCorners)
        {
            var t = CreateBlankTex(w, h);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (roundCorners && (x == 0 || x == w - 1) && (y == 0 || y == h - 1)) continue;
                    bool isCornerBorder = roundCorners && (x == 1 || x == w - 2) && (y == 1 || y == h - 2);
                    if (x == 0 || x == w - 1 || y == 0 || y == h - 1 || isCornerBorder)
                        t.SetPixel(x, y, border);
                    else if (y == h - 2)
                        t.SetPixel(x, y, topHi);
                    else if (y == 1)
                        t.SetPixel(x, y, botShade);
                    else
                        t.SetPixel(x, y, fill);
                }
            }
            return t;
        }

        private static Texture2D BuildSlotNormalTexture(int w, int h, Color border, Color topInset, Color botHi, Color fill)
        {
            var t = CreateBlankTex(w, h);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if ((x == 0 || x == w - 1) && (y == 0 || y == h - 1)) continue;
                    if (x == 0 || x == w - 1 || y == 0 || y == h - 1)
                        t.SetPixel(x, y, border);
                    else if (y == h - 2 || x == 1)
                        t.SetPixel(x, y, topInset);
                    else if (y == 1 || x == w - 2)
                        t.SetPixel(x, y, botHi);
                    else
                        t.SetPixel(x, y, fill);
                }
            }
            return t;
        }

        private static Texture2D BuildSlotSelectedTexture(int w, int h, Color outer, Color inner)
        {
            var t = CreateBlankTex(w, h);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if ((x == 0 || x == w - 1) && (y == 0 || y == h - 1)) continue;
                    if (x == 0 || x == w - 1 || y == 0 || y == h - 1)
                        t.SetPixel(x, y, outer);
                    else if (x == 1 || x == w - 2 || y == 1 || y == h - 2)
                        t.SetPixel(x, y, inner);
                }
            }
            return t;
        }

        private static Texture2D BuildPixelButton(int w, int h, Color outline, Color topHi, Color fill, Color botBevel, bool pressed)
        {
            var t = CreateBlankTex(w, h);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if ((x == 0 || x == w - 1) && (y == 0 || y == h - 1)) continue;
                    bool innerCorner = (x == 1 || x == w - 2) && (y == 1 || y == h - 2);
                    if (x == 0 || x == w - 1 || y == 0 || y == h - 1 || innerCorner)
                    {
                        t.SetPixel(x, y, outline);
                    }
                    else if (!pressed && (y == 1 || y == 2))
                    {
                        // 2px crisp pixel bevel along bottom edge
                        t.SetPixel(x, y, botBevel);
                    }
                    else if (pressed && y == 1)
                    {
                        t.SetPixel(x, y, botBevel);
                    }
                    else if (y == h - 2)
                    {
                        t.SetPixel(x, y, topHi);
                    }
                    else
                    {
                        t.SetPixel(x, y, fill);
                    }
                }
            }
            return t;
        }

        private static Texture2D BuildTopTabTexture(int w, int h, Color outline, Color woodRim, Color topHi, Color fill, bool openBottom)
        {
            var t = CreateBlankTex(w, h);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // Rounded top corners only
                    if (y == h - 1 && (x == 0 || x == w - 1)) continue;
                    if (y == h - 2 && (x == 0 || x == w - 1))
                    {
                        t.SetPixel(x, y, outline);
                        continue;
                    }

                    bool isOutline = x == 0 || x == w - 1 || y == h - 1 || (!openBottom && y == 0);
                    if (isOutline)
                    {
                        t.SetPixel(x, y, outline);
                    }
                    else if (x == 1 || x == w - 2 || y == h - 2)
                    {
                        t.SetPixel(x, y, y == h - 2 ? topHi : woodRim);
                    }
                    else
                    {
                        t.SetPixel(x, y, fill);
                    }
                }
            }
            return t;
        }

        private static Texture2D BuildCloseButtonTexture(int size, Color outline, Color topHi, Color fill, Color botBevel, Color xColor, bool pressed)
        {
            var t = BuildPixelButton(size, size, outline, topHi, fill, botBevel, pressed);
            int yShift = pressed ? -1 : 0;
            // Draw crisp 2px-thick pixel art 'X' centered inside 20x20 square
            for (int i = 5; i <= 14; i++)
            {
                int y1 = i + yShift;
                int y2 = (size - 1 - i) + yShift;
                SetThickPixel(t, i, y1, xColor);
                SetThickPixel(t, i, y2, xColor);
            }
            return t;
        }

        private static void SetThickPixel(Texture2D t, int x, int y, Color c)
        {
            if (x >= 2 && x < t.width - 2 && y >= 2 && y < t.height - 2)
                t.SetPixel(x, y, c);
            if (x + 1 >= 2 && x + 1 < t.width - 2 && y >= 2 && y < t.height - 2)
                t.SetPixel(x + 1, y, c);
        }

        private static void SaveTintedTrashCan(Texture2D baseTex, string dir, string fileName, Color tint)
        {
            var tex = new Texture2D(baseTex.width, baseTex.height, TextureFormat.RGBA32, false);
            var px = baseTex.GetPixels();
            for (int i = 0; i < px.Length; i++)
            {
                if (px[i].a < 0.05f) continue;
                float lum = 0.299f * px[i].r + 0.587f * px[i].g + 0.114f * px[i].b;
                // Keep dark pixel-art outlines dark, colorize mid/highlight metallic pixels cleanly
                if (lum < 0.25f) continue;
                float boost = Mathf.Clamp01(lum * 1.32f);
                px[i] = new Color(
                    Mathf.Clamp01(tint.r * boost),
                    Mathf.Clamp01(tint.g * boost),
                    Mathf.Clamp01(tint.b * boost),
                    px[i].a);
            }
            tex.SetPixels(px);
            tex.Apply();
            SavePng(tex, dir, fileName);
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void ExtractNewItemSprites()
        {
            var so = LoadRawTexture(SpringObjectsPath);
            try
            {
                ExtractSpringObject(so, "bar_copper", 334);
                ExtractSpringObject(so, "bar_iron", 335);
                ExtractSpringObject(so, "bar_gold", 336);
                ExtractSpringObject(so, "bar_iridium", 337);
                ExtractSpringObject(so, "fertilizer_basic", 368);
                ExtractSpringObject(so, "speed_gro", 465);
                ExtractSpringObject(so, "sapling_cherry", 628);
                ExtractSpringObject(so, "sapling_peach", 632);
                ExtractSpringObject(so, "sapling_apple", 633);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(so);
            }

            var tl = LoadRawTexture(ToolsSheetPath);
            try
            {
                ExtractRect(tl, ArtItemsDir, "watering_can_basic", 32, 224, 16, 16);
                ExtractRect(tl, ArtItemsDir, "watering_can_copper", 144, 224, 16, 16);
                ExtractRect(tl, ArtItemsDir, "watering_can_steel", 256, 224, 16, 16);
                ExtractRect(tl, ArtItemsDir, "watering_can_gold", 32, 256, 16, 16);
                ExtractRect(tl, ArtItemsDir, "watering_can_iridium", 144, 256, 16, 16);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tl);
            }
        }

        private static void ExtractSpringObject(Texture2D so, string name, int index)
        {
            int col = index % 24;
            int row = index / 24;
            ExtractRect(so, ArtItemsDir, name, col * 16, row * 16, 16, 16);
        }

        private static void ConfigureExtractedSpriteImporters()
        {
            foreach (string folder in new[] { ArtUiDir, ArtItemsDir })
            {
                foreach (string png in Directory.GetFiles(folder, "*.png"))
                {
                    string assetPath = png.Replace('\\', '/');
                    var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (imp == null) continue;

                    imp.textureType = TextureImporterType.Sprite;
                    imp.spriteImportMode = SpriteImportMode.Single;
                    imp.spritePixelsPerUnit = 16f;
                    imp.filterMode = FilterMode.Point;
                    imp.textureCompression = TextureImporterCompression.Uncompressed;
                    imp.mipmapEnabled = false;
                    imp.alphaIsTransparency = true;
                    imp.wrapMode = TextureWrapMode.Clamp;

                    string file = Path.GetFileNameWithoutExtension(assetPath);
                    bool isCozyUi = file.StartsWith("Cozy") || file.StartsWith("Btn");
                    imp.spritePixelsPerUnit = isCozyUi ? 50f : 16f;

                    imp.spriteBorder = file switch
                    {
                        "ShopRowBox9Slice" => new Vector4(4, 4, 4, 4),
                        "ShopGoldPlaque9Slice" => new Vector4(4, 4, 5, 6),
                        "ShopScrollThumb" => new Vector4(2, 2, 2, 2),
                        "ShopScrollTrack" => new Vector4(2, 2, 2, 2),
                        "CozyWindowFrame" => new Vector4(5, 5, 5, 5),
                        "CozyPortraitFrame" => new Vector4(4, 4, 4, 4),
                        "CozySubPanel" => new Vector4(3, 3, 3, 3),
                        "CozyCurrencyPill" => new Vector4(3, 3, 3, 3),
                        "CozyTooltip" => new Vector4(3, 3, 3, 3),
                        "CozySlotNormal" => new Vector4(3, 3, 3, 3),
                        "CozySlotSelected" => new Vector4(3, 3, 3, 3),
                        "BtnPrimary_Normal" or "BtnPrimary_Hover" or "BtnPrimary_Pressed" or "BtnPrimary_Disabled" => new Vector4(3, 4, 3, 3),
                        "BtnSecondary_Normal" or "BtnSecondary_Hover" or "BtnSecondary_Pressed" or "BtnSecondary_Disabled" => new Vector4(3, 4, 3, 3),
                        "BtnQty_Normal" or "BtnQty_Hover" or "BtnQty_Pressed" or "BtnQty_Disabled" => new Vector4(3, 4, 3, 3),
                        "BtnTab_Active" or "BtnTab_Inactive" or "BtnTab_Hover" => new Vector4(4, 3, 4, 4),
                        "BtnCat_Active" or "BtnCat_Inactive" or "BtnCat_Hover" => new Vector4(3, 3, 3, 3),
                        _ => Vector4.zero
                    };

                    imp.SaveAndReimport();
                }
            }
        }

        private static StardewShopSprites BuildShopSpritesCatalog(Sprite merchantPortrait, Sprite blacksmithPortrait)
        {
            string path = $"{ResourcesShopDir}/StardewShopSprites.asset";
            var asset = AssetDatabase.LoadAssetAtPath<StardewShopSprites>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<StardewShopSprites>();
                AssetDatabase.CreateAsset(asset, path);
            }

            var menu = StardewMenuSprites.Load();
            asset.merchantPortrait = merchantPortrait;
            asset.blacksmithPortrait = blacksmithPortrait;

            asset.goldCoinIcon = LoadSprite($"{ArtUiDir}/ShopGoldCoin.png");
            asset.scrollArrowUp = LoadSprite($"{ArtUiDir}/ShopScrollUp.png");
            asset.scrollArrowDown = LoadSprite($"{ArtUiDir}/ShopScrollDown.png");
            asset.scrollThumb = LoadSprite($"{ArtUiDir}/ShopScrollThumb.png");
            asset.scrollTrack = LoadSprite($"{ArtUiDir}/ShopScrollTrack.png");
            asset.rowBox9Slice = LoadSprite($"{ArtUiDir}/ShopRowBox9Slice.png");
            asset.goldPlaque9Slice = LoadSprite($"{ArtUiDir}/ShopGoldPlaque9Slice.png");

            asset.windowFrame9Slice = menu?.menuWindow9Slice;
            asset.portraitFrame9Slice = menu?.portraitFrame9Slice ?? menu?.menuWindow9Slice;
            asset.dialogueBox9Slice = menu?.menuWindow9Slice;
            asset.itemSlotNormal = menu?.itemSlotNormal;
            asset.itemSlotSelected = menu?.itemSlotSelected;
            asset.closeButton = menu?.closeButton;
            asset.goldStar = menu?.smallGoldStar ?? menu?.goldStar;

            // Cozy Rustic Farm redesigned UI sprites
            asset.cozyWindowFrame9Slice = LoadSprite($"{ArtUiDir}/CozyWindowFrame.png");
            asset.cozySubPanel9Slice = LoadSprite($"{ArtUiDir}/CozySubPanel.png");
            asset.cozyPortraitFrame9Slice = LoadSprite($"{ArtUiDir}/CozyPortraitFrame.png");
            asset.cozyCurrencyPill9Slice = LoadSprite($"{ArtUiDir}/CozyCurrencyPill.png");
            asset.cozyTooltip9Slice = LoadSprite($"{ArtUiDir}/CozyTooltip.png");
            asset.cozySlotNormal = LoadSprite($"{ArtUiDir}/CozySlotNormal.png");
            asset.cozySlotSelected = LoadSprite($"{ArtUiDir}/CozySlotSelected.png");

            asset.btnPrimaryNormal = LoadSprite($"{ArtUiDir}/BtnPrimary_Normal.png");
            asset.btnPrimaryHover = LoadSprite($"{ArtUiDir}/BtnPrimary_Hover.png");
            asset.btnPrimaryPressed = LoadSprite($"{ArtUiDir}/BtnPrimary_Pressed.png");
            asset.btnPrimaryDisabled = LoadSprite($"{ArtUiDir}/BtnPrimary_Disabled.png");

            asset.btnSecondaryNormal = LoadSprite($"{ArtUiDir}/BtnSecondary_Normal.png");
            asset.btnSecondaryHover = LoadSprite($"{ArtUiDir}/BtnSecondary_Hover.png");
            asset.btnSecondaryPressed = LoadSprite($"{ArtUiDir}/BtnSecondary_Pressed.png");
            asset.btnSecondaryDisabled = LoadSprite($"{ArtUiDir}/BtnSecondary_Disabled.png");

            asset.btnQtyNormal = LoadSprite($"{ArtUiDir}/BtnQty_Normal.png");
            asset.btnQtyHover = LoadSprite($"{ArtUiDir}/BtnQty_Hover.png");
            asset.btnQtyPressed = LoadSprite($"{ArtUiDir}/BtnQty_Pressed.png");
            asset.btnQtyDisabled = LoadSprite($"{ArtUiDir}/BtnQty_Disabled.png");

            asset.btnTabActive = LoadSprite($"{ArtUiDir}/BtnTab_Active.png");
            asset.btnTabInactive = LoadSprite($"{ArtUiDir}/BtnTab_Inactive.png");
            asset.btnTabHover = LoadSprite($"{ArtUiDir}/BtnTab_Hover.png");

            asset.btnCatActive = LoadSprite($"{ArtUiDir}/BtnCat_Active.png");
            asset.btnCatInactive = LoadSprite($"{ArtUiDir}/BtnCat_Inactive.png");
            asset.btnCatHover = LoadSprite($"{ArtUiDir}/BtnCat_Hover.png");

            asset.btnCloseNormal = LoadSprite($"{ArtUiDir}/BtnClose_Normal.png");
            asset.btnCloseHover = LoadSprite($"{ArtUiDir}/BtnClose_Hover.png");
            asset.btnClosePressed = LoadSprite($"{ArtUiDir}/BtnClose_Pressed.png");

            asset.trashCanIcons = new[]
            {
                LoadSprite($"{ArtUiDir}/TrashCan_Basic.png"),
                LoadSprite($"{ArtUiDir}/TrashCan_Copper.png"),
                LoadSprite($"{ArtUiDir}/TrashCan_Steel.png"),
                LoadSprite($"{ArtUiDir}/TrashCan_Gold.png"),
                LoadSprite($"{ArtUiDir}/TrashCan_Iridium.png")
            };

            EditorUtility.SetDirty(asset);
            return asset;
        }

        // =====================================================================
        // 4. NEW FUNCTIONAL ITEMS & DUNGEONCONTENT REGISTRATION
        // =====================================================================

        private static Dictionary<string, ItemData> BuildNewItemsAndRegisterCatalog()
        {
            var result = new Dictionary<string, ItemData>();

            // Metal Bars (required for Blacksmith tool upgrades + mineral trade)
            result["bar_copper"] = CreateOrUpdateItem("bar_copper", "Thỏi Đồng",
                "Thỏi đồng tinh luyện dùng để nâng cấp công cụ bậc Đồng.",
                LoadSprite($"{ArtItemsDir}/bar_copper.png"), ItemCategory.Resource, ToolType.None,
                maxStack: 99, buyPrice: 300, sellPrice: 60, group: ShopItemGroup.MetalBar);

            result["bar_iron"] = CreateOrUpdateItem("bar_iron", "Thỏi Sắt",
                "Thỏi sắt chắc chắn dùng để nâng cấp công cụ bậc Thép.",
                LoadSprite($"{ArtItemsDir}/bar_iron.png"), ItemCategory.Resource, ToolType.None,
                maxStack: 99, buyPrice: 600, sellPrice: 120, group: ShopItemGroup.MetalBar);

            result["bar_gold"] = CreateOrUpdateItem("bar_gold", "Thỏi Vàng",
                "Thỏi vàng nguyên chất dùng để nâng cấp công cụ bậc Vàng.",
                LoadSprite($"{ArtItemsDir}/bar_gold.png"), ItemCategory.Resource, ToolType.None,
                maxStack: 99, buyPrice: 1250, sellPrice: 250, group: ShopItemGroup.MetalBar);

            result["bar_iridium"] = CreateOrUpdateItem("bar_iridium", "Thỏi Iridium",
                "Kim loại quý hiếm nhất, dùng để rèn công cụ bậc Iridium tối thượng.",
                LoadSprite($"{ArtItemsDir}/bar_iridium.png"), ItemCategory.Resource, ToolType.None,
                maxStack: 99, buyPrice: 5000, sellPrice: 1000, group: ShopItemGroup.MetalBar);

            // Upgraded Watering Cans (Basic already exists as Assets/Data/Item/WateringCan.asset -> id "watering_can")
            result["watering_can_copper"] = CreateOrUpdateItem("watering_can_copper", "Bình tưới Đồng",
                "Chứa 40 nước. Giữ chuột trái để tưới 3 ô đất thẳng hàng cùng lúc.",
                LoadSprite($"{ArtItemsDir}/watering_can_copper.png"), ItemCategory.Tool, ToolType.WateringCan,
                maxStack: 1, buyPrice: 0, sellPrice: 0, group: ShopItemGroup.Tool, cannotSell: true);

            result["watering_can_steel"] = CreateOrUpdateItem("watering_can_steel", "Bình tưới Thép",
                "Chứa 55 nước. Giữ chuột trái để tưới 5 ô đất thẳng hàng cùng lúc.",
                LoadSprite($"{ArtItemsDir}/watering_can_steel.png"), ItemCategory.Tool, ToolType.WateringCan,
                maxStack: 1, buyPrice: 0, sellPrice: 0, group: ShopItemGroup.Tool, cannotSell: true);

            result["watering_can_gold"] = CreateOrUpdateItem("watering_can_gold", "Bình tưới Vàng",
                "Chứa 70 nước. Giữ chuột trái để tưới vùng 3×3 (9 ô đất) cùng lúc.",
                LoadSprite($"{ArtItemsDir}/watering_can_gold.png"), ItemCategory.Tool, ToolType.WateringCan,
                maxStack: 1, buyPrice: 0, sellPrice: 0, group: ShopItemGroup.Tool, cannotSell: true);

            result["watering_can_iridium"] = CreateOrUpdateItem("watering_can_iridium", "Bình tưới Iridium",
                "Chứa 100 nước. Giữ chuột trái để tưới vùng 6×3 (18 ô đất) cùng lúc.",
                LoadSprite($"{ArtItemsDir}/watering_can_iridium.png"), ItemCategory.Tool, ToolType.WateringCan,
                maxStack: 1, buyPrice: 0, sellPrice: 0, group: ShopItemGroup.Tool, cannotSell: true);

            // Saplings (for Merchant Saplings category)
            result["sapling_cherry"] = CreateOrUpdateItem("sapling_cherry", "Cây giống Anh Đào",
                "Cây ăn quả mùa Xuân, cho hoa và quả anh đào tươi ngon.",
                LoadSprite($"{ArtItemsDir}/sapling_cherry.png"), ItemCategory.Resource, ToolType.None,
                maxStack: 99, buyPrice: 3400, sellPrice: 850, group: ShopItemGroup.Sapling);

            result["sapling_peach"] = CreateOrUpdateItem("sapling_peach", "Cây giống Đào",
                "Cây ăn quả mùa Hè, cho những trái đào chín mọng giá trị cao.",
                LoadSprite($"{ArtItemsDir}/sapling_peach.png"), ItemCategory.Resource, ToolType.None,
                maxStack: 99, buyPrice: 6000, sellPrice: 1500, group: ShopItemGroup.Sapling);

            result["sapling_apple"] = CreateOrUpdateItem("sapling_apple", "Cây giống Táo",
                "Cây ăn quả mùa Thu, cho táo đỏ giòn ngọt.",
                LoadSprite($"{ArtItemsDir}/sapling_apple.png"), ItemCategory.Resource, ToolType.None,
                maxStack: 99, buyPrice: 4000, sellPrice: 1000, group: ShopItemGroup.Sapling);

            // Agricultural Support Items (for Merchant Other category)
            result["fertilizer_basic"] = CreateOrUpdateItem("fertilizer_basic", "Phân bón cơ bản",
                "Cải thiện độ màu mỡ của đất trồng nông trại.",
                LoadSprite($"{ArtItemsDir}/fertilizer_basic.png"), ItemCategory.Resource, ToolType.None,
                maxStack: 99, buyPrice: 100, sellPrice: 25, group: ShopItemGroup.Other);

            result["speed_gro"] = CreateOrUpdateItem("speed_gro", "Thuốc kích tăng trưởng",
                "Hỗ trợ cây trồng phát triển nhanh hơn trong vụ mùa.",
                LoadSprite($"{ArtItemsDir}/speed_gro.png"), ItemCategory.Resource, ToolType.None,
                maxStack: 99, buyPrice: 150, sellPrice: 40, group: ShopItemGroup.Other);

            // Register all new items cleanly in DungeonContent.itemCatalog (zero duplicates!)
            var content = Resources.Load<DungeonContent>("DungeonContent");
            if (content != null)
            {
                var list = content.itemCatalog != null ? content.itemCatalog.Where(i => i != null).ToList() : new List<ItemData>();
                var existingIds = new HashSet<string>(list.Select(i => i.itemID), StringComparer.OrdinalIgnoreCase);
                foreach (var kv in result)
                {
                    if (!existingIds.Contains(kv.Key))
                    {
                        list.Add(kv.Value);
                        existingIds.Add(kv.Key);
                    }
                }
                content.itemCatalog = list.ToArray();
                EditorUtility.SetDirty(content);
            }

            return result;
        }

        private static ItemData CreateOrUpdateItem(
            string id,
            string displayName,
            string desc,
            Sprite icon,
            ItemCategory category,
            ToolType toolType,
            int maxStack,
            int buyPrice,
            int sellPrice,
            ShopItemGroup group,
            bool cannotSell = false)
        {
            string path = $"{ItemsDataDir}/{id}.asset";
            var item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemData>();
                AssetDatabase.CreateAsset(item, path);
            }

            item.itemID = id;
            item.itemName = displayName;
            item.description = desc;
            item.icon = icon;
            item.itemCategory = category;
            item.toolType = toolType;
            item.maxStack = maxStack;

            var so = new SerializedObject(item);
            so.FindProperty("buyPrice").intValue = buyPrice;
            so.FindProperty("sellPrice").intValue = sellPrice;
            so.FindProperty("cannotSell").boolValue = cannotSell;
            so.FindProperty("shopGroup").enumValueIndex = (int)group;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(item);
            return item;
        }

        private static void TuneToolDefinitionsForProgression()
        {
            // Ensure real gameplay power scaling on Hoe, Pickaxe, Axe across Basic(Wood) -> Copper -> Steel(Silver) -> Gold -> Iridium(Diamond)
            var db = Resources.Load<ToolUpgradeDatabase>("ToolUpgradeDatabase");
            if (db == null || db.tools == null) return;

            foreach (var td in db.tools)
            {
                if (td == null) continue;
                int power = td.tier switch
                {
                    EquipmentTier.Wood => 2,
                    EquipmentTier.Copper => 4,
                    EquipmentTier.Silver => 7,
                    EquipmentTier.Gold => 11,
                    EquipmentTier.Diamond => 16,
                    EquipmentTier.Crimson => 22,
                    _ => td.power
                };

                if (td.kind == EquipmentKind.Pickaxe || td.kind == EquipmentKind.Axe)
                {
                    td.power = Mathf.Max(td.power, power);
                    EditorUtility.SetDirty(td);
                }
                else if (td.kind == EquipmentKind.Hoe)
                {
                    td.power = Mathf.Max(td.power, power);
                    td.areaRadius = td.tier switch
                    {
                        EquipmentTier.Wood => 0,
                        EquipmentTier.Copper => 1,
                        EquipmentTier.Silver => 1,
                        EquipmentTier.Gold => 1,
                        EquipmentTier.Diamond => 2,
                        EquipmentTier.Crimson => 2,
                        _ => td.areaRadius
                    };
                    EditorUtility.SetDirty(td);
                }
            }
        }

        // =====================================================================
        // 5. SHOP CATALOGS & TOOL UPGRADE CONFIG
        // =====================================================================

        private static ShopCatalogData BuildGeneralMerchantCatalog(Sprite portrait, Dictionary<string, ItemData> created)
        {
            string path = $"{ResourcesShopDir}/GeneralMerchantCatalog.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalogData>(path);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<ShopCatalogData>();
                AssetDatabase.CreateAsset(catalog, path);
            }

            catalog.shopId = "general_merchant_abigail";
            catalog.shopTitle = "Cửa Hàng Nông Nghiệp Sigma";
            catalog.npcDisplayName = "Sigma";
            catalog.shopType = NPCShopType.GeneralMerchant;
            catalog.npcPortrait = portrait;
            catalog.enforceOperatingHours = false;
            catalog.openHour = 6;
            catalog.closeHour = 22;
            catalog.highValueConfirmThreshold = 200;

            catalog.greetingLine = "Chào bạn! Tôi là Sigma. Hôm nay bạn muốn mua hạt giống hay bán nông sản nào?";
            catalog.buySuccessLine = "Cảm ơn bạn đã ủng hộ! Chúc mùa vụ bội thu nhé.";
            catalog.sellSuccessLine = "Hàng chất lượng lắm! Tôi đã thanh toán đủ vàng cho bạn rồi.";
            catalog.insufficientFundsLine = "Bạn chưa đủ vàng để mua món này rồi!";
            catalog.inventoryFullLine = "Túi đồ của bạn đang đầy, hãy dọn trống một ô rồi mua nhé.";
            catalog.outOfSeasonLine = "Hạt giống này không trồng được ngoài trời trong mùa hiện tại!";

            catalog.products = new List<ShopCatalogEntry>();
            var content = Resources.Load<DungeonContent>("DungeonContent");

            // A. All 15 Seasonal Seeds (derived directly from DungeonContent.cropCatalog — zero hardcoding!)
            if (content != null && content.cropCatalog != null)
            {
                foreach (var crop in content.cropCatalog)
                {
                    if (crop == null || crop.seedItem == null) continue;
                    var seasons = new List<SeasonType>();
                    if (crop.growInSpring) seasons.Add(SeasonType.Spring);
                    if (crop.growInSummer) seasons.Add(SeasonType.Summer);
                    if (crop.growInAutumn) seasons.Add(SeasonType.Autumn);
                    if (crop.growInWinter) seasons.Add(SeasonType.Winter);

                    catalog.products.Add(new ShopCatalogEntry
                    {
                        item = crop.seedItem,
                        categoryOverride = ShopItemGroup.Seed,
                        buyPriceOverride = 0, // uses ItemData.BuyPrice
                        seasonRestricted = true,
                        allowedSeasons = seasons.ToArray(),
                        active = true
                    });
                }
            }

            // B. Saplings
            AddProduct(catalog, created["sapling_cherry"], ShopItemGroup.Sapling, false);
            AddProduct(catalog, created["sapling_apple"], ShopItemGroup.Sapling, false);
            AddProduct(catalog, created["sapling_peach"], ShopItemGroup.Sapling, false);

            // C. Selected Crops available to buy back / stock
            if (content != null)
            {
                foreach (string cropId in new[] { "parsnip", "carrot", "potato", "wheat", "sunflower", "pumpkin" })
                {
                    var item = content.FindItem(cropId);
                    if (item != null) AddProduct(catalog, item, item.ResolveShopGroup(), false);
                }

                // D. Resources
                foreach (string resId in new[] { "snowhex_wood", "snowhex_fibre", "snowhex_soil", "snowhex_sand", "dungeon_cave_stone" })
                {
                    var item = content.FindItem(resId);
                    if (item != null) AddProduct(catalog, item, ShopItemGroup.Resource, false);
                }

                // E. Other agricultural support items
                AddProduct(catalog, created["fertilizer_basic"], ShopItemGroup.Other, false);
                AddProduct(catalog, created["speed_gro"], ShopItemGroup.Other, false);
                if (content.ration != null)
                    AddProduct(catalog, content.ration, ShopItemGroup.Food, false);
            }

            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        private static ShopCatalogData BuildBlacksmithMineralCatalog(Sprite portrait, Dictionary<string, ItemData> created)
        {
            string path = $"{ResourcesShopDir}/BlacksmithMineralCatalog.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalogData>(path);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<ShopCatalogData>();
                AssetDatabase.CreateAsset(catalog, path);
            }

            catalog.shopId = "blacksmith_minerals_sandy";
            catalog.shopTitle = "Khoáng Sản — Cô gái bán than!";
            catalog.npcDisplayName = "Cô gái bán than!";
            catalog.shopType = NPCShopType.BlacksmithMinerals;
            catalog.npcPortrait = portrait;
            catalog.enforceOperatingHours = false;
            catalog.openHour = 6;
            catalog.closeHour = 22;
            catalog.highValueConfirmThreshold = 300;

            catalog.greetingLine = "Lò than luôn đỏ lửa! Tôi có bán quặng, khoáng sản, thỏi kim loại và thu mua mọi khoáng sản bạn đào được.";
            catalog.buySuccessLine = "Nguyên liệu chuẩn lò rèn đấy! Chúc bạn rèn được trang bị ưng ý.";
            catalog.sellSuccessLine = "Quặng rất tốt! Tôi đã trả đủ vàng cho bạn.";
            catalog.insufficientFundsLine = "Bạn chưa đủ vàng để mua khoáng sản này.";
            catalog.inventoryFullLine = "Túi đồ của bạn đã đầy rồi!";
            catalog.cannotSellLine = "Tôi là thợ rèn — chỉ thu mua quặng, khoáng sản và thỏi kim loại thôi!";

            catalog.products = new List<ShopCatalogEntry>();
            var content = Resources.Load<DungeonContent>("DungeonContent");

            // ONLY Ores, Minerals, and Metal Bars!
            if (content != null)
            {
                foreach (string id in new[]
                {
                    "dungeon_cave_stone",
                    "overhaul_coal",
                    "snowhex_copper_ore",
                    "snowhex_silver_ore",
                    "overhaul_quartz",
                    "snowhex_gold_ore",
                    "snowhex_diamond_ore",
                    "overhaul_gem",
                    "snowhex_crimson_ore"
                })
                {
                    var item = content.FindItem(id);
                    if (item != null)
                        AddProduct(catalog, item, item.ResolveShopGroup(), false);
                }
            }

            AddProduct(catalog, created["bar_copper"], ShopItemGroup.MetalBar, false);
            AddProduct(catalog, created["bar_iron"], ShopItemGroup.MetalBar, false);
            AddProduct(catalog, created["bar_gold"], ShopItemGroup.MetalBar, false);
            AddProduct(catalog, created["bar_iridium"], ShopItemGroup.MetalBar, false);

            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        private static void AddProduct(ShopCatalogData catalog, ItemData item, ShopItemGroup group, bool seasonRestricted)
        {
            if (catalog == null || item == null) return;
            if (catalog.products.Any(p => p != null && p.item == item)) return;
            catalog.products.Add(new ShopCatalogEntry
            {
                item = item,
                categoryOverride = group,
                buyPriceOverride = 0,
                seasonRestricted = seasonRestricted,
                active = true
            });
        }

        private static ToolUpgradeConfig BuildToolUpgradeConfig(Sprite portrait, StardewShopSprites sprites, Dictionary<string, ItemData> created)
        {
            string path = $"{ResourcesShopDir}/ToolUpgradeConfig.asset";
            var cfg = AssetDatabase.LoadAssetAtPath<ToolUpgradeConfig>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<ToolUpgradeConfig>();
                AssetDatabase.CreateAsset(cfg, path);
            }

            cfg.blacksmithName = "Cô gái bán than!";
            cfg.shopTitle = "Lò Rèn — Cô gái bán than!";
            cfg.npcPortrait = portrait;

            // Stardew Valley Upgrade Table: 5 bars + 2,000 / 5,000 / 10,000 / 25,000G (Trash Can: 1,000 / 2,500 / 5,000 / 12,500G), 2 in-game days
            cfg.steps = new List<ToolUpgradeStepConfig>
            {
                new ToolUpgradeStepConfig
                {
                    fromTier = ToolUpgradeTier.Basic,
                    toTier = ToolUpgradeTier.Copper,
                    requiredMaterial = created["bar_copper"],
                    materialCount = 5,
                    goldCost = 2000,
                    trashCanGoldCost = 1000,
                    durationDays = 2
                },
                new ToolUpgradeStepConfig
                {
                    fromTier = ToolUpgradeTier.Copper,
                    toTier = ToolUpgradeTier.Steel,
                    requiredMaterial = created["bar_iron"],
                    materialCount = 5,
                    goldCost = 5000,
                    trashCanGoldCost = 2500,
                    durationDays = 2
                },
                new ToolUpgradeStepConfig
                {
                    fromTier = ToolUpgradeTier.Steel,
                    toTier = ToolUpgradeTier.Gold,
                    requiredMaterial = created["bar_gold"],
                    materialCount = 5,
                    goldCost = 10000,
                    trashCanGoldCost = 5000,
                    durationDays = 2
                },
                new ToolUpgradeStepConfig
                {
                    fromTier = ToolUpgradeTier.Gold,
                    toTier = ToolUpgradeTier.Iridium,
                    requiredMaterial = created["bar_iridium"],
                    materialCount = 5,
                    goldCost = 25000,
                    trashCanGoldCost = 12500,
                    durationDays = 2
                }
            };

            var content = Resources.Load<DungeonContent>("DungeonContent");
            ItemData Find(string id) => content != null ? content.FindItem(id) : null;

            cfg.toolLines = new List<ToolUpgradeLine>
            {
                new ToolUpgradeLine
                {
                    toolType = UpgradeableToolType.Hoe,
                    baseVietnameseName = "Cuốc",
                    tierItems = new[]
                    {
                        Find("snowhex_wood_hoe"),
                        Find("snowhex_copper_hoe"),
                        Find("snowhex_silver_hoe"),
                        Find("snowhex_gold_hoe"),
                        Find("snowhex_diamond_hoe")
                    },
                    legacyBasicIds = new[] { "hue" }
                },
                new ToolUpgradeLine
                {
                    toolType = UpgradeableToolType.WateringCan,
                    baseVietnameseName = "Bình tưới",
                    tierItems = new[]
                    {
                        Find("watering_can"),
                        created["watering_can_copper"],
                        created["watering_can_steel"],
                        created["watering_can_gold"],
                        created["watering_can_iridium"]
                    }
                },
                new ToolUpgradeLine
                {
                    toolType = UpgradeableToolType.Pickaxe,
                    baseVietnameseName = "Cúp",
                    tierItems = new[]
                    {
                        Find("snowhex_wood_pickaxe"),
                        Find("snowhex_copper_pickaxe"),
                        Find("snowhex_silver_pickaxe"),
                        Find("snowhex_gold_pickaxe"),
                        Find("snowhex_diamond_pickaxe")
                    }
                },
                new ToolUpgradeLine
                {
                    toolType = UpgradeableToolType.Axe,
                    baseVietnameseName = "Rìu",
                    tierItems = new[]
                    {
                        Find("snowhex_wood_axe"),
                        Find("snowhex_copper_axe"),
                        Find("snowhex_silver_axe"),
                        Find("snowhex_gold_axe"),
                        Find("snowhex_diamond_axe")
                    }
                },
                new ToolUpgradeLine
                {
                    toolType = UpgradeableToolType.Shovel,
                    baseVietnameseName = "Xẻng",
                    tierItems = new[]
                    {
                        Find("snowhex_wood_shovel"),
                        Find("snowhex_copper_shovel"),
                        Find("snowhex_silver_shovel"),
                        Find("snowhex_gold_shovel"),
                        Find("snowhex_diamond_shovel")
                    }
                },
                new ToolUpgradeLine
                {
                    toolType = UpgradeableToolType.Scythe,
                    baseVietnameseName = "Liềm",
                    tierItems = new[]
                    {
                        Find("snowhex_wood_scythe"),
                        Find("snowhex_copper_scythe"),
                        Find("snowhex_silver_scythe"),
                        Find("snowhex_gold_scythe"),
                        Find("snowhex_diamond_scythe")
                    }
                },
                new ToolUpgradeLine
                {
                    toolType = UpgradeableToolType.TrashCan,
                    baseVietnameseName = "Thùng rác",
                    tierItems = new ItemData[5],
                    tierIcons = sprites != null ? (Sprite[])sprites.trashCanIcons.Clone() : new Sprite[5]
                }
            };

            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        // =====================================================================
        // 6. SCENE INTEGRATION (Vung1.unity) & PREFAB EXPORT
        // =====================================================================

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            if (c == null) c = go.AddComponent<T>();
            return c;
        }

        private static void IntegrateNpcsIntoVung1(
            Sprite abigailIdleDown, AnimatorController abigailCtrl, ShopCatalogData merchantCatalog,
            Sprite sandyIdleDown, AnimatorController sandyCtrl, ToolUpgradeConfig upgradeConfig, ShopCatalogData mineralCatalog)
        {
            var scene = EditorSceneManager.OpenScene(Vung1ScenePath, OpenSceneMode.Single);

            // --- NPC 1: General Merchant (Abigail) ---
            var merchantGo = GameObject.Find("NPC");
            if (merchantGo == null)
            {
                merchantGo = new GameObject("NPC");
            }

            merchantGo.transform.position = new Vector3(23.3f, -2.6f, 0f);

            var mSr = GetOrAdd<SpriteRenderer>(merchantGo);
            mSr.drawMode = SpriteDrawMode.Simple;
            mSr.sprite = abigailIdleDown;
            mSr.sortingLayerName = "NguoiChoi";
            mSr.sortingOrder = 0;
            merchantGo.transform.localScale = Vector3.one; // Set AFTER drawMode=Simple so Unity never keeps legacy tiled scale!
            EditorUtility.SetDirty(mSr);
            if (PrefabUtility.IsPartOfPrefabInstance(mSr)) PrefabUtility.RecordPrefabInstancePropertyModifications(mSr);

            var mAnim = GetOrAdd<Animator>(merchantGo);
            mAnim.runtimeAnimatorController = abigailCtrl;

            var mRb = GetOrAdd<Rigidbody2D>(merchantGo);
            mRb.bodyType = RigidbodyType2D.Dynamic;
            mRb.gravityScale = 0f;
            mRb.freezeRotation = true;
            mRb.mass = 100f; // Player cannot shove NPC out of position

            var mBox = GetOrAdd<BoxCollider2D>(merchantGo);
            mBox.isTrigger = false;
            mBox.size = new Vector2(0.50f, 0.36f);
            mBox.offset = new Vector2(0f, 0.18f);

            // Disable legacy NPCInteraction so pressing [E] cleanly opens the new Stardew General Merchant UI without double triggers
            var legacyInteract = merchantGo.GetComponent<NPCInteraction>();
            if (legacyInteract != null) legacyInteract.enabled = false;

            var mSg = GetOrAdd<SortingGroup>(merchantGo);
            mSg.sortingLayerName = "NguoiChoi";
            GetOrAdd<WorldDepthSorting>(merchantGo);

            // Configure WanderArea cleanly around Merchant's plaza spot (doesn't overlap trees or Blacksmith!)
            var mWanderGo = GameObject.Find("NPC_WanderArea");
            if (mWanderGo != null)
            {
                mWanderGo.transform.position = new Vector3(23.3f, -2.8f, 0f);
                var wb = mWanderGo.GetComponent<BoxCollider2D>();
                if (wb != null) { wb.isTrigger = true; wb.size = new Vector2(2.2f, 1.4f); }
            }
            var mNpcCtrl = GetOrAdd<NPCController>(merchantGo);
            SetNpcControllerFields(mNpcCtrl, mWanderGo != null ? mWanderGo.GetComponent<BoxCollider2D>() : null, mAnim, moveSpeed: 1.15f);

            var merchantCtrl = GetOrAdd<MerchantNPCController>(merchantGo);
            merchantCtrl.shopCatalog = merchantCatalog;
            merchantCtrl.interactRange = 2.35f;
            merchantCtrl.promptLabel = "[E] Sigma";
            EditorUtility.SetDirty(merchantGo);

            // --- NPC 2: Blacksmith (Sandy) ---
            var workshop = GameObject.Find("SnowHex workshop");
            var smithGo = GameObject.Find("SnowHex workshop/SnowHex Blacksmith");
            if (smithGo == null) smithGo = GameObject.Find("SnowHex Blacksmith");
            if (smithGo == null)
            {
                smithGo = new GameObject("SnowHex Blacksmith");
                if (workshop != null) smithGo.transform.SetParent(workshop.transform, true);
            }

            smithGo.transform.position = new Vector3(27.3f, -2.6f, 0f);
            smithGo.transform.localScale = Vector3.one; // Exact 1:1 pixel ratio at 24 PPU (no stretching!)

            var sSr = GetOrAdd<SpriteRenderer>(smithGo);
            sSr.drawMode = SpriteDrawMode.Simple;
            sSr.sprite = sandyIdleDown;
            sSr.sortingLayerName = "NguoiChoi";
            sSr.sortingOrder = 0;
            EditorUtility.SetDirty(sSr);
            if (PrefabUtility.IsPartOfPrefabInstance(sSr)) PrefabUtility.RecordPrefabInstancePropertyModifications(sSr);

            var sAnim = GetOrAdd<Animator>(smithGo);
            sAnim.runtimeAnimatorController = sandyCtrl;

            var sRb = GetOrAdd<Rigidbody2D>(smithGo);
            sRb.bodyType = RigidbodyType2D.Dynamic;
            sRb.gravityScale = 0f;
            sRb.freezeRotation = true;
            sRb.mass = 100f;

            var sBox = GetOrAdd<BoxCollider2D>(smithGo);
            sBox.isTrigger = false;
            sBox.size = new Vector2(0.50f, 0.36f);
            sBox.offset = new Vector2(0f, 0.18f);

            // Disable legacy BlacksmithStation & hide old clunky overhead text child
            var legacyBs = smithGo.GetComponent<BlacksmithStation>();
            if (legacyBs != null) legacyBs.enabled = false;
            var oldNameChild = smithGo.transform.Find("Blacksmith name");
            if (oldNameChild != null) oldNameChild.gameObject.SetActive(false);

            var sSg = GetOrAdd<SortingGroup>(smithGo);
            sSg.sortingLayerName = "NguoiChoi";
            GetOrAdd<WorldDepthSorting>(smithGo);

            // Dedicated WanderArea for Blacksmith cleanly separated on east side of plaza
            var sWanderGo = GameObject.Find("Blacksmith_WanderArea");
            if (sWanderGo == null)
            {
                sWanderGo = new GameObject("Blacksmith_WanderArea", typeof(BoxCollider2D));
                if (workshop != null) sWanderGo.transform.SetParent(workshop.transform, true);
            }
            sWanderGo.transform.position = new Vector3(27.3f, -2.8f, 0f);
            var swb = GetOrAdd<BoxCollider2D>(sWanderGo);
            swb.isTrigger = true;
            swb.size = new Vector2(2.2f, 1.4f);

            var sNpcCtrl = GetOrAdd<NPCController>(smithGo);
            SetNpcControllerFields(sNpcCtrl, swb, sAnim, moveSpeed: 1.05f);

            var smithCtrl = GetOrAdd<BlacksmithNPCController>(smithGo);
            smithCtrl.upgradeConfig = upgradeConfig;
            smithCtrl.mineralCatalog = mineralCatalog;
            smithCtrl.interactRange = 2.35f;
            EditorUtility.SetDirty(smithGo);

            // Save reusable Prefabs
            PrefabUtility.SaveAsPrefabAsset(merchantGo, $"{PrefabsNpcDir}/GeneralMerchant_Abigail.prefab");
            PrefabUtility.SaveAsPrefabAsset(smithGo, $"{PrefabsNpcDir}/Blacksmith_Sandy.prefab");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void SetNpcControllerFields(NPCController ctrl, BoxCollider2D wander, Animator anim, float moveSpeed)
        {
            var so = new SerializedObject(ctrl);
            so.FindProperty("moveSpeed").floatValue = moveSpeed;
            so.FindProperty("wanderArea").objectReferenceValue = wander;
            so.FindProperty("minWaitTime").floatValue = 2.2f;
            so.FindProperty("maxWaitTime").floatValue = 4.5f;
            so.FindProperty("arriveDistance").floatValue = 0.15f;
            so.FindProperty("animator").objectReferenceValue = anim;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // =====================================================================
        // TEXTURE HELPERS
        // =====================================================================

        private static Texture2D LoadRawTexture(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException($"Missing texture: {path}");
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(File.ReadAllBytes(path)))
            {
                UnityEngine.Object.DestroyImmediate(tex);
                throw new InvalidOperationException($"Failed to decode PNG: {path}");
            }
            return tex;
        }

        private static Texture2D CopyRectToTex(Texture2D src, int x, int topY, int w, int h)
        {
            int botY = src.height - topY - h;
            var dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
            dst.SetPixels(src.GetPixels(x, botY, w, h));
            dst.Apply();
            return dst;
        }

        private static void ExtractRect(Texture2D src, string dir, string fileName, int x, int topY, int w, int h)
        {
            var tex = CopyRectToTex(src, x, topY, w, h);
            SavePng(tex, dir, fileName);
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void SavePng(Texture2D tex, string dir, string fileName)
        {
            File.WriteAllBytes($"{dir}/{fileName}.png", tex.EncodeToPNG());
        }

        private static Sprite LoadSprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
