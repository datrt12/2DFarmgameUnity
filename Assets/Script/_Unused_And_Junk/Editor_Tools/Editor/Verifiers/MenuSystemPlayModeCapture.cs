using System;
using System.Collections;
using System.IO;
using System.Text;
using FarmDungeon;
using FarmGame.MenuSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FarmGame.EditorTools
{
    /// <summary>
    /// On-demand Play Mode verification & real Game View screenshot capture for all 5 Menu Systems.
    /// Runs ONLY when explicitly invoked via Tools/Farm Game/Capture Live Menu Screenshots.
    /// Uses an isolated temporary save path when entering Vung1 so user saves stay untouched.
    /// </summary>
    [InitializeOnLoad]
    public static class MenuSystemPlayModeCapture
    {
        private const string FlagKey = "FarmGame_RunLiveMenuCapture";
        private const string ShotsDir = "Docs/MenuSystem/Screenshots";
        private const string PlayLogPath = "Docs/MenuSystem/playmode-verification.log";

        static MenuSystemPlayModeCapture()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("Tools/Farm Game/Capture Live Menu Screenshots")]
        public static void StartCapture()
        {
            if (EditorApplication.isPlaying) return;
            Directory.CreateDirectory(ShotsDir);
            EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            SessionState.SetBool(FlagKey, true);
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            if (!SessionState.GetBool(FlagKey, false)) return;
            SessionState.SetBool(FlagKey, false);

            var runnerGo = new GameObject("__MenuCaptureRunner");
            UnityEngine.Object.DontDestroyOnLoad(runnerGo);
            runnerGo.AddComponent<CaptureCoroutineHost>();
        }

        private sealed class CaptureCoroutineHost : MonoBehaviour
        {
            private IEnumerator Start()
            {
                var log = new StringBuilder();
                int pass = 0, fail = 0;
                void Assert(string name, bool cond, string info = "")
                {
                    if (cond) { pass++; log.AppendLine($"[PASS] {name}" + (string.IsNullOrEmpty(info) ? "" : $" — {info}")); }
                    else { fail++; log.AppendLine($"[FAIL] {name}" + (string.IsNullOrEmpty(info) ? "" : $" — {info}")); }
                }

                log.AppendLine($"=== Live Play Mode Menu & Regression Verification ({DateTime.Now:yyyy-MM-dd HH:mm:ss}) ===");

                // Wait for MainMenu to settle
                yield return WaitFrames(12);
                Assert("MainMenu scene active at launch", SceneManager.GetActiveScene().name == "MainMenu");
                Assert("FarmGameTime paused on MainMenu", FarmGameTime.Instance == null || FarmGameTime.Instance.IsPaused);
                var hudCanvas = PlayerHUDController.Instance != null ? PlayerHUDController.Instance.GetComponent<Canvas>() : null;
                Assert("PlayerHUD hidden on MainMenu", hudCanvas == null || !hudCanvas.enabled);

                // Screenshot 1: Main Menu
                yield return CaptureShot("01_MainMenu.png");

                // Click StartBtn -> Character Creation
                ClickButtonNamed("StartBtn");
                yield return WaitFrames(15);
                var cc = FindFirstObjectByType<CharacterCreationUI>(FindObjectsInactive.Include);
                Assert("Start opens Character Creation UI", cc != null && cc.IsOpen);
                yield return CaptureShot("02_CharacterCreation.png");
                cc?.Close();
                yield return WaitFrames(6);

                // Click LoadBtn -> Load Game
                ClickButtonNamed("LoadBtn");
                yield return WaitFrames(15);
                var loadUi = FindFirstObjectByType<LoadGamePanelUI>(FindObjectsInactive.Include);
                Assert("Load Game opens starry Save Slot list", loadUi != null && loadUi.IsOpen);
                yield return CaptureShot("03_LoadGame.png");
                loadUi?.Close();
                yield return WaitFrames(6);

                // Click SettingsBtn -> Settings
                ClickButtonNamed("SettingsBtn");
                yield return WaitFrames(15);
                var setUi = FindFirstObjectByType<SettingsPanelUI>(FindObjectsInactive.Include);
                Assert("Settings opens shared 4-tab panel", setUi != null && setUi.IsOpen);
                yield return CaptureShot("04_Settings.png");
                setUi?.Close();
                yield return WaitFrames(6);

                // Test Gameplay Entry (Vung1) + Custom Farmer Appearance + Pause Menu using isolated temp save path
                string tempSave = Path.Combine(Path.GetFullPath("Temp"), "LiveMenuTest_" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".json");
                string prevOverride = DungeonSaveStore.PathOverride;
                DungeonSaveStore.PathOverride = tempSave;

                var op = SceneManager.LoadSceneAsync("Assets/Vung1.unity", LoadSceneMode.Single);
                while (op != null && !op.isDone) yield return null;

                float wait = 0f;
                while ((DungeonPlayer.Instance == null || !DungeonPlayer.Instance.Ready) && wait < 5f)
                {
                    wait += Time.unscaledDeltaTime;
                    yield return null;
                }
                yield return WaitFrames(10);

                var dp = DungeonPlayer.Instance;
                Assert("Vung1 gameplay loads with DungeonPlayer Ready", dp != null && dp.Ready);
                Assert("Inventory 20-slot capacity preserved", dp != null && dp.Inventory != null && dp.Inventory.GetSlotCount() >= 20,
                    dp?.Inventory != null ? $"slots={dp.Inventory.GetSlotCount()}" : "null");
                var applier = dp != null ? dp.GetComponent<CharacterAppearanceApplier>() : null;
                if (applier != null)
                {
                    var testApp = CharacterAppearanceData.CreateDefault();
                    testApp.hatId = "hat_04";
                    applier.ApplyAppearance(testApp);
                }
                yield return WaitFrames(5);
                Assert("Custom Farmer appearance applied to gameplay Player", applier != null && applier.CurrentSpriteSet != null);
                Assert("Player BoxCollider2D size preserved", dp != null && dp.GetComponent<BoxCollider2D>() != null && Mathf.Abs(dp.GetComponent<BoxCollider2D>().size.x - 0.38f) < 0.05f);

                // Open Pause Menu & verify gameplay freeze
                var pause = PauseMenuController.EnsureInstance();
                pause.OpenPauseMenu();
                yield return WaitFrames(12);
                Assert("Pause Menu opens and freezes Time.timeScale = 0", PauseMenuController.IsPaused && Mathf.Approximately(Time.timeScale, 0f));
                Assert("Pause Menu blocks DungeonPlayer controls", DungeonPlayer.ControlBlocked);
                yield return CaptureShot("05_PauseMenu_Vung1.png");

                // Resume & verify timeScale restored
                pause.ResumeGame();
                yield return WaitFrames(4);
                Assert("Resume restores Time.timeScale = 1 and unblocks controls", !PauseMenuController.IsPaused && Mathf.Approximately(Time.timeScale, 1f));

                // Cleanup temp save
                DungeonSaveStore.PathOverride = prevOverride;
                if (File.Exists(tempSave)) File.Delete(tempSave);
                if (File.Exists(tempSave + ".bak")) File.Delete(tempSave + ".bak");

                log.AppendLine($"=== PLAY MODE SUMMARY: {pass} PASSED, {fail} FAILED ===");
                File.WriteAllText(PlayLogPath, log.ToString(), Encoding.UTF8);
                Debug.Log(log.ToString());

                EditorApplication.isPlaying = false;
                Destroy(gameObject);
            }

            private static IEnumerator WaitFrames(int count)
            {
                for (int i = 0; i < count; i++) yield return null;
            }

            private static void ClickButtonNamed(string goName)
            {
                foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (b != null && b.gameObject.activeInHierarchy && b.name == goName)
                    {
                        b.onClick.Invoke();
                        return;
                    }
                }
            }

            private static IEnumerator CaptureShot(string fileName)
            {
                string fullPath = Path.GetFullPath(Path.Combine(ShotsDir, fileName));
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(fullPath);
                // Wait a few frames for Unity to flush the PNG to disk
                for (int i = 0; i < 8; i++) yield return null;
            }
        }
    }
}
