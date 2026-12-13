// ============================================================================
// [CHỨC NĂNG]: Điều phối Giao diện HUD Stardew
// [MODULE]:    Assets/Script/Core/HUD/
// [MÔ TẢ]:     Tự khởi tạo HUD bền vững, ẩn trên MainMenu và đồng bộ thanh Máu/Năng lượng theo Scene.
// ============================================================================
using System.Collections;
using FarmDungeon;
using FarmGame.MenuSystem;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmGame.HUD.Stardew
{
    /// <summary>
    /// Persistent Stardew Valley style In-Game HUD root controller.
    /// Hosts:
    /// - Top-Right: DateTimeHUD (Date, Weather, Season, AM/PM Clock + rotating hand) & CurrencyHUD (Gold box)
    /// - Bottom-Right: EnergyBarUI (always visible in gameplay) + HealthBarUI (shown ONLY inside Dungeon.unity)
    /// Strictly preserves Inventory UI & Hotbar untouched and reuses existing FarmGameTime, FarmWeather,
    /// PlayerCurrency, and PlayerStats directly.
    /// </summary>
    [DefaultExecutionOrder(-120)]
    public sealed class StardewHUDController : MonoBehaviour
    {
        public static StardewHUDController Instance { get; private set; }
        public static bool IsActive => Instance != null && Instance.isActiveAndEnabled;

        [Header("Sub-HUD Modules")]
        [SerializeField] private Canvas hudCanvas;
        [SerializeField] private DateTimeHUD dateTimeHud;
        [SerializeField] private CurrencyHUD currencyHud;
        [SerializeField] private VitalBarUI energyBar;
        [SerializeField] private VitalBarUI healthBar;

        private DungeonPlayer boundPlayer;
        private PlayerStats boundStats;
        private Coroutine bindRoutine;

        public DateTimeHUD DateTime => dateTimeHud;
        public CurrencyHUD Currency => currencyHud;
        public VitalBarUI EnergyBar => energyBar;
        public VitalBarUI HealthBar => healthBar;
        public bool HealthBarVisible => healthBar != null && healthBar.gameObject.activeSelf;
        public bool EnergyBarVisible => energyBar != null && energyBar.gameObject.activeSelf;

        public static bool IsInDungeonScene =>
            string.Equals(SceneManager.GetActiveScene().path, DungeonEntrance.ScenePath, System.StringComparison.OrdinalIgnoreCase);

        public static bool IsInTutorialScene =>
            string.Equals(SceneManager.GetActiveScene().name, "TutorialIntro", System.StringComparison.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var prefab = Resources.Load<GameObject>("HUD/StardewHUD");
            if (prefab != null) Instantiate(prefab);
        }

        public void ConfigureReferences(Canvas canvas, DateTimeHUD dt, CurrencyHUD cur, VitalBarUI energy, VitalBarUI health)
        {
            hudCanvas = canvas;
            dateTimeHud = dt;
            currencyHud = cur;
            energyBar = energy;
            healthBar = health;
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
            if (hudCanvas == null) hudCanvas = GetComponent<Canvas>();
            RefreshSceneVisibility();
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            StartBinding();
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            UnbindPlayer();
        }

        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            UnbindPlayer();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RefreshSceneVisibility();
            if (!UIStateManager.IsMainMenuScene)
            {
                dateTimeHud?.BindClock();
                if (boundPlayer == null) StartBinding();
            }
            else
            {
                UnbindPlayer();
            }
        }

        private void StartBinding()
        {
            if (bindRoutine != null) StopCoroutine(bindRoutine);
            bindRoutine = StartCoroutine(BindToPlayerRoutine());
        }

        private IEnumerator BindToPlayerRoutine()
        {
            while (UIStateManager.IsMainMenuScene || DungeonPlayer.Instance == null || !DungeonPlayer.Instance.Ready)
            {
                RefreshSceneVisibility();
                yield return null;
            }

            BindPlayer(DungeonPlayer.Instance);
            dateTimeHud?.BindClock();
            RefreshSceneVisibility();
            bindRoutine = null;
        }

        private void BindPlayer(DungeonPlayer dp)
        {
            if (dp == boundPlayer && dp != null) return;
            UnbindPlayer();
            boundPlayer = dp;
            if (boundPlayer == null) return;

            currencyHud?.Bind(boundPlayer.Currency);

            boundStats = boundPlayer.Stats;
            if (boundStats != null)
            {
                boundStats.OnEnergyChanged += HandleEnergyChanged;
                boundStats.OnHealthChanged += HandleHealthChanged;
                energyBar?.SetValue(boundStats.Energy, boundStats.maxEnergy, immediate: true);
                healthBar?.SetValue(boundStats.Health, boundStats.maxHealth, immediate: true);
            }
        }

        private void UnbindPlayer()
        {
            if (boundStats != null)
            {
                boundStats.OnEnergyChanged -= HandleEnergyChanged;
                boundStats.OnHealthChanged -= HandleHealthChanged;
                boundStats = null;
            }
            currencyHud?.Unbind();
            boundPlayer = null;
        }

        private void HandleEnergyChanged(int current, int maximum)
        {
            energyBar?.SetValue(current, maximum, immediate: false);
        }

        private void HandleHealthChanged(int current, int maximum)
        {
            healthBar?.SetValue(current, maximum, immediate: false);
        }

        // [Cập nhật cuối khung] Đồng bộ hiển thị, camera hoặc vị trí sau Update
        private void LateUpdate()
        {
            if (hudCanvas == null) return;
            bool shouldShow = !UIStateManager.IsMainMenuScene &&
                              !UIStateManager.IsLoadingScene &&
                              boundPlayer != null &&
                              !boundPlayer.ModalBlocked;
            if (hudCanvas.enabled != shouldShow)
                hudCanvas.enabled = shouldShow;

            if (shouldShow && healthBar != null)
            {
                bool showHealth = IsInDungeonScene || IsInTutorialScene;
                if (healthBar.gameObject.activeSelf != showHealth)
                {
                    healthBar.gameObject.SetActive(showHealth);
                    if (showHealth && boundStats != null)
                        healthBar.SetValue(boundStats.Health, boundStats.maxHealth, immediate: true);
                }
                energyBar?.SetReadoutOffsetX(showHealth ? -72f : -10f);
            }
        }

        public void RefreshSceneVisibility()
        {
            bool onMenu = UIStateManager.IsMainMenuScene;
            if (hudCanvas != null)
                hudCanvas.enabled = !onMenu && boundPlayer != null;

            bool inDungeonOrTutorial = !onMenu && (IsInDungeonScene || IsInTutorialScene);
            if (healthBar != null)
                healthBar.gameObject.SetActive(inDungeonOrTutorial);
            if (energyBar != null)
                energyBar.gameObject.SetActive(!onMenu);
        }
    }
}
