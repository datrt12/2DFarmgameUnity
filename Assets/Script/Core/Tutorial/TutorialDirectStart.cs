// ============================================================================
// [CHỨC NĂNG]: Khởi chạy trực tiếp Màn Hướng dẫn trong Editor
// [MODULE]:    Assets/Script/Core/Tutorial/
// [MÔ TẢ]:     Nếu mở trực tiếp TutorialIntro.unity khi chưa có DungeonPlayer, tự nạp qua Vung1 rồi quay lại TutorialIntro.
// ============================================================================
using System.Collections;
using FarmDungeon;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmGame.Tutorial
{
    public sealed class TutorialDirectStart : MonoBehaviour
    {
        private static bool redirecting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => redirecting = false;

        private void Awake()
        {
            if (DungeonPlayer.Instance != null || redirecting)
            {
                Destroy(gameObject);
                return;
            }
            redirecting = true;
            DontDestroyOnLoad(gameObject);
            StartCoroutine(BootstrapRoutine());
        }

        private IEnumerator BootstrapRoutine()
        {
            var op = SceneManager.LoadSceneAsync(TutorialConstants.FarmScenePath);
            if (op != null)
            {
                while (!op.isDone) yield return null;
            }
            yield return null;

            float deadline = Time.unscaledTime + 10f;
            while ((DungeonPlayer.Instance == null || !DungeonPlayer.Instance.Ready) && Time.unscaledTime < deadline)
                yield return null;

            if (DungeonPlayer.Instance != null)
            {
                var movement = DungeonPlayer.Instance.GetComponent<PlayerMovement>();
                SceneTransition.Request(TutorialConstants.TutorialScenePath, TutorialConstants.TutorialSpawnID, movement, skipSave: true);
                while (SceneTransition.IsTransitioning) yield return null;
            }

            redirecting = false;
            Destroy(gameObject);
        }
    }
}
