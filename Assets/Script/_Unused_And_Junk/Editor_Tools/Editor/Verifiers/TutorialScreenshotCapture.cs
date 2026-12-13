using System;
using System.Collections;
using System.IO;
using FarmDungeon;
using FarmGame.Crafting;
using FarmGame.Farmhouse;
using FarmGame.Fishing;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmGame.EditorTools
{
    /// <summary>
    /// Captures live Play Mode screenshots of Fishing, Crafting, Farmhouse, and Forest Trees
    /// into Assets/Screenshots/Report/ for Tutorial.docx.
    /// </summary>
    [InitializeOnLoad]
    public static class TutorialScreenshotCapture
    {
        private const string FlagKey = "FarmGame_RunTutorialScreenshotCapture";
        private const string ShotsDir = "Assets/Screenshots/Report";

        static TutorialScreenshotCapture()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("Tools/Farm Game/Capture Tutorial Screenshots")]
        public static void StartCapture()
        {
            if (EditorApplication.isPlaying) return;
            Directory.CreateDirectory(ShotsDir);
            EditorSceneManager.OpenScene("Assets/Vung1.unity", OpenSceneMode.Single);
            SessionState.SetBool(FlagKey, true);
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            if (!SessionState.GetBool(FlagKey, false)) return;
            SessionState.SetBool(FlagKey, false);

            var runnerGo = new GameObject("__TutorialCaptureRunner");
            UnityEngine.Object.DontDestroyOnLoad(runnerGo);
            runnerGo.AddComponent<CaptureRunner>();
        }

        private sealed class CaptureRunner : MonoBehaviour
        {
            private IEnumerator Start()
            {
                string tempSave = Path.Combine(
                    Path.GetFullPath("Temp"),
                    "TutorialCapture_" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".json");
                string prevOverride = DungeonSaveStore.PathOverride;
                DungeonSaveStore.PathOverride = tempSave;

                float wait = 0f;
                while ((DungeonPlayer.Instance == null || !DungeonPlayer.Instance.Ready) && wait < 8f)
                {
                    wait += Time.unscaledDeltaTime;
                    yield return null;
                }
                yield return WaitFrames(15);

                var dp = DungeonPlayer.Instance;
                if (dp == null)
                {
                    Debug.LogError("[TutorialScreenshotCapture] DungeonPlayer not ready.");
                    CleanupAndExit(prevOverride, tempSave);
                    yield break;
                }

                // 1. Forest Trees (16_forest_trees.png) - move player next to a Mature ForestTree
                var trees = FindObjectsByType<ForestTree>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                ForestTree targetTree = null;
                foreach (var t in trees)
                {
                    if (t != null && t.Stage == ForestTreeStage.Mature)
                    {
                        targetTree = t;
                        break;
                    }
                }
                if (targetTree != null)
                {
                    dp.transform.position = targetTree.transform.position + new Vector3(-0.9f, -0.7f, 0f);
                    yield return WaitFrames(15);
                }
                yield return CaptureShot("16_forest_trees.png");

                // 2. Crafting Station UI (14_crafting_station.png) - open Cooking Oven
                var craftUi = CraftingStationUIController.EnsureInstance();
                craftUi.Open("tutorial_oven", CraftingStationKind.CookingOven);
                yield return WaitFrames(15);
                yield return CaptureShot("14_crafting_station.png");
                craftUi.Close(quiet: true);
                yield return WaitFrames(8);

                // 3. Fishing Minigame UI (13_fishing_minigame.png) - start 4K mania fishing
                var fishCtrl = dp.GetComponent<PlayerFishingController>();
                if (fishCtrl == null) fishCtrl = FindFirstObjectByType<PlayerFishingController>();
                var fishDb = FishingDatabase.LoadDefault();
                if (fishCtrl != null && fishDb != null)
                {
                    var fishEntry = fishDb.FindById("fish_salmon") ?? fishDb.FindById("fish_carp") ?? fishDb.entries[0];
                    var mg = fishCtrl.MinigameUI ?? dp.GetComponent<FishingMinigameUI>() ?? dp.gameObject.AddComponent<FishingMinigameUI>();
                    mg.StartMinigame(fishDb, fishEntry, fishingLevel: 3, fishingSpeedMult: 1f, spawnTreasure: true, _ => { });
                    // Wait ~1.2s so rhythm notes are visibly scrolling in the 4 lanes
                    float elapsed = 0f;
                    while (elapsed < 1.2f && mg.IsRunning)
                    {
                        elapsed += Time.unscaledDeltaTime;
                        yield return null;
                    }
                    yield return CaptureShot("13_fishing_minigame.png");
                    mg.HideMinigame();
                    yield return WaitFrames(8);
                }

                // 4. Farmhouse Interior (15_farmhouse_interior.png)
                var house = FarmhouseController.Instance ?? FindFirstObjectByType<FarmhouseController>();
                if (house != null)
                {
                    house.EnterHouse();
                    float houseWait = 0f;
                    while ((house.IsTransitioningDoor || !house.IsPlayerInside) && houseWait < 4f)
                    {
                        houseWait += Time.unscaledDeltaTime;
                        yield return null;
                    }
                    yield return WaitFrames(18);
                }
                yield return CaptureShot("15_farmhouse_interior.png");

                Debug.Log("[TutorialScreenshotCapture] Captured all 4 tutorial screenshots successfully.");
                CleanupAndExit(prevOverride, tempSave);
            }

            private void CleanupAndExit(string prevOverride, string tempSave)
            {
                DungeonSaveStore.PathOverride = prevOverride;
                try
                {
                    if (File.Exists(tempSave)) File.Delete(tempSave);
                    if (File.Exists(tempSave + ".bak")) File.Delete(tempSave + ".bak");
                }
                catch { }
                EditorApplication.isPlaying = false;
                Destroy(gameObject);
            }

            private static IEnumerator WaitFrames(int count)
            {
                for (int i = 0; i < count; i++) yield return null;
            }

            private static IEnumerator CaptureShot(string fileName)
            {
                string fullPath = Path.GetFullPath(Path.Combine(ShotsDir, fileName));
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(fullPath);
                for (int i = 0; i < 12; i++) yield return null;
            }
        }
    }
}
