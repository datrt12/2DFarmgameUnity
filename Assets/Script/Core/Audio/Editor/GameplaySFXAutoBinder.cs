// ============================================================================
// [CHỨC NĂNG]: Công cụ Tự động Gắn & Cấu hình Âm thanh Gameplay SFX
// [MODULE]:    Assets/Script/Core/Audio/Editor/
// [MÔ TẢ]:     Quét Assets/Audio/SFX, tối ưu AudioImporter, điền GameplaySFXLibrary và cập nhật các ScriptableObject liên quan.
// ============================================================================
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using FarmGame.Animals;
using FarmGame.Fishing;
using FarmGame.Skills;
using UnityEditor;
using UnityEngine;

namespace FarmGame.Audio.Editor
{
    public static class GameplaySFXAutoBinder
    {
        private const string SfxFolder = "Assets/Audio/SFX";
        private const string LibraryAssetPath = "Assets/Resources/Audio/GameplaySFXLibrary.asset";
        private const string FarmingSettingsPath = "Assets/Resources/FarmingSettings.asset";
        private const string AnimalDatabasePath = "Assets/Resources/AnimalDatabase.asset";
        private const string FishingDatabasePath = "Assets/Resources/FishingDatabase.asset";
        private const string ForestTreeLibraryPath = "Assets/Resources/ForestTreeLibrary.asset";
        private const string SkillConfigPath = "Assets/Resources/Skills/SkillSystemConfig.asset";

        [MenuItem("FarmGame/Audio/Bind All Gameplay SFX")]
        public static void BindAll()
        {
            var report = new StringBuilder();
            report.AppendLine("[GameplaySFXAutoBinder] Starting full Gameplay SFX binding...");

            if (!AssetDatabase.IsValidFolder(SfxFolder))
            {
                Debug.LogWarning($"[GameplaySFXAutoBinder] SFX folder not found at '{SfxFolder}'. Ensure audio files exist before binding.");
                return;
            }

            // 1. Import & optimize all audio clips in Assets/Audio/SFX/
            int reimportedCount = ConfigureAllSfxImporters();

            // 2. Index all AudioClips in Assets/Audio/SFX/ by lowercase stem name
            var clipsByStem = LoadClipsByStem(SfxFolder);
            report.AppendLine($"Indexed {clipsByStem.Count} AudioClip(s) from {SfxFolder} (reimported {reimportedCount}).");

            // 3. Create or load Assets/Resources/Audio/GameplaySFXLibrary.asset
            EnsureFolderExists("Assets/Resources");
            EnsureFolderExists("Assets/Resources/Audio");

            var library = AssetDatabase.LoadAssetAtPath<GameplaySFXLibrary>(LibraryAssetPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<GameplaySFXLibrary>();
                AssetDatabase.CreateAsset(library, LibraryAssetPath);
            }

            var missing = new List<string>();
            int boundFields = 0;

            library.footstepGrass = FindMatchingClips(clipsByStem, "sfx_step_grass", missing, ref boundFields);
            library.footstepDirt = FindMatchingClips(clipsByStem, "sfx_step_dirt", missing, ref boundFields);
            library.footstepWood = FindMatchingClips(clipsByStem, "sfx_step_wood", missing, ref boundFields);
            library.footstepStone = FindMatchingClips(clipsByStem, "sfx_step_stone", missing, ref boundFields);

            library.hoeTill = FindClip(clipsByStem, "sfx_hoe_till", missing, ref boundFields);
            library.seedPlant = FindClip(clipsByStem, "sfx_seed_plant", missing, ref boundFields);
            library.cropHarvest = FindClip(clipsByStem, "sfx_crop_harvest", missing, ref boundFields);
            library.waterPour = FindClip(clipsByStem, "sfx_water_pour", missing, ref boundFields);
            library.waterRefill = FindClip(clipsByStem, "sfx_water_refill", missing, ref boundFields);
            library.scytheCut = FindClip(clipsByStem, "sfx_scythe_cut", missing, ref boundFields);
            library.itemPickup = FindClip(clipsByStem, "sfx_item_pickup", missing, ref boundFields);

            library.axeChop = FindClip(clipsByStem, "sfx_axe_chop", missing, ref boundFields);
            library.treeFall = FindClip(clipsByStem, "sfx_tree_fall", missing, ref boundFields);
            library.pickaxeMine = FindClip(clipsByStem, "sfx_pickaxe_mine", missing, ref boundFields);
            library.rockBreak = FindClip(clipsByStem, "sfx_rock_break", missing, ref boundFields);

            library.animalPet = FindClip(clipsByStem, "sfx_animal_pet", missing, ref boundFields);
            library.animalHarvest = FindClip(clipsByStem, "sfx_animal_harvest", missing, ref boundFields);
            library.animalFeed = FindClip(clipsByStem, "sfx_animal_feed", missing, ref boundFields);

            library.fishCast = FindClip(clipsByStem, "sfx_fish_cast", missing, ref boundFields);
            library.fishSplash = FindClip(clipsByStem, "sfx_fish_splash", missing, ref boundFields);
            library.fishBite = FindClip(clipsByStem, "sfx_fish_bite", missing, ref boundFields);
            library.fishCatch = FindClip(clipsByStem, "sfx_fish_catch", missing, ref boundFields);
            library.fishEscape = FindClip(clipsByStem, "sfx_fish_escape", missing, ref boundFields);

            library.coinBuy = FindClip(clipsByStem, "sfx_coin_buy", missing, ref boundFields);
            library.coinSell = FindClip(clipsByStem, "sfx_coin_sell", missing, ref boundFields);

            library.craftComplete = FindClip(clipsByStem, "sfx_craft_complete", missing, ref boundFields);
            library.cookSizzle = FindClip(clipsByStem, "sfx_cook_sizzle", missing, ref boundFields);
            library.blacksmithAnvil = FindClip(clipsByStem, "sfx_blacksmith_anvil", missing, ref boundFields);

            library.doorOpen = FindClip(clipsByStem, "sfx_door_open", missing, ref boundFields);
            library.doorClose = FindClip(clipsByStem, "sfx_door_close", missing, ref boundFields);
            library.sleepChime = FindClip(clipsByStem, "sfx_sleep_chime", missing, ref boundFields);
            library.portalWarp = FindClip(clipsByStem, "sfx_portal_warp", missing, ref boundFields);

            library.expGain = FindClip(clipsByStem, "sfx_exp_gain", missing, ref boundFields);
            library.levelUp = FindClip(clipsByStem, "sfx_level_up", missing, ref boundFields);
            library.specChosen = FindClip(clipsByStem, "sfx_spec_chosen", missing, ref boundFields);

            EditorUtility.SetDirty(library);
            report.AppendLine($"Updated {LibraryAssetPath}: {boundFields} clip slot(s) bound.");

            // 4. Update existing ScriptableObject databases
            int updatedAssets = 0;

            updatedAssets += BindFarmingSettings(library, report);
            updatedAssets += BindAnimalDatabase(library, report);
            updatedAssets += BindFishingDatabase(library, report);
            updatedAssets += BindForestTreeLibrary(library, report);
            updatedAssets += BindSkillSystemConfig(library, report);
            updatedAssets += BindToolDefinitions(library, report);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            report.AppendLine($"Completed! Updated {updatedAssets} ScriptableObject asset(s).");
            if (missing.Count > 0)
                report.AppendLine($"Missing SFX clips ({missing.Count}): {string.Join(", ", missing)}");
            else
                report.AppendLine("All expected Gameplay SFX slots resolved with zero missing clips!");

            Debug.Log(report.ToString());
        }

        private static int ConfigureAllSfxImporters()
        {
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { SfxFolder });
            int changed = 0;

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path)) continue;

                var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer == null) continue;

                bool dirty = false;
                if (!importer.forceToMono)
                {
                    importer.forceToMono = true;
                    dirty = true;
                }
                if (importer.ambisonic)
                {
                    importer.ambisonic = false;
                    dirty = true;
                }

                var settings = importer.defaultSampleSettings;
                if (settings.loadType != AudioClipLoadType.DecompressOnLoad)
                {
                    settings.loadType = AudioClipLoadType.DecompressOnLoad;
                    dirty = true;
                }
                if (settings.compressionFormat != AudioCompressionFormat.ADPCM)
                {
                    settings.compressionFormat = AudioCompressionFormat.ADPCM;
                    dirty = true;
                }

                if (dirty)
                {
                    importer.defaultSampleSettings = settings;
                    importer.SaveAndReimport();
                    changed++;
                }
            }

            return changed;
        }

        private static Dictionary<string, AudioClip> LoadClipsByStem(string folder)
        {
            var map = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { folder });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) continue;
                string stem = Path.GetFileNameWithoutExtension(path).Trim().ToLowerInvariant();
                if (!map.ContainsKey(stem))
                    map[stem] = clip;
            }
            return map;
        }

        private static AudioClip FindClip(
            Dictionary<string, AudioClip> clipsByStem,
            string expectedStem,
            List<string> missing,
            ref int boundCount)
        {
            if (clipsByStem.TryGetValue(expectedStem, out var exact) && exact != null)
            {
                boundCount++;
                return exact;
            }

            // Fallback: prefix match (e.g. sfx_hoe_till_1 if exact stem wasn't present)
            var prefixMatch = clipsByStem
                .Where(kv => kv.Key.StartsWith(expectedStem, StringComparison.OrdinalIgnoreCase) && kv.Value != null)
                .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();

            if (prefixMatch.Value != null)
            {
                boundCount++;
                return prefixMatch.Value;
            }

            missing.Add(expectedStem);
            return null;
        }

        private static AudioClip[] FindMatchingClips(
            Dictionary<string, AudioClip> clipsByStem,
            string prefix,
            List<string> missing,
            ref int boundCount)
        {
            var matched = clipsByStem
                .Where(kv => kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && kv.Value != null)
                .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                .Select(kv => kv.Value)
                .ToArray();

            if (matched.Length > 0)
            {
                boundCount += matched.Length;
                return matched;
            }

            missing.Add(prefix + "*");
            return Array.Empty<AudioClip>();
        }

        private static int BindFarmingSettings(GameplaySFXLibrary lib, StringBuilder report)
        {
            var asset = AssetDatabase.LoadAssetAtPath<FarmingSettings>(FarmingSettingsPath);
            if (asset == null)
            {
                report.AppendLine($"  [Skip] {FarmingSettingsPath} not found.");
                return 0;
            }

            bool changed = false;
            if (lib.waterPour != null && asset.wateringSound != lib.waterPour) { asset.wateringSound = lib.waterPour; changed = true; }
            if (lib.waterRefill != null && asset.refillSound != lib.waterRefill) { asset.refillSound = lib.waterRefill; changed = true; }
            if (changed) EditorUtility.SetDirty(asset);
            report.AppendLine($"  FarmingSettings: wateringSound={NameOf(asset.wateringSound)}, refillSound={NameOf(asset.refillSound)}");
            return changed ? 1 : 0;
        }

        private static int BindAnimalDatabase(GameplaySFXLibrary lib, StringBuilder report)
        {
            var asset = AssetDatabase.LoadAssetAtPath<AnimalDatabase>(AnimalDatabasePath);
            if (asset == null)
            {
                report.AppendLine($"  [Skip] {AnimalDatabasePath} not found.");
                return 0;
            }

            bool changed = false;
            if (lib.animalPet != null && asset.petSound != lib.animalPet) { asset.petSound = lib.animalPet; changed = true; }
            if (lib.animalHarvest != null && asset.harvestSound != lib.animalHarvest) { asset.harvestSound = lib.animalHarvest; changed = true; }
            if (lib.animalFeed != null && asset.feedSound != lib.animalFeed) { asset.feedSound = lib.animalFeed; changed = true; }
            if (changed) EditorUtility.SetDirty(asset);
            report.AppendLine($"  AnimalDatabase: pet={NameOf(asset.petSound)}, harvest={NameOf(asset.harvestSound)}, feed={NameOf(asset.feedSound)}");
            return changed ? 1 : 0;
        }

        private static int BindFishingDatabase(GameplaySFXLibrary lib, StringBuilder report)
        {
            var asset = AssetDatabase.LoadAssetAtPath<FishingDatabase>(FishingDatabasePath);
            if (asset == null)
            {
                report.AppendLine($"  [Skip] {FishingDatabasePath} not found.");
                return 0;
            }

            bool changed = false;
            if (lib.fishCast != null && asset.castClip != lib.fishCast) { asset.castClip = lib.fishCast; changed = true; }
            if (lib.fishSplash != null && asset.splashClip != lib.fishSplash) { asset.splashClip = lib.fishSplash; changed = true; }
            if (lib.fishBite != null && asset.biteClip != lib.fishBite) { asset.biteClip = lib.fishBite; changed = true; }
            if (lib.fishCatch != null && asset.catchSuccessClip != lib.fishCatch) { asset.catchSuccessClip = lib.fishCatch; changed = true; }
            if (lib.fishEscape != null && asset.escapeClip != lib.fishEscape) { asset.escapeClip = lib.fishEscape; changed = true; }
            if (changed) EditorUtility.SetDirty(asset);
            report.AppendLine($"  FishingDatabase: cast={NameOf(asset.castClip)}, splash={NameOf(asset.splashClip)}, bite={NameOf(asset.biteClip)}, catch={NameOf(asset.catchSuccessClip)}, escape={NameOf(asset.escapeClip)}");
            return changed ? 1 : 0;
        }

        private static int BindForestTreeLibrary(GameplaySFXLibrary lib, StringBuilder report)
        {
            var asset = AssetDatabase.LoadAssetAtPath<ForestTreeLibrary>(ForestTreeLibraryPath);
            if (asset == null)
            {
                report.AppendLine($"  [Skip] {ForestTreeLibraryPath} not found.");
                return 0;
            }

            bool changed = false;
            if (lib.axeChop != null && asset.chopSound != lib.axeChop) { asset.chopSound = lib.axeChop; changed = true; }
            if (lib.treeFall != null && asset.fallImpactSound != lib.treeFall) { asset.fallImpactSound = lib.treeFall; changed = true; }
            if (changed) EditorUtility.SetDirty(asset);
            report.AppendLine($"  ForestTreeLibrary: chop={NameOf(asset.chopSound)}, fall={NameOf(asset.fallImpactSound)}");
            return changed ? 1 : 0;
        }

        private static int BindSkillSystemConfig(GameplaySFXLibrary lib, StringBuilder report)
        {
            var asset = AssetDatabase.LoadAssetAtPath<SkillSystemConfig>(SkillConfigPath);
            if (asset == null)
            {
                report.AppendLine($"  [Skip] {SkillConfigPath} not found.");
                return 0;
            }

            bool changed = false;
            if (lib.expGain != null && asset.expGainClip != lib.expGain) { asset.expGainClip = lib.expGain; changed = true; }
            if (lib.levelUp != null && asset.levelUpClip != lib.levelUp) { asset.levelUpClip = lib.levelUp; changed = true; }
            if (lib.specChosen != null && asset.specializationChosenClip != lib.specChosen) { asset.specializationChosenClip = lib.specChosen; changed = true; }
            if (changed) EditorUtility.SetDirty(asset);
            report.AppendLine($"  SkillSystemConfig: exp={NameOf(asset.expGainClip)}, levelUp={NameOf(asset.levelUpClip)}, spec={NameOf(asset.specializationChosenClip)}");
            return changed ? 1 : 0;
        }

        private static int BindToolDefinitions(GameplaySFXLibrary lib, StringBuilder report)
        {
            string[] guids = AssetDatabase.FindAssets("t:ToolDefinition", new[] { "Assets/Data" });
            if (guids.Length == 0)
                guids = AssetDatabase.FindAssets("t:ToolDefinition");

            int updated = 0;
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var tool = AssetDatabase.LoadAssetAtPath<ToolDefinition>(path);
                if (tool == null) continue;

                AudioClip desired = tool.kind switch
                {
                    EquipmentKind.Hoe => lib.hoeTill,
                    EquipmentKind.Axe => lib.axeChop,
                    EquipmentKind.Pickaxe => lib.pickaxeMine,
                    EquipmentKind.Scythe => lib.scytheCut,
                    EquipmentKind.Shovel => lib.hoeTill,
                    _ => null
                };

                if (desired != null && tool.impact != desired)
                {
                    tool.impact = desired;
                    EditorUtility.SetDirty(tool);
                    updated++;
                }
            }

            report.AppendLine($"  ToolDefinitions: scanned {guids.Length}, updated {updated}.");
            return updated;
        }

        private static void EnsureFolderExists(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
            string leaf = Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(leaf))
            {
                EnsureFolderExists(parent);
                AssetDatabase.CreateFolder(parent, leaf);
            }
        }

        private static string NameOf(AudioClip clip) => clip != null ? clip.name : "<null>";
    }
}
#endif
