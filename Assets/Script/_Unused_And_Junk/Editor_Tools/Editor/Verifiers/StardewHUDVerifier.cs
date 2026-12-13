using System;
using System.Collections;
using System.IO;
using System.Text;
using FarmDungeon;
using FarmGame.HUD.Stardew;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmGame.EditorTools
{
    /// <summary>
    /// On-demand Play Mode verification & real Game View screenshot capture
    /// testing Stardew HUD across Farm (Vung1) -> Dungeon -> Farm transitions.
    /// Uses an isolated temp save path so user saves stay completely untouched.
    /// </summary>
    [InitializeOnLoad]
    public static class StardewHUDVerifier
    {
        private const string FlagKey = "FarmGame_RunStardewHUDVerify";
        private const string OutDir = "Docs/HUD";
        private const string LogPath = "Docs/HUD/stardew-hud-verification.log";

        static StardewHUDVerifier()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("Tools/Farm Game/Verify & Capture Stardew HUD")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) return;
            Directory.CreateDirectory(OutDir);
            EditorSceneManager.OpenScene("Assets/Vung1.unity", OpenSceneMode.Single);
            SessionState.SetBool(FlagKey, true);
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            if (!SessionState.GetBool(FlagKey, false)) return;
            SessionState.SetBool(FlagKey, false);

            var go = new GameObject("__StardewHUDVerifyRunner");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<VerifyHost>();
        }

        private sealed class VerifyHost : MonoBehaviour
        {
            private IEnumerator Start()
            {
                string tempSave = Path.Combine(Path.GetFullPath("Temp"), "StardewHUDVerify_" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".json");
                string prevOverride = DungeonSaveStore.PathOverride;
                DungeonSaveStore.PathOverride = tempSave;

                var sb = new StringBuilder();
                int pass = 0, fail = 0;
                void Assert(string name, bool cond, string detail = "")
                {
                    if (cond) { pass++; sb.AppendLine($"[PASS] {name}" + (string.IsNullOrEmpty(detail) ? "" : $" — {detail}")); }
                    else { fail++; sb.AppendLine($"[FAIL] {name}" + (string.IsNullOrEmpty(detail) ? "" : $" — {detail}")); }
                }

                sb.AppendLine($"=== Stardew Valley HUD Live Play Mode Verification ({DateTime.Now:yyyy-MM-dd HH:mm:ss}) ===");

                float wait = 0f;
                while ((DungeonPlayer.Instance == null || !DungeonPlayer.Instance.Ready || StardewHUDController.Instance == null) && wait < 6f)
                {
                    wait += Time.unscaledDeltaTime;
                    yield return null;
                }
                yield return WaitFrames(10);

                var hud = StardewHUDController.Instance;
                var dp = DungeonPlayer.Instance;
                Assert("StardewHUDController booted on Farm (Vung1)", hud != null && dp != null && dp.Ready);

                // Verify Clock advances and formats AM/PM
                if (FarmGameTime.Instance != null)
                {
                    FarmGameTime.Instance.Advance(230 * FarmGameTime.Instance.RealSecondsPerGameMinute); // 6:00 am -> 9:50 am
                }
                yield return WaitFrames(4);
                Assert("DateTimeHUD displays live in-game Date & AM/PM Clock",
                    hud.DateTime != null && !string.IsNullOrEmpty(hud.DateTime.CurrentDateText) && hud.DateTime.CurrentTimeText.Contains("am"),
                    hud.DateTime != null ? $"Date='{hud.DateTime.CurrentDateText}', Time='{hud.DateTime.CurrentTimeText}'" : "null");

                // Verify live Currency update
                int startMoney = dp.Currency.Money;
                dp.Currency.AddMoney(3307);
                yield return WaitFrames(3);
                string expectedMoney = (startMoney + 3307).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
                Assert("CurrencyHUD updates live from PlayerCurrency",
                    hud.Currency != null && hud.Currency.CurrentMoneyText == expectedMoney,
                    $"Shown='{hud.Currency?.CurrentMoneyText}', Expected='{expectedMoney}'");

                // Verify Farm vital visibility: Energy ONLY (Health hidden)
                Assert("Farm HUD shows EnergyBar and hides HealthBar", hud.EnergyBarVisible && !hud.HealthBarVisible);

                // Verify Energy consumption updates vertical fill
                dp.Stats.ConsumeEnergy(83); // 270 -> 187
                yield return WaitUnscaled(0.30f);
                Assert("EnergyBar fill reflects real PlayerStats energy (187/270)",
                    hud.EnergyBar != null && Mathf.Abs(hud.EnergyBar.FillAmount - (187f / 270f)) < 0.03f,
                    $"Fill={hud.EnergyBar?.FillAmount:F3}, Readout={hud.EnergyBar?.ReadoutText}");

                // Verify Inventory UI untouched & Top-Left / Top-Right layout separation
                var invUi = FindFirstObjectByType<InventoryUI>(FindObjectsInactive.Include);
                var hotbar = FindFirstObjectByType<HotbarUI>(FindObjectsInactive.Include);
                Assert("Inventory UI & Hotbar untouched", dp.Inventory.GetSlotCount() >= 20 && invUi != null && hotbar != null);

                var charInfo = PlayerHUDController.Instance != null ? PlayerHUDController.Instance.transform.Find("Character information") : null;
                Assert("Legacy left Player Information panel removed/hidden", charInfo == null || !charInfo.gameObject.activeInHierarchy);

                var dtRect = hud.DateTime.GetComponent<RectTransform>();
                var miniRim = PlayerHUDController.Instance != null ? PlayerHUDController.Instance.transform.Find("Minimap rim") as RectTransform : null;
                Assert("DateTime+Currency HUD anchored at TOP-LEFT", dtRect.anchorMin == new Vector2(0f, 1f) && dtRect.position.x < Screen.width * 0.35f,
                    $"anchor={dtRect.anchorMin}, posX={dtRect.position.x:F1}");
                Assert("Minimap stays at TOP-RIGHT", miniRim != null && miniRim.anchorMin == new Vector2(1f, 1f) && miniRim.position.x > Screen.width * 0.65f,
                    miniRim != null ? $"anchor={miniRim.anchorMin}, posX={miniRim.position.x:F1}" : "null");
                Assert("Top-Left Clock HUD and Top-Right Minimap do not overlap", miniRim != null && dtRect.position.x + dtRect.rect.width * 0.5f < miniRim.position.x - miniRim.rect.width * 0.5f);

                // Screenshot 1: Farm HUD
                yield return CaptureShot("StardewHUD_01_Farm.png");

                // Transition to Dungeon.unity
                var op = SceneManager.LoadSceneAsync(DungeonEntrance.ScenePath, LoadSceneMode.Single);
                while (op != null && !op.isDone) yield return null;
                float dWait = 0f;
                while ((DungeonManager.Instance == null || DungeonManager.Instance.Transitioning) && dWait < 5f)
                {
                    dWait += Time.unscaledDeltaTime;
                    yield return null;
                }
                yield return WaitFrames(8);

                Assert("Dungeon HUD reveals HealthBar alongside EnergyBar", hud.HealthBarVisible && hud.EnergyBarVisible);

                // Verify HealthBar sits to the LEFT of EnergyBar
                float healthX = hud.HealthBar.GetComponent<RectTransform>().position.x;
                float energyX = hud.EnergyBar.GetComponent<RectTransform>().position.x;
                Assert("HealthBar positioned to the LEFT of EnergyBar", healthX < energyX, $"healthX={healthX:F1}, energyX={energyX:F1}");

                // Verify Health damage updates vertical fill & preserves Energy across travel
                dp.Stats.TakeDamage(35); // 100 -> 65
                yield return WaitUnscaled(0.30f);
                Assert("HealthBar fill reflects real PlayerStats HP (65/100)",
                    Mathf.Abs(hud.HealthBar.FillAmount - 0.65f) < 0.03f,
                    $"Fill={hud.HealthBar.FillAmount:F3}, Readout={hud.HealthBar.ReadoutText}");
                Assert("Energy value preserved across Farm -> Dungeon travel", dp.Stats.Energy == 187, $"Energy={dp.Stats.Energy}");

                // Screenshot 2: Dungeon HUD
                yield return CaptureShot("StardewHUD_02_Dungeon.png");

                // Return to Farm (Vung1) and verify HealthBar hides immediately
                var backOp = SceneManager.LoadSceneAsync("Assets/Vung1.unity", LoadSceneMode.Single);
                while (backOp != null && !backOp.isDone) yield return null;
                yield return WaitFrames(12);
                Assert("Leaving Dungeon hides HealthBar and keeps EnergyBar visible", !hud.HealthBarVisible && hud.EnergyBarVisible);

                // Cleanup temp save
                DungeonSaveStore.PathOverride = prevOverride;
                if (File.Exists(tempSave)) File.Delete(tempSave);
                if (File.Exists(tempSave + ".bak")) File.Delete(tempSave + ".bak");

                sb.AppendLine($"=== STARDEW HUD SUMMARY: {pass} PASSED, {fail} FAILED ===");
                File.WriteAllText(LogPath, sb.ToString(), Encoding.UTF8);
                Debug.Log(sb.ToString());

                EditorApplication.isPlaying = false;
                Destroy(gameObject);
            }

            private static IEnumerator WaitFrames(int count)
            {
                for (int i = 0; i < count; i++) yield return null;
            }

            private static IEnumerator WaitUnscaled(float sec)
            {
                float t = 0f;
                while (t < sec) { t += Time.unscaledDeltaTime; yield return null; }
            }

            private static IEnumerator CaptureShot(string fileName)
            {
                string fullPath = Path.GetFullPath(Path.Combine(OutDir, fileName));
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(fullPath);
                for (int i = 0; i < 8; i++) yield return null;
            }
        }
    }
}
