// ============================================================================
// [CHỨC NĂNG]: Công cụ Editor Tự động Cài đặt BGM & Ambient
// [MODULE]:    Assets/Script/Core/Audio/Editor/
// [MÔ TẢ]:     Quét Assets/Audio/BGM và Assets/Audio/Ambient, tối ưu AudioImporter (Streaming/Vorbis),
//              tạo/cập nhật Resources/Audio/BGMAudioLibrary.asset, cập nhật GameFlowConfig.menuBgm
//              và vô hiệu hóa AudioSource Fire Keepers cũ trong MainMenu.unity & Vung1.unity.
// ============================================================================
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using FarmGame.MenuSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmGame.Audio.Editor
{
    public static class BGMAudioSetupTool
    {
        private const string BgmFolder = "Assets/Audio/BGM";
        private const string AmbientFolder = "Assets/Audio/Ambient";
        private const string ResourcesFolder = "Assets/Resources";
        private const string ResourcesAudioFolder = "Assets/Resources/Audio";
        private const string LibraryAssetPath = "Assets/Resources/Audio/BGMAudioLibrary.asset";
        private const string GameFlowConfigAssetPath = "Assets/Resources/MenuSystem/GameFlowConfig.asset";

        private static readonly string[] LegacyScenesToClean =
        {
            "Assets/Scenes/MainMenu.unity",
            "Assets/Vung1.unity"
        };

        private static readonly HashSet<string> SupportedAudioExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".ogg", ".mp3", ".wav", ".flac", ".aiff", ".aif"
        };

        [MenuItem("FarmGame/Audio/Setup BGM & Ambient Assets")]
        public static void SetupAll()
        {
            SetupAllWithReport();
        }

        public static string SetupAllWithReport()
        {
            var report = new StringBuilder();
            report.AppendLine("[BGMAudioSetupTool] Starting BGM & Ambient setup...");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var bgmFiles = ScanAudioClips(BgmFolder);
            var ambientFiles = ScanAudioClips(AmbientFolder);

            int reimportedCount = 0;
            reimportedCount += ConfigureImporters(bgmFiles);
            reimportedCount += ConfigureImporters(ambientFiles);

            EnsureFolder(ResourcesFolder, "Audio");
            var library = AssetDatabase.LoadAssetAtPath<BGMAudioLibrary>(LibraryAssetPath);
            bool createdLibrary = false;
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<BGMAudioLibrary>();
                AssetDatabase.CreateAsset(library, LibraryAssetPath);
                createdLibrary = true;
            }

            int boundCount = 0;
            var missingList = new List<string>();

            // Bind BGM clips
            boundCount += BindClip(bgmFiles, ref library.mainMenu, missingList, "bgm_main_menu");
            boundCount += BindClip(bgmFiles, ref library.tutorialIntro, missingList, "bgm_tutorial", "bgm_tutorial_intro");
            boundCount += BindClip(bgmFiles, ref library.farmSpring, missingList, "bgm_farm_spring");
            boundCount += BindClip(bgmFiles, ref library.farmSummer, missingList, "bgm_farm_summer");
            boundCount += BindClip(bgmFiles, ref library.farmFall, missingList, "bgm_farm_fall", "bgm_farm_autumn");
            boundCount += BindClip(bgmFiles, ref library.farmWinter, missingList, "bgm_farm_winter");
            boundCount += BindClip(bgmFiles, ref library.farmNight, missingList, "bgm_farm_night");
            boundCount += BindClip(bgmFiles, ref library.indoor, missingList, "bgm_indoor");
            boundCount += BindClip(bgmFiles, ref library.town, missingList, "bgm_town");
            boundCount += BindClip(bgmFiles, ref library.dungeon, missingList, "bgm_dungeon");

            // Bind Ambient clips
            boundCount += BindClip(ambientFiles, ref library.dayBirds, missingList, "amb_day_birds");
            boundCount += BindClip(ambientFiles, ref library.nightCrickets, missingList, "amb_night_crickets");
            boundCount += BindClip(ambientFiles, ref library.rainOutdoor, missingList, "amb_rain_outdoor");
            boundCount += BindClip(ambientFiles, ref library.rainIndoor, missingList, "amb_rain_indoor");
            boundCount += BindClip(ambientFiles, ref library.dungeonCave, missingList, "amb_dungeon_cave");

            EditorUtility.SetDirty(library);

            // Update GameFlowConfig.menuBgm
            bool updatedGameFlow = false;
            var flowConfig = AssetDatabase.LoadAssetAtPath<GameFlowConfig>(GameFlowConfigAssetPath);
            if (flowConfig != null && library.mainMenu != null)
            {
                if (flowConfig.menuBgm != library.mainMenu)
                {
                    flowConfig.menuBgm = library.mainMenu;
                    EditorUtility.SetDirty(flowConfig);
                    updatedGameFlow = true;
                }
            }

            AssetDatabase.SaveAssets();

            // Clean up legacy Fire Keepers auto-play AudioSources in MainMenu.unity & Vung1.unity
            int cleanedScenes = CleanLegacySceneBgmSources(report);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            report.AppendLine($"Library: {(createdLibrary ? "Created" : "Updated")} at {LibraryAssetPath}");
            report.AppendLine($"Reimported Streaming/Vorbis audio assets: {reimportedCount}");
            report.AppendLine($"Bound clips: {boundCount}/15");
            if (missingList.Count > 0)
                report.AppendLine($"Missing clips ({missingList.Count}): {string.Join(", ", missingList)}");
            report.AppendLine($"GameFlowConfig.menuBgm updated: {updatedGameFlow}");
            report.AppendLine($"Legacy scene BGM AudioSources cleaned: {cleanedScenes}");

            string summary = report.ToString();
            Debug.Log(summary);
            return summary;
        }

        private static Dictionary<string, string> ScanAudioClips(string folderAssetPath)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string fullDir = Path.GetFullPath(folderAssetPath);
            if (!Directory.Exists(fullDir))
                return result;

            string projectRoot = Path.GetFullPath(".").TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            foreach (string file in Directory.GetFiles(fullDir, "*.*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(file);
                if (!SupportedAudioExtensions.Contains(ext)) continue;

                string stem = Path.GetFileNameWithoutExtension(file);
                if (string.IsNullOrEmpty(stem)) continue;

                string fullFile = Path.GetFullPath(file);
                if (!fullFile.StartsWith(projectRoot, StringComparison.OrdinalIgnoreCase)) continue;
                string rel = fullFile.Substring(projectRoot.Length).Replace('\\', '/');
                if (!result.ContainsKey(stem))
                    result[stem] = rel;
            }

            return result;
        }

        private static int ConfigureImporters(Dictionary<string, string> stemToPath)
        {
            int changed = 0;
            foreach (var kvp in stemToPath)
            {
                // Never touch temporary Fire Keepers.mp3 if it still exists
                if (kvp.Key.IndexOf("Fire Keepers", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                var importer = AssetImporter.GetAtPath(kvp.Value) as AudioImporter;
                if (importer == null) continue;

                bool dirty = false;
                if (importer.forceToMono)
                {
                    importer.forceToMono = false;
                    dirty = true;
                }

                var settings = importer.defaultSampleSettings;
                if (settings.loadType != AudioClipLoadType.Streaming)
                {
                    settings.loadType = AudioClipLoadType.Streaming;
                    dirty = true;
                }
                if (settings.compressionFormat != AudioCompressionFormat.Vorbis)
                {
                    settings.compressionFormat = AudioCompressionFormat.Vorbis;
                    dirty = true;
                }
                if (Mathf.Abs(settings.quality - 0.7f) > 0.01f)
                {
                    settings.quality = 0.7f;
                    dirty = true;
                }
                if (settings.sampleRateSetting != AudioSampleRateSetting.PreserveSampleRate)
                {
                    settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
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

        private static int BindClip(
            Dictionary<string, string> map,
            ref AudioClip targetField,
            List<string> missingList,
            params string[] candidateNames)
        {
            for (int i = 0; i < candidateNames.Length; i++)
            {
                string key = candidateNames[i];
                if (map.TryGetValue(key, out string assetPath))
                {
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
                    if (clip == null)
                    {
                        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                        clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
                    }
                    if (clip != null)
                    {
                        targetField = clip;
                        return 1;
                    }
                }
            }

            if (targetField != null)
                return 1;

            if (candidateNames.Length > 0)
                missingList.Add(candidateNames[0]);
            return 0;
        }

        private static int CleanLegacySceneBgmSources(StringBuilder report)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                report.AppendLine("Skipped scene cleanup while in Play Mode.");
                return 0;
            }

            int cleanedTotal = 0;
            SceneSetup[] originalSetup = EditorSceneManager.GetSceneManagerSetup();
            bool hadUnsavedChanges = false;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    hadUnsavedChanges = true;
                    break;
                }
            }

            if (hadUnsavedChanges)
            {
                report.AppendLine("Skipped modifying scene files because open scenes have unsaved changes (BGMManager will still silence legacy sources at runtime).");
                return 0;
            }

            try
            {
                for (int i = 0; i < LegacyScenesToClean.Length; i++)
                {
                    string scenePath = LegacyScenesToClean[i];
                    if (!File.Exists(Path.GetFullPath(scenePath))) continue;

                    Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                    int sceneCleaned = 0;

                    var roots = scene.GetRootGameObjects();
                    for (int r = 0; r < roots.Length; r++)
                    {
                        var sources = roots[r].GetComponentsInChildren<AudioSource>(true);
                        for (int s = 0; s < sources.Length; s++)
                        {
                            var src = sources[s];
                            if (src == null) continue;

                            bool isFireKeepers = src.clip != null &&
                                                 src.clip.name.IndexOf("Fire Keepers", StringComparison.OrdinalIgnoreCase) >= 0;
                            string goName = src.gameObject.name;
                            bool isLegacyBgm = string.Equals(goName, "MenuBGM", StringComparison.OrdinalIgnoreCase) ||
                                               string.Equals(goName, "BGM", StringComparison.OrdinalIgnoreCase);

                            if (isFireKeepers || (isLegacyBgm && src.playOnAwake && src.loop))
                            {
                                bool modified = false;
                                if (src.playOnAwake) { src.playOnAwake = false; modified = true; }
                                if (src.enabled) { src.enabled = false; modified = true; }
                                if (isFireKeepers && src.clip != null) { src.clip = null; modified = true; }
                                if (modified)
                                {
                                    EditorUtility.SetDirty(src);
                                    sceneCleaned++;
                                }
                            }
                        }
                    }

                    if (sceneCleaned > 0)
                    {
                        EditorSceneManager.MarkSceneDirty(scene);
                        EditorSceneManager.SaveScene(scene);
                        cleanedTotal += sceneCleaned;
                        report.AppendLine($"Cleaned {sceneCleaned} legacy BGM AudioSource(s) in {scenePath}.");
                    }
                }
            }
            finally
            {
                if (originalSetup != null && originalSetup.Length > 0)
                    EditorSceneManager.RestoreSceneManagerSetup(originalSetup);
            }

            return cleanedTotal;
        }

        private static void EnsureFolder(string parent, string childName)
        {
            string full = $"{parent}/{childName}";
            if (!AssetDatabase.IsValidFolder(parent))
            {
                string grandParent = Path.GetDirectoryName(parent)?.Replace('\\', '/');
                string parentName = Path.GetFileName(parent);
                if (!string.IsNullOrEmpty(grandParent) && !string.IsNullOrEmpty(parentName))
                    AssetDatabase.CreateFolder(grandParent, parentName);
            }
            if (!AssetDatabase.IsValidFolder(full))
                AssetDatabase.CreateFolder(parent, childName);
        }
    }
}
#endif
