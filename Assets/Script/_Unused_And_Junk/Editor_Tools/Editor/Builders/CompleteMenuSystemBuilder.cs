using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FarmGame.MenuSystem;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

namespace FarmGame.EditorTools
{
    /// <summary>
    /// Idempotent one-click Unity Editor automation configuring the complete Menu System:
    /// - Vietnamese Pixel TMP Font (GameFontVI from FarmPixel.ttf)
    /// - Cozy Harvest UI & Farmer Texture import settings
    /// - Procedural Cozy UI SFX WAV clips + GameAudioMixer (Master/Music/SFX/Ambient/UI)
    /// - GameFlowConfig & CharacterAppearanceDatabase ScriptableObjects
    /// - Animated MainMenu.unity scene using existing farm assets
    /// - Player.prefab CharacterAppearanceApplier integration
    /// - EditorBuildSettings with MainMenu.unity at Index 0
    /// </summary>
    public static class CompleteMenuSystemBuilder
    {
        private const string MenuResourcesFolder = "Assets/Resources/MenuSystem";
        private const string AudioUiFolder = "Assets/Audio/UI";
        private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
        private const string MainMenuArtFolder = "Assets/Art/MainMenu";
        private const string CozySpritesFolder = "Assets/Titemap/Cozy-Harvest-UI/unity/Bevelsmith/Cozy Harvest/Sprites";
        private const string CozyGodotKitFolder = "Assets/Titemap/Cozy-Harvest-UI/godot/ui_kit";
        private const string CozyGodotIconsFolder = "Assets/Titemap/Cozy-Harvest-UI/godot/ui/icons";
        private const string FarmerFolder = "Assets/Titemap/Farmer";

        [MenuItem("Tools/Farm Game/Setup Complete Menu System")]
        public static void SetupAll()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[CompleteMenuSystemBuilder] Stop Play Mode before running setup.");
                return;
            }

            Directory.CreateDirectory(MenuResourcesFolder);
            Directory.CreateDirectory(AudioUiFolder);
            Directory.CreateDirectory(MainMenuArtFolder);
            Directory.CreateDirectory("Assets/Scenes");

            ConfigureFarmerTextures();
            ConfigureCozyExtraSprites();
            GenerateMainMenuArtAssets();
            BuildVietnamesePixelFont();
            GenerateCozyUiAudioClips();
            var mixer = BuildOrLoadAudioMixer();
            var config = BuildOrUpdateGameFlowConfig(mixer);
            BuildOrUpdateAppearanceDatabase();
            EnsurePlayerPrefabApplier();
            BuildMainMenuScene(config);
            ConfigureBuildSettings();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[CompleteMenuSystemBuilder] Complete Menu System setup finished successfully!");
        }

        private static void ConfigureFarmerTextures()
        {
            string[] files =
            {
                "farmer_base..png", "farmer_girl_base..png",
                "hairstyles..png", "shirts..png", "hats..png",
                "accessories..png", "skinColors..png", "shoeColors..png"
            };
            foreach (string f in files)
            {
                string path = $"{FarmerFolder}/{f}";
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;
                bool changed = false;
                if (!imp.isReadable) { imp.isReadable = true; changed = true; }
                if (imp.filterMode != FilterMode.Point) { imp.filterMode = FilterMode.Point; changed = true; }
                if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
                if (imp.mipmapEnabled) { imp.mipmapEnabled = false; changed = true; }
                if (imp.npotScale != TextureImporterNPOTScale.None) { imp.npotScale = TextureImporterNPOTScale.None; changed = true; }
                if (changed) imp.SaveAndReimport();
            }
        }

        private static void ConfigureCozyExtraSprites()
        {
            string[] slicedButtons =
            {
                $"{CozyGodotKitFolder}/accent_button_normal.png",
                $"{CozyGodotKitFolder}/accent_button_hover.png",
                $"{CozyGodotKitFolder}/accent_button_pressed.png",
                $"{CozyGodotKitFolder}/danger_button_normal.png",
                $"{CozyGodotKitFolder}/danger_button_hover.png",
                $"{CozyGodotKitFolder}/danger_button_pressed.png"
            };
            foreach (string p in slicedButtons)
            {
                EnsureSpriteImport(p, new Vector4(4, 6, 4, 6));
            }

            string[] simpleIcons =
            {
                $"{CozyGodotKitFolder}/arrow_left.png",
                $"{CozyGodotKitFolder}/arrow_right.png",
                $"{CozyGodotKitFolder}/arrow_up.png",
                $"{CozyGodotKitFolder}/arrow_down.png",
                $"{CozyGodotIconsFolder}/coin.png"
            };
            foreach (string p in simpleIcons)
            {
                EnsureSpriteImport(p, Vector4.zero);
            }
        }

        private static void EnsureSpriteImport(string path, Vector4 border)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            bool changed = false;
            if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; changed = true; }
            if (imp.spriteImportMode != SpriteImportMode.Single) { imp.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (imp.filterMode != FilterMode.Point) { imp.filterMode = FilterMode.Point; changed = true; }
            if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
            if (imp.mipmapEnabled) { imp.mipmapEnabled = false; changed = true; }
            if (border != Vector4.zero && imp.spriteBorder != border) { imp.spriteBorder = border; changed = true; }
            if (changed) imp.SaveAndReimport();
        }

        private static void BuildVietnamesePixelFont()
        {
            const string fontAssetPath = "Assets/Resources/GameFontVI.asset";
            var sourceFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Resources/FarmPixel.ttf");
            if (sourceFont == null)
            {
                Debug.LogWarning("[CompleteMenuSystemBuilder] Assets/Resources/FarmPixel.ttf not found; skipping GameFontVI.");
                return;
            }

            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fontAssetPath);
            if (existing != null)
            {
                // Pre-warm Vietnamese charset if needed
                WarmVietnameseCharacters(existing);
                EditorUtility.SetDirty(existing);
                return;
            }

            var tmpFont = TMP_FontAsset.CreateFontAsset(
                sourceFont,
                samplingPointSize: 36,
                atlasPadding: 4,
                renderMode: GlyphRenderMode.SDFAA,
                atlasWidth: 1024,
                atlasHeight: 1024,
                atlasPopulationMode: AtlasPopulationMode.Dynamic,
                enableMultiAtlasSupport: true);

            if (tmpFont == null) return;
            tmpFont.name = "GameFontVI";
            AssetDatabase.CreateAsset(tmpFont, fontAssetPath);
            if (tmpFont.atlasTexture != null)
            {
                tmpFont.atlasTexture.name = "GameFontVI Atlas";
                AssetDatabase.AddObjectToAsset(tmpFont.atlasTexture, tmpFont);
            }
            if (tmpFont.material != null)
            {
                tmpFont.material.name = "GameFontVI Material";
                AssetDatabase.AddObjectToAsset(tmpFont.material, tmpFont);
            }

            // Add LiberationSans SDF fallback for any exotic symbols
            var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            if (fallback != null)
            {
                tmpFont.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
                if (!tmpFont.fallbackFontAssetTable.Contains(fallback))
                    tmpFont.fallbackFontAssetTable.Add(fallback);
            }

            WarmVietnameseCharacters(tmpFont);
            EditorUtility.SetDirty(tmpFont);
        }

        private static void WarmVietnameseCharacters(TMP_FontAsset fontAsset)
        {
            const string chars =
                " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
                "•·—–×…" +
                "àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđ" +
                "ÀÁẢÃẠĂẰẮẲẴẶÂẦẤẨẪẬÈÉẺẼẸÊỀẾỂỄỆÌÍỈĨỊÒÓỎÕỌÔỒỐỔỖỘƠỜỚỞỠỢÙÚỦŨỤƯỪỨỬỮỰỲÝỶỸỴĐ";
            fontAsset.TryAddCharacters(chars, out _);
        }

        private static void GenerateCozyUiAudioClips()
        {
            WriteCozyWav($"{AudioUiFolder}/ui_hover.wav", 0.045f, (t, d) => Mathf.Sin(2f * Mathf.PI * 660f * t) * (1f - t / d) * 0.25f);
            WriteCozyWav($"{AudioUiFolder}/ui_click.wav", 0.065f, (t, d) =>
            {
                float f = Mathf.Lerp(520f, 340f, t / d);
                return Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 40f) * 0.45f;
            });
            WriteCozyWav($"{AudioUiFolder}/ui_open.wav", 0.14f, (t, d) =>
            {
                float f = Mathf.Lerp(420f, 680f, t / d);
                return Mathf.Sin(2f * Mathf.PI * f * t) * (1f - t / d) * 0.35f;
            });
            WriteCozyWav($"{AudioUiFolder}/ui_close.wav", 0.13f, (t, d) =>
            {
                float f = Mathf.Lerp(580f, 340f, t / d);
                return Mathf.Sin(2f * Mathf.PI * f * t) * (1f - t / d) * 0.32f;
            });
            WriteCozyWav($"{AudioUiFolder}/ui_confirm.wav", 0.20f, (t, d) =>
            {
                float f = t < d * 0.45f ? 523.25f : 659.25f;
                return Mathf.Sin(2f * Mathf.PI * f * t) * (1f - t / d) * 0.38f;
            });
            WriteCozyWav($"{AudioUiFolder}/ui_cancel.wav", 0.16f, (t, d) =>
            {
                float f = t < d * 0.5f ? 440f : 330f;
                return Mathf.Sin(2f * Mathf.PI * f * t) * (1f - t / d) * 0.32f;
            });
            WriteCozyWav($"{AudioUiFolder}/ui_save.wav", 0.32f, (t, d) =>
            {
                float f = t < d * 0.33f ? 523.25f : (t < d * 0.66f ? 659.25f : 783.99f);
                return (Mathf.Sin(2f * Mathf.PI * f * t) + 0.25f * Mathf.Sin(4f * Mathf.PI * f * t)) * (1f - t / d) * 0.32f;
            });
            WriteCozyWav($"{AudioUiFolder}/ui_error.wav", 0.22f, (t, d) =>
            {
                float f = 190f + Mathf.Sin(t * 90f) * 18f;
                return Mathf.Clamp(Mathf.Sin(2f * Mathf.PI * f * t) * 1.4f, -1f, 1f) * (1f - t / d) * 0.30f;
            });
            AssetDatabase.Refresh();
        }

        private static void WriteCozyWav(string assetPath, float durationSeconds, Func<float, float, float> sampleFunc)
        {
            if (File.Exists(assetPath)) return;
            const int sampleRate = 22050;
            int samples = Mathf.Max(64, Mathf.RoundToInt(sampleRate * durationSeconds));
            using var fs = new FileStream(assetPath, FileMode.Create, FileAccess.Write);
            using var bw = new BinaryWriter(fs);

            int dataBytes = samples * 2;
            bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + dataBytes);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1); // PCM
            bw.Write((short)1); // Mono
            bw.Write(sampleRate);
            bw.Write(sampleRate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            bw.Write(dataBytes);

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sampleRate;
                float val = Mathf.Clamp(sampleFunc(t, durationSeconds), -1f, 1f);
                bw.Write((short)(val * 32767f));
            }
        }

        private static AudioMixer BuildOrLoadAudioMixer()
        {
            const string mixerPath = MenuResourcesFolder + "/GameAudioMixer.mixer";
            var existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(mixerPath);
            if (existing != null) return existing;

            try
            {
                var editorAsm = typeof(UnityEditor.Editor).Assembly;
                var ctrlType = editorAsm.GetType("UnityEditor.Audio.AudioMixerController");
                if (ctrlType == null) return null;

                var createMethod = ctrlType.GetMethod("CreateMixerControllerAtPath", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                var mixerObj = createMethod?.Invoke(null, new object[] { mixerPath });
                if (mixerObj == null) return null;

                var masterGroupProp = ctrlType.GetProperty("masterGroup", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var masterGroup = masterGroupProp?.GetValue(mixerObj);

                var createGroupMethod = ctrlType.GetMethod("CreateNewGroup", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var addChildMethod = ctrlType.GetMethod("AddChildToParent", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var addExposedMethod = ctrlType.GetMethod("AddExposedParameter", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

                var groupType = editorAsm.GetType("UnityEditor.Audio.AudioMixerGroupController");
                var getVolGuidMethod = groupType?.GetMethod("GetGUIDForVolume", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var exposedType = editorAsm.GetType("UnityEditor.Audio.ExposedAudioParameter");

                void ExposeVolume(object group, string exposedName)
                {
                    if (group == null || getVolGuidMethod == null || exposedType == null || addExposedMethod == null) return;
                    var guid = getVolGuidMethod.Invoke(group, null);
                    var exposed = Activator.CreateInstance(exposedType);
                    exposedType.GetField("guid")?.SetValue(exposed, guid);
                    exposedType.GetField("name")?.SetValue(exposed, exposedName);
                    addExposedMethod.Invoke(mixerObj, new[] { exposed });
                }

                ExposeVolume(masterGroup, SettingsManager.ParamMaster);

                string[] subGroups = { "Music", "SFX", "Ambient", "UI" };
                string[] paramNames = { SettingsManager.ParamMusic, SettingsManager.ParamSFX, SettingsManager.ParamAmbient, SettingsManager.ParamUI };

                for (int i = 0; i < subGroups.Length; i++)
                {
                    object sub = createGroupMethod?.Invoke(mixerObj, new object[] { subGroups[i], false });
                    if (sub != null && masterGroup != null)
                    {
                        addChildMethod?.Invoke(mixerObj, new[] { sub, masterGroup });
                        ExposeVolume(sub, paramNames[i]);
                    }
                }

                EditorUtility.SetDirty((UnityEngine.Object)mixerObj);
                AssetDatabase.SaveAssets();
                return AssetDatabase.LoadAssetAtPath<AudioMixer>(mixerPath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[CompleteMenuSystemBuilder] AudioMixer creation warning: {e.Message}");
                return AssetDatabase.LoadAssetAtPath<AudioMixer>(mixerPath);
            }
        }

        private static GameFlowConfig BuildOrUpdateGameFlowConfig(AudioMixer mixer)
        {
            const string path = MenuResourcesFolder + "/GameFlowConfig.asset";
            var cfg = AssetDatabase.LoadAssetAtPath<GameFlowConfig>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<GameFlowConfig>();
                AssetDatabase.CreateAsset(cfg, path);
            }

            cfg.gameTitleVi = "NÔNG TRẠI VUI VẺ";
            cfg.mainMenuScenePath = MainMenuScenePath;
            cfg.mainMenuSceneName = "MainMenu";
            cfg.firstGameplayScenePath = "Assets/Vung1.unity";

            // Cozy Harvest UI Unity kit sprites
            cfg.panel = LoadSprite($"{CozySpritesFolder}/panel.png");
            cfg.inset = LoadSprite($"{CozySpritesFolder}/inset.png");
            cfg.tooltip = LoadSprite($"{CozySpritesFolder}/tooltip.png");
            cfg.focusFrame = LoadSprite($"{CozySpritesFolder}/focus_frame.png");
            cfg.separatorH = LoadSprite($"{CozySpritesFolder}/separator_h.png");
            cfg.separatorV = LoadSprite($"{CozySpritesFolder}/separator_v.png");
            cfg.buttonNormal = LoadSprite($"{CozySpritesFolder}/button_normal.png");
            cfg.buttonHover = LoadSprite($"{CozySpritesFolder}/button_hover.png");
            cfg.buttonPressed = LoadSprite($"{CozySpritesFolder}/button_pressed.png");
            cfg.buttonDisabled = LoadSprite($"{CozySpritesFolder}/button_disabled.png");
            cfg.accentButtonNormal = LoadSprite($"{CozyGodotKitFolder}/accent_button_normal.png");
            cfg.accentButtonHover = LoadSprite($"{CozyGodotKitFolder}/accent_button_hover.png");
            cfg.accentButtonPressed = LoadSprite($"{CozyGodotKitFolder}/accent_button_pressed.png");
            cfg.dangerButtonNormal = LoadSprite($"{CozyGodotKitFolder}/danger_button_normal.png");
            cfg.dangerButtonHover = LoadSprite($"{CozyGodotKitFolder}/danger_button_hover.png");
            cfg.dangerButtonPressed = LoadSprite($"{CozyGodotKitFolder}/danger_button_pressed.png");
            cfg.closeNormal = LoadSprite($"{CozySpritesFolder}/close_normal.png");
            cfg.closeHover = LoadSprite($"{CozySpritesFolder}/close_hover.png");
            cfg.closePressed = LoadSprite($"{CozySpritesFolder}/close_pressed.png");
            cfg.tabSelected = LoadSprite($"{CozySpritesFolder}/tab_selected.png");
            cfg.tabUnselected = LoadSprite($"{CozySpritesFolder}/tab_unselected.png");
            cfg.tabHover = LoadSprite($"{CozySpritesFolder}/tab_hover.png");
            cfg.tabDisabled = LoadSprite($"{CozySpritesFolder}/tab_disabled.png");
            cfg.checkboxOn = LoadSprite($"{CozySpritesFolder}/checkbox_on.png");
            cfg.checkboxOff = LoadSprite($"{CozySpritesFolder}/checkbox_off.png");
            cfg.toggleOn = LoadSprite($"{CozySpritesFolder}/toggle_on.png");
            cfg.toggleOff = LoadSprite($"{CozySpritesFolder}/toggle_off.png");
            cfg.radioOn = LoadSprite($"{CozySpritesFolder}/radio_on.png");
            cfg.radioOff = LoadSprite($"{CozySpritesFolder}/radio_off.png");
            cfg.sliderGrabberNormal = LoadSprite($"{CozySpritesFolder}/slider_grabber_normal.png");
            cfg.sliderGrabberHover = LoadSprite($"{CozySpritesFolder}/slider_grabber_hover.png");
            cfg.barFill = LoadSprite($"{CozySpritesFolder}/bar_fill.png");
            cfg.scrollThumbNormal = LoadSprite($"{CozySpritesFolder}/scroll_thumb_normal.png");
            cfg.scrollThumbHover = LoadSprite($"{CozySpritesFolder}/scroll_thumb_hover.png");
            cfg.scrollThumbPressed = LoadSprite($"{CozySpritesFolder}/scroll_thumb_pressed.png");
            cfg.slot = LoadSprite($"{CozySpritesFolder}/slot.png");
            cfg.slotHover = LoadSprite($"{CozySpritesFolder}/slot_hover.png");
            cfg.slotSelected = LoadSprite($"{CozySpritesFolder}/slot_selected.png");
            cfg.arrowLeft = LoadSprite($"{CozyGodotKitFolder}/arrow_left.png");
            cfg.arrowRight = LoadSprite($"{CozyGodotKitFolder}/arrow_right.png");
            cfg.arrowUp = LoadSprite($"{CozyGodotKitFolder}/arrow_up.png");
            cfg.arrowDown = LoadSprite($"{CozySpritesFolder}/arrow_down.png");

            // Icons & Theme accents
            cfg.coinIcon = LoadSprite("Assets/UI/coin1_16x16.png") ?? LoadSprite($"{CozyGodotIconsFolder}/coin.png");
            var wheatItem = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Item/Wheat.asset");
            cfg.wheatIcon = (wheatItem != null && wheatItem.icon != null)
                ? wheatItem.icon
                : (LoadSprite("Assets/Art/Overhaul/Crops/crop_wheat_harvest_icon.png") ?? LoadSprite("Assets/Titemap/CocotasFarm_Starter/png/carrot.png"));
            var hoeItem = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/Data/Item/Hoe.asset");
            cfg.hoeIcon = (hoeItem != null && hoeItem.icon != null)
                ? hoeItem.icon
                : (LoadSprite("Assets/Art/Overhaul/Tools/hoe_Gold.png") ?? LoadSprite("Assets/Titemap/CocotasFarm_Starter/png/hoe.png"));
            cfg.leafIcon = LoadSprite("Assets/Art/ForestTrees/oak_leafA_s0.png") ?? LoadSprite("Assets/Titemap/CocotasFarm_Starter/png/carrot_sprout.png");
            cfg.clockIcon = LoadFirstSpriteInFolder("Assets/clock") ?? cfg.coinIcon;
            cfg.parchmentPanel = LoadSprite("Assets/UI/FarmTheme/ParchmentPanel.png");
            cfg.walnutFrame = LoadSprite("Assets/UI/FarmTheme/WalnutFrame.png");

            // Main Menu Redesign Assets
            cfg.logoWoodPlaque = LoadSprite($"{MainMenuArtFolder}/LogoWoodSignboard.png");
            cfg.logoScrollRibbon = LoadSprite("Assets/Art/StardewHUD/StardewScrollPlaque.png") ?? cfg.inset;
            cfg.menuWoodFrame = LoadSprite("Assets/Art/StardewMenu/StardewWoodFrame9Slice.png") ?? cfg.panel;
            cfg.logoStarIcon = LoadSprite("Assets/Art/StardewMenu/GoldStar.png");
            cfg.logoSmallStarIcon = LoadSprite("Assets/Art/StardewMenu/SmallGoldStar.png");
            cfg.logoSunflowerIcon = LoadSprite("Assets/Art/Overhaul/Crops/crop_sunflower_stage4.png") ?? LoadSprite("Assets/Art/Overhaul/Crops/crop_sunflower_harvest_icon.png");
            cfg.logoPumpkinIcon = LoadSprite("Assets/Art/Overhaul/Crops/crop_pumpkin_stage5.png") ?? LoadSprite("Assets/Art/Overhaul/Crops/crop_pumpkin_harvest_icon.png");
            cfg.logoOakLeafIcon = LoadSprite("Assets/Art/ForestTrees/oak_leafA_s0.png");
            cfg.logoMapleLeafIcon = LoadSprite("Assets/Art/ForestTrees/maple_leafA_s0.png");
            cfg.logoStartIcon = LoadSprite("Assets/Art/Overhaul/Crops/crop_strawberry_harvest_icon.png") ?? LoadSprite("Assets/Art/Overhaul/Crops/crop_sunflower_harvest_icon.png");
            cfg.logoLoadIcon = LoadSprite("Assets/Art/Farmhouse/chest_wood.png");
            cfg.logoExitIcon = LoadSprite("Assets/Art/StardewMenu/Tab_Exit.png");

            // Cursors
            cfg.cursorNormal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CozySpritesFolder}/cursor_normal.png");
            cfg.cursorHover = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CozySpritesFolder}/cursor_hover.png");
            cfg.cursorPressed = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CozySpritesFolder}/cursor_pressed.png");

            // Audio
            cfg.audioMixer = mixer;
            cfg.menuBgm = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Fire Keepers.mp3");
            cfg.sfxHover = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioUiFolder}/ui_hover.wav");
            cfg.sfxClick = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioUiFolder}/ui_click.wav");
            cfg.sfxOpen = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioUiFolder}/ui_open.wav");
            cfg.sfxClose = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioUiFolder}/ui_close.wav");
            cfg.sfxConfirm = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioUiFolder}/ui_confirm.wav");
            cfg.sfxCancel = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioUiFolder}/ui_cancel.wav");
            cfg.sfxSave = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioUiFolder}/ui_save.wav");
            cfg.sfxError = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioUiFolder}/ui_error.wav");

            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static void GenerateMainMenuArtAssets()
        {
            Directory.CreateDirectory(MainMenuArtFolder);

            // 1. Copy PanoramaValley & Silo directly without touching source .meta files
            CopyRawPngAndImport("Assets/Titemap/Stardew valley/LooseSprites/stardewPanorama..png", $"{MainMenuArtFolder}/PanoramaValley.png", 32f);
            CopyRawPngAndImport("Assets/Titemap/Stardew valley/Buildings/Silo..png", $"{MainMenuArtFolder}/Silo.png", 16f);

            // 2. Extract Clouds & Foreground Corner Canopies (512x696, PPU=32)
            var cloudsTex = LoadTextureRaw("Assets/Titemap/Stardew valley/Minigames/Clouds..png");
            if (cloudsTex != null)
            {
                try
                {
                    ExtractTopDownSprite(cloudsTex, "CloudBig.png", 14, 6, 480, 330, 32f);
                    ExtractTopDownSprite(cloudsTex, "CloudMedRight.png", 260, 336, 168, 116, 32f);
                    ExtractTopDownSprite(cloudsTex, "CloudMedLeft.png", 115, 349, 123, 82, 32f);
                    ExtractTopDownSprite(cloudsTex, "CloudSmallGray.png", 20, 414, 82, 46, 32f);
                    ExtractTopDownSprite(cloudsTex, "CloudBrightMed.png", 152, 447, 123, 55, 32f);
                    ExtractTopDownSprite(cloudsTex, "CloudBrightSmall.png", 410, 467, 64, 36, 32f);
                    ExtractTopDownSprite(cloudsTex, "ForegroundTreesLeft.png", 0, 554, 164, 142, 32f);
                    ExtractTopDownSprite(cloudsTex, "ForegroundTreesRight.png", 390, 543, 122, 153, 32f);
                }
                finally { UnityEngine.Object.DestroyImmediate(cloudsTex); }
            }

            // 3. Extract Windmill Body & 10 Rotating Blade Frames (224x128, PPU=16)
            var millTex = LoadTextureRaw("Assets/Titemap/Stardew valley/Buildings/Mill..png");
            if (millTex != null)
            {
                try
                {
                    ExtractTopDownSprite(millTex, "MillBody.png", 0, 0, 64, 128, 16f);
                    for (int i = 0; i < 5; i++)
                    {
                        ExtractTopDownSprite(millTex, $"MillBlade_{i}.png", 64 + i * 32, 0, 32, 32, 16f);
                        ExtractTopDownSprite(millTex, $"MillBlade_{i + 5}.png", 64 + i * 32, 32, 32, 32, 16f);
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(millTex); }
            }

            // 4. Extract Animated Birds & Butterflies from critters..png (320x320, PPU=16)
            var crittersTex = LoadTextureRaw("Assets/animal-notcrop/critters..png");
            if (crittersTex != null)
            {
                try
                {
                    for (int i = 0; i < 3; i++)
                    {
                        ExtractTopDownSprite(crittersTex, $"BirdSparrow_{i}.png", 32 + i * 32, 96, 32, 32, 16f);
                        ExtractTopDownSprite(crittersTex, $"BirdBlue_{i}.png", 32 + i * 32, 160, 32, 32, 16f);
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        ExtractTopDownSprite(crittersTex, $"ButterflyBlue_{i}.png", 128 + i * 16, 96, 16, 16, 16f);
                        ExtractTopDownSprite(crittersTex, $"ButterflyYellow_{i}.png", 256 + i * 16, 96, 16, 16, 16f);
                        ExtractTopDownSprite(crittersTex, $"ButterflyPink_{i}.png", 192 + i * 16, 112, 16, 16, 16f);
                        ExtractTopDownSprite(crittersTex, $"ButterflyOrange_{i}.png", 256 + i * 16, 112, 16, 16, 16f);
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(crittersTex); }
            }

            // 5. Bake FarmMeadowGround.png (448x112 = 28x7 tiles of 16x16, PPU=16)
            BakeFarmMeadowGround();

            // 6. Bake Animated Pond Water Frames (96x48, PPU=16)
            BakePondWaterSprites();

            // 7. Bake Carved Wooden Logo Signboard (240x72, PPU=16)
            BakeLogoWoodSignboard();

            // 8. Bake SoftGlowCircle (32x32) and SmokePuff (16x16)
            BakeSoftGlowCircle();
            BakeSmokePuff();

            AssetDatabase.Refresh();
        }

        private static Texture2D LoadTextureRaw(string assetPath)
        {
            if (!File.Exists(assetPath))
            {
                Debug.LogWarning($"[CompleteMenuSystemBuilder] Missing source texture: {assetPath}");
                return null;
            }
            byte[] bytes = File.ReadAllBytes(assetPath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(bytes))
            {
                UnityEngine.Object.DestroyImmediate(tex);
                return null;
            }
            return tex;
        }

        private static void CopyRawPngAndImport(string srcPath, string dstPath, float ppu)
        {
            if (!File.Exists(srcPath)) return;
            File.Copy(srcPath, dstPath, overwrite: true);
            AssetDatabase.ImportAsset(dstPath, ImportAssetOptions.ForceUpdate);
            EnsureMainMenuSpriteImport(dstPath, ppu);
        }

        private static void ExtractTopDownSprite(Texture2D srcTex, string fileName, int topDownX, int topDownY, int w, int h, float ppu)
        {
            int unityY = srcTex.height - topDownY - h;
            if (topDownX < 0 || unityY < 0 || topDownX + w > srcTex.width || unityY + h > srcTex.height)
            {
                Debug.LogWarning($"[CompleteMenuSystemBuilder] Rect out of bounds for {fileName}: ({topDownX},{topDownY},{w},{h}) in {srcTex.width}x{srcTex.height}");
                return;
            }
            var dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
            dst.SetPixels(srcTex.GetPixels(topDownX, unityY, w, h));
            dst.Apply();
            SaveBakedTexture($"{MainMenuArtFolder}/{fileName}", dst, ppu);
            UnityEngine.Object.DestroyImmediate(dst);
        }

        private static void SaveBakedTexture(string assetPath, Texture2D tex, float ppu)
        {
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            EnsureMainMenuSpriteImport(assetPath, ppu);
        }

        private static void EnsureMainMenuSpriteImport(string path, float ppu)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            bool changed = false;
            if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; changed = true; }
            if (imp.spriteImportMode != SpriteImportMode.Single) { imp.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (imp.filterMode != FilterMode.Point) { imp.filterMode = FilterMode.Point; changed = true; }
            if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
            if (imp.mipmapEnabled) { imp.mipmapEnabled = false; changed = true; }
            if (imp.npotScale != TextureImporterNPOTScale.None) { imp.npotScale = TextureImporterNPOTScale.None; changed = true; }
            if (Mathf.Abs(imp.spritePixelsPerUnit - ppu) > 0.01f) { imp.spritePixelsPerUnit = ppu; changed = true; }
            if (changed) imp.SaveAndReimport();
        }

        private static void BakeFarmMeadowGround()
        {
            const int cols = 28;
            const int rows = 7;
            const int tile = 16;
            const int w = cols * tile;  // 448
            const int h = rows * tile;  // 112

            var grassTiles = new List<Texture2D>();
            string[] grassPaths =
            {
                "Assets/Art/FarmRework/EnvTiles/grass_a_s0.png",
                "Assets/Art/FarmRework/EnvTiles/grass_b_s0.png",
                "Assets/Art/FarmRework/EnvTiles/grass_c_s0.png",
                "Assets/Art/FarmRework/EnvTiles/grass_d_s0.png"
            };
            foreach (string p in grassPaths)
            {
                var t = LoadTextureRaw(p);
                if (t != null) grassTiles.Add(t);
            }

            var flowerGrass = new List<Texture2D>();
            foreach (string p in new[]
            {
                "Assets/Art/FarmRework/EnvTiles/grass_flower_a_s0.png",
                "Assets/Art/FarmRework/EnvTiles/grass_flower_b_s0.png",
                "Assets/Art/FarmRework/EnvTiles/grass_flower_c_s0.png"
            })
            {
                var t = LoadTextureRaw(p);
                if (t != null) flowerGrass.Add(t);
            }

            var tuftOverlay = LoadTextureRaw("Assets/Art/FarmRework/EnvTiles/detail_tuft_a_s0.png");
            var flowerOverlay = LoadTextureRaw("Assets/Art/FarmRework/EnvTiles/detail_flower_a_s0.png");
            var cobble = LoadTextureRaw("Assets/Art/FarmRework/EnvTiles/path_cobble.png");
            var stone = LoadTextureRaw("Assets/Art/FarmRework/EnvTiles/path_stone.png");
            var wetDirt = LoadTextureRaw("Assets/Art/FarmRework/Soil/HoeDirtWet.png");

            var canvas = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var rng = new System.Random(2026);

            try
            {
                // 1. Base meadow grass tiles
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        Texture2D src = grassTiles.Count > 0 ? grassTiles[rng.Next(grassTiles.Count)] : null;
                        if (flowerGrass.Count > 0 && rng.NextDouble() < 0.14 && r != 2)
                            src = flowerGrass[rng.Next(flowerGrass.Count)];

                        int unityRowY = (rows - 1 - r) * tile;
                        if (src != null)
                            BlitTileOpaque(canvas, src, 0, 0, c * tile, unityRowY, tile, tile);

                        if (r != 2 && rng.NextDouble() < 0.16)
                        {
                            var dec = rng.NextDouble() < 0.65 ? tuftOverlay : flowerOverlay;
                            if (dec != null) BlitTileAlpha(canvas, dec, 0, 0, c * tile, unityRowY, tile, tile);
                        }
                    }
                }

                // 2. Cobblestone farm lane: horizontal from Farmhouse door (cols 5..14, row 2) + vertical center lane (cols 13..14, rows 2..6)
                for (int c = 5; c <= 14; c++)
                {
                    var pTex = (c % 3 == 0 && stone != null) ? stone : cobble;
                    if (pTex != null) BlitTileAlpha(canvas, pTex, 0, 0, c * tile, (rows - 1 - 2) * tile, tile, tile);
                }
                for (int r = 3; r < rows; r++)
                {
                    for (int c = 13; c <= 14; c++)
                    {
                        var pTex = ((r + c) % 3 == 0 && stone != null) ? stone : cobble;
                        if (pTex != null) BlitTileAlpha(canvas, pTex, 0, 0, c * tile, (rows - 1 - r) * tile, tile, tile);
                    }
                }

                // 3. Neat 6x3 wet tilled garden bed on left-foreground (cols 4..9, rows 3..5)
                // Uses the 3x3 rounded soil block inside HoeDirtWet.png (64x64: cols x=16,32,48; topDown y=0,16,32)
                if (wetDirt != null)
                {
                    const int bedC0 = 4, bedC1 = 9;
                    const int bedR0 = 3, bedR1 = 5;
                    for (int r = bedR0; r <= bedR1; r++)
                    {
                        int subR = r == bedR0 ? 0 : (r == bedR1 ? 2 : 1);
                        int srcUnityY = wetDirt.height - (subR + 1) * tile;
                        int dstUnityY = (rows - 1 - r) * tile;
                        for (int c = bedC0; c <= bedC1; c++)
                        {
                            int subC = c == bedC0 ? 0 : (c == bedC1 ? 2 : 1);
                            int srcX = 16 + subC * tile;
                            BlitTileAlpha(canvas, wetDirt, srcX, srcUnityY, c * tile, dstUnityY, tile, tile);
                        }
                    }
                }

                // 4. Soft tufted grass transition along very top edge (top 5 pixels of row 0)
                for (int x = 0; x < w; x++)
                {
                    int grassHeight = 2 + (Mathf.Abs((x * 7 + x / 3) % 5) % 3); // jagged pixel grass tips 2..4px
                    for (int dy = 0; dy < 5; dy++)
                    {
                        int py = h - 1 - dy;
                        Color col = canvas.GetPixel(x, py);
                        if (dy < grassHeight)
                            col.a = dy == grassHeight - 1 ? 0.55f : 0f;
                        else
                            col.a = 1f;
                        canvas.SetPixel(x, py, col);
                    }
                }

                canvas.Apply();
                SaveBakedTexture($"{MainMenuArtFolder}/FarmMeadowGround.png", canvas, 16f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvas);
                foreach (var t in grassTiles) UnityEngine.Object.DestroyImmediate(t);
                foreach (var t in flowerGrass) UnityEngine.Object.DestroyImmediate(t);
                if (tuftOverlay != null) UnityEngine.Object.DestroyImmediate(tuftOverlay);
                if (flowerOverlay != null) UnityEngine.Object.DestroyImmediate(flowerOverlay);
                if (cobble != null) UnityEngine.Object.DestroyImmediate(cobble);
                if (stone != null) UnityEngine.Object.DestroyImmediate(stone);
                if (wetDirt != null) UnityEngine.Object.DestroyImmediate(wetDirt);
            }
        }

        private static void BakePondWaterSprites()
        {
            const int w = 96;
            const int h = 48;
            var waterA = LoadTextureRaw("Assets/Art/FarmRework/EnvTiles/water_a.png");
            var waterB = LoadTextureRaw("Assets/Art/FarmRework/EnvTiles/water_b.png") ?? waterA;
            if (waterA == null) return;

            try
            {
                for (int frame = 0; frame < 2; frame++)
                {
                    var src = frame == 0 ? waterA : waterB;
                    var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                    int shiftX = frame * 6;
                    int shiftY = frame * 3;

                    for (int y = 0; y < h; y++)
                    {
                        for (int x = 0; x < w; x++)
                        {
                            float nx = (x - w * 0.5f) / (w * 0.45f);
                            float ny = (y - h * 0.5f) / (h * 0.40f);
                            float wobble = Mathf.Sin(x * 0.16f) * 0.05f + Mathf.Cos(y * 0.22f) * 0.04f;
                            float d = nx * nx + ny * ny + wobble;

                            if (d > 1.18f)
                            {
                                tex.SetPixel(x, y, Color.clear);
                            }
                            else if (d > 1.04f)
                            {
                                // Outer mossy/dark bank rim
                                tex.SetPixel(x, y, new Color(0.28f, 0.40f, 0.19f, 0.92f));
                            }
                            else if (d > 0.92f)
                            {
                                // Warm sandy/earthen shoreline
                                tex.SetPixel(x, y, new Color(0.65f, 0.54f, 0.36f, 1f));
                            }
                            else
                            {
                                Color wc = src.GetPixel((x + shiftX) % src.width, (y + shiftY) % src.height);
                                if (d > 0.80f)
                                    wc = Color.Lerp(wc, new Color(0.45f, 0.78f, 0.92f, 1f), 0.35f);
                                // Subtle animated water glint
                                if (frame == 1 && ((x + y * 2) % 23 == 0) && d < 0.65f)
                                    wc = Color.Lerp(wc, new Color(0.88f, 0.98f, 1f, 1f), 0.55f);
                                wc.a = 1f;
                                tex.SetPixel(x, y, wc);
                            }
                        }
                    }

                    tex.Apply();
                    SaveBakedTexture($"{MainMenuArtFolder}/PondWater_{frame}.png", tex, 16f);
                    UnityEngine.Object.DestroyImmediate(tex);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(waterA);
                if (waterB != null && waterB != waterA) UnityEngine.Object.DestroyImmediate(waterB);
            }
        }

        private static void BakeLogoWoodSignboard()
        {
            const int w = 240;
            const int h = 72;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);

            Color outline = Hex("#3A1B0E");
            Color frameDark = Hex("#6B3618");
            Color frameMid = Hex("#9B5324");
            Color frameHi = Hex("#C97F3B");
            Color plankLight = Hex("#E9B96E");
            Color plankMid = Hex("#DC9F52");
            Color plankWarm = Hex("#CA8A3E");
            Color plankGroove = Hex("#7B421B");
            Color rivetEdge = Hex("#2B2E36");
            Color rivetMetal = Hex("#8B98A4");
            Color rivetHi = Hex("#DCE4EC");

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // Cut 3x3 notched corners for handcrafted signboard silhouette
                    int dx = Mathf.Min(x, w - 1 - x);
                    int dy = Mathf.Min(y, h - 1 - y);
                    if (dx + dy < 3)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    bool isOuterOutline = (dx < 2 || dy < 2 || dx + dy < 5);
                    if (isOuterOutline)
                    {
                        tex.SetPixel(x, y, outline);
                        continue;
                    }

                    bool isFrame = (dx < 8 || dy < 7);
                    if (isFrame)
                    {
                        Color fc = frameMid;
                        if (y > h - 5 || x < 5) fc = frameHi;
                        else if (y < 5 || x > w - 6 || dx == 7 || dy == 6) fc = frameDark;
                        tex.SetPixel(x, y, fc);
                        continue;
                    }

                    // Inner honey-oak horizontal wood planks (4 planks across y = 7..64)
                    int innerY = y - 7;
                    int innerH = h - 14; // 58
                    int plankIdx = (innerY * 4) / innerH;
                    int localPlankY = innerY - (plankIdx * innerH) / 4;

                    Color pc = (plankIdx % 2 == 0) ? plankLight : plankMid;
                    if (localPlankY == 0)
                    {
                        pc = plankGroove;
                    }
                    else if (localPlankY == 1)
                    {
                        pc = Color.Lerp(pc, Color.white, 0.14f);
                    }
                    else if (innerY < 3 || innerY > innerH - 3 || dx < 10)
                    {
                        pc = Color.Lerp(pc, plankWarm, 0.55f);
                    }
                    else
                    {
                        // Subtle horizontal wood-grain dither
                        int grain = (x * 13 + y * 29 + plankIdx * 7) % 37;
                        if (grain == 0 || grain == 1) pc = plankWarm;
                        else if (grain == 19) pc = Color.Lerp(plankLight, Color.white, 0.12f);
                    }

                    tex.SetPixel(x, y, pc);
                }
            }

            // 4 crisp 5x5 iron corner rivets
            int[] rx = { 12, w - 17 };
            int[] ry = { 10, h - 15 };
            foreach (int ox in rx)
            {
                foreach (int oy in ry)
                {
                    for (int iy = 0; iy < 5; iy++)
                    {
                        for (int ix = 0; ix < 5; ix++)
                        {
                            if ((ix == 0 || ix == 4) && (iy == 0 || iy == 4)) continue;
                            Color rc = (ix == 0 || ix == 4 || iy == 0 || iy == 4) ? rivetEdge
                                : (ix == 1 && iy == 3) ? rivetHi : rivetMetal;
                            tex.SetPixel(ox + ix, oy + iy, rc);
                        }
                    }
                }
            }

            tex.Apply();
            SaveBakedTexture($"{MainMenuArtFolder}/LogoWoodSignboard.png", tex, 16f);
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void BakeSoftGlowCircle()
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half)) / half;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;
                    tex.SetPixel(x, y, new Color(1f, 0.96f, 0.80f, a));
                }
            }
            tex.Apply();
            SaveBakedTexture($"{MainMenuArtFolder}/SoftGlowCircle.png", tex, 16f);
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void BakeSmokePuff()
        {
            const int size = 16;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d1 = Vector2.Distance(new Vector2(x, y), new Vector2(7f, 7f)) / 5.5f;
                    float d2 = Vector2.Distance(new Vector2(x, y), new Vector2(10f, 9f)) / 4.2f;
                    float d3 = Vector2.Distance(new Vector2(x, y), new Vector2(5f, 9f)) / 3.8f;
                    float d = Mathf.Min(d1, Mathf.Min(d2, d3));
                    if (d > 1f) tex.SetPixel(x, y, Color.clear);
                    else
                    {
                        float a = d > 0.78f ? 0.45f : (d > 0.50f ? 0.78f : 0.95f);
                        float shade = d > 0.65f ? 0.88f : 1f;
                        tex.SetPixel(x, y, new Color(shade, shade, shade, a));
                    }
                }
            }
            tex.Apply();
            SaveBakedTexture($"{MainMenuArtFolder}/SmokePuff.png", tex, 16f);
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void BlitTileOpaque(Texture2D dst, Texture2D src, int srcX, int srcY, int dstX, int dstY, int w, int h)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = src.GetPixel((srcX + x) % src.width, (srcY + y) % src.height);
                    c.a = 1f;
                    dst.SetPixel(dstX + x, dstY + y, c);
                }
            }
        }

        private static void BlitTileAlpha(Texture2D dst, Texture2D src, int srcX, int srcY, int dstX, int dstY, int w, int h)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int sx = Mathf.Clamp(srcX + x, 0, src.width - 1);
                    int sy = Mathf.Clamp(srcY + y, 0, src.height - 1);
                    Color sc = src.GetPixel(sx, sy);
                    if (sc.a <= 0.05f) continue;
                    Color dc = dst.GetPixel(dstX + x, dstY + y);
                    Color blended = Color.Lerp(dc, sc, sc.a);
                    blended.a = 1f;
                    dst.SetPixel(dstX + x, dstY + y, blended);
                }
            }
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white;
        }

        private static void BuildOrUpdateAppearanceDatabase()
        {
            const string path = MenuResourcesFolder + "/CharacterAppearanceDatabase.asset";
            var db = AssetDatabase.LoadAssetAtPath<CharacterAppearanceDatabase>(path);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<CharacterAppearanceDatabase>();
                AssetDatabase.CreateAsset(db, path);
            }

            db.maleBaseSheet = AssetDatabase.LoadAssetAtPath<Texture2D>($"{FarmerFolder}/farmer_base..png");
            db.femaleBaseSheet = AssetDatabase.LoadAssetAtPath<Texture2D>($"{FarmerFolder}/farmer_girl_base..png");
            db.hairstylesSheet = AssetDatabase.LoadAssetAtPath<Texture2D>($"{FarmerFolder}/hairstyles..png");
            db.shirtsSheet = AssetDatabase.LoadAssetAtPath<Texture2D>($"{FarmerFolder}/shirts..png");
            db.hatsSheet = AssetDatabase.LoadAssetAtPath<Texture2D>($"{FarmerFolder}/hats..png");
            db.accessoriesSheet = AssetDatabase.LoadAssetAtPath<Texture2D>($"{FarmerFolder}/accessories..png");
            db.skinColorsTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{FarmerFolder}/skinColors..png");
            db.shoeColorsTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{FarmerFolder}/shoeColors..png");

            db.PopulateDefaultCatalogs();
            EditorUtility.SetDirty(db);
        }

        private static void EnsurePlayerPrefabApplier()
        {
            const string prefabPath = "Assets/Prefabs/Player.prefab";
            var contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                if (contents.GetComponent<CharacterAppearanceApplier>() == null)
                {
                    contents.AddComponent<CharacterAppearanceApplier>();
                    PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void BuildMainMenuScene(GameFlowConfig config)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Dedicated Menu Camera + AudioListener
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.72f, 0.96f, 1f);

            // 2. EventSystem with Unity Input System UI Module
            var esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            esGo.transform.position = Vector3.zero;

            // 3. Menu BGM AudioSource routed to GameAudioMixer/Music
            var bgmGo = new GameObject("MenuBGM", typeof(AudioSource));
            var bgm = bgmGo.GetComponent<AudioSource>();
            bgm.clip = config != null ? config.menuBgm : null;
            bgm.loop = true;
            bgm.playOnAwake = true;
            bgm.volume = 0.65f;
            if (config != null && config.audioMixer != null)
            {
                var groups = config.audioMixer.FindMatchingGroups("Music");
                if (groups != null && groups.Length > 0) bgm.outputAudioMixerGroup = groups[0];
            }

            // 4. Living Pixel-Art Farming Diorama Background
            BuildFarmingBackdropDiorama(cam);

            // 5. MainMenuController host
            var ctrlGo = new GameObject("MainMenuController", typeof(MainMenuController));
            ctrlGo.transform.position = Vector3.zero;

            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
        }

        private static void BuildFarmingBackdropDiorama(Camera menuCam)
        {
            var root = new GameObject("FarmBackdropDiorama");
            var anim = root.AddComponent<MainMenuBackgroundAnimator>();
            anim.menuCamera = menuCam;
            anim.cycleDurationSeconds = 90f;

            var square = LoadWhiteSquareSprite();
            var glowCircle = LoadSprite($"{MainMenuArtFolder}/SoftGlowCircle.png") ?? square;
            var smokePuff = LoadSprite($"{MainMenuArtFolder}/SmokePuff.png") ?? square;

            // 1. Sky & Distant Mountain Valley Panorama (-60)
            var panoSpr = LoadSprite($"{MainMenuArtFolder}/PanoramaValley.png");
            if (panoSpr != null)
            {
                anim.panoramaRenderer = CreateQuadSprite("PanoramaValley", root.transform, panoSpr,
                    new Vector3(0f, 1.95f, 0f), new Vector3(1.25f, 0.88f, 1f), Color.white, -60);
            }

            // 2. Night Stars (-55)
            var stars = new List<SpriteRenderer>();
            var rng = new System.Random(1024);
            for (int i = 0; i < 30; i++)
            {
                float sx = (float)(rng.NextDouble() * 19.0 - 9.5);
                float sy = (float)(1.5 + rng.NextDouble() * 3.6);
                var st = CreateQuadSprite($"SkyStar_{i}", root.transform, glowCircle, new Vector3(sx, sy, 0f),
                    Vector3.one * (i % 4 == 0 ? 0.10f : 0.06f), new Color(1f, 0.98f, 0.86f, 0f), -55);
                stars.Add(st);
            }
            anim.starRenderers = stars.ToArray();

            // 3. Drifting Pixel Clouds (-48..-45)
            var cloudList = new List<Transform>();
            var cloudSpeedList = new List<float>();
            var cloudSpecs = new (string file, Vector3 pos, float scale, float speed, int order)[]
            {
                ("CloudBig.png",         new Vector3(-6.2f, 3.35f, 0f), 0.42f, 0.14f, -48),
                ("CloudMedRight.png",    new Vector3( 3.15f, 3.85f, 0f), 0.54f, 0.21f, -47),
                ("CloudMedLeft.png",     new Vector3(-1.4f, 4.15f, 0f), 0.58f, 0.18f, -47),
                ("CloudSmallGray.png",   new Vector3( 9.5f, 2.35f, 0f), 0.62f, 0.27f, -46),
                ("CloudBrightMed.png",   new Vector3( 2.4f, 2.65f, 0f), 0.68f, 0.24f, -46),
                ("CloudBrightSmall.png", new Vector3(-9.5f, 2.35f, 0f), 0.72f, 0.34f, -45)
            };
            for (int i = 0; i < cloudSpecs.Length; i++)
            {
                var spec = cloudSpecs[i];
                var cSpr = LoadSprite($"{MainMenuArtFolder}/{spec.file}");
                if (cSpr == null) continue;
                var sr = CreateQuadSprite($"Cloud_{i}", root.transform, cSpr, spec.pos, Vector3.one * spec.scale, new Color(1f, 1f, 1f, 0.96f), spec.order);
                cloudList.Add(sr.transform);
                cloudSpeedList.Add(spec.speed);
            }
            anim.clouds = cloudList.ToArray();
            anim.cloudSpeeds = cloudSpeedList.ToArray();

            // 4. Baked Farm Meadow Ground with Cobblestone Lane & Wet Soil Beds (-35)
            const float groundPosY = -3.55f;
            const float groundScaleX = 0.76f;
            const float groundScaleY = 0.72f;
            var meadowSpr = LoadSprite($"{MainMenuArtFolder}/FarmMeadowGround.png");
            if (meadowSpr != null)
            {
                CreateQuadSprite("FarmMeadowGround", root.transform, meadowSpr,
                    new Vector3(0f, groundPosY, 0f), new Vector3(groundScaleX, groundScaleY, 1f), Color.white, -35);
            }

            // 5. Sparkling Animated Farm Pond (-32..-31)
            var frameLoops = new List<SpriteFrameLoop>();
            var pond0 = LoadSprite($"{MainMenuArtFolder}/PondWater_0.png");
            var pond1 = LoadSprite($"{MainMenuArtFolder}/PondWater_1.png");
            if (pond0 != null)
            {
                var pondSr = CreateQuadSprite("FarmPond", root.transform, pond0, new Vector3(6.85f, -4.15f, 0f), Vector3.one * 0.85f, Color.white, -32);
                if (pond1 != null)
                {
                    frameLoops.Add(new SpriteFrameLoop
                    {
                        target = pondSr,
                        frames = new[] { pond0, pond1 },
                        fps = 1.6f,
                        phaseOffset = 0f
                    });
                }

                var lilySpr = LoadSprite("Assets/Art/FarmRework/EnvTiles/detail_lilypad_s0.png");
                if (lilySpr != null)
                {
                    CreateQuadSprite("PondLily_0", root.transform, lilySpr, new Vector3(6.25f, -4.05f, 0f), Vector3.one * 0.58f, Color.white, -31);
                    CreateQuadSprite("PondLily_1", root.transform, lilySpr, new Vector3(7.45f, -4.32f, 0f), Vector3.one * 0.50f, Color.white, -31);
                    CreateQuadSprite("PondLily_2", root.transform, lilySpr, new Vector3(6.95f, -3.82f, 0f), Vector3.one * 0.48f, Color.white, -31);
                }
            }

            // 6. Horizon Treeline & Bushes (-30..-25)
            var sways = new List<Transform>();
            var treeDefs = new (string path, Vector3 pos, float scale, int order)[]
            {
                ("Assets/Art/FarmRework/Props/tree_blossom_giant_s0.png", new Vector3(-8.70f, -0.45f, 0f), 0.62f, -26),
                ("Assets/Art/FarmRework/Props/tree_oak_s0.png",           new Vector3(-4.10f, -0.40f, 0f), 0.60f, -27),
                ("Assets/Art/FarmRework/Props/tree_pine_s0.png",          new Vector3(-2.50f, -0.55f, 0f), 0.52f, -29),
                ("Assets/Art/FarmRework/Props/tree_maple_s0.png",         new Vector3( 2.50f, -0.55f, 0f), 0.52f, -29),
                ("Assets/Art/FarmRework/Props/tree_maple_s0.png",         new Vector3( 4.00f, -0.55f, 0f), 0.58f, -27),
                ("Assets/Art/FarmRework/Props/tree_pine_s0.png",          new Vector3( 9.20f, -0.50f, 0f), 0.62f, -26)
            };
            for (int i = 0; i < treeDefs.Length; i++)
            {
                var td = treeDefs[i];
                var spr = LoadSprite(td.path);
                if (spr == null) continue;
                var sr = CreateQuadSprite($"HorizonTree_{i}", root.transform, spr, td.pos, Vector3.one * td.scale, Color.white, td.order);
                sways.Add(sr.transform);
            }

            var bushLarge = LoadSprite("Assets/Art/FarmRework/Props/bush_large_s0.png");
            var bushMed = LoadSprite("Assets/Art/FarmRework/Props/bush_medium_s0.png");
            var bushFlower = LoadSprite("Assets/Art/FarmRework/Props/bush_flower_s0.png");
            Vector3[] horizonBushes = { new(-7.75f, -1.25f, 0f), new(-4.65f, -1.22f, 0f), new(-1.60f, -1.18f, 0f), new(1.65f, -1.18f, 0f), new(8.25f, -1.28f, 0f) };
            for (int i = 0; i < horizonBushes.Length; i++)
            {
                var bSpr = (i % 2 == 0 ? bushLarge : bushMed) ?? bushFlower;
                if (bSpr != null)
                    CreateQuadSprite($"HorizonBush_{i}", root.transform, bSpr, horizonBushes[i], Vector3.one * 0.58f, Color.white, -25);
            }

            // 7. Left Hero Farmstead: Farmhouse, Window Glows, Chimney Smoke, Well, ShippingBin, LampPost, Fence, Crops
            var houseSpr = LoadSprite("Assets/Art/Farmhouse/farmhouse_ext.png");
            if (houseSpr != null)
            {
                var houseSr = CreateQuadSprite("Farmhouse", root.transform, houseSpr, new Vector3(-6.35f, -0.65f, 0f), Vector3.one * 0.60f, Color.white, -18);
                var houseRoot = houseSr.transform;

                // 4 Warm Dusk Window Glows aligned over Farmhouse windows
                var winGlows = new List<SpriteRenderer>
                {
                    CreateQuadSprite("WinGlow_TopL", root.transform, glowCircle, new Vector3(-6.75f, -0.10f, 0f), Vector3.one * 0.42f, new Color(1f, 0.84f, 0.42f, 0.15f), -17),
                    CreateQuadSprite("WinGlow_TopR", root.transform, glowCircle, new Vector3(-5.70f, -0.10f, 0f), Vector3.one * 0.42f, new Color(1f, 0.84f, 0.42f, 0.15f), -17),
                    CreateQuadSprite("WinGlow_BotL", root.transform, glowCircle, new Vector3(-6.90f, -0.92f, 0f), Vector3.one * 0.46f, new Color(1f, 0.84f, 0.42f, 0.15f), -17),
                    CreateQuadSprite("WinGlow_BotR", root.transform, glowCircle, new Vector3(-5.15f, -0.92f, 0f), Vector3.one * 0.44f, new Color(1f, 0.84f, 0.42f, 0.15f), -17)
                };
                anim.windowGlows = winGlows.ToArray();

                // 4 Looping Chimney Smoke Puffs rising from top-right brick chimney
                var puffs = new List<ChimneySmokePuff>();
                Vector3 chimneyTop = new(-4.72f, 1.25f, 0f);
                for (int i = 0; i < 4; i++)
                {
                    var pSr = CreateQuadSprite($"ChimneySmoke_{i}", root.transform, smokePuff, chimneyTop, Vector3.one * 0.24f, new Color(1f, 1f, 1f, 0f), -16);
                    puffs.Add(new ChimneySmokePuff
                    {
                        renderer = pSr,
                        spawnLocalPos = chimneyTop,
                        riseHeight = 1.65f,
                        driftX = 0.58f,
                        lifetime = 3.8f,
                        phaseOffset = i * 0.95f,
                        startScale = 0.22f,
                        endScale = 0.68f
                    });
                }
                anim.smokePuffs = puffs.ToArray();
            }

            var shippingSpr = LoadSprite("Assets/Art/FarmRework/Props/shipping_bin_s0.png");
            if (shippingSpr != null)
                CreateQuadSprite("ShippingBin", root.transform, shippingSpr, new Vector3(-4.15f, -1.75f, 0f), Vector3.one * 0.55f, Color.white, -17);

            var wellSpr = LoadSprite("Assets/Art/FarmRework/Buildings/well_ext.png");
            if (wellSpr != null)
                CreateQuadSprite("StoneWell", root.transform, wellSpr, new Vector3(-3.00f, -2.55f, 0f), Vector3.one * 0.48f, Color.white, -16);

            var lampSpr = LoadSprite("Assets/Art/FarmRework/Props/lamp_post.png");
            if (lampSpr != null)
            {
                CreateQuadSprite("LampPost", root.transform, lampSpr, new Vector3(-2.35f, -1.85f, 0f), Vector3.one * 0.55f, Color.white, -16);
                var lampGlow = CreateQuadSprite("LampPostGlow", root.transform, glowCircle, new Vector3(-2.35f, -1.42f, 0f), Vector3.one * 0.65f, new Color(1f, 0.85f, 0.45f, 0.15f), -15);
                anim.lampGlows = new[] { lampGlow };
            }

            var planterSpr = LoadSprite("Assets/Art/FarmRework/Props/flower_planter_s0.png");
            if (planterSpr != null)
            {
                CreateQuadSprite("Planter_0", root.transform, planterSpr, new Vector3(-7.70f, -2.05f, 0f), Vector3.one * 0.55f, Color.white, -16);
                CreateQuadSprite("Planter_1", root.transform, planterSpr, new Vector3(-4.75f, -2.05f, 0f), Vector3.one * 0.55f, Color.white, -16);
            }

            // Wooden Fences framing garden & lane
            var fenceH = LoadSprite("Assets/Art/FarmRework/Props/fence_h.png");
            var fencePost = LoadSprite("Assets/Art/FarmRework/Props/fence_post.png");
            if (fenceH != null)
            {
                for (int i = 0; i < 6; i++)
                    CreateQuadSprite($"GardenFence_{i}", root.transform, fenceH, new Vector3(-7.65f + i * 0.76f, -3.12f, 0f), Vector3.one * 0.48f, Color.white, -19);
                for (int i = 0; i < 5; i++)
                    CreateQuadSprite($"PastureFence_{i}", root.transform, fenceH, new Vector3(2.85f + i * 0.76f, -1.65f, 0f), Vector3.one * 0.48f, Color.white, -19);
            }
            if (fencePost != null)
            {
                CreateQuadSprite("FenceEnd_L", root.transform, fencePost, new Vector3(-8.03f, -3.12f, 0f), Vector3.one * 0.48f, Color.white, -19);
                CreateQuadSprite("FenceEnd_R", root.transform, fencePost, new Vector3(-3.47f, -3.12f, 0f), Vector3.one * 0.48f, Color.white, -19);
            }

            // Tilled Crop Garden (3 rows x 6 cols aligned to FarmMeadowGround wet soil cols 4..9, rows 3..5)
            Sprite[] cropSprites =
            {
                LoadSprite("Assets/Art/Overhaul/Crops/crop_sunflower_stage4.png"),
                LoadSprite("Assets/Art/Overhaul/Crops/crop_pumpkin_stage5.png"),
                LoadSprite("Assets/Art/Overhaul/Crops/crop_wheat_stage4.png"),
                LoadSprite("Assets/Art/Overhaul/Crops/crop_strawberry_stage5.png"),
                LoadSprite("Assets/Art/Overhaul/Crops/crop_carrot_stage5.png")
            };
            for (int r = 3; r <= 5; r++)
            {
                for (int c = 4; c <= 9; c++)
                {
                    var cSpr = cropSprites[(r + c) % cropSprites.Length];
                    if (cSpr == null) continue;
                    float wx = (-13.5f + c) * groundScaleX;
                    float wy = groundPosY + (3.0f - r) * groundScaleY + 0.14f;
                    var sr = CreateQuadSprite($"GardenCrop_{r}_{c}", root.transform, cSpr, new Vector3(wx, wy, 0f), Vector3.one * 0.50f, Color.white, -15 + (r - 3));
                    sways.Add(sr.transform);
                }
            }
            anim.swayTargets = sways.ToArray();

            // 8. Right Hero Farmstead: Spinning Windmill, Barn, Silo, Coop
            var millBodySpr = LoadSprite($"{MainMenuArtFolder}/MillBody.png");
            if (millBodySpr != null)
            {
                var millGo = CreateQuadSprite("Windmill", root.transform, millBodySpr, new Vector3(4.65f, -0.40f, 0f), Vector3.one * 0.48f, Color.white, -19);
                var bladeFrames = new List<Sprite>();
                for (int i = 0; i < 10; i++)
                {
                    var b = LoadSprite($"{MainMenuArtFolder}/MillBlade_{i}.png");
                    if (b != null) bladeFrames.Add(b);
                }
                if (bladeFrames.Count > 0)
                {
                    var bladesSr = CreateQuadSprite("MillBlades", millGo.transform, bladeFrames[0], new Vector3(-0.531f, 3.00f, 0f), Vector3.one * 1.95f, Color.white, -18);
                    frameLoops.Add(new SpriteFrameLoop
                    {
                        target = bladesSr,
                        frames = bladeFrames.ToArray(),
                        fps = 9f,
                        phaseOffset = 0f
                    });
                }
            }
            anim.frameLoops = frameLoops.ToArray();

            var barnSpr = LoadSprite("Assets/Art/FarmRework/Buildings/barn_ext.png");
            if (barnSpr != null)
                CreateQuadSprite("RedBarn", root.transform, barnSpr, new Vector3(7.45f, -0.65f, 0f), Vector3.one * 0.54f, Color.white, -21);

            var siloSpr = LoadSprite($"{MainMenuArtFolder}/Silo.png");
            if (siloSpr != null)
                CreateQuadSprite("FarmSilo", root.transform, siloSpr, new Vector3(9.05f, -0.25f, 0f), Vector3.one * 0.44f, Color.white, -22);

            var coopSpr = LoadSprite("Assets/Art/FarmRework/Buildings/coop_ext.png");
            if (coopSpr != null)
                CreateQuadSprite("ChickenCoop", root.transform, coopSpr, new Vector3(2.85f, -1.45f, 0f), Vector3.one * 0.42f, Color.white, -20);

            if (bushFlower != null)
                CreateQuadSprite("PondBankBush", root.transform, bushFlower, new Vector3(5.05f, -4.35f, 0f), Vector3.one * 0.56f, Color.white, -30);

            // 9. Animated Farm Animals (Cows, Sheep, Chickens, Duck)
            var roamerList = new List<AnimatedRoamer>();
            AddAnimalRoamer(roamerList, root.transform, "WhiteCow", "whitecow", new Vector3(5.4f, -2.35f, 0f), 0.72f, 4.2f, 7.8f, 0.48f, true, 0.0f, -13);
            AddAnimalRoamer(roamerList, root.transform, "BrownCow", "browncow", new Vector3(7.2f, -2.85f, 0f), 0.70f, 5.2f, 8.6f, 0.44f, false, 1.3f, -12);
            AddAnimalRoamer(roamerList, root.transform, "Sheep", "sheep", new Vector3(4.3f, -3.15f, 0f), 0.68f, 3.2f, 6.2f, 0.52f, true, 2.1f, -11);
            AddAnimalRoamer(roamerList, root.transform, "WhiteChicken", "whitechicken", new Vector3(3.5f, -2.45f, 0f), 0.55f, 2.6f, 4.8f, 0.62f, true, 0.7f, -12);
            AddAnimalRoamer(roamerList, root.transform, "BrownChicken", "brownchicken", new Vector3(4.5f, -3.65f, 0f), 0.55f, 3.4f, 5.5f, 0.58f, false, 1.8f, -11);
            AddAnimalRoamer(roamerList, root.transform, "PondDuck", "duck", new Vector3(6.8f, -4.10f, 0f), 0.54f, 5.6f, 8.0f, 0.38f, true, 0.4f, -30);
            anim.roamers = roamerList.ToArray();

            // 10. Animated Birds & Butterflies
            var birdBlue = LoadFrameSeries($"{MainMenuArtFolder}/BirdBlue", 3);
            var birdSparrow = LoadFrameSeries($"{MainMenuArtFolder}/BirdSparrow", 3);
            var bflyBlue = LoadFrameSeries($"{MainMenuArtFolder}/ButterflyBlue", 4);
            var bflyYellow = LoadFrameSeries($"{MainMenuArtFolder}/ButterflyYellow", 4);
            var bflyPink = LoadFrameSeries($"{MainMenuArtFolder}/ButterflyPink", 4);
            var bflyOrange = LoadFrameSeries($"{MainMenuArtFolder}/ButterflyOrange", 4);

            var flyerList = new List<AnimatedFlyer>();
            AddBirdFlyer(flyerList, root.transform, "SkyBird_0", birdBlue, new Vector3(-8.5f, 2.7f, 0f), 0.44f, 1.35f, 0.22f, 0.0f, -42);
            AddBirdFlyer(flyerList, root.transform, "SkyBird_1", birdBlue, new Vector3(-9.4f, 3.0f, 0f), 0.38f, 1.35f, 0.22f, 0.5f, -42);
            AddBirdFlyer(flyerList, root.transform, "SkyBird_2", birdSparrow, new Vector3(6.2f, 1.8f, 0f), 0.42f, -1.15f, 0.18f, 1.1f, -42);
            AddBirdFlyer(flyerList, root.transform, "SkyBird_3", birdSparrow, new Vector3(2.5f, 3.6f, 0f), 0.36f, 1.05f, 0.20f, 2.0f, -42);
            AddBirdFlyer(flyerList, root.transform, "SkyBird_4", birdBlue, new Vector3(-2.5f, 1.55f, 0f), 0.40f, -1.28f, 0.16f, 1.6f, -42);

            AddButterflyFlyer(flyerList, root.transform, "Butterfly_0", bflyBlue, new Vector3(-5.8f, -3.5f, 0f), 0.42f, -7.8f, -3.5f, 0.72f, 0.0f, -9);
            AddButterflyFlyer(flyerList, root.transform, "Butterfly_1", bflyYellow, new Vector3(-4.4f, -4.2f, 0f), 0.42f, -7.4f, -3.2f, 0.65f, 1.4f, -9);
            AddButterflyFlyer(flyerList, root.transform, "Butterfly_2", bflyPink, new Vector3(5.3f, -3.9f, 0f), 0.42f, 3.6f, 7.6f, 0.68f, 0.8f, -9);
            AddButterflyFlyer(flyerList, root.transform, "Butterfly_3", bflyOrange, new Vector3(7.1f, -3.4f, 0f), 0.42f, 4.5f, 8.4f, 0.75f, 2.2f, -9);
            anim.flyers = flyerList.ToArray();

            // 11. Gently Drifting Falling Leaves (-8)
            var oakLeaf = LoadSprite("Assets/Art/ForestTrees/oak_leafA_s0.png");
            var mapleLeaf = LoadSprite("Assets/Art/ForestTrees/maple_leafA_s0.png") ?? oakLeaf;
            if (oakLeaf != null)
            {
                var leaves = new List<FallingLeaf>();
                Vector3[] leafOrigins =
                {
                    new(-8.6f, 1.2f, 0f), new(-5.2f, 1.5f, 0f), new(-2.8f, 1.1f, 0f),
                    new(2.8f, 1.3f, 0f),  new(5.6f, 1.6f, 0f),  new(8.4f, 1.1f, 0f)
                };
                for (int i = 0; i < leafOrigins.Length; i++)
                {
                    var lSr = CreateQuadSprite($"FallingLeaf_{i}", root.transform, i % 2 == 0 ? oakLeaf : mapleLeaf,
                        leafOrigins[i], Vector3.one * 0.36f, Color.white, -8);
                    leaves.Add(new FallingLeaf
                    {
                        renderer = lSr,
                        origin = leafOrigins[i],
                        fallDistance = 5.4f,
                        swayAmp = 0.55f,
                        speed = 0.42f + (i % 3) * 0.08f,
                        phaseOffset = i * 1.35f
                    });
                }
                anim.fallingLeaves = leaves.ToArray();
            }

            // 12. Foreground Corner Framing Trees & Flower Bushes (-6..-5)
            var fgLeft = LoadSprite($"{MainMenuArtFolder}/ForegroundTreesLeft.png");
            if (fgLeft != null)
                CreateQuadSprite("ForegroundTreesLeft", root.transform, fgLeft, new Vector3(-8.55f, -4.45f, 0f), Vector3.one * 0.62f, Color.white, -5);
            var fgRight = LoadSprite($"{MainMenuArtFolder}/ForegroundTreesRight.png");
            if (fgRight != null)
                CreateQuadSprite("ForegroundTreesRight", root.transform, fgRight, new Vector3(8.75f, -4.40f, 0f), Vector3.one * 0.62f, Color.white, -5);
            if (bushFlower != null)
            {
                CreateQuadSprite("CornerFlower_L", root.transform, bushFlower, new Vector3(-7.45f, -5.05f, 0f), Vector3.one * 0.60f, Color.white, -6);
                CreateQuadSprite("CornerFlower_R", root.transform, bushFlower, new Vector3(7.85f, -5.00f, 0f), Vector3.one * 0.60f, Color.white, -6);
            }

            // 13. Subtle Twilight Atmospheric Overlay (+5)
            anim.skyOverlay = CreateQuadSprite("TwilightTint", root.transform, square, Vector3.zero, new Vector3(28f, 16f, 1f), new Color(0.08f, 0.10f, 0.24f, 0f), 5);
        }

        private static Sprite[] LoadFrameSeries(string prefixPath, int count)
        {
            var list = new List<Sprite>();
            for (int i = 0; i < count; i++)
            {
                var s = LoadSprite($"{prefixPath}_{i}.png");
                if (s != null) list.Add(s);
            }
            return list.ToArray();
        }

        private static void AddAnimalRoamer(List<AnimatedRoamer> list, Transform parent, string name, string species,
            Vector3 pos, float scale, float minX, float maxX, float speed, bool faceRight, float phase, int sortingOrder)
        {
            var walk = new List<Sprite>();
            for (int i = 0; i < 4; i++)
            {
                var s = LoadSprite($"Assets/Art/Animals/Sprites/{species}_adult_side_{i}.png");
                if (s != null) walk.Add(s);
            }
            if (walk.Count == 0) return;

            var eat = new List<Sprite>();
            for (int i = 0; i < 2; i++)
            {
                var s = LoadSprite($"Assets/Art/Animals/Sprites/{species}_adult_eat_{i}.png");
                if (s != null) eat.Add(s);
            }

            var sr = CreateQuadSprite(name, parent, walk[0], pos, Vector3.one * scale, Color.white, sortingOrder);
            list.Add(new AnimatedRoamer
            {
                renderer = sr,
                walkFrames = walk.ToArray(),
                eatFrames = eat.ToArray(),
                minX = minX,
                maxX = maxX,
                moveSpeed = speed,
                walkFps = 5.5f,
                eatFps = 2.4f,
                startFacingRight = faceRight,
                phaseOffset = phase
            });
        }

        private static void AddBirdFlyer(List<AnimatedFlyer> list, Transform parent, string name, Sprite[] frames,
            Vector3 pos, float scale, float speedX, float bobAmp, float phase, int sortingOrder)
        {
            if (frames == null || frames.Length == 0) return;
            var sr = CreateQuadSprite(name, parent, frames[0], pos, Vector3.one * scale, Color.white, sortingOrder);
            list.Add(new AnimatedFlyer
            {
                renderer = sr,
                frames = frames,
                fps = 7.5f,
                speedX = speedX,
                wrapX = 13.5f,
                bobAmplitude = bobAmp,
                bobFrequency = 2.6f,
                phaseOffset = phase,
                hoverInZone = false
            });
        }

        private static void AddButterflyFlyer(List<AnimatedFlyer> list, Transform parent, string name, Sprite[] frames,
            Vector3 pos, float scale, float minX, float maxX, float speed, float phase, int sortingOrder)
        {
            if (frames == null || frames.Length == 0) return;
            var sr = CreateQuadSprite(name, parent, frames[0], pos, Vector3.one * scale, Color.white, sortingOrder);
            list.Add(new AnimatedFlyer
            {
                renderer = sr,
                frames = frames,
                fps = 8.5f,
                speedX = speed,
                wrapX = 13.5f,
                bobAmplitude = 0.24f,
                bobFrequency = 3.2f,
                phaseOffset = phase,
                hoverInZone = true,
                zoneMinX = minX,
                zoneMaxX = maxX
            });
        }

        private static SpriteRenderer CreateQuadSprite(string name, Transform parent, Sprite sprite, Vector3 localPos, Vector3 localScale, Color color, int sortingOrder)
        {
            var go = new GameObject(name, typeof(SpriteRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var sr = go.GetComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;
            return sr;
        }

        private static Sprite LoadWhiteSquareSprite()
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>("Packages/com.unity.2d.sprite/Editor/ObjectMenuCreation/DefaultAssets/Textures/v2/Square.png");
        }

        private static Sprite LoadSprite(string path)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (s != null) return s;
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
        }

        private static Sprite LoadLargestSprite(string path)
        {
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .OrderByDescending(s => s.rect.width * s.rect.height)
                .FirstOrDefault();
        }

        private static Sprite LoadFirstSpriteInFolder(string folder)
        {
            if (!Directory.Exists(folder)) return null;
            foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { folder }))
            {
                var s = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(guid));
                if (s != null) return s;
            }
            return null;
        }

        private static void ConfigureBuildSettings()
        {
            var desired = new List<string>
            {
                MainMenuScenePath,
                "Assets/Vung1.unity",
                "Assets/Vung2.unity",
                "Assets/Scenes/Dungeon.unity"
            };

            var existing = EditorBuildSettings.scenes.ToList();
            var finalScenes = new List<EditorBuildSettingsScene>();

            foreach (string path in desired)
            {
                if (!File.Exists(path)) continue;
                finalScenes.Add(new EditorBuildSettingsScene(path, true));
            }
            foreach (var s in existing)
            {
                if (finalScenes.Any(x => string.Equals(x.path, s.path, StringComparison.OrdinalIgnoreCase))) continue;
                finalScenes.Add(s);
            }

            EditorBuildSettings.scenes = finalScenes.ToArray();
        }
    }
}
