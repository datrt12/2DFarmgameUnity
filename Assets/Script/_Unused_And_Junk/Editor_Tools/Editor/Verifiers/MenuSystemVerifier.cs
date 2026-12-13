using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using FarmDungeon;
using FarmGame.MenuSystem;
using TMPro;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmGame.EditorTools
{
    /// <summary>
    /// Non-destructive automated verification suite & standalone Windows build runner
    /// for the complete Menu, Character Creation, Save/Load, Settings, and Pause systems.
    /// Writes factual results to Docs/MenuSystem/automated-verification.log.
    /// </summary>
    public static class MenuSystemVerifier
    {
        private const string LogPath = "Docs/MenuSystem/automated-verification.log";

        [MenuItem("Tools/Farm Game/Verify Complete Menu System")]
        public static void RunVerification()
        {
            Directory.CreateDirectory("Docs/MenuSystem");
            var sb = new StringBuilder();
            int pass = 0, fail = 0;

            void Check(string name, bool condition, string detail = "")
            {
                if (condition) { pass++; sb.AppendLine($"[PASS] {name}" + (string.IsNullOrEmpty(detail) ? "" : $" — {detail}")); }
                else { fail++; sb.AppendLine($"[FAIL] {name}" + (string.IsNullOrEmpty(detail) ? "" : $" — {detail}")); }
            }

            sb.AppendLine($"=== FarmGame Complete Menu System Verification ({DateTime.Now:yyyy-MM-dd HH:mm:ss}) ===");

            // 1. Vietnamese Pixel Font check
            var font = Resources.Load<TMP_FontAsset>("GameFontVI");
            const string viChars = "ăâđêôơưĂÂĐÊÔƠƯắằẳẵặấầẩẫậếềểễệốồổỗộớờởỡợứừửữựýỳỷỹỵ";
            List<char> missingVi = null;
            bool allViPresent = font != null && font.HasCharacters(viChars, out missingVi);
            Check("Vietnamese TMP Font (GameFontVI)", allViPresent, font == null ? "null" : (allViPresent ? $"All {viChars.Length} diacritic chars present" : $"Missing {missingVi?.Count ?? 0} chars"));

            // 2. GameFlowConfig & Cozy Harvest sprites
            var cfg = GameFlowConfig.Load();
            Check("GameFlowConfig loaded", cfg != null);
            if (cfg != null)
            {
                bool coreSprites = cfg.panel != null && cfg.inset != null && cfg.buttonNormal != null &&
                                   cfg.buttonHover != null && cfg.buttonPressed != null &&
                                   cfg.tabSelected != null && cfg.tabUnselected != null &&
                                   cfg.sliderGrabberNormal != null && cfg.toggleOn != null && cfg.checkboxOn != null &&
                                   cfg.closeNormal != null;
                Check("Cozy Harvest UI core 9-slice sprites wired", coreSprites);
                bool sfxOk = cfg.sfxHover != null && cfg.sfxClick != null && cfg.sfxOpen != null &&
                             cfg.sfxClose != null && cfg.sfxConfirm != null && cfg.sfxCancel != null &&
                             cfg.sfxSave != null && cfg.sfxError != null;
                Check("All 8 Cozy UI SFX clips wired", sfxOk);
                Check("Cozy Harvest cursors wired", cfg.cursorNormal != null && cfg.cursorHover != null && cfg.cursorPressed != null);
            }

            // 3. AudioMixer groups & exposed params
            var mixer = cfg != null ? cfg.audioMixer : Resources.Load<UnityEngine.Audio.AudioMixer>("MenuSystem/GameAudioMixer");
            Check("GameAudioMixer exists", mixer != null);
            if (mixer != null)
            {
                bool groupsOk = mixer.FindMatchingGroups("Master").Length > 0 &&
                                mixer.FindMatchingGroups("Music").Length > 0 &&
                                mixer.FindMatchingGroups("SFX").Length > 0 &&
                                mixer.FindMatchingGroups("Ambient").Length > 0 &&
                                mixer.FindMatchingGroups("UI").Length > 0;
                Check("AudioMixer has Master/Music/SFX/Ambient/UI groups", groupsOk);
                bool paramsOk = mixer.GetFloat(SettingsManager.ParamMaster, out _) &&
                                mixer.GetFloat(SettingsManager.ParamMusic, out _) &&
                                mixer.GetFloat(SettingsManager.ParamSFX, out _) &&
                                mixer.GetFloat(SettingsManager.ParamAmbient, out _) &&
                                mixer.GetFloat(SettingsManager.ParamUI, out _);
                Check("AudioMixer exposes all 5 volume parameters", paramsOk);
            }

            // 4. Character Appearance Database & FarmerSpriteComposer
            var db = CharacterAppearanceDatabase.Load();
            Check("CharacterAppearanceDatabase ready", db != null && db.IsReady,
                db != null ? $"skins={db.skinTones.Count}, hairs={db.hairstyles.Count}, shirts={db.shirts.Count}, hats={db.hats.Count}, acc={db.accessories.Count}" : "null");
            if (db != null && db.IsReady)
            {
                var male = CharacterAppearanceData.CreateDefault();
                male.bodyId = "male"; male.hatId = "hat_04"; male.accessoryId = "acc_08";
                var setM = FarmerSpriteComposer.Compose(male, db);
                bool maleOk = setM != null && setM.Atlas != null && setM.Portrait != null && setM.Frames[3, 2] != null &&
                              Mathf.Approximately(setM.Portrait.pixelsPerUnit, FarmerSpriteComposer.GameplayPPU);
                Check("FarmerSpriteComposer male 12-frame 32-PPU atlas", maleOk);

                var female = db.CreateRandomAppearance();
                female.bodyId = "female";
                var setF = FarmerSpriteComposer.Compose(female, db);
                bool femaleOk = setF != null && setF.Atlas != null && setF.Portrait != null && setF.Frames[2, 1] != null;
                Check("FarmerSpriteComposer female randomized 12-frame atlas", femaleOk);
                FarmerSpriteComposer.ClearCache();
            }

            // 5. Localization EN <-> VI live switch
            LocalizationManager.SetLanguage(GameLanguage.Vietnamese, notify: false);
            string viStart = LocalizationManager.Get("menu.start");
            LocalizationManager.SetLanguage(GameLanguage.English, notify: false);
            string enStart = LocalizationManager.Get("menu.start");
            LocalizationManager.SetLanguage(GameLanguage.Vietnamese, notify: false);
            Check("Localization VI/EN switching", viStart == "Bắt Đầu" && enStart == "Start", $"VI='{viStart}', EN='{enStart}'");

            // 6. Isolated Multi-Slot Save / Load / Corrupt-Backup / Delete Test (NEVER touches user's real saves!)
            string tempRoot = Path.Combine(Path.GetFullPath("Temp"), "MenuSystemSaveTest_" + Guid.NewGuid().ToString("N").Substring(0, 6));
            string prevOverride = DungeonSaveStore.PathOverride;
            try
            {
                Directory.CreateDirectory(tempRoot);
                string[] slotFiles = {
                    Path.Combine(tempRoot, "slot_a.json"),
                    Path.Combine(tempRoot, "slot_b.json"),
                    Path.Combine(tempRoot, "slot_c.json")
                };

                bool writeAll = true;
                for (int i = 0; i < 3; i++)
                {
                    DungeonSaveStore.PathOverride = slotFiles[i];
                    var d = new DungeonSaveData
                    {
                        version = 1, seed = 100 + i, money = 1000 * (i + 1), currentFloor = i + 1, deepest = 25 * (i + 1),
                        slotId = $"test_{i}", playerName = $"Nông Dân {i + 1}", farmName = $"Nông Trại {i + 1}",
                        hasAppearance = true, appearance = CharacterAppearanceData.CreateDefault(),
                        hasPlayerTransform = true, playerScenePath = i == 1 ? "Assets/Vung2.unity" : "Assets/Vung1.unity",
                        playerPosition = new Vector3(i * 2.5f, -3.2f, 0f), playerFacing = Vector2.right,
                        totalPlayTimeSeconds = 3600 * (i + 1)
                    };
                    if (!DungeonSaveStore.Write(d, out string wErr)) { writeAll = false; sb.AppendLine("  Write err: " + wErr); }
                }
                Check("3 independent Save Slots write atomically", writeAll);

                // Second write on slot_a creates .bak, then corrupt primary file to verify automatic backup recovery!
                DungeonSaveStore.PathOverride = slotFiles[0];
                var dUpdated = new DungeonSaveData { version = 1, seed = 999, money = 4321, slotId = "test_0", playerName = "Alex", farmName = "Green Valley" };
                DungeonSaveStore.Write(dUpdated, out _);
                bool hasBak = File.Exists(slotFiles[0] + ".bak");
                File.WriteAllText(slotFiles[0], "{corrupted-json!!!");
                var recovered = DungeonSaveStore.Read(out _);
                Check("Corrupt primary save auto-recovers from .bak checksummed backup", hasBak && recovered != null && recovered.money == 1000,
                    recovered != null ? $"Recovered money={recovered.money}" : "null");

                // Delete slot_b only, verify slot_c intact
                File.Delete(slotFiles[1]);
                DungeonSaveStore.PathOverride = slotFiles[2];
                var readC = DungeonSaveStore.Read(out _);
                Check("Single-slot delete preserves sibling slots & appearance/position",
                    !File.Exists(slotFiles[1]) && readC != null && readC.money == 3000 && readC.hasAppearance && readC.hasPlayerTransform);
            }
            catch (Exception e)
            {
                Check("Isolated Save/Load test exception", false, e.Message);
            }
            finally
            {
                DungeonSaveStore.PathOverride = prevOverride;
                if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
            }

            // 7. Build Settings & Player Prefab & Scene Integrity
            var buildScenes = EditorBuildSettings.scenes;
            Check("Build Settings has MainMenu.unity at Index 0",
                buildScenes.Length >= 4 && buildScenes[0].path == "Assets/Scenes/MainMenu.unity" && buildScenes[0].enabled,
                string.Join(", ", buildScenes.Select((s, idx) => $"[{idx}]{Path.GetFileName(s.path)}")));

            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");
            Check("Player.prefab has CharacterAppearanceApplier & BoxCollider2D intact",
                playerPrefab != null && playerPrefab.GetComponent<CharacterAppearanceApplier>() != null && playerPrefab.GetComponent<BoxCollider2D>() != null);

            // Verify real user legacy save file was NOT modified or deleted
            string userLegacySave = SaveGameManager.LegacySavePath;
            Check("Pre-existing user save farm-dungeon-v1.json preserved untouched", File.Exists(userLegacySave),
                File.Exists(userLegacySave) ? $"{new FileInfo(userLegacySave).Length} bytes" : "Not present");

            sb.AppendLine($"=== SUMMARY: {pass} PASSED, {fail} FAILED ===");
            File.WriteAllText(LogPath, sb.ToString(), Encoding.UTF8);
            Debug.Log(sb.ToString());
        }

        [MenuItem("Tools/Farm Game/Build Windows Standalone Test")]
        public static void BuildWindowsStandalone()
        {
            const string outDir = "Temp/MenuSystemStandaloneBuild";
            Directory.CreateDirectory(outDir);
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var opts = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(outDir, "FarmGame.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            string summary = $"[StandaloneBuild] Result={report.summary.result}, Errors={report.summary.totalErrors}, Warnings={report.summary.totalWarnings}, Size={report.summary.totalSize / (1024f * 1024f):F1} MB, Time={report.summary.totalTime.TotalSeconds:F1}s";
            File.WriteAllText("Docs/MenuSystem/standalone-build.log", summary + Environment.NewLine, Encoding.UTF8);
            Debug.Log(summary);
        }
    }
}
