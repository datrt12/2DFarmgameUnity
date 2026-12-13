// ============================================================================
// [CHỨC NĂNG]: Bộ Kiểm chứng Hệ thống Âm thanh (AudioSystemVerifier)
// [MODULE]:    Assets/Script/Core/Audio/Editor/
// [MÔ TẢ]:     Kiểm tra toàn bộ BGMAudioLibrary, GameplaySFXLibrary, AudioImporter,
//              GameAudioMixer, các ScriptableObject database, ToolDefinition và Scene AudioSource.
// ============================================================================
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using FarmGame.Animals;
using FarmGame.Fishing;
using FarmGame.MenuSystem;
using FarmGame.Skills;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace FarmGame.Audio.Editor
{
    public static class AudioSystemVerifier
    {
        private const string BgmLibraryPath = "Assets/Resources/Audio/BGMAudioLibrary.asset";
        private const string SfxLibraryPath = "Assets/Resources/Audio/GameplaySFXLibrary.asset";
        private const string GameFlowConfigPath = "Assets/Resources/MenuSystem/GameFlowConfig.asset";
        private const string FarmingSettingsPath = "Assets/Resources/FarmingSettings.asset";
        private const string AnimalDatabasePath = "Assets/Resources/AnimalDatabase.asset";
        private const string FishingDatabasePath = "Assets/Resources/FishingDatabase.asset";
        private const string ForestTreeLibraryPath = "Assets/Resources/ForestTreeLibrary.asset";
        private const string SkillConfigPath = "Assets/Resources/Skills/SkillSystemConfig.asset";

        private static readonly string[] RequiredMixerGroups = { "Master", "Music", "SFX", "Ambient", "UI" };
        private static readonly string[] LegacyScenesToCheck = { "Assets/Scenes/MainMenu.unity", "Assets/Vung1.unity" };

        [MenuItem("FarmGame/Audio/Run Audio Verification Suite")]
        public static void RunVerificationMenu()
        {
            RunVerificationReport();
        }

        public static string RunVerificationReport()
        {
            var sb = new StringBuilder();
            var errors = new List<string>();
            var warnings = new List<string>();

            sb.AppendLine("=== FarmGame Audio Verification Suite ===");

            VerifyMixerAndGameFlow(sb, errors, warnings);
            VerifyBgmLibrary(sb, errors, warnings);
            VerifySfxLibrary(sb, errors, warnings);
            VerifyGameplayDatabases(sb, errors, warnings);
            VerifyToolDefinitions(sb, errors, warnings);
            VerifyLegacyScenes(sb, errors, warnings);

            sb.AppendLine("-----------------------------------------");
            sb.AppendLine($"Result: {errors.Count} error(s), {warnings.Count} warning(s).");

            if (errors.Count > 0)
            {
                sb.AppendLine("ERRORS:");
                for (int i = 0; i < errors.Count; i++)
                    sb.AppendLine($"  [FAIL] {errors[i]}");
            }
            if (warnings.Count > 0)
            {
                sb.AppendLine("WARNINGS:");
                for (int i = 0; i < warnings.Count; i++)
                    sb.AppendLine($"  [WARN] {warnings[i]}");
            }

            string report = sb.ToString();
            if (errors.Count > 0)
                Debug.LogError(report);
            else if (warnings.Count > 0)
                Debug.LogWarning(report);
            else
                Debug.Log(report);

            return report;
        }

        private static void VerifyMixerAndGameFlow(StringBuilder sb, List<string> errors, List<string> warnings)
        {
            var flow = AssetDatabase.LoadAssetAtPath<GameFlowConfig>(GameFlowConfigPath);
            if (flow == null)
            {
                errors.Add($"Missing {GameFlowConfigPath}");
                return;
            }

            if (flow.menuBgm == null)
                errors.Add("GameFlowConfig.menuBgm is null.");
            else if (flow.menuBgm.name.IndexOf("Fire Keepers", StringComparison.OrdinalIgnoreCase) >= 0)
                errors.Add($"GameFlowConfig.menuBgm still references deprecated clip '{flow.menuBgm.name}'.");

            AudioMixer mixer = flow.audioMixer != null
                ? flow.audioMixer
                : Resources.Load<AudioMixer>("MenuSystem/GameAudioMixer");

            if (mixer == null)
            {
                errors.Add("GameAudioMixer not found in GameFlowConfig or Resources/MenuSystem/GameAudioMixer.");
                return;
            }

            int foundGroups = 0;
            for (int i = 0; i < RequiredMixerGroups.Length; i++)
            {
                string g = RequiredMixerGroups[i];
                var matches = mixer.FindMatchingGroups(g);
                if (matches == null || matches.Length == 0)
                    errors.Add($"GameAudioMixer missing group '{g}'.");
                else
                    foundGroups++;
            }

            sb.AppendLine($"[Mixer & GameFlow] menuBgm={NameOf(flow.menuBgm)}, mixerGroups={foundGroups}/{RequiredMixerGroups.Length}");
        }

        private static void VerifyBgmLibrary(StringBuilder sb, List<string> errors, List<string> warnings)
        {
            var lib = AssetDatabase.LoadAssetAtPath<BGMAudioLibrary>(BgmLibraryPath);
            if (lib == null)
            {
                errors.Add($"Missing {BgmLibraryPath}. Run 'FarmGame/Audio/Setup BGM & Ambient Assets'.");
                return;
            }

            var bgmSlots = new (string label, AudioClip clip)[]
            {
                ("mainMenu", lib.mainMenu),
                ("tutorialIntro", lib.tutorialIntro),
                ("farmSpring", lib.farmSpring),
                ("farmSummer", lib.farmSummer),
                ("farmFall", lib.farmFall),
                ("farmWinter", lib.farmWinter),
                ("farmNight", lib.farmNight),
                ("indoor", lib.indoor),
                ("town", lib.town),
                ("dungeon", lib.dungeon),
            };

            var ambientSlots = new (string label, AudioClip clip)[]
            {
                ("dayBirds", lib.dayBirds),
                ("nightCrickets", lib.nightCrickets),
                ("rainOutdoor", lib.rainOutdoor),
                ("rainIndoor", lib.rainIndoor),
                ("dungeonCave", lib.dungeonCave),
            };

            int bgmOk = CheckLongClipGroup("BGM", bgmSlots, minSeconds: 20f, errors, warnings);
            int ambOk = CheckLongClipGroup("Ambient", ambientSlots, minSeconds: 5f, errors, warnings);

            sb.AppendLine($"[BGMAudioLibrary] BGM={bgmOk}/{bgmSlots.Length}, Ambient={ambOk}/{ambientSlots.Length}");
        }

        private static int CheckLongClipGroup(
            string category,
            (string label, AudioClip clip)[] slots,
            float minSeconds,
            List<string> errors,
            List<string> warnings)
        {
            int ok = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                var (label, clip) = slots[i];
                if (clip == null)
                {
                    errors.Add($"BGMAudioLibrary.{label} ({category}) is null.");
                    continue;
                }

                if (clip.name.IndexOf("Fire Keepers", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    errors.Add($"BGMAudioLibrary.{label} references deprecated '{clip.name}'.");
                    continue;
                }

                if (clip.length < minSeconds)
                    warnings.Add($"BGMAudioLibrary.{label} ({clip.name}) is short ({clip.length:F2}s < {minSeconds:F0}s).");

                string path = AssetDatabase.GetAssetPath(clip);
                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer != null)
                {
                    if (importer.forceToMono)
                        warnings.Add($"{path}: forceToMono should be false for stereo {category}.");
                    if (importer.defaultSampleSettings.loadType != AudioClipLoadType.Streaming)
                        warnings.Add($"{path}: loadType is {importer.defaultSampleSettings.loadType}, expected Streaming.");
                    if (importer.defaultSampleSettings.compressionFormat != AudioCompressionFormat.Vorbis)
                        warnings.Add($"{path}: compressionFormat is {importer.defaultSampleSettings.compressionFormat}, expected Vorbis.");
                }

                ok++;
            }
            return ok;
        }

        private static void VerifySfxLibrary(StringBuilder sb, List<string> errors, List<string> warnings)
        {
            var lib = AssetDatabase.LoadAssetAtPath<GameplaySFXLibrary>(SfxLibraryPath);
            if (lib == null)
            {
                errors.Add($"Missing {SfxLibraryPath}. Run 'FarmGame/Audio/Bind All Gameplay SFX'.");
                return;
            }

            int footstepCount = 0;
            footstepCount += VerifyFootstepArray("footstepGrass", lib.footstepGrass, errors, warnings);
            footstepCount += VerifyFootstepArray("footstepDirt", lib.footstepDirt, errors, warnings);
            footstepCount += VerifyFootstepArray("footstepWood", lib.footstepWood, errors, warnings);
            footstepCount += VerifyFootstepArray("footstepStone", lib.footstepStone, errors, warnings);

            var singleSlots = new (string label, AudioClip clip, float maxSec)[]
            {
                ("hoeTill", lib.hoeTill, 1.5f),
                ("seedPlant", lib.seedPlant, 1.2f),
                ("cropHarvest", lib.cropHarvest, 1.2f),
                ("waterPour", lib.waterPour, 1.5f),
                ("waterRefill", lib.waterRefill, 1.5f),
                ("scytheCut", lib.scytheCut, 1.0f),
                ("itemPickup", lib.itemPickup, 1.0f),
                ("axeChop", lib.axeChop, 1.0f),
                ("treeFall", lib.treeFall, 3.5f),
                ("pickaxeMine", lib.pickaxeMine, 1.2f),
                ("rockBreak", lib.rockBreak, 1.5f),
                ("animalPet", lib.animalPet, 1.2f),
                ("animalHarvest", lib.animalHarvest, 1.2f),
                ("animalFeed", lib.animalFeed, 1.5f),
                ("fishCast", lib.fishCast, 1.0f),
                ("fishSplash", lib.fishSplash, 1.8f),
                ("fishBite", lib.fishBite, 1.2f),
                ("fishCatch", lib.fishCatch, 2.5f),
                ("fishEscape", lib.fishEscape, 2.5f),
                ("coinBuy", lib.coinBuy, 1.5f),
                ("coinSell", lib.coinSell, 1.2f),
                ("craftComplete", lib.craftComplete, 1.5f),
                ("cookSizzle", lib.cookSizzle, 2.0f),
                ("blacksmithAnvil", lib.blacksmithAnvil, 2.8f),
                ("doorOpen", lib.doorOpen, 1.5f),
                ("doorClose", lib.doorClose, 1.5f),
                ("sleepChime", lib.sleepChime, 3.0f),
                ("portalWarp", lib.portalWarp, 2.5f),
                ("expGain", lib.expGain, 1.0f),
                ("levelUp", lib.levelUp, 4.0f),
                ("specChosen", lib.specChosen, 2.5f),
            };

            int singleOk = 0;
            for (int i = 0; i < singleSlots.Length; i++)
            {
                var (label, clip, maxSec) = singleSlots[i];
                if (VerifySingleSfx($"GameplaySFXLibrary.{label}", clip, maxSec, errors, warnings))
                    singleOk++;
            }

            sb.AppendLine($"[GameplaySFXLibrary] Footsteps={footstepCount}/8, SingleSFX={singleOk}/{singleSlots.Length}");
        }

        private static int VerifyFootstepArray(string label, AudioClip[] clips, List<string> errors, List<string> warnings)
        {
            if (clips == null || clips.Length < 2)
            {
                errors.Add($"GameplaySFXLibrary.{label} expected >=2 clips, found {(clips == null ? 0 : clips.Length)}.");
                return clips == null ? 0 : clips.Length;
            }

            int ok = 0;
            for (int i = 0; i < clips.Length; i++)
            {
                if (VerifySingleSfx($"GameplaySFXLibrary.{label}[{i}]", clips[i], 0.6f, errors, warnings))
                    ok++;
            }
            return ok;
        }

        private static bool VerifySingleSfx(string label, AudioClip clip, float maxSeconds, List<string> errors, List<string> warnings)
        {
            if (clip == null)
            {
                errors.Add($"{label} is null.");
                return false;
            }

            if (IsPlaceholderClip(clip))
            {
                errors.Add($"{label} still uses placeholder clip '{clip.name}'.");
                return false;
            }

            if (clip.length < 0.04f)
                errors.Add($"{label} ({clip.name}) is near-empty ({clip.length:F3}s).");
            else if (clip.length > maxSeconds)
                warnings.Add($"{label} ({clip.name}) duration {clip.length:F2}s exceeds {maxSeconds:F2}s target.");

            string path = AssetDatabase.GetAssetPath(clip);
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer != null)
            {
                if (!importer.forceToMono)
                    warnings.Add($"{path}: forceToMono should be true for 2D SFX.");
                if (importer.defaultSampleSettings.loadType != AudioClipLoadType.DecompressOnLoad)
                    warnings.Add($"{path}: loadType is {importer.defaultSampleSettings.loadType}, expected DecompressOnLoad.");
                if (importer.defaultSampleSettings.compressionFormat != AudioCompressionFormat.ADPCM)
                    warnings.Add($"{path}: compressionFormat is {importer.defaultSampleSettings.compressionFormat}, expected ADPCM.");
            }

            return true;
        }

        private static void VerifyGameplayDatabases(StringBuilder sb, List<string> errors, List<string> warnings)
        {
            int checkedCount = 0;

            var farm = AssetDatabase.LoadAssetAtPath<FarmingSettings>(FarmingSettingsPath);
            if (farm == null) errors.Add($"Missing {FarmingSettingsPath}");
            else
            {
                checkedCount++;
                RequireNonPlaceholder("FarmingSettings.wateringSound", farm.wateringSound, errors);
                RequireNonPlaceholder("FarmingSettings.refillSound", farm.refillSound, errors);
            }

            var animals = AssetDatabase.LoadAssetAtPath<AnimalDatabase>(AnimalDatabasePath);
            if (animals == null) errors.Add($"Missing {AnimalDatabasePath}");
            else
            {
                checkedCount++;
                RequireNonPlaceholder("AnimalDatabase.petSound", animals.petSound, errors);
                RequireNonPlaceholder("AnimalDatabase.harvestSound", animals.harvestSound, errors);
                RequireNonPlaceholder("AnimalDatabase.feedSound", animals.feedSound, errors);
            }

            var fishing = AssetDatabase.LoadAssetAtPath<FishingDatabase>(FishingDatabasePath);
            if (fishing == null) errors.Add($"Missing {FishingDatabasePath}");
            else
            {
                checkedCount++;
                RequireNonPlaceholder("FishingDatabase.castClip", fishing.castClip, errors);
                RequireNonPlaceholder("FishingDatabase.splashClip", fishing.splashClip, errors);
                RequireNonPlaceholder("FishingDatabase.biteClip", fishing.biteClip, errors);
                RequireNonPlaceholder("FishingDatabase.catchSuccessClip", fishing.catchSuccessClip, errors);
                RequireNonPlaceholder("FishingDatabase.escapeClip", fishing.escapeClip, errors);
            }

            var trees = AssetDatabase.LoadAssetAtPath<ForestTreeLibrary>(ForestTreeLibraryPath);
            if (trees == null) errors.Add($"Missing {ForestTreeLibraryPath}");
            else
            {
                checkedCount++;
                RequireNonPlaceholder("ForestTreeLibrary.chopSound", trees.chopSound, errors);
                RequireNonPlaceholder("ForestTreeLibrary.fallImpactSound", trees.fallImpactSound, errors);
            }

            var skills = AssetDatabase.LoadAssetAtPath<SkillSystemConfig>(SkillConfigPath);
            if (skills == null) errors.Add($"Missing {SkillConfigPath}");
            else
            {
                checkedCount++;
                RequireNonPlaceholder("SkillSystemConfig.expGainClip", skills.expGainClip, errors);
                RequireNonPlaceholder("SkillSystemConfig.levelUpClip", skills.levelUpClip, errors);
                RequireNonPlaceholder("SkillSystemConfig.specializationChosenClip", skills.specializationChosenClip, errors);
            }

            sb.AppendLine($"[Databases] Checked {checkedCount}/5 core ScriptableObject databases.");
        }

        private static void VerifyToolDefinitions(StringBuilder sb, List<string> errors, List<string> warnings)
        {
            string[] guids = AssetDatabase.FindAssets("t:ToolDefinition", new[] { "Assets/Data" });
            int farmingToolsChecked = 0;
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var tool = AssetDatabase.LoadAssetAtPath<ToolDefinition>(path);
                if (tool == null) continue;

                if (tool.kind == EquipmentKind.Sword || tool.kind == EquipmentKind.Dagger)
                    continue;

                farmingToolsChecked++;
                if (tool.impact == null)
                {
                    errors.Add($"ToolDefinition '{tool.name}' ({tool.kind}) has null impact clip.");
                }
                else if (IsPlaceholderClip(tool.impact))
                {
                    errors.Add($"ToolDefinition '{tool.name}' ({tool.kind}) still uses placeholder clip '{tool.impact.name}'.");
                }
            }

            sb.AppendLine($"[ToolDefinitions] Checked {farmingToolsChecked} non-weapon ToolDefinition(s) across {guids.Length} total.");
        }

        private static void VerifyLegacyScenes(StringBuilder sb, List<string> errors, List<string> warnings)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                warnings.Add("Skipped legacy scene YAML inspection while in Play Mode.");
                return;
            }

            int checkedScenes = 0;
            for (int i = 0; i < LegacyScenesToCheck.Length; i++)
            {
                string relPath = LegacyScenesToCheck[i];
                string fullPath = Path.GetFullPath(relPath);
                if (!File.Exists(fullPath)) continue;

                checkedScenes++;
                string yaml = File.ReadAllText(fullPath);
                // Quick check on serialized AudioSource blocks without disturbing active open scenes
                string[] docs = yaml.Split(new[] { "--- !u!" }, StringSplitOptions.None);
                for (int d = 1; d < docs.Length; d++)
                {
                    string doc = docs[d];
                    if (!doc.StartsWith("82 ", StringComparison.Ordinal)) continue;

                    bool enabled = doc.IndexOf("m_Enabled: 1", StringComparison.Ordinal) >= 0;
                    bool playOnAwake = doc.IndexOf("m_PlayOnAwake: 1", StringComparison.Ordinal) >= 0;
                    bool hasClip = doc.IndexOf("m_audioClip: {fileID: 8300000", StringComparison.Ordinal) >= 0;
                    if (enabled && playOnAwake && hasClip)
                    {
                        errors.Add($"{relPath} still has an enabled playOnAwake AudioSource with an assigned clip.");
                    }
                }
            }

            sb.AppendLine($"[Scenes] Verified {checkedScenes}/{LegacyScenesToCheck.Length} legacy scenes have no active auto-playing BGM AudioSource.");
        }

        private static void RequireNonPlaceholder(string label, AudioClip clip, List<string> errors)
        {
            if (clip == null)
                errors.Add($"{label} is null.");
            else if (IsPlaceholderClip(clip))
                errors.Add($"{label} still uses placeholder clip '{clip.name}'.");
        }

        private static bool IsPlaceholderClip(AudioClip clip)
        {
            if (clip == null) return false;
            string n = clip.name;
            return n.IndexOf("SwordSwing", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("SwordHit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("ui_click", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("Fire Keepers", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string NameOf(AudioClip clip) => clip != null ? clip.name : "<null>";
    }
}
#endif
