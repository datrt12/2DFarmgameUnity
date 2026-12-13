// ============================================================================
// [CHỨC NĂNG]: Xử lý Ngủ Chuyển Ngày & Hồi phục
// [MODULE]:    Assets/Script/Core/Farmhouse/
// [MÔ TẢ]:     Thực hiện chuỗi ngủ qua đêm (06:00 sáng hôm sau), hồi HP/Energy và tự động lưu Slot.
// ============================================================================
using System;
using System.Collections;
using FarmDungeon;
using FarmGame.Audio;
using FarmGame.MenuSystem;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmGame.Farmhouse
{
    public enum DayAdvanceReason
    {
        Sleep = 0,
        DungeonDefeat = 1
    }

    public readonly struct DayAdvanceResult
    {
        public readonly DayAdvanceReason Reason;
        public readonly GameDate PreviousDate;
        public readonly GameDate NewDate;
        public readonly int RestoredHealth;
        public readonly int MaxHealth;
        public readonly int RestoredEnergy;
        public readonly int MaxEnergy;

        public DayAdvanceResult(DayAdvanceReason reason, GameDate prev, GameDate next,
            int hp, int maxHp, int energy, int maxEnergy)
        {
            Reason = reason;
            PreviousDate = prev;
            NewDate = next;
            RestoredHealth = hp;
            MaxHealth = maxHp;
            RestoredEnergy = energy;
            MaxEnergy = maxEnergy;
        }
    }

    /// <summary>
    /// Single unified Day Advancement & Recovery coordinator for both Bed Sleep (100% HP/Stamina)
    /// and Dungeon Death Recovery (50% HP/Stamina + exit Dungeon + wake in Farmhouse Bedroom).
    /// Guarantees atomic non-reentrant execution, exact single-day advance, single crop growth step,
    /// and clean Save persistence AFTER recovery completes.
    /// </summary>
    [DefaultExecutionOrder(-850)]
    public sealed class DayAdvanceController : MonoBehaviour
    {
        public static DayAdvanceController Instance { get; private set; }
        public static bool IsAdvancing { get; private set; }

        public const int WakeUpHour = 6;

        public static event Action<DayAdvanceReason> OnDayAdvanceStarted;
        public static event Action<DayAdvanceResult> OnDayAdvanceCompleted;

        private Coroutine activeRoutine;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            IsAdvancing = false;
            OnDayAdvanceStarted = null;
            OnDayAdvanceCompleted = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap() => EnsureInstance();

        public static DayAdvanceController EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("DayAdvanceController");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<DayAdvanceController>();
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

        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        private void OnDestroy()
        {
            if (Instance == this)
            {
                IsAdvancing = false;
                Instance = null;
            }
        }

        public static (float hpFraction, float energyFraction) GetRecoveryFractions(DayAdvanceReason reason)
        {
            return reason switch
            {
                DayAdvanceReason.Sleep => (1.0f, 1.0f),
                DayAdvanceReason.DungeonDefeat => (0.5f, 0.5f),
                _ => (1.0f, 1.0f)
            };
        }

        public static void CalculateRecoveredStats(DayAdvanceReason reason, int maxHp, int maxEnergy, out int hp, out int energy)
        {
            var (hpFrac, enFrac) = GetRecoveryFractions(reason);
            int safeMaxHp = Mathf.Max(1, maxHp);
            int safeMaxEn = Mathf.Max(1, maxEnergy);
            int roundedHp = (int)Math.Round(safeMaxHp * (double)hpFrac, MidpointRounding.AwayFromZero);
            int roundedEn = (int)Math.Round(safeMaxEn * (double)enFrac, MidpointRounding.AwayFromZero);
            hp = Mathf.Clamp(Mathf.Max(1, roundedHp), 1, safeMaxHp);
            energy = Mathf.Clamp(Mathf.Max(1, roundedEn), 1, safeMaxEn);
        }

        public static bool IsPlayerInDungeon()
        {
            if (DungeonManager.Instance != null) return true;
            var active = SceneManager.GetActiveScene();
            return active.IsValid() &&
                   (string.Equals(active.path, DungeonEntrance.ScenePath, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(active.name, "Dungeon", StringComparison.OrdinalIgnoreCase));
        }

        public bool TriggerDayAdvance(DayAdvanceReason reason)
        {
            if (IsAdvancing) return false;
            var player = DungeonPlayer.Instance;
            if (player == null || !player.Ready) return false;
            if (UIStateManager.IsMainMenuScene || UIStateManager.IsLoadingScene) return false;

            IsAdvancing = true;
            activeRoutine = StartCoroutine(ExecuteDayAdvanceRoutine(reason, player));
            return true;
        }

        public void CancelForMenuCleanup()
        {
            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
                activeRoutine = null;
            }
            if (IsAdvancing && FarmGameTime.Instance != null)
                FarmGameTime.Instance.Resume();
            IsAdvancing = false;
            FarmhouseInteractionUI.Instance?.HideAllQuietly();
        }

        private IEnumerator ExecuteDayAdvanceRoutine(DayAdvanceReason reason, DungeonPlayer player)
        {
            OnDayAdvanceStarted?.Invoke(reason);

            // 1. Lock controls, pause game clock during fade, cancel in-flight actions/menus, stop velocity
            var clock = FarmGameTime.Instance;
            bool clockWasPaused = clock != null && clock.IsPaused;
            if (clock != null) clock.Pause();

            GameMenuController.Instance?.ForceCloseQuietly();
            SkillNotificationOverlay.Instance?.ForceCloseQuietly();
            FarmhouseInteractionUI.EnsureInstance().CloseChestAndDialogsQuietly();
            InventorySlotUI.CancelDrag();
            StardewInventorySlotUI.CancelDrag();

            player.Combat?.CancelAttack();
            player.Tools?.Cancel();
            player.Fishing?.CancelFishing();
            player.GetComponent<PlayerFarmActions>()?.CancelAction();
            player.HUD?.CloseModal();

            var rb = player.GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;
            var anim = player.GetComponent<Animator>();
            if (anim != null) anim.SetBool("isWalking", false);

            var ui = FarmhouseInteractionUI.EnsureInstance();
            GameDate prevDate = clock != null ? clock.Date : new GameDate(2026, 3, 1);

            // 2. Defeat fall visual (DungeonDefeat only) + Fade Out
            if (reason == DayAdvanceReason.DungeonDefeat)
            {
                UIAudioController.PlayError();
                yield return ui.ShowTransitionFadeIn(
                    LocalizationManager.Get("death.defeated_title"),
                    LocalizationManager.Get("death.defeated_subtitle"),
                    isDefeat: true);
                yield return new WaitForSecondsRealtime(1.15f);
            }
            else
            {
                GameplaySFXManager.PlaySleepChime();
                yield return ui.ShowTransitionFadeIn(
                    LocalizationManager.Get("sleep.transition_title"),
                    LocalizationManager.Get("sleep.transition_subtitle"),
                    isDefeat: false);
                yield return new WaitForSecondsRealtime(0.55f);
            }

            // 3. If not currently in Vung1.unity (e.g. DungeonDefeat in Dungeon.unity), cleanly exit Dungeon & load Vung1
            string activePath = SceneManager.GetActiveScene().path;
            if (!string.Equals(activePath, "Assets/Vung1.unity", StringComparison.OrdinalIgnoreCase))
            {
                while (SceneTransition.IsTransitioning) yield return null;

                var movement = player.GetComponent<PlayerMovement>();
                // Ensure SceneTransition doesn't double-save HP=0 state before travel
                if (SceneTransition.Request("Assets/Vung1.unity", "farmhouse-bed-return", movement, skipSave: true))
                {
                    while (SceneTransition.IsTransitioning) yield return null;
                }
                else
                {
                    var op = SceneManager.LoadSceneAsync("Assets/Vung1.unity", LoadSceneMode.Single);
                    if (op != null) while (!op.isDone) yield return null;
                }

                // Wait for Vung1 scene & RestoreFarm to finish initializing crops before advancing overnight growth!
                yield return null;
                yield return null;
                float waitTimeout = Time.unscaledTime + 3f;
                while (player.IsRestoringFarm && Time.unscaledTime < waitTimeout)
                    yield return null;
            }

            // 4. Advance Day EXACTLY ONCE to Next Day 06:00 AM (grows all crops once & updates soil/weather/season/year)
            if (clock != null)
            {
                clock.AdvanceToNextMorning(WakeUpHour);
            }
            GameDate newDate = clock != null ? clock.Date : prevDate.NextDay();

            // 5. Restore Player Health & Stamina according to DayAdvanceReason (100% for Sleep, 50% for DungeonDefeat)
            var (hpFrac, enFrac) = GetRecoveryFractions(reason);
            player.Stats.RecoverExactFraction(hpFrac, enFrac);
            player.ResetBodyVisualAfterRecovery();

            // 6. Place Player inside Farmhouse Bedroom (or safe fallback if FarmhouseController missing)
            var house = FarmhouseController.Instance ?? FindFirstObjectByType<FarmhouseController>();
            if (house != null)
            {
                house.PlacePlayerAtBedroomWakeSpawn(player.transform);
            }

            // 7. Save cleanly AFTER full recovery & day transition (never saving HP=0 or stale Dungeon state!)
            if (player.Data != null)
            {
                player.Data.currentFloor = Mathf.Clamp(player.Data.currentFloor, 1, Mathf.Max(1, player.Data.deepest));
            }
            player.SaveNow(showToast: false);

            // 8. Show Morning Summary text briefly before fading back into gameplay
            string dateBanner = LocalizationManager.FormatSaveDate(newDate.day, newDate.Season, newDate.year);
            string recoveryLine = reason == DayAdvanceReason.Sleep
                ? LocalizationManager.Format("sleep.morning_recovery", player.Stats.Health, player.Stats.maxHealth, player.Stats.Energy, player.Stats.maxEnergy)
                : LocalizationManager.Format("death.morning_recovery", player.Stats.Health, player.Stats.maxHealth, player.Stats.Energy, player.Stats.maxEnergy);

            ui.UpdateTransitionText($"{dateBanner}  •  06:00", recoveryLine);
            yield return new WaitForSecondsRealtime(reason == DayAdvanceReason.DungeonDefeat ? 1.1f : 0.75f);

            // 9. Fade back to live game, resume clock at exact 06:00, & restore control
            yield return ui.HideTransitionFadeOut();

            if (clock != null && !clockWasPaused)
                clock.Resume();

            var result = new DayAdvanceResult(
                reason, prevDate, newDate,
                player.Stats.Health, player.Stats.maxHealth,
                player.Stats.Energy, player.Stats.maxEnergy);

            IsAdvancing = false;
            activeRoutine = null;
            OnDayAdvanceCompleted?.Invoke(result);
        }
    }
}
