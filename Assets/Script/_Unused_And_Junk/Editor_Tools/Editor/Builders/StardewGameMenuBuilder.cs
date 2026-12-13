using System;
using System.IO;
using FarmGame.MenuSystem;
using FarmGame.Skills;
using UnityEditor;
using UnityEngine;

namespace FarmGame.EditorTools
{
    /// <summary>
    /// Idempotent Unity Editor builder for the Unified Stardew Valley Inventory, Skills & Pause Menu System:
    /// - Extracts pixel-exact, FilterMode.Point, uncompressed sprites directly from Assets/Titemap/Stardew valley
    ///   (Maps/MenuTiles..png, LooseSprites/Cursors..png, LooseSprites/daybg..png, LooseSprites/hoverBox..png,
    ///    LooseSprites/map..png, TileSheets/BuffsIcons..png)
    /// - Generates & populates Assets/Resources/MenuSystem/StardewMenuSprites.asset
    /// - Generates & populates Assets/Resources/Skills/SkillSystemConfig.asset with full EXP, Passive Bonus,
    ///   and Level 5 / Level 10 Specialization definitions wired to authentic Stardew BuffsIcons sprites.
    /// </summary>
    public static class StardewGameMenuBuilder
    {
        private const string MenuTilesPath = "Assets/Titemap/Stardew valley/Maps/MenuTiles..png";
        private const string CursorsPath = "Assets/Titemap/Stardew valley/LooseSprites/Cursors..png";
        private const string DayBgPath = "Assets/Titemap/Stardew valley/LooseSprites/daybg..png";
        private const string HoverBoxPath = "Assets/Titemap/Stardew valley/LooseSprites/hoverBox..png";
        private const string MapPath = "Assets/Titemap/Stardew valley/LooseSprites/map..png";
        private const string BuffsIconsPath = "Assets/Titemap/Stardew valley/TileSheets/BuffsIcons..png";

        private const string OutputArtFolder = "Assets/Art/StardewMenu";
        private const string MenuResourcesFolder = "Assets/Resources/MenuSystem";
        private const string SkillResourcesFolder = "Assets/Resources/Skills";
        private const string SpritesAssetPath = MenuResourcesFolder + "/StardewMenuSprites.asset";
        private const string SkillConfigAssetPath = SkillResourcesFolder + "/SkillSystemConfig.asset";

        [MenuItem("Tools/Farm Game/Build Stardew Game Menu & Skill System")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[StardewGameMenuBuilder] Stop Play Mode before running builder.");
                return;
            }

            Directory.CreateDirectory(OutputArtFolder);
            Directory.CreateDirectory(MenuResourcesFolder);
            Directory.CreateDirectory(SkillResourcesFolder);

            ExtractFromMenuTiles();
            ExtractFromCursors();
            ExtractFromBuffsIcons();
            CopyStandaloneTextures();

            AssetDatabase.Refresh();
            ConfigureSpriteImporters();

            var spritesCatalog = BuildOrUpdateSpritesCatalog();
            BuildOrUpdateSkillConfig(spritesCatalog);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[StardewGameMenuBuilder] Stardew Menu Sprites & Skill System Config built successfully!");
        }

        private static Texture2D LoadRawTexture(string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException($"Missing Stardew asset: {path}");
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(File.ReadAllBytes(path)))
            {
                UnityEngine.Object.DestroyImmediate(tex);
                throw new InvalidOperationException($"Failed to decode PNG: {path}");
            }
            return tex;
        }

        private static void ExtractFromMenuTiles()
        {
            var src = LoadRawTexture(MenuTilesPath);
            try
            {
                // 1. Compose seamless 160x160 Stardew Menu Window 9-slice (trimmed of 16px outer transparent margin!)
                var winFull = new Texture2D(192, 192, TextureFormat.RGBA32, false);
                winFull.SetPixels(new Color[192 * 192]);

                // Warm cream/peach interior fill sampled from tile (1,2)
                Color creamFill = GetTilePixel(src, 1, 2, 32, 32);
                for (int y = 24; y < 168; y++)
                    for (int x = 24; x < 168; x++)
                        winFull.SetPixel(x, y, creamFill);

                // Blit 8 wooden frame tiles over seamless uniform cream interior
                BlitMenuTile(src, 0, 0, winFull, 0, 2);   // Top-Left
                BlitMenuTile(src, 2, 0, winFull, 1, 2);   // Top-Mid
                BlitMenuTile(src, 3, 0, winFull, 2, 2);   // Top-Right
                BlitMenuTile(src, 0, 2, winFull, 0, 1);   // Mid-Left
                BlitMenuTile(src, 3, 2, winFull, 2, 1);   // Mid-Right
                BlitMenuTile(src, 0, 3, winFull, 0, 0);   // Bottom-Left
                BlitMenuTile(src, 2, 3, winFull, 1, 0);   // Bottom-Mid
                BlitMenuTile(src, 3, 3, winFull, 2, 0);   // Bottom-Right
                winFull.Apply();

                // Trim exact 16px outer transparent margin so top tabs & borders snap pixel-flush with ZERO gap!
                var winTrimmed = new Texture2D(160, 160, TextureFormat.RGBA32, false);
                winTrimmed.SetPixels(winFull.GetPixels(16, 16, 160, 160));
                winTrimmed.Apply();
                SavePng(winTrimmed, "StardewMenuWindow");
                UnityEngine.Object.DestroyImmediate(winTrimmed);
                UnityEngine.Object.DestroyImmediate(winFull);

                // 2. Compose 168x32 Horizontal Wooden Divider Bar (trimmed of 12px horizontal transparent margins!)
                var divFull = new Texture2D(192, 32, TextureFormat.RGBA32, false);
                BlitSubRect(src, 0 * 64, 1 * 64 + 16, 64, 32, divFull, 0, 0);
                BlitSubRect(src, 2 * 64, 1 * 64 + 16, 64, 32, divFull, 64, 0);
                BlitSubRect(src, 3 * 64, 1 * 64 + 16, 64, 32, divFull, 128, 0);
                divFull.Apply();

                var divTrimmed = new Texture2D(168, 32, TextureFormat.RGBA32, false);
                divTrimmed.SetPixels(divFull.GetPixels(12, 0, 168, 32));
                divTrimmed.Apply();
                SavePng(divTrimmed, "StardewMenuDividerH");
                UnityEngine.Object.DestroyImmediate(divTrimmed);
                UnityEngine.Object.DestroyImmediate(divFull);

                // 3. Individual 64x64 MenuTiles sprites
                ExtractRect(src, "StardewPortraitFrame", 0 * 64, 4 * 64, 64, 64);
                ExtractRect(src, "StardewItemSlot", 0 * 64, 5 * 64, 64, 64);
                ExtractRect(src, "StardewItemSlotSelected", 0 * 64, 14 * 64, 64, 64);
                ExtractRect(src, "StardewItemSlotLocked", 1 * 64, 14 * 64, 64, 64);
                ExtractRect(src, "EquipBoots", 0 * 64, 10 * 64, 64, 64);
                ExtractRect(src, "EquipRing", 1 * 64, 10 * 64, 64, 64);
                ExtractRect(src, "EquipHat", 2 * 64, 10 * 64, 64, 64);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(src);
            }
        }

        private static void ExtractFromCursors()
        {
            var src = LoadRawTexture(CursorsPath);
            try
            {
                // 8 Top Navigation Tabs (16x16 at y=368)
                ExtractRect(src, "Tab_Inventory", 0, 368, 16, 16);
                ExtractRect(src, "Tab_SkillsBlank", 16, 368, 16, 16);
                ExtractRect(src, "Tab_Social", 32, 368, 16, 16);
                ExtractRect(src, "Tab_Map", 48, 368, 16, 16);
                ExtractRect(src, "Tab_Crafting", 64, 368, 16, 16);
                ExtractRect(src, "Tab_Collections", 80, 368, 16, 16);
                ExtractRect(src, "Tab_Settings", 96, 368, 16, 16);
                ExtractRect(src, "Tab_Exit", 112, 368, 16, 16);

                // 5 Skill Icons (10x10 at y=428)
                ExtractRect(src, "Skill_Farming", 10, 428, 10, 10);
                ExtractRect(src, "Skill_Fishing", 20, 428, 10, 10);
                ExtractRect(src, "Skill_Mining", 30, 428, 10, 10);
                ExtractRect(src, "Skill_Foraging", 60, 428, 10, 10);
                ExtractRect(src, "Skill_Combat", 120, 428, 10, 10);

                // 4 Skill Level Pips (y=338)
                ExtractRect(src, "Pip_SmallEmpty", 129, 338, 7, 9);
                ExtractRect(src, "Pip_SmallFilled", 137, 338, 7, 9);
                ExtractRect(src, "Pip_BigEmpty", 145, 338, 13, 9);
                ExtractRect(src, "Pip_BigFilled", 159, 338, 13, 9);

                // Controls, Badges & 9-slice Frames
                ExtractRect(src, "TrashCan", 669, 258, 19, 28);
                ExtractRect(src, "CloseButton", 337, 494, 12, 12);
                ExtractRect(src, "OkButton", 128, 256, 64, 64);
                ExtractRect(src, "CancelButton", 192, 256, 64, 64);
                ExtractRect(src, "LevelUpBanner", 363, 79, 58, 30);
                ExtractRect(src, "GoldStar", 192, 128, 64, 64);
                ExtractRect(src, "SmallGoldStar", 294, 392, 16, 16);
                ExtractRect(src, "StardewWoodFrame9Slice", 384, 373, 18, 18);
                ExtractRect(src, "StardewInset9Slice", 384, 396, 15, 15);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(src);
            }
        }

        private static void ExtractFromBuffsIcons()
        {
            var src = LoadRawTexture(BuffsIconsPath);
            try
            {
                // Row 0 (y=0, 16x16 each)
                ExtractRect(src, "Buff_Farming", 0 * 16, 0, 16, 16);
                ExtractRect(src, "Buff_Fishing", 1 * 16, 0, 16, 16);
                ExtractRect(src, "Buff_Mining", 2 * 16, 0, 16, 16);
                ExtractRect(src, "Buff_Coin", 4 * 16, 0, 16, 16);
                ExtractRect(src, "Buff_GreenThumb", 5 * 16, 0, 16, 16);
                ExtractRect(src, "Buff_Magnet", 8 * 16, 0, 16, 16);
                ExtractRect(src, "Buff_Speed", 9 * 16, 0, 16, 16);
                ExtractRect(src, "Buff_Berserker", 11 * 16, 0, 16, 16);

                // Row 1 (y=16, 16x16 each)
                ExtractRect(src, "Buff_MasterCultivator", 4 * 16, 16, 16, 16);
                ExtractRect(src, "Buff_Geologist", 5 * 16, 16, 16, 16);
                ExtractRect(src, "Buff_Warrior", 8 * 16, 16, 16, 16);
                ExtractRect(src, "Buff_GoldenStar", 9 * 16, 16, 16, 16);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(src);
            }
        }

        private static void CopyStandaloneTextures()
        {
            if (File.Exists(DayBgPath))
                File.Copy(DayBgPath, $"{OutputArtFolder}/StardewPortraitBg.png", overwrite: true);
            if (File.Exists(HoverBoxPath))
                File.Copy(HoverBoxPath, $"{OutputArtFolder}/StardewTooltipBox9Slice.png", overwrite: true);
            if (File.Exists(MapPath))
                File.Copy(MapPath, $"{OutputArtFolder}/StardewWorldMap.png", overwrite: true);
        }

        private static void ConfigureSpriteImporters()
        {
            foreach (string png in Directory.GetFiles(OutputArtFolder, "*.png"))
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
                if (file == "StardewMenuWindow" || file == "StardewMenuDividerH")
                {
                    // 100 PPU for direct 1:1 UI pixel sizing on 1920x1080 CanvasScaler
                    imp.spritePixelsPerUnit = 100f;
                }
                imp.spriteBorder = file switch
                {
                    "StardewMenuWindow" => new Vector4(28, 28, 28, 28),
                    "StardewMenuDividerH" => new Vector4(28, 0, 28, 0),
                    "StardewPortraitFrame" => new Vector4(16, 16, 16, 16),
                    "StardewWoodFrame9Slice" => new Vector4(4, 4, 5, 6),
                    "StardewInset9Slice" => new Vector4(5, 5, 5, 5),
                    "StardewTooltipBox9Slice" => new Vector4(16, 16, 16, 16),
                    _ => Vector4.zero
                };

                imp.SaveAndReimport();
            }
        }

        private static StardewMenuSprites BuildOrUpdateSpritesCatalog()
        {
            var cat = AssetDatabase.LoadAssetAtPath<StardewMenuSprites>(SpritesAssetPath);
            if (cat == null)
            {
                cat = ScriptableObject.CreateInstance<StardewMenuSprites>();
                AssetDatabase.CreateAsset(cat, SpritesAssetPath);
            }

            cat.menuWindow9Slice = LoadSprite("StardewMenuWindow");
            cat.menuDividerH = LoadSprite("StardewMenuDividerH");
            cat.menuInset9Slice = LoadSprite("StardewInset9Slice");
            cat.woodFrame9Slice = LoadSprite("StardewWoodFrame9Slice");
            cat.tooltipBox9Slice = LoadSprite("StardewTooltipBox9Slice");
            cat.portraitFrame9Slice = LoadSprite("StardewPortraitFrame");

            cat.itemSlotNormal = LoadSprite("StardewItemSlot");
            cat.itemSlotSelected = LoadSprite("StardewItemSlotSelected");
            cat.itemSlotLocked = LoadSprite("StardewItemSlotLocked");
            cat.trashCan = LoadSprite("TrashCan");
            cat.closeButton = LoadSprite("CloseButton");
            cat.okButton = LoadSprite("OkButton");
            cat.cancelButton = LoadSprite("CancelButton");

            cat.portraitBackground = LoadSprite("StardewPortraitBg");
            cat.equipHatIcon = LoadSprite("EquipHat");
            cat.equipBootsIcon = LoadSprite("EquipBoots");
            cat.equipRingIcon = LoadSprite("EquipRing");

            cat.tabInventory = LoadSprite("Tab_Inventory");
            cat.tabSkillsBlank = LoadSprite("Tab_SkillsBlank");
            cat.tabSocial = LoadSprite("Tab_Social");
            cat.tabMap = LoadSprite("Tab_Map");
            cat.tabCrafting = LoadSprite("Tab_Crafting");
            cat.tabCollections = LoadSprite("Tab_Collections");
            cat.tabSettings = LoadSprite("Tab_Settings");
            cat.tabExit = LoadSprite("Tab_Exit");

            cat.skillFarming = LoadSprite("Skill_Farming");
            cat.skillMining = LoadSprite("Skill_Mining");
            cat.skillForaging = LoadSprite("Skill_Foraging");
            cat.skillFishing = LoadSprite("Skill_Fishing");
            cat.skillCombat = LoadSprite("Skill_Combat");

            cat.pipSmallEmpty = LoadSprite("Pip_SmallEmpty");
            cat.pipSmallFilled = LoadSprite("Pip_SmallFilled");
            cat.pipBigEmpty = LoadSprite("Pip_BigEmpty");
            cat.pipBigFilled = LoadSprite("Pip_BigFilled");

            cat.levelUpBanner = LoadSprite("LevelUpBanner");
            cat.goldStar = LoadSprite("GoldStar");
            cat.smallGoldStar = LoadSprite("SmallGoldStar");
            cat.worldMapSprite = LoadSprite("StardewWorldMap");

            cat.buffFarming = LoadSprite("Buff_Farming");
            cat.buffMining = LoadSprite("Buff_Mining");
            cat.buffFishing = LoadSprite("Buff_Fishing");
            cat.buffCombat = LoadSprite("Buff_Warrior");
            cat.buffGreenThumb = LoadSprite("Buff_GreenThumb");
            cat.buffBountifulHarvest = LoadSprite("Buff_Coin");
            cat.buffMasterCultivator = LoadSprite("Buff_MasterCultivator");
            cat.buffGoldenHarvest = LoadSprite("Buff_GoldenStar");
            cat.buffExcavator = LoadSprite("Buff_Speed");
            cat.buffProspector = LoadSprite("Buff_Magnet");
            cat.buffMasterMiner = LoadSprite("Buff_Mining");
            cat.buffGeologist = LoadSprite("Buff_Geologist");
            cat.buffWarrior = LoadSprite("Buff_Warrior");
            cat.buffHunter = LoadSprite("Buff_Magnet");
            cat.buffBerserker = LoadSprite("Buff_Berserker");
            cat.buffTreasureHunter = LoadSprite("Buff_GoldenStar");

            EditorUtility.SetDirty(cat);
            return cat;
        }

        private static void BuildOrUpdateSkillConfig(StardewMenuSprites sprites)
        {
            var cfg = AssetDatabase.LoadAssetAtPath<SkillSystemConfig>(SkillConfigAssetPath);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<SkillSystemConfig>();
                cfg.PopulateDefaults();
                AssetDatabase.CreateAsset(cfg, SkillConfigAssetPath);
            }
            else
            {
                cfg.EnsurePopulated();
            }

            foreach (var def in cfg.skills)
            {
                if (def == null) continue;
                def.icon = sprites.GetSkillIcon(def.skill);
                def.badgeIcon = sprites.GetSkillBadge(def.skill);
                if (def.level5OptionA != null) def.level5OptionA.icon = sprites.GetSpecializationIcon(def.level5OptionA.id);
                if (def.level5OptionB != null) def.level5OptionB.icon = sprites.GetSpecializationIcon(def.level5OptionB.id);
                if (def.level10OptionA != null) def.level10OptionA.icon = sprites.GetSpecializationIcon(def.level10OptionA.id);
                if (def.level10OptionB != null) def.level10OptionB.icon = sprites.GetSpecializationIcon(def.level10OptionB.id);
            }

            var flowCfg = Resources.Load<GameFlowConfig>("MenuSystem/GameFlowConfig");
            if (flowCfg != null)
            {
                cfg.expGainClip = flowCfg.sfxClick;
                cfg.levelUpClip = flowCfg.sfxConfirm;
                cfg.specializationChosenClip = flowCfg.sfxSave;
            }

            EditorUtility.SetDirty(cfg);
        }

        private static Sprite LoadSprite(string name) =>
            AssetDatabase.LoadAssetAtPath<Sprite>($"{OutputArtFolder}/{name}.png");

        private static Color GetTilePixel(Texture2D src, int tileCol, int tileRowTopDown, int lx, int lyTopDown)
        {
            int sx = tileCol * 64 + lx;
            int sy = src.height - 1 - (tileRowTopDown * 64 + lyTopDown);
            return src.GetPixel(sx, sy);
        }

        private static void BlitMenuTile(Texture2D src, int tileCol, int tileRowTopDown, Texture2D dst, int dstCol, int dstRowBottomUp)
        {
            int srcX = tileCol * 64;
            int srcYBottomUp = src.height - (tileRowTopDown + 1) * 64;
            int dstX = dstCol * 64;
            int dstY = dstRowBottomUp * 64;
            for (int y = 0; y < 64; y++)
            {
                for (int x = 0; x < 64; x++)
                {
                    Color c = src.GetPixel(srcX + x, srcYBottomUp + y);
                    if (c.a > 0.05f)
                        dst.SetPixel(dstX + x, dstY + y, c);
                }
            }
        }

        private static void BlitSubRect(Texture2D src, int topLeftX, int topLeftY, int width, int height, Texture2D dst, int dstX, int dstY)
        {
            int bottomUpY = src.height - topLeftY - height;
            Color[] pixels = src.GetPixels(topLeftX, bottomUpY, width, height);
            dst.SetPixels(dstX, dstY, width, height, pixels);
        }

        private static void ExtractRect(Texture2D src, string name, int topLeftX, int topLeftY, int width, int height)
        {
            int bottomUpY = src.height - topLeftY - height;
            Color[] pixels = src.GetPixels(topLeftX, bottomUpY, width, height);
            var dst = new Texture2D(width, height, TextureFormat.RGBA32, false);
            dst.SetPixels(pixels);
            dst.Apply();
            SavePng(dst, name);
            UnityEngine.Object.DestroyImmediate(dst);
        }

        private static void SavePng(Texture2D tex, string name)
        {
            File.WriteAllBytes($"{OutputArtFolder}/{name}.png", tex.EncodeToPNG());
        }
    }
}
