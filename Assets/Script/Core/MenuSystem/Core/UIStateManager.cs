// ============================================================================
// [CHỨC NĂNG]: Điều phối Trạng thái UI & Fade Scene
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Quản lý trạng thái Pause/Loading toàn cục và chuyển Scene kèm màn hình chờ mượt.
// ============================================================================
using System;
using System.Collections;
using FarmDungeon;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmGame.MenuSystem
{
    /// <summary>
    /// Pre-frame centralized UI state observer and async scene-loading coordinator.
    /// Runs at execution order -3000 so ESC priority never double-triggers across modals and PauseMenu.
    /// </summary>
    [DefaultExecutionOrder(-3000)]
    public sealed class UIStateManager : MonoBehaviour
    {
        public static UIStateManager Instance { get; private set; }

        public static bool HadGameplayModalAtFrameStart { get; private set; }
        public static bool IsLoadingScene { get; private set; }
        public static bool IsGameplayPaused => PauseMenuController.IsPaused;

        public static bool IsMainMenuScene
        {
            get
            {
                var active = SceneManager.GetActiveScene();
                return active.IsValid() && string.Equals(active.name, "MainMenu", StringComparison.OrdinalIgnoreCase);
            }
        }

        private LoadingScreenController loadingScreen;
        private AudioListener fallbackAudioListener;
        private int lastEscapeConsumedFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            HadGameplayModalAtFrameStart = false;
            IsLoadingScene = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            EnsureInstance();
        }

        public static UIStateManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("UIStateManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<UIStateManager>();
            return Instance;
        }

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            // Snapshot whether any gameplay modal is open BEFORE other scripts process ESC this frame.
            HadGameplayModalAtFrameStart = IsAnyGameplayModalOpen();
        }

        public static void ConsumeEscapeThisFrame()
        {
            if (Instance != null) Instance.lastEscapeConsumedFrame = Time.frameCount;
        }

        public static bool WasEscapeConsumedThisFrame =>
            Instance != null && Instance.lastEscapeConsumedFrame == Time.frameCount;

        public static bool IsAnyGameplayModalOpen()
        {
            if (GameTestMenu.IsOpen || GameTestMenu.BlocksInput) return true;
            if (CalendarUI.IsOpen || TradingUI.AnyOpen) return true;
            if (PlayerHUDController.ModalOpen) return true;
            if (DungeonPlayer.DungeonModalOpen) return true;
            if (InventorySlotUI.IsDragging || StardewInventorySlotUI.IsDragging) return true;
            if (SkillNotificationOverlay.IsSpecializationModalOpen || SkillNotificationOverlay.IsLevelUpPopupOpen) return true;
            if (FarmGame.Farmhouse.DayAdvanceController.IsAdvancing || FarmGame.Farmhouse.FarmhouseInteractionUI.IsModalOpen) return true;
            if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueOpen()) return true;
            if (FarmGame.Tutorial.TutorialIntroManager.IsTutorialModalOpen) return true;
            var bag = FindFirstObjectByType<InventoryUI>();
            if (bag != null && bag.IsOpen && !GameMenuController.IsMenuOpen) return true;
            return false;
        }

        public LoadingScreenController EnsureLoadingScreen()
        {
            if (loadingScreen != null) return loadingScreen;
            var go = new GameObject("LoadingScreenController");
            go.transform.SetParent(transform, false);
            loadingScreen = go.AddComponent<LoadingScreenController>();
            return loadingScreen;
        }

        /// <summary>
        /// Safely destroys all persistent gameplay session objects (Player, Inventory HUD, Trading Canvas,
        /// Dialogue Canvas) before returning to MainMenu or switching save slots, preventing leaked state.
        /// </summary>
        public static void CleanupGameplaySession()
        {
            Time.timeScale = 1f;
            PauseMenuController.ForceCloseQuietly();
            SkillNotificationOverlay.Instance?.ForceCloseQuietly();
            FarmGame.Farmhouse.DayAdvanceController.Instance?.CancelForMenuCleanup();
            InventorySlotUI.CancelDrag();

            DestroyIfFound<PlayerPersistence>();
            if (DungeonPlayer.Instance != null)
            {
                DungeonPlayer.Instance.gameObject.SetActive(false);
                Destroy(DungeonPlayer.Instance.gameObject);
            }
            DestroyIfFound<FarmInventoryPresentation>();
            DestroyIfFound<PersistentTradingCanvas>();
            DestroyIfFound<UIManager>();

            // Keep FarmGameTime and PlayerHUDController alive (they self-hide on MainMenu and rebind cleanly).
            if (FarmGameTime.Instance != null)
            {
                FarmGameTime.Instance.Pause();
            }
            if (PlayerHUDController.Instance != null)
            {
                PlayerHUDController.Instance.HideForMainMenu();
            }
            GameplayEnvironment.ResetForMenu();
            SceneSpawnManager.ResetForMenu();
            SceneTransition.ResetForMenu();
            FarmGame.Skills.SkillManager.Instance?.ResetAllToZero(notify: false);
        }

        private static void DestroyIfFound<T>() where T : Component
        {
            var objs = FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var obj in objs)
            {
                if (obj != null && obj.gameObject != null)
                {
                    obj.gameObject.SetActive(false);
                    Destroy(obj.gameObject);
                }
            }
        }

        public void LoadSceneWithFade(string scenePathOrName, string statusKey, bool cleanupGameplayBeforeLoad, Action onSceneReady = null)
        {
            if (IsLoadingScene) return;
            StartCoroutine(LoadSceneRoutine(scenePathOrName, statusKey, cleanupGameplayBeforeLoad, onSceneReady));
        }

        private IEnumerator LoadSceneRoutine(string scenePathOrName, string statusKey, bool cleanupGameplayBeforeLoad, Action onSceneReady)
        {
            IsLoadingScene = true;
            Time.timeScale = 1f;
            var loader = EnsureLoadingScreen();
            try
            {
                yield return loader.FadeIn(LocalizationManager.Get(statusKey));

                if (cleanupGameplayBeforeLoad)
                {
                    CleanupGameplaySession();
                    UpdateFallbackAudioListener(true);
                    yield return null;
                }

                if (!Application.CanStreamedLevelBeLoaded(scenePathOrName))
                {
                    Debug.LogError($"[UIStateManager] Scene cannot be loaded (not in Build Settings?): {scenePathOrName}");
                    UpdateFallbackAudioListener(false);
                    yield return loader.FadeOut();
                    yield break;
                }

                var op = SceneManager.LoadSceneAsync(scenePathOrName, LoadSceneMode.Single);
                if (op != null)
                {
                    while (!op.isDone)
                    {
                        loader.SetProgress(op.progress);
                        yield return null;
                    }
                }

                UpdateFallbackAudioListener(false);
                yield return null;
                onSceneReady?.Invoke();
                yield return null;

                // Keep the loading screen opaque until persistent Player initialization and any immediate
                // redirect (e.g., Character Creation -> Vung1 bootstrap -> TutorialIntro) settle.
                if (!IsMainMenuScene)
                {
                    float settleDeadline = Time.unscaledTime + 8f;
                    while (Time.unscaledTime < settleDeadline &&
                           (!string.IsNullOrEmpty(SaveGameManager.PendingTargetScenePath) ||
                            SceneTransition.IsTransitioning ||
                            (DungeonPlayer.Instance != null && !DungeonPlayer.Instance.Ready)))
                    {
                        yield return null;
                    }
                    yield return null;
                }

                yield return loader.FadeOut();
            }
            finally
            {
                UpdateFallbackAudioListener(false);
                if (loader != null) loader.ForceHide();
                IsLoadingScene = false;
            }
        }

        public bool TransitionToSceneWithSpawn(
            string scenePath,
            string spawnId,
            string statusKey,
            bool saveAfterArrive,
            Vector3 fallbackPosition,
            Action onBeforeLoad = null,
            Action onFailed = null)
        {
            if (IsLoadingScene || string.IsNullOrEmpty(scenePath) || !Application.CanStreamedLevelBeLoaded(scenePath))
            {
                onFailed?.Invoke();
                return false;
            }

            StartCoroutine(TransitionToSceneWithSpawnRoutine(
                scenePath, spawnId, statusKey, saveAfterArrive, fallbackPosition, onBeforeLoad, onFailed));
            return true;
        }

        private IEnumerator TransitionToSceneWithSpawnRoutine(
            string scenePath,
            string spawnId,
            string statusKey,
            bool saveAfterArrive,
            Vector3 fallbackPosition,
            Action onBeforeLoad,
            Action onFailed)
        {
            IsLoadingScene = true;
            Time.timeScale = 1f;
            var loader = EnsureLoadingScreen();
            try
            {
                yield return loader.FadeIn(LocalizationManager.Get(statusKey));

                float waitDeadline = Time.unscaledTime + 3f;
                while (SceneTransition.IsTransitioning && Time.unscaledTime < waitDeadline)
                    yield return null;

                var player = SceneSpawnManager.ResolvePlayer();
                var movement = player != null ? player.GetComponent<PlayerMovement>() : null;
                if (player == null || movement == null)
                {
                    Debug.LogWarning("[UIStateManager] TransitionToSceneWithSpawn failed: active Player/PlayerMovement missing.");
                    yield return loader.FadeOut();
                    onFailed?.Invoke();
                    yield break;
                }

                onBeforeLoad?.Invoke();

                if (!SceneTransition.Request(scenePath, spawnId, movement, skipSave: true))
                {
                    Debug.LogWarning($"[UIStateManager] SceneTransition.Request rejected for {scenePath}.");
                    yield return loader.FadeOut();
                    onFailed?.Invoke();
                    yield break;
                }

                while (SceneTransition.IsTransitioning)
                    yield return null;

                yield return null;
                yield return null;

                player = SceneSpawnManager.ResolvePlayer();
                if (player != null)
                {
                    if (!string.IsNullOrEmpty(SceneTransition.PendingSpawnID))
                    {
                        SceneTransition.ConsumeSpawn();
                        SceneSpawnManager.WarpPlayerToPoint(player, fallbackPosition, Vector2.down);
                    }

                    SceneSpawnManager.EnsureSinglePersistentCameraAndListener(player);

                    var bodyTransform = player.transform.Find("Visual/Body");
                    var bodyRenderer = bodyTransform != null
                        ? bodyTransform.GetComponent<SpriteRenderer>()
                        : player.GetComponent<SpriteRenderer>();
                    if (bodyRenderer != null)
                        bodyRenderer.enabled = true;

                    if (DungeonPlayer.Instance != null && DungeonPlayer.Instance.Recovering)
                        DungeonPlayer.Instance.ResetBodyVisualAfterRecovery();
                }

                if (saveAfterArrive && DungeonPlayer.Instance != null && DungeonPlayer.Instance.Ready)
                    DungeonPlayer.Instance.SaveNow();

                UpdateFallbackAudioListener(false);
                yield return loader.FadeOut();
            }
            finally
            {
                UpdateFallbackAudioListener(false);
                if (loader != null) loader.ForceHide();
                IsLoadingScene = false;
            }
        }

        private void UpdateFallbackAudioListener(bool activeDuringTransition)
        {
            if (activeDuringTransition)
            {
                bool hasOtherEnabled = false;
                foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                {
                    if (listener != null && listener != fallbackAudioListener && listener.isActiveAndEnabled)
                    {
                        hasOtherEnabled = true;
                        break;
                    }
                }

                if (!hasOtherEnabled)
                {
                    if (fallbackAudioListener == null)
                    {
                        fallbackAudioListener = gameObject.GetComponent<AudioListener>();
                        if (fallbackAudioListener == null)
                            fallbackAudioListener = gameObject.AddComponent<AudioListener>();
                    }
                    fallbackAudioListener.enabled = true;
                }
                else if (fallbackAudioListener != null)
                {
                    fallbackAudioListener.enabled = false;
                }
            }
            else if (fallbackAudioListener != null)
            {
                fallbackAudioListener.enabled = false;
            }
        }
    }
}
