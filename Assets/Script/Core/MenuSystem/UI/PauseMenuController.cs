// ============================================================================
// [CHỨC NĂNG]: Điều khiển Menu Tạm dừng (ESC)
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Mở/đóng bảng tạm dừng trong gameplay, đóng băng Time.timeScale = 0 và khóa điều khiển người chơi.
// ============================================================================
using UnityEngine;

namespace FarmGame.MenuSystem
{
    /// <summary>
    /// Compatibility facade unifying Pause Menu with GameMenuController (single Stardew-style tabbed menu).
    /// Prevents duplicate pause windows while keeping PauseMenuController.IsPaused, OpenPauseMenu(),
    /// ResumeGame(), and ForceCloseQuietly() 100% API-compatible for all callers.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public sealed class PauseMenuController : MonoBehaviour
    {
        public static PauseMenuController Instance { get; private set; }
        public static bool IsPaused { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            IsPaused = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            EnsureInstance();
        }

        public static PauseMenuController EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("PauseMenuController");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<PauseMenuController>();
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
            GameMenuController.EnsureInstance();
        }

        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        private void OnDestroy()
        {
            if (Instance == this)
            {
                IsPaused = false;
                Instance = null;
            }
        }

        internal static void SyncPausedState(bool paused)
        {
            IsPaused = paused;
        }

        public void OpenPauseMenu()
        {
            GameMenuController.EnsureInstance().Open(GameMenuTab.Inventory);
        }

        public void ResumeGame(bool quiet = false)
        {
            if (GameMenuController.Instance != null)
                GameMenuController.Instance.Close(quiet);
            else
                IsPaused = false;
        }

        public static void ForceCloseQuietly()
        {
            IsPaused = false;
            if (GameMenuController.Instance != null)
                GameMenuController.Instance.ForceCloseQuietly();
        }
    }
}
