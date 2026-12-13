// ============================================================================
// [CHỨC NĂNG]: Giao diện Cửa hàng Tổng hợp & Thợ rèn
// [MODULE]:    Assets/Script/Core/NPCShop/
// [MÔ TẢ]:     Hiển thị danh mục mua/bán, tab nâng cấp công cụ và tính tổng giá theo số lượng.
// ============================================================================
using System;
using System.Collections.Generic;
using FarmDungeon;
using FarmGame.Animals;
using FarmGame.MenuSystem;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FarmGame.NPCShop
{
    public enum NPCShopWindowMode
    {
        Closed = 0,
        MerchantBuy = 1,
        MerchantSell = 2,
        BlacksmithUpgrade = 3,
        BlacksmithBuyMinerals = 4,
        BlacksmithSellMinerals = 5,
        BlacksmithRetrieve = 6,
        MerchantBuyAnimals = 7,
        MerchantSellAnimals = 8
    }

    /// <summary>
    /// Cozy Pixel Art – Rustic Farm UI controller for both Sigma (General Merchant)
    /// and Cô gái bán than! (Blacksmith / Tool Upgrade).
    /// Clean single-border wooden frames, warm cream panels, unified ShopButtonWidget controls,
    /// uncluttered product/upgrade lists, compact single-row currency display, live 20-slot
    /// inventory tray, and compact non-obstructive floating tooltips.
    /// </summary>
    [DefaultExecutionOrder(460)]
    public sealed class NPCShopUIController : MonoBehaviour
    {
        public static NPCShopUIController Instance { get; private set; }
        public static bool IsAnyOpen => Instance != null && Instance.IsOpen;

        public bool IsOpen { get; private set; }
        public NPCShopWindowMode CurrentMode { get; private set; } = NPCShopWindowMode.Closed;

        private StardewShopSprites shopSprites;
        private StardewMenuSprites menuSprites;

        // Active runtime context
        private bool isBlacksmithSession;
        private ShopCatalogData activeCatalog;
        private ToolUpgradeConfig activeUpgradeConfig;
        private MonoBehaviour activeNpcOwner;
        private Transform activeNpcTransform;
        private Action onClosedCallback;

        private Inventory playerInventory;
        private PlayerCurrency playerWallet;

        // Selection state
        private MerchantCategoryFilter merchantFilter = MerchantCategoryFilter.All;
        private ShopCatalogEntry selectedBuyEntry;
        private int buyQuantity = 1;
        private int selectedSellSlot = -1;
        private int sellQuantity = 1;
        private ToolUpgradeOption selectedUpgradeOption;
        private readonly List<ToolUpgradeOption> cachedUpgradeOptions = new();
        private AnimalSpeciesConfig selectedBuyAnimal;
        private FarmAnimalRecord selectedSellAnimal;

        // Canvas & Root
        private Canvas shopCanvas;
        private GameObject backdropRoot;
        private RectTransform layoutAnchor;
        private ConfirmationDialog confirmDialog;

        // Left Column (Portrait + Nameplate + Dialogue)
        private Image portraitImage;
        private TextMeshProUGUI npcNameLabel;
        private TextMeshProUGUI dialogueText;

        // Top Mode Tabs & Close Button
        private RectTransform modeTabsBar;
        private readonly List<(NPCShopWindowMode mode, ShopButtonWidget widget)> modeTabs = new();
        private ShopButtonWidget closeShopBtn;

        // Main Right Window
        private RectTransform mainWindowRt;
        private GameObject categoryFilterBar;
        private readonly List<(MerchantCategoryFilter filter, ShopButtonWidget widget)> categoryButtons = new();
        private TextMeshProUGUI seasonPillText;

        // Scrollable List Area
        private GameObject scrollSectionRoot;
        private ScrollRect listScrollRect;
        private RectTransform listContentRt;
        private Button scrollUpBtn;
        private Button scrollDownBtn;
        private TextMeshProUGUI emptyListLabel;

        // Specialized Panels inside Main Window (Sell / Retrieve)
        private GameObject sellDetailPanel;
        private Image sellItemIcon;
        private TextMeshProUGUI sellItemName;
        private TextMeshProUGUI sellItemMeta;
        private TextMeshProUGUI sellQtyLabel;
        private TextMeshProUGUI sellTotalLabel;
        private ShopButtonWidget sellMinusBtn, sellPlusBtn, sellHalfBtn, sellAllBtn, sellConfirmBtn;

        private GameObject retrievePanel;
        private Image retrieveToolIcon;
        private TextMeshProUGUI retrieveTitleText;
        private TextMeshProUGUI retrieveDescText;
        private ShopButtonWidget retrieveConfirmBtn;

        // Footer Action Bar inside Main Window (Buy & Upgrade)
        private GameObject footerBarRoot;
        private TextMeshProUGUI footerSummaryText;
        private GameObject buyQtyControlsRoot;
        private TextMeshProUGUI buyQtyValueText;
        private ShopButtonWidget buyMinusBtn, buyPlusBtn, buyPlus5Btn, buyMaxBtn;
        private ShopButtonWidget footerPrimaryBtn;
        private ShopButtonWidget footerCancelBtn;

        // Bottom Row (Currency Pill + Player Inventory 10x2)
        private TextMeshProUGUI goldAmountText;
        private RectTransform invGridRoot;
        private readonly List<ShopInventorySlotWidget> invSlots = new();

        // Compact Floating Tooltip
        private RectTransform tooltipRoot;
        private TextMeshProUGUI tooltipTitle;
        private TextMeshProUGUI tooltipCategory;
        private TextMeshProUGUI tooltipDesc;
        private GameObject tooltipPriceRow;
        private TextMeshProUGUI tooltipPriceText;

        // Cozy Pixel Art – Rustic Farm Palette
        private static readonly Color BgCream = new(0.957f, 0.890f, 0.757f, 1f);         // #F4E3C1
        private static readonly Color PanelCream = new(0.980f, 0.941f, 0.847f, 1f);      // #FAF0D8
        private static readonly Color RowEvenBg = new(0.984f, 0.949f, 0.863f, 1f);       // #FBF2DC
        private static readonly Color RowOddBg = new(0.961f, 0.914f, 0.808f, 1f);        // #F5E9CE
        private static readonly Color RowHoverBg = new(0.992f, 0.918f, 0.725f, 1f);      // #FDEAB9
        private static readonly Color RowSelectedBg = new(0.973f, 0.855f, 0.565f, 1f);   // #F8DA90
        private static readonly Color RowDisabledBg = new(0.910f, 0.867f, 0.776f, 1f);   // #E8DDC6
        private static readonly Color RowDivider = new(0.855f, 0.761f, 0.592f, 0.85f);   // #DAC297
        private static readonly Color SelectedAccent = new(0.796f, 0.486f, 0.145f, 1f);  // #CB7C25
        private static readonly Color InkDark = new(0.239f, 0.129f, 0.059f, 1f);         // #3D210F
        private static readonly Color InkMuted = new(0.435f, 0.318f, 0.231f, 1f);        // #6F513B
        private static readonly Color CurrencyGold = new(0.675f, 0.427f, 0.067f, 1f);    // #AC6D11
        private static readonly Color SoftGreenText = new(0.235f, 0.482f, 0.180f, 1f);   // #3C7B2E
        private static readonly Color SoftRedText = new(0.714f, 0.227f, 0.169f, 1f);     // #B63A2B
        private static readonly Color QtyBoxFill = new(0.996f, 0.973f, 0.910f, 1f);      // #FEF8E8
        private static readonly Color QtyBoxBorder = new(0.725f, 0.545f, 0.357f, 1f);    // #B98B5B

        private float lastTransactionTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            NPCShopState.AnyOpen = false;
        }

        public static NPCShopUIController EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("NPCShopUIController");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<NPCShopUIController>();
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
            shopSprites = StardewShopSprites.Load();
            menuSprites = StardewMenuSprites.Load();
            BuildUI();
            ForceCloseQuiet();
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            SceneManager.activeSceneChanged += OnSceneChanged;
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= OnSceneChanged;
            if (IsOpen) Close(quiet: true);
        }

        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        private void OnDestroy()
        {
            if (Instance == this)
            {
                NPCShopState.AnyOpen = false;
                Instance = null;
            }
        }

        private void OnSceneChanged(Scene prev, Scene next)
        {
            if (IsOpen) Close(quiet: true);
        }

        // =====================================================================
        // PUBLIC OPEN / CLOSE ENTRY POINTS
        // =====================================================================

        public bool OpenGeneralMerchant(ShopCatalogData catalog, MonoBehaviour npcOwner = null, Action onClosed = null)
        {
            if (catalog == null) catalog = ShopCatalogData.LoadGeneralMerchant();
            if (catalog == null)
            {
                Debug.LogError("[NPCShopUIController] GeneralMerchantCatalog missing in Resources/NPCShop!");
                return false;
            }

            if (!CanOpenSession(catalog)) return false;

            int hour = FarmGameTime.Instance != null ? FarmGameTime.Instance.HourOfDay : 10;
            if (!catalog.IsOpenAtHour(hour))
            {
                DungeonPlayer.Instance?.HUD?.Toast(string.IsNullOrWhiteSpace(catalog.closedHoursLine)
                    ? $"Cửa hàng mở cửa từ {catalog.openHour:00}:00 đến {catalog.closeHour:00}:00."
                    : catalog.closedHoursLine);
                return false;
            }

            BeginSession(isBlacksmith: false, catalog, null, npcOwner, onClosed);
            SetPortrait(catalog.npcPortrait != null ? catalog.npcPortrait : shopSprites?.merchantPortrait, catalog.npcDisplayName);
            SetDialogue(catalog.greetingLine);

            RebuildModeTabs();
            merchantFilter = MerchantCategoryFilter.All;
            SwitchMode(NPCShopWindowMode.MerchantBuy, playAudio: false);
            return true;
        }

        public bool OpenBlacksmith(ToolUpgradeConfig upgradeConfig, ShopCatalogData mineralCatalog, MonoBehaviour npcOwner = null, Action onClosed = null)
        {
            if (upgradeConfig == null) upgradeConfig = ToolUpgradeConfig.Load();
            if (mineralCatalog == null) mineralCatalog = ShopCatalogData.LoadBlacksmithMinerals();
            if (upgradeConfig == null || mineralCatalog == null)
            {
                Debug.LogError("[NPCShopUIController] Blacksmith config or mineral catalog missing in Resources/NPCShop!");
                return false;
            }

            if (!CanOpenSession(mineralCatalog)) return false;

            int hour = FarmGameTime.Instance != null ? FarmGameTime.Instance.HourOfDay : 10;
            if (!mineralCatalog.IsOpenAtHour(hour))
            {
                DungeonPlayer.Instance?.HUD?.Toast(mineralCatalog.closedHoursLine);
                return false;
            }

            BeginSession(isBlacksmith: true, mineralCatalog, upgradeConfig, npcOwner, onClosed);
            SetPortrait(upgradeConfig.npcPortrait != null ? upgradeConfig.npcPortrait : shopSprites?.blacksmithPortrait, upgradeConfig.blacksmithName);

            var mgr = ToolUpgradeManager.EnsureInstance();
            mgr.EvaluateCompletion(notifyPlayer: false);

            RebuildModeTabs();

            if (mgr.HasCompletedJobReady)
            {
                SetDialogue(string.Format(upgradeConfig.readyToRetrieveLine, mgr.ActiveJob.toolDisplayName));
                SwitchMode(NPCShopWindowMode.BlacksmithRetrieve, playAudio: false);
            }
            else if (mgr.HasActiveJob)
            {
                int rem = mgr.ActiveJob.RemainingDays(mgr.GetCurrentDaySerial());
                SetDialogue(string.Format(upgradeConfig.inProgressLine, rem));
                SwitchMode(NPCShopWindowMode.BlacksmithUpgrade, playAudio: false);
            }
            else
            {
                SetDialogue(upgradeConfig.greetingLine);
                SwitchMode(NPCShopWindowMode.BlacksmithUpgrade, playAudio: false);
            }
            return true;
        }

        private bool CanOpenSession(ShopCatalogData catalog)
        {
            if (IsOpen || NPCShopState.AnyOpen) return false;
            if (GameTestMenu.BlocksInput || CalendarUI.IsOpen || TradingUI.AnyOpen || PlayerHUDController.ModalOpen) return false;
            if (GameMenuController.IsMenuOpen || PauseMenuController.IsPaused || UIStateManager.IsLoadingScene) return false;
            if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueOpen()) return false;

            var dp = DungeonPlayer.Instance;
            if (dp == null || dp.Inventory == null || dp.Currency == null) return false;
            return catalog != null;
        }

        private void BeginSession(bool isBlacksmith, ShopCatalogData catalog, ToolUpgradeConfig upgradeCfg, MonoBehaviour npcOwner, Action onClosed)
        {
            var dp = DungeonPlayer.Instance;
            playerInventory = dp.Inventory;
            playerWallet = dp.Currency;

            dp.Tools?.Cancel();
            dp.Combat?.CancelAttack();
            dp.GetComponent<PlayerFarmActions>()?.CancelAction();
            var rb = dp.GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;

            isBlacksmithSession = isBlacksmith;
            activeCatalog = catalog;
            activeUpgradeConfig = upgradeCfg;
            activeNpcOwner = npcOwner;
            activeNpcTransform = npcOwner != null ? npcOwner.transform : null;
            onClosedCallback = onClosed;

            npcOwner?.GetComponent<NPCController>()?.SetTalking(true);

            selectedBuyEntry = null;
            buyQuantity = 1;
            selectedSellSlot = -1;
            sellQuantity = 1;
            selectedUpgradeOption = null;

            IsOpen = true;
            NPCShopState.AnyOpen = true;
            backdropRoot.SetActive(true);
            confirmDialog?.HideQuiet();
            HideTooltip();

            playerInventory.OnInventoryChanged += HandlePlayerDataChanged;
            playerWallet.OnMoneyChanged += HandleMoneyChanged;
            ToolUpgradeManager.EnsureInstance().OnUpgradeStateChanged += HandleUpgradeStateChanged;

            CozyButtonFeedback.ResetCursor();
            UIAudioController.PlayOpen();
        }

        public void Close(bool quiet = false)
        {
            if (!IsOpen && (backdropRoot == null || !backdropRoot.activeSelf)) return;

            if (playerInventory != null) playerInventory.OnInventoryChanged -= HandlePlayerDataChanged;
            if (playerWallet != null) playerWallet.OnMoneyChanged -= HandleMoneyChanged;
            if (ToolUpgradeManager.Instance != null) ToolUpgradeManager.Instance.OnUpgradeStateChanged -= HandleUpgradeStateChanged;

            activeNpcOwner?.GetComponent<NPCController>()?.SetTalking(false);
            var cb = onClosedCallback;

            IsOpen = false;
            CurrentMode = NPCShopWindowMode.Closed;
            NPCShopState.AnyOpen = false;
            activeCatalog = null;
            activeUpgradeConfig = null;
            activeNpcOwner = null;
            activeNpcTransform = null;
            onClosedCallback = null;
            selectedBuyEntry = null;
            selectedSellSlot = -1;
            selectedUpgradeOption = null;

            HideTooltip();
            confirmDialog?.HideQuiet();
            if (backdropRoot != null) backdropRoot.SetActive(false);

            cb?.Invoke();
            if (!quiet) UIAudioController.PlayClose();
        }

        private void ForceCloseQuiet()
        {
            IsOpen = false;
            CurrentMode = NPCShopWindowMode.Closed;
            NPCShopState.AnyOpen = false;
            if (backdropRoot != null) backdropRoot.SetActive(false);
            HideTooltip();
            confirmDialog?.HideQuiet();
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (!IsOpen) return;

            if (tooltipRoot != null && tooltipRoot.gameObject.activeSelf)
                UpdateTooltipPosition();

            if (activeNpcOwner != null && !activeNpcOwner.isActiveAndEnabled)
            {
                Close(quiet: true);
                return;
            }
            if (activeNpcTransform != null && DungeonPlayer.Instance != null)
            {
                if (Vector2.Distance(activeNpcTransform.position, DungeonPlayer.Instance.transform.position) > 6.5f)
                {
                    Close();
                    return;
                }
            }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (confirmDialog != null && confirmDialog.IsOpen)
                    confirmDialog.CancelByEscape();
                else
                    Close();
                UIStateManager.ConsumeEscapeThisFrame();
            }
        }

        private void HandlePlayerDataChanged()
        {
            if (IsOpen) RefreshAll();
        }

        private void HandleMoneyChanged(int _)
        {
            if (IsOpen) RefreshAll();
        }

        private void HandleUpgradeStateChanged()
        {
            if (!IsOpen) return;
            RebuildModeTabs();
            RefreshAll();
        }

        // =====================================================================
        // MODE & CATEGORY SWITCHING
        // =====================================================================

        public void SwitchMode(NPCShopWindowMode mode, bool playAudio = true)
        {
            CurrentMode = mode;
            selectedBuyEntry = null;
            buyQuantity = 1;
            selectedSellSlot = -1;
            sellQuantity = 1;
            selectedUpgradeOption = null;
            selectedBuyAnimal = null;
            selectedSellAnimal = null;
            HideTooltip();
            if (playAudio) UIAudioController.PlayClick();

            UpdateModeTabVisuals();
            RefreshAll();
            ResetListScrollToTop();
        }

        private void SetMerchantFilter(MerchantCategoryFilter filter)
        {
            merchantFilter = filter;
            selectedBuyEntry = null;
            buyQuantity = 1;
            UIAudioController.PlayClick();
            RefreshAll();
            ResetListScrollToTop();
        }

        private void ResetListScrollToTop()
        {
            if (listScrollRect == null) return;
            Canvas.ForceUpdateCanvases();
            listScrollRect.verticalNormalizedPosition = 1f;
        }

        private void SetPortrait(Sprite sprite, string displayName)
        {
            if (portraitImage != null)
            {
                portraitImage.sprite = sprite;
                portraitImage.enabled = sprite != null;
            }
            if (npcNameLabel != null)
                npcNameLabel.text = string.IsNullOrWhiteSpace(displayName) ? "NPC" : displayName;
        }

        private void SetDialogue(string message)
        {
            if (dialogueText != null)
                dialogueText.text = message ?? "";
        }

        // =====================================================================
        // MASTER REFRESH
        // =====================================================================

        public void RefreshAll()
        {
            if (!IsOpen || playerInventory == null || playerWallet == null) return;

            RefreshGoldDisplay();
            RefreshInventoryGrid();

            bool isBuyMode = CurrentMode == NPCShopWindowMode.MerchantBuy || CurrentMode == NPCShopWindowMode.BlacksmithBuyMinerals;
            bool isSellMode = CurrentMode == NPCShopWindowMode.MerchantSell || CurrentMode == NPCShopWindowMode.BlacksmithSellMinerals;
            bool isUpgradeMode = CurrentMode == NPCShopWindowMode.BlacksmithUpgrade;
            bool isRetrieveMode = CurrentMode == NPCShopWindowMode.BlacksmithRetrieve;
            bool isBuyAnimalMode = CurrentMode == NPCShopWindowMode.MerchantBuyAnimals;
            bool isSellAnimalMode = CurrentMode == NPCShopWindowMode.MerchantSellAnimals;

            categoryFilterBar.SetActive(CurrentMode == NPCShopWindowMode.MerchantBuy);
            if (scrollSectionRoot != null)
            {
                var srt = scrollSectionRoot.GetComponent<RectTransform>();
                srt.offsetMin = new Vector2(0f, 76f);
                srt.offsetMax = new Vector2(0f, CurrentMode == NPCShopWindowMode.MerchantBuy ? -44f : 0f);
            }
            scrollSectionRoot.SetActive(isBuyMode || isUpgradeMode || isBuyAnimalMode || isSellAnimalMode);
            sellDetailPanel.SetActive(isSellMode);
            retrievePanel.SetActive(isRetrieveMode);
            footerBarRoot.SetActive(isBuyMode || isUpgradeMode || isBuyAnimalMode || isSellAnimalMode);

            if (CurrentMode == NPCShopWindowMode.MerchantBuy)
                RefreshCategoryBar();

            if (isBuyMode)
                RefreshBuyList();
            else if (isUpgradeMode)
                RefreshUpgradeList();
            else if (isSellMode)
                RefreshSellPanel();
            else if (isRetrieveMode)
                RefreshRetrievePanel();
            else if (isBuyAnimalMode)
                RefreshBuyAnimalsList();
            else if (isSellAnimalMode)
                RefreshSellAnimalsList();
        }

        private void RefreshGoldDisplay()
        {
            if (goldAmountText != null && playerWallet != null)
                goldAmountText.text = $"{playerWallet.Money:N0} G";
        }

        private void RefreshInventoryGrid()
        {
            var items = playerInventory.GetItems();
            int count = Mathf.Max(20, items.Count);
            EnsureInventorySlots(count);

            bool isSellMode = CurrentMode == NPCShopWindowMode.MerchantSell || CurrentMode == NPCShopWindowMode.BlacksmithSellMinerals;

            for (int i = 0; i < invSlots.Count; i++)
            {
                bool active = i < count;
                invSlots[i].gameObject.SetActive(active);
                if (!active) continue;

                var stack = i < items.Count ? items[i] : null;
                bool canSell = stack != null && stack.item != null &&
                               ShopTransactionService.CanShopBuyFromPlayer(activeCatalog, stack.item, out _, out _);

                invSlots[i].Bind(stack, sellableHighlight: canSell, dimUnsellable: isSellMode);
                invSlots[i].SetSelected(isSellMode && i == selectedSellSlot);
            }
        }

        private void RefreshCategoryBar()
        {
            var season = FarmGameTime.Instance != null ? FarmGameTime.Instance.Season : SeasonType.Spring;
            if (seasonPillText != null)
                seasonPillText.text = $"Mùa: {ShopTransactionService.ShortSeasonName(season)}";

            foreach (var c in categoryButtons)
                c.widget.SetSelected(c.filter == merchantFilter);
        }

        // =====================================================================
        // BUY LIST (SIGMA & CÔ GÁI BÁN THAN! MINERALS)
        // =====================================================================

        private void RefreshBuyList()
        {
            ClearListContent();
            if (activeCatalog == null || activeCatalog.products == null)
            {
                ShowEmptyListMessage("Hiện không có mặt hàng nào.");
                RefreshBuyFooter();
                return;
            }

            SeasonType currentSeason = FarmGameTime.Instance != null ? FarmGameTime.Instance.Season : SeasonType.Spring;
            var displayed = new List<ShopCatalogEntry>();
            for (int i = 0; i < activeCatalog.products.Count; i++)
            {
                var entry = activeCatalog.products[i];
                if (entry == null || entry.item == null || !entry.active) continue;
                if (CurrentMode == NPCShopWindowMode.MerchantBuy && !ShopTransactionService.MatchesMerchantFilter(entry, merchantFilter))
                    continue;
                if (CurrentMode == NPCShopWindowMode.BlacksmithBuyMinerals && !entry.item.IsMineralOrMiningResource())
                    continue;
                displayed.Add(entry);
            }

            displayed.Sort((a, b) =>
            {
                bool aIn = ShopTransactionService.IsEntryAvailableInSeason(a, currentSeason);
                bool bIn = ShopTransactionService.IsEntryAvailableInSeason(b, currentSeason);
                if (aIn != bIn) return aIn ? -1 : 1;
                int grpA = GroupSortRank(a.EffectiveGroup);
                int grpB = GroupSortRank(b.EffectiveGroup);
                if (grpA != grpB) return grpA.CompareTo(grpB);
                return ShopTransactionService.GetBuyUnitPrice(a).CompareTo(ShopTransactionService.GetBuyUnitPrice(b));
            });

            if (displayed.Count == 0)
            {
                ShowEmptyListMessage("Không có sản phẩm trong danh mục này.");
                selectedBuyEntry = null;
                RefreshBuyFooter();
                return;
            }

            HideEmptyListMessage();

            if (selectedBuyEntry == null || !displayed.Contains(selectedBuyEntry))
            {
                selectedBuyEntry = displayed[0];
                buyQuantity = 1;
            }

            for (int i = 0; i < displayed.Count; i++)
                CreateBuyProductRow(displayed[i], currentSeason, i);

            RefreshBuyFooter();
        }

        private void CreateBuyProductRow(ShopCatalogEntry entry, SeasonType currentSeason, int rowIndex)
        {
            bool inSeason = ShopTransactionService.IsEntryAvailableInSeason(entry, currentSeason);
            int unitPrice = ShopTransactionService.GetBuyUnitPrice(entry);
            bool canAffordOne = playerWallet.HasEnoughMoney(unitPrice);
            bool isSelected = entry == selectedBuyEntry;

            Color baseColor = isSelected ? RowSelectedBg : (inSeason ? (rowIndex % 2 == 0 ? RowEvenBg : RowOddBg) : RowDisabledBg);

            var rowRt = MenuThemeFactory.CreateUIObject($"Row_{entry.item.itemID}", listContentRt);
            var le = rowRt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 66f;
            le.preferredHeight = 66f;

            var bg = rowRt.gameObject.AddComponent<Image>();
            bg.color = baseColor;
            bg.raycastTarget = true;

            // Subtle bottom divider (replaces heavy per-row frames)
            CreateRowDivider(rowRt);

            // Crisp warm left accent strip when selected
            if (isSelected) CreateSelectedLeftAccent(rowRt);

            var btn = rowRt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            var captured = entry;
            btn.onClick.AddListener(() =>
            {
                UIAudioController.PlayClick();
                if (selectedBuyEntry == captured) return;
                selectedBuyEntry = captured;
                buyQuantity = 1;
                if (!ShopTransactionService.IsEntryAvailableInSeason(captured, currentSeason))
                    SetDialogue(activeCatalog.outOfSeasonLine);
                RefreshAll();
            });

            AddRowHoverEvents(rowRt.gameObject, bg, isSelected, baseColor,
                onEnter: () => ShowShopItemTooltip(captured.item, isBuyPrice: true, price: unitPrice, seasonNote: ShopTransactionService.GetEntrySeasonLabel(captured), outOfSeason: !inSeason),
                onExit: HideTooltip);

            // Icon (left)
            var iconRt = MenuThemeFactory.CreateUIObject("Icon", rowRt);
            iconRt.anchorMin = iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0f, 0.5f);
            iconRt.anchoredPosition = new Vector2(18f, 0f);
            iconRt.sizeDelta = new Vector2(46f, 46f);
            var iconImg = iconRt.gameObject.AddComponent<Image>();
            iconImg.sprite = entry.item.icon;
            iconImg.preserveAspect = true;
            iconImg.color = inSeason ? Color.white : new Color(0.68f, 0.64f, 0.60f, 0.68f);
            iconImg.raycastTarget = false;

            // Item Name & clean subtitle
            var nameTxt = MenuThemeFactory.CreateText("ItemName", rowRt, entry.item.itemName, 22f,
                TextAlignmentOptions.MidlineLeft, inSeason ? InkDark : InkMuted);
            nameTxt.fontStyle = FontStyles.Bold;
            nameTxt.overflowMode = TextOverflowModes.Ellipsis;
            var nrt = nameTxt.rectTransform;
            nrt.anchorMin = new Vector2(0f, 0.5f);
            nrt.anchorMax = new Vector2(1f, 0.5f);
            nrt.pivot = new Vector2(0f, 0.5f);
            nrt.offsetMin = new Vector2(78f, 0f);
            nrt.offsetMax = new Vector2(-188f, 26f);

            string seasonLabel = ShopTransactionService.GetEntrySeasonLabel(entry);
            string groupLabel = GetGroupVietnameseName(entry.EffectiveGroup);
            string sub = !inSeason
                ? $"Trái mùa • Chỉ trồng mùa: {seasonLabel}"
                : (!string.IsNullOrEmpty(seasonLabel) ? $"{groupLabel} • Mùa: {seasonLabel}" : groupLabel);

            var subTxt = MenuThemeFactory.CreateText("ItemSub", rowRt, sub, 15f,
                TextAlignmentOptions.MidlineLeft, inSeason ? InkMuted : SoftRedText);
            subTxt.overflowMode = TextOverflowModes.Ellipsis;
            var srt = subTxt.rectTransform;
            srt.anchorMin = new Vector2(0f, 0.5f);
            srt.anchorMax = new Vector2(1f, 0.5f);
            srt.pivot = new Vector2(0f, 0.5f);
            srt.offsetMin = new Vector2(78f, -24f);
            srt.offsetMax = new Vector2(-188f, -1f);

            // Price (right-aligned) + Gold Coin
            var priceTxt = MenuThemeFactory.CreateText("Price", rowRt, unitPrice.ToString("N0"), 22f,
                TextAlignmentOptions.MidlineRight, (!inSeason || !canAffordOne) ? SoftRedText : CurrencyGold);
            priceTxt.fontStyle = FontStyles.Bold;
            var prt = priceTxt.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(1f, 0.5f);
            prt.pivot = new Vector2(1f, 0.5f);
            prt.anchoredPosition = new Vector2(-50f, 0f);
            prt.sizeDelta = new Vector2(124f, 38f);

            CreateCoinIcon(rowRt, new Vector2(-18f, 0f), 24f);
        }

        private void RefreshBuyFooter()
        {
            buyQtyControlsRoot.SetActive(true);
            footerCancelBtn.gameObject.SetActive(false);
            footerSummaryText.rectTransform.offsetMax = new Vector2(-438f, -6f);

            if (selectedBuyEntry == null || selectedBuyEntry.item == null)
            {
                footerSummaryText.text = "Chọn một sản phẩm ở danh sách trên để mua.";
                buyQtyValueText.text = "0";
                buyMinusBtn.SetInteractable(false);
                buyPlusBtn.SetInteractable(false);
                buyPlus5Btn.SetInteractable(false);
                buyMaxBtn.SetInteractable(false);
                footerPrimaryBtn.SetInteractable(false);
                footerPrimaryBtn.SetLabel("MUA");
                return;
            }

            int maxPossible = Mathf.Max(1, ShopTransactionService.ComputeMaxBuyQuantity(playerInventory, playerWallet, activeCatalog, selectedBuyEntry, 99));
            buyQuantity = Mathf.Clamp(buyQuantity, 1, 99);

            var check = ShopTransactionService.ValidateBuy(playerInventory, playerWallet, activeCatalog, selectedBuyEntry, buyQuantity);
            int unitPrice = ShopTransactionService.GetBuyUnitPrice(selectedBuyEntry);
            long total = (long)unitPrice * buyQuantity;

            buyQtyValueText.text = buyQuantity.ToString();
            buyMinusBtn.SetInteractable(buyQuantity > 1);
            buyPlusBtn.SetInteractable(buyQuantity < 99);
            buyPlus5Btn.SetInteractable(buyQuantity < 99);
            buyMaxBtn.SetInteractable(maxPossible > 1);

            footerSummaryText.text = check.Valid
                ? $"<b>{selectedBuyEntry.item.itemName}</b> ×{buyQuantity}\n<color=#AC6D11><b>Tổng: {total:N0} G</b></color>"
                : $"<b>{selectedBuyEntry.item.itemName}</b>\n<color=#B63A2B>{check.Message}</color>";

            footerPrimaryBtn.SetInteractable(check.Valid);
            footerPrimaryBtn.SetLabel($"MUA ({total:N0}G)");
        }

        private void ExecuteSelectedBuy()
        {
            if (Time.unscaledTime - lastTransactionTime < 0.12f) return;
            if (selectedBuyEntry == null) return;

            var outcome = ShopTransactionService.ExecuteBuy(playerInventory, playerWallet, activeCatalog, selectedBuyEntry, buyQuantity);
            lastTransactionTime = Time.unscaledTime;

            if (outcome.Valid)
            {
                UIAudioController.PlayClick();
                SetDialogue(activeCatalog.buySuccessLine + $"\n({outcome.Message})");
                buyQuantity = 1;
            }
            else
            {
                UIAudioController.PlayError();
                if (outcome.Result == ShopTransactionResult.InsufficientFunds)
                    SetDialogue(activeCatalog.insufficientFundsLine);
                else if (outcome.Result == ShopTransactionResult.InventoryFull)
                    SetDialogue(activeCatalog.inventoryFullLine);
                else if (outcome.Result == ShopTransactionResult.OutOfSeason)
                    SetDialogue(activeCatalog.outOfSeasonLine);
                else
                    SetDialogue(outcome.Message);
            }

            RefreshAll();
        }

        // =====================================================================
        // ANIMAL BUY & SELL PANELS (NPC SIGMA)
        // =====================================================================

        private void RefreshBuyAnimalsList()
        {
            ClearListContent();
            var mgr = FarmAnimalManager.EnsureInstance();
            var db = mgr.Database != null ? mgr.Database : AnimalDatabase.LoadDefault();
            if (db == null || db.species == null || db.species.Count == 0)
            {
                ShowEmptyListMessage("Hiện chưa có vật nuôi nào được mở bán.");
                RefreshBuyAnimalFooter(mgr);
                return;
            }

            HideEmptyListMessage();
            CreatePastureCapacityBanner(mgr, isSelling: false);

            for (int i = 0; i < db.species.Count; i++)
            {
                var cfg = db.species[i];
                if (cfg == null) continue;
                CreateBuyAnimalRow(mgr, cfg, i);
            }

            RefreshBuyAnimalFooter(mgr);
        }

        private void CreatePastureCapacityBanner(FarmAnimalManager mgr, bool isSelling)
        {
            var rt = MenuThemeFactory.CreateUIObject("PastureCapacityBanner", listContentRt);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 46f;
            le.preferredHeight = 46f;

            var bg = rt.gameObject.AddComponent<Image>();
            bg.color = new Color(0.94f, 0.87f, 0.72f, 1f);
            CreateRowDivider(rt);
            CreateSelectedLeftAccent(rt, SoftGreenText);

            int hay = mgr.State != null ? mgr.State.troughHayCount : 0;
            string msg = isSelling
                ? $"Vật nuôi trong bãi: <b>{mgr.AnimalCount} / {mgr.MaxCapacity}</b>  -  Vật nuôi trưởng thành và nhiều tim sẽ bán được giá cao hơn!"
                : $"Sức chứa bãi chăn thả: <b>{mgr.AnimalCount} / {mgr.MaxCapacity}</b>  -  Máng cỏ hiện có: <b>{hay}</b> Cỏ khô";

            var txt = MenuThemeFactory.CreateText("BannerTxt", rt, msg, 16f, TextAlignmentOptions.MidlineLeft, InkDark);
            var trt = txt.rectTransform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(18f, 0f); trt.offsetMax = new Vector2(-14f, 0f);
        }

        private void CreateBuyAnimalRow(FarmAnimalManager mgr, AnimalSpeciesConfig cfg, int rowIndex)
        {
            bool isSelected = selectedBuyAnimal == cfg;
            bool canBuy = mgr.CanBuyAnimal(cfg.species, playerWallet, out int price, out _);
            Color baseColor = isSelected ? RowSelectedBg : (canBuy ? (rowIndex % 2 == 0 ? RowEvenBg : RowOddBg) : RowDisabledBg);

            var rowRt = MenuThemeFactory.CreateUIObject($"AnimalBuyRow_{cfg.species}", listContentRt);
            var le = rowRt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 68f;
            le.preferredHeight = 68f;

            var bg = rowRt.gameObject.AddComponent<Image>();
            bg.color = baseColor;
            bg.raycastTarget = true;

            CreateRowDivider(rowRt);
            if (isSelected) CreateSelectedLeftAccent(rowRt);

            var btn = rowRt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            var captured = cfg;
            btn.onClick.AddListener(() =>
            {
                UIAudioController.PlayClick();
                selectedBuyAnimal = captured;
                string prodName = captured.baseProduct != null ? captured.baseProduct.itemName : "Nông sản";
                string delName = captured.deluxeProduct != null ? $" / {captured.deluxeProduct.itemName}" : "";
                SetDialogue($"{captured.displayName}: {captured.description}\nSản phẩm: {prodName}{delName} (mỗi {captured.produceIntervalDays} ngày sau khi trưởng thành — cần cho ăn Cỏ khô mỗi ngày).");
                RefreshAll();
            });

            AddRowHoverEvents(rowRt.gameObject, bg, isSelected, baseColor, null, null);

            var iconRt = MenuThemeFactory.CreateUIObject("AnimalIcon", rowRt);
            iconRt.anchorMin = iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0f, 0.5f);
            iconRt.anchoredPosition = new Vector2(16f, 0f);
            iconRt.sizeDelta = new Vector2(48f, 48f);
            var iconImg = iconRt.gameObject.AddComponent<Image>();
            iconImg.sprite = cfg.icon;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            var nameTxt = MenuThemeFactory.CreateText("Name", rowRt, cfg.displayName, 21f, TextAlignmentOptions.MidlineLeft, InkDark);
            nameTxt.fontStyle = FontStyles.Bold;
            var nrt = nameTxt.rectTransform;
            nrt.anchorMin = new Vector2(0f, 0.5f); nrt.anchorMax = new Vector2(1f, 0.5f);
            nrt.offsetMin = new Vector2(76f, 2f); nrt.offsetMax = new Vector2(-180f, 28f);

            string pName = cfg.baseProduct != null ? cfg.baseProduct.itemName : "Nông sản";
            string sub = $"Sản phẩm: {pName}  -  Trưởng thành: {cfg.maturityDays} ngày";
            var subTxt = MenuThemeFactory.CreateText("Sub", rowRt, sub, 15f, TextAlignmentOptions.MidlineLeft, InkMuted);
            var srt = subTxt.rectTransform;
            srt.anchorMin = new Vector2(0f, 0.5f); srt.anchorMax = new Vector2(1f, 0.5f);
            srt.offsetMin = new Vector2(76f, -26f); srt.offsetMax = new Vector2(-180f, -2f);

            CreateCoinIcon(rowRt, new Vector2(-18f, 0f), 22f);
            var priceTxt = MenuThemeFactory.CreateText("Price", rowRt, $"{price:N0} G", 20f, TextAlignmentOptions.MidlineRight,
                canBuy ? CurrencyGold : SoftRedText);
            priceTxt.fontStyle = FontStyles.Bold;
            var prt = priceTxt.rectTransform;
            prt.anchorMin = new Vector2(1f, 0.5f); prt.anchorMax = new Vector2(1f, 0.5f);
            prt.pivot = new Vector2(1f, 0.5f);
            prt.anchoredPosition = new Vector2(-46f, 0f);
            prt.sizeDelta = new Vector2(130f, 34f);
        }

        private void RefreshBuyAnimalFooter(FarmAnimalManager mgr)
        {
            buyQtyControlsRoot.SetActive(false);
            footerCancelBtn.gameObject.SetActive(false);
            footerSummaryText.rectTransform.offsetMax = new Vector2(-214f, -6f);

            if (selectedBuyAnimal == null)
            {
                footerSummaryText.text = $"Chọn một loài vật nuôi ở danh sách trên để mua (Bãi: {mgr.AnimalCount}/{mgr.MaxCapacity}).";
                footerPrimaryBtn.SetInteractable(false);
                footerPrimaryBtn.SetLabel("MUA");
                return;
            }

            bool ok = mgr.CanBuyAnimal(selectedBuyAnimal.species, playerWallet, out int price, out string reason);
            footerSummaryText.text = ok
                ? $"<b>{selectedBuyAnimal.displayName}</b> (Con non -> trưởng thành sau {selectedBuyAnimal.maturityDays} ngày)\n<color=#AC6D11><b>Giá: {price:N0} G</b></color>"
                : $"<b>{selectedBuyAnimal.displayName}</b>\n<color=#B63A2B>{reason}</color>";
            footerPrimaryBtn.SetInteractable(ok);
            footerPrimaryBtn.SetLabel($"MUA ({price:N0}G)");
        }

        private void ExecuteSelectedBuyAnimal()
        {
            if (Time.unscaledTime - lastTransactionTime < 0.12f || selectedBuyAnimal == null) return;
            var mgr = FarmAnimalManager.EnsureInstance();
            bool ok = mgr.BuyAnimal(selectedBuyAnimal.species, playerWallet, out string msg, out _);
            lastTransactionTime = Time.unscaledTime;

            if (ok) UIAudioController.PlayClick();
            else UIAudioController.PlayError();
            SetDialogue(msg);
            RefreshAll();
        }

        private void RefreshSellAnimalsList()
        {
            ClearListContent();
            var mgr = FarmAnimalManager.EnsureInstance();
            var db = mgr.Database != null ? mgr.Database : AnimalDatabase.LoadDefault();
            var animals = mgr.Animals;

            if (selectedSellAnimal != null && (animals == null || !System.Linq.Enumerable.Any(animals, a => a != null && a.uid == selectedSellAnimal.uid)))
                selectedSellAnimal = null;

            if (animals == null || animals.Count == 0)
            {
                ShowEmptyListMessage("Trang trại hiện chưa có vật nuôi nào. Hãy sang tab 'Mua vật nuôi'!");
                RefreshSellAnimalFooter(mgr);
                return;
            }

            HideEmptyListMessage();
            CreatePastureCapacityBanner(mgr, isSelling: true);

            for (int i = 0; i < animals.Count; i++)
            {
                var rec = animals[i];
                if (rec == null) continue;
                var cfg = db != null ? db.GetSpecies(rec.SpeciesId) : null;
                CreateSellAnimalRow(mgr, rec, cfg, i);
            }

            RefreshSellAnimalFooter(mgr);
        }

        private void CreateSellAnimalRow(FarmAnimalManager mgr, FarmAnimalRecord rec, AnimalSpeciesConfig cfg, int rowIndex)
        {
            bool isSelected = selectedSellAnimal != null && selectedSellAnimal.uid == rec.uid;
            Color baseColor = isSelected ? RowSelectedBg : (rowIndex % 2 == 0 ? RowEvenBg : RowOddBg);

            var rowRt = MenuThemeFactory.CreateUIObject($"AnimalSellRow_{rec.uid}", listContentRt);
            var le = rowRt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 68f;
            le.preferredHeight = 68f;

            var bg = rowRt.gameObject.AddComponent<Image>();
            bg.color = baseColor;
            bg.raycastTarget = true;

            CreateRowDivider(rowRt);
            if (isSelected) CreateSelectedLeftAccent(rowRt);

            var btn = rowRt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            var captured = rec;
            int sellPrice = mgr.GetSellPrice(rec);
            btn.onClick.AddListener(() =>
            {
                UIAudioController.PlayClick();
                selectedSellAnimal = captured;
                SetDialogue($"Bạn muốn bán {captured.nickname}? Tôi có thể thu mua với giá {sellPrice:N0} G.");
                RefreshAll();
            });

            AddRowHoverEvents(rowRt.gameObject, bg, isSelected, baseColor, null, null);

            var iconRt = MenuThemeFactory.CreateUIObject("AnimalIcon", rowRt);
            iconRt.anchorMin = iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0f, 0.5f);
            iconRt.anchoredPosition = new Vector2(16f, 0f);
            iconRt.sizeDelta = new Vector2(48f, 48f);
            var iconImg = iconRt.gameObject.AddComponent<Image>();
            iconImg.sprite = cfg != null ? cfg.icon : null;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            string speciesName = cfg != null ? cfg.displayName : rec.SpeciesId.ToString();
            bool isAdult = cfg != null && rec.ageDays >= cfg.maturityDays;
            int hearts = AnimalDatabase.FriendshipToHearts(rec.friendship);

            var nameTxt = MenuThemeFactory.CreateText("Name", rowRt, $"{rec.nickname} ({speciesName})", 20f, TextAlignmentOptions.MidlineLeft, InkDark);
            nameTxt.fontStyle = FontStyles.Bold;
            var nrt = nameTxt.rectTransform;
            nrt.anchorMin = new Vector2(0f, 0.5f); nrt.anchorMax = new Vector2(1f, 0.5f);
            nrt.offsetMin = new Vector2(76f, 2f); nrt.offsetMax = new Vector2(-180f, 28f);

            string ageStr = isAdult ? "Trưởng thành" : $"Con non ({rec.ageDays}/{(cfg != null ? cfg.maturityDays : 3)} ngày)";
            string feedStr = rec.fedToday ? "Đã ăn" : "Đang đói";
            var subTxt = MenuThemeFactory.CreateText("Sub", rowRt, $"{ageStr}  -  {feedStr}  -  Thân mật: {hearts}/5 tim", 15f, TextAlignmentOptions.MidlineLeft, InkMuted);
            var srt = subTxt.rectTransform;
            srt.anchorMin = new Vector2(0f, 0.5f); srt.anchorMax = new Vector2(1f, 0.5f);
            srt.offsetMin = new Vector2(76f, -26f); srt.offsetMax = new Vector2(-180f, -2f);

            CreateCoinIcon(rowRt, new Vector2(-18f, 0f), 22f);
            var priceTxt = MenuThemeFactory.CreateText("Price", rowRt, $"+{sellPrice:N0} G", 20f, TextAlignmentOptions.MidlineRight, SoftGreenText);
            priceTxt.fontStyle = FontStyles.Bold;
            var prt = priceTxt.rectTransform;
            prt.anchorMin = new Vector2(1f, 0.5f); prt.anchorMax = new Vector2(1f, 0.5f);
            prt.pivot = new Vector2(1f, 0.5f);
            prt.anchoredPosition = new Vector2(-46f, 0f);
            prt.sizeDelta = new Vector2(130f, 34f);
        }

        private void RefreshSellAnimalFooter(FarmAnimalManager mgr)
        {
            buyQtyControlsRoot.SetActive(false);
            footerCancelBtn.gameObject.SetActive(false);
            footerSummaryText.rectTransform.offsetMax = new Vector2(-214f, -6f);

            if (selectedSellAnimal == null)
            {
                footerSummaryText.text = "Chọn một vật nuôi ở danh sách trên để bán lại cho Sigma.";
                footerPrimaryBtn.SetInteractable(false);
                footerPrimaryBtn.SetLabel("BÁN");
                return;
            }

            int price = mgr.GetSellPrice(selectedSellAnimal);
            footerSummaryText.text = $"<b>{selectedSellAnimal.nickname}</b>  -  Thân mật: {AnimalDatabase.FriendshipToHearts(selectedSellAnimal.friendship)}/5 tim\n<color=#3C7B2E><b>Giá thu mua: +{price:N0} G</b></color>";
            footerPrimaryBtn.SetInteractable(price > 0);
            footerPrimaryBtn.SetLabel($"BÁN (+{price:N0}G)");
        }

        private void RequestSelectedSellAnimal()
        {
            if (Time.unscaledTime - lastTransactionTime < 0.12f || selectedSellAnimal == null) return;
            var mgr = FarmAnimalManager.EnsureInstance();
            var target = selectedSellAnimal;
            int price = mgr.GetSellPrice(target);

            if (confirmDialog != null)
            {
                confirmDialog.Show(
                    "Xác nhận bán vật nuôi",
                    $"Bạn có chắc muốn bán <b>{target.nickname}</b> với giá <b>+{price:N0} G</b>?",
                    "Bán ngay",
                    "Hủy",
                    () => ExecuteSellAnimalConfirmed(target.uid),
                    null);
            }
            else
            {
                ExecuteSellAnimalConfirmed(target.uid);
            }
        }

        private void ExecuteSellAnimalConfirmed(string uid)
        {
            var mgr = FarmAnimalManager.EnsureInstance();
            bool ok = mgr.SellAnimal(uid, playerWallet, out string msg, out _);
            lastTransactionTime = Time.unscaledTime;
            selectedSellAnimal = null;
            if (ok) UIAudioController.PlayClick();
            else UIAudioController.PlayError();
            SetDialogue(msg);
            RefreshAll();
        }

        // =====================================================================
        // SELL PANEL (SIGMA & CÔ GÁI BÁN THAN!)
        // =====================================================================

        private void RefreshSellPanel()
        {
            if (selectedSellSlot >= 0)
            {
                var items = playerInventory.GetItems();
                if (selectedSellSlot >= items.Count || items[selectedSellSlot] == null || items[selectedSellSlot].item == null || items[selectedSellSlot].quantity <= 0)
                {
                    selectedSellSlot = -1;
                    sellQuantity = 1;
                }
            }

            if (selectedSellSlot < 0)
            {
                sellItemIcon.enabled = false;
                sellItemName.text = isBlacksmithSession
                    ? "Chọn quặng, khoáng sản hoặc thỏi kim loại ở túi đồ bên dưới"
                    : "Chọn vật phẩm trong túi đồ bên dưới để bán";
                sellItemMeta.text = isBlacksmithSession
                    ? "Cô gái bán than! chỉ thu mua Quặng, Khoáng sản, Đá quý và Thỏi kim loại.\nCông cụ, hạt giống và nông sản không thể bán tại đây."
                    : "Sigma thu mua nông sản, hoa, khoáng sản, tài nguyên và vật phẩm thu thập được.\nCông cụ, vũ khí và vật phẩm nhiệm vụ được bảo vệ tự động.";
                sellQtyLabel.text = "0";
                sellTotalLabel.text = "0 G";
                sellTotalLabel.color = InkMuted;
                sellMinusBtn.SetInteractable(false);
                sellPlusBtn.SetInteractable(false);
                sellHalfBtn.SetInteractable(false);
                sellAllBtn.SetInteractable(false);
                sellConfirmBtn.SetInteractable(false);
                return;
            }

            var stack = playerInventory.GetItems()[selectedSellSlot];
            sellQuantity = Mathf.Clamp(sellQuantity, 1, stack.quantity);
            var check = ShopTransactionService.ValidateSellSlot(playerInventory, playerWallet, activeCatalog, selectedSellSlot, sellQuantity);

            sellItemIcon.enabled = stack.item.icon != null;
            sellItemIcon.sprite = stack.item.icon;
            sellItemName.text = stack.item.itemName;

            if (check.Valid)
            {
                sellItemMeta.text = $"{GetGroupVietnameseName(stack.item.ResolveShopGroup())}  •  Đang có: {stack.quantity}\nĐơn giá thu mua: <b>{check.UnitPrice:N0} G</b> / cái";
                sellTotalLabel.text = $"+{check.TotalPrice:N0} G";
                sellTotalLabel.color = SoftGreenText;
            }
            else
            {
                sellItemMeta.text = $"<color=#B63A2B>{check.Message}</color>";
                sellTotalLabel.text = "Không thể bán";
                sellTotalLabel.color = SoftRedText;
            }

            sellQtyLabel.text = $"{sellQuantity} / {stack.quantity}";
            sellMinusBtn.SetInteractable(check.Valid && sellQuantity > 1);
            sellPlusBtn.SetInteractable(check.Valid && sellQuantity < stack.quantity);
            sellHalfBtn.SetInteractable(check.Valid && stack.quantity > 1);
            sellAllBtn.SetInteractable(check.Valid && sellQuantity < stack.quantity);
            sellConfirmBtn.SetInteractable(check.Valid);
        }

        private void RequestExecuteSell()
        {
            if (Time.unscaledTime - lastTransactionTime < 0.12f) return;
            if (selectedSellSlot < 0) return;

            var check = ShopTransactionService.ValidateSellSlot(playerInventory, playerWallet, activeCatalog, selectedSellSlot, sellQuantity);
            if (!check.Valid)
            {
                UIAudioController.PlayError();
                SetDialogue(check.Message);
                RefreshAll();
                return;
            }

            var stack = playerInventory.GetItems()[selectedSellSlot];
            int threshold = activeCatalog != null ? Mathf.Max(1, activeCatalog.highValueConfirmThreshold) : 200;

            if (check.TotalPrice >= threshold && confirmDialog != null)
            {
                int slotSnapshot = selectedSellSlot;
                int qtySnapshot = sellQuantity;
                confirmDialog.Show(
                    "Xác nhận bán vật phẩm giá trị cao",
                    $"Bạn có chắc muốn bán <b>{stack.item.itemName} ×{qtySnapshot}</b> để nhận <b>+{check.TotalPrice:N0} G</b> không?",
                    "Bán ngay",
                    "Hủy",
                    confirmCallback: () => CommitSell(slotSnapshot, qtySnapshot),
                    dangerConfirm: false);
            }
            else
            {
                CommitSell(selectedSellSlot, sellQuantity);
            }
        }

        private void CommitSell(int slotIndex, int quantity)
        {
            var outcome = ShopTransactionService.ExecuteSellSlot(playerInventory, playerWallet, activeCatalog, slotIndex, quantity);
            lastTransactionTime = Time.unscaledTime;

            if (outcome.Valid)
            {
                UIAudioController.PlayClick();
                SetDialogue(activeCatalog.sellSuccessLine + $"\n({outcome.Message})");
                sellQuantity = 1;
            }
            else
            {
                UIAudioController.PlayError();
                SetDialogue(outcome.Message);
            }
            RefreshAll();
        }

        // =====================================================================
        // BLACKSMITH TOOL UPGRADE LIST (CÔ GÁI BÁN THAN!)
        // =====================================================================

        private void RefreshUpgradeList()
        {
            ClearListContent();
            var mgr = ToolUpgradeManager.EnsureInstance();
            mgr.EvaluateCompletion(notifyPlayer: false);

            if (mgr.HasActiveJob)
                CreateActiveForgingBanner(mgr.ActiveJob, mgr.GetCurrentDaySerial());

            cachedUpgradeOptions.Clear();
            cachedUpgradeOptions.AddRange(mgr.GetAvailableUpgrades(playerInventory, playerWallet));

            if (cachedUpgradeOptions.Count == 0 && !mgr.HasActiveJob)
            {
                ShowEmptyListMessage("Không có công cụ nào trong túi đồ đủ điều kiện nâng cấp (hoặc đã đạt cấp Iridium tối đa).");
                selectedUpgradeOption = null;
                RefreshUpgradeFooter();
                return;
            }

            HideEmptyListMessage();

            if (selectedUpgradeOption != null)
            {
                selectedUpgradeOption = cachedUpgradeOptions.Find(o =>
                    o.ToolType == selectedUpgradeOption.ToolType && o.InventorySlotIndex == selectedUpgradeOption.InventorySlotIndex);
            }
            if (selectedUpgradeOption == null && cachedUpgradeOptions.Count > 0 && !mgr.HasActiveJob)
                selectedUpgradeOption = cachedUpgradeOptions[0];

            for (int i = 0; i < cachedUpgradeOptions.Count; i++)
                CreateToolUpgradeRow(cachedUpgradeOptions[i], i);

            RefreshUpgradeFooter();
        }

        private void CreateActiveForgingBanner(ToolUpgradeJob job, int currentDaySerial)
        {
            var rt = MenuThemeFactory.CreateUIObject("ActiveForgingBanner", listContentRt);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 82f;
            le.preferredHeight = 82f;

            var bg = rt.gameObject.AddComponent<Image>();
            bg.color = job.IsReadyToRetrieve ? new Color(0.88f, 0.95f, 0.80f, 1f) : new Color(0.96f, 0.88f, 0.70f, 1f);
            CreateRowDivider(rt);
            CreateSelectedLeftAccent(rt, job.IsReadyToRetrieve ? SoftGreenText : SelectedAccent);

            var iconRt = MenuThemeFactory.CreateUIObject("ToolIcon", rt);
            iconRt.anchorMin = iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0f, 0.5f);
            iconRt.anchoredPosition = new Vector2(18f, 0f);
            iconRt.sizeDelta = new Vector2(52f, 52f);
            var iconImg = iconRt.gameObject.AddComponent<Image>();
            iconImg.sprite = ToolUpgradeManager.EnsureInstance().ResolveJobIcon(job);
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            int rem = job.RemainingDays(currentDaySerial);
            string title = job.IsReadyToRetrieve
                ? $"★ ĐÃ HOÀN THÀNH: {job.toolDisplayName}!"
                : $"ĐANG RÈN: {job.toolDisplayName} ({ToolUpgradeConfig.GetTierVietnameseName(job.fromTier)} → {ToolUpgradeConfig.GetTierVietnameseName(job.toTier)})";
            string sub = job.IsReadyToRetrieve
                ? "Chuyển sang tab 'Nhận công cụ' hoặc nhấn nút bên dưới để lấy lại công cụ."
                : $"Ngày gửi: {job.submittedDate}  •  Hoàn thành: {job.completionDate}  •  Còn {rem} ngày";

            var titleTxt = MenuThemeFactory.CreateText("BannerTitle", rt, title, 20f, TextAlignmentOptions.MidlineLeft,
                job.IsReadyToRetrieve ? SoftGreenText : InkDark);
            titleTxt.fontStyle = FontStyles.Bold;
            var trt = titleTxt.rectTransform;
            trt.anchorMin = new Vector2(0f, 0.5f); trt.anchorMax = new Vector2(1f, 0.5f);
            trt.offsetMin = new Vector2(82f, 2f); trt.offsetMax = new Vector2(-16f, 30f);

            var subTxt = MenuThemeFactory.CreateText("BannerSub", rt, sub, 16f, TextAlignmentOptions.MidlineLeft, InkMuted);
            var srt = subTxt.rectTransform;
            srt.anchorMin = new Vector2(0f, 0.5f); srt.anchorMax = new Vector2(1f, 0.5f);
            srt.offsetMin = new Vector2(82f, -28f); srt.offsetMax = new Vector2(-16f, -2f);
        }

        private void CreateToolUpgradeRow(ToolUpgradeOption opt, int rowIndex)
        {
            bool isSelected = selectedUpgradeOption == opt;
            bool eligible = opt.CanSubmitNow;
            Color baseColor = isSelected ? RowSelectedBg : (eligible ? (rowIndex % 2 == 0 ? RowEvenBg : RowOddBg) : RowDisabledBg);

            var rowRt = MenuThemeFactory.CreateUIObject($"UpgradeRow_{opt.ToolType}", listContentRt);
            var le = rowRt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 70f;
            le.preferredHeight = 70f;

            var bg = rowRt.gameObject.AddComponent<Image>();
            bg.color = baseColor;
            bg.raycastTarget = true;

            CreateRowDivider(rowRt);
            if (isSelected) CreateSelectedLeftAccent(rowRt);

            var btn = rowRt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            var captured = opt;
            btn.onClick.AddListener(() =>
            {
                UIAudioController.PlayClick();
                selectedUpgradeOption = captured;
                SetDialogue(captured.CanSubmitNow
                    ? $"Nâng cấp {captured.SourceDisplayName} → {captured.TargetDisplayName} cần {captured.RequiredMaterial?.itemName} ×{captured.RequiredMaterialCount}, {captured.GoldCost:N0}G và mất {captured.DurationDays} ngày rèn."
                    : captured.BlockReason);
                RefreshAll();
            });

            AddRowHoverEvents(rowRt.gameObject, bg, isSelected, baseColor,
                onEnter: () => ShowUpgradeTooltip(captured),
                onExit: HideTooltip);

            // Tool Icon
            var toolIconRt = MenuThemeFactory.CreateUIObject("ToolIcon", rowRt);
            toolIconRt.anchorMin = toolIconRt.anchorMax = new Vector2(0f, 0.5f);
            toolIconRt.pivot = new Vector2(0f, 0.5f);
            toolIconRt.anchoredPosition = new Vector2(18f, 0f);
            toolIconRt.sizeDelta = new Vector2(48f, 48f);
            var toolImg = toolIconRt.gameObject.AddComponent<Image>();
            toolImg.sprite = opt.DisplayIcon;
            toolImg.preserveAspect = true;
            toolImg.color = eligible ? Color.white : new Color(0.80f, 0.76f, 0.70f, 0.85f);
            toolImg.raycastTarget = false;

            // Upgraded Tool Name + Tier progression
            var nameTxt = MenuThemeFactory.CreateText("UpgradeName", rowRt, opt.TargetDisplayName, 22f,
                TextAlignmentOptions.MidlineLeft, InkDark);
            nameTxt.fontStyle = FontStyles.Bold;
            nameTxt.overflowMode = TextOverflowModes.Ellipsis;
            var nrt = nameTxt.rectTransform;
            nrt.anchorMin = new Vector2(0f, 0.5f); nrt.anchorMax = new Vector2(1f, 0.5f);
            nrt.offsetMin = new Vector2(80f, 1f); nrt.offsetMax = new Vector2(-338f, 27f);

            var subTxt = MenuThemeFactory.CreateText("UpgradeSub", rowRt,
                $"{ToolUpgradeConfig.GetTierVietnameseName(opt.FromTier)} → {ToolUpgradeConfig.GetTierVietnameseName(opt.ToTier)}  •  {opt.DurationDays} ngày",
                15f, TextAlignmentOptions.MidlineLeft, InkMuted);
            var srt = subTxt.rectTransform;
            srt.anchorMin = new Vector2(0f, 0.5f); srt.anchorMax = new Vector2(1f, 0.5f);
            srt.offsetMin = new Vector2(80f, -25f); srt.offsetMax = new Vector2(-338f, -1f);

            // Middle-right: Required Metal Bar Icon + x5 (owned/required)
            if (opt.RequiredMaterial != null)
            {
                var matIconRt = MenuThemeFactory.CreateUIObject("BarIcon", rowRt);
                matIconRt.anchorMin = matIconRt.anchorMax = new Vector2(1f, 0.5f);
                matIconRt.pivot = new Vector2(1f, 0.5f);
                matIconRt.anchoredPosition = new Vector2(-286f, 0f);
                matIconRt.sizeDelta = new Vector2(36f, 36f);
                var matImg = matIconRt.gameObject.AddComponent<Image>();
                matImg.sprite = opt.RequiredMaterial.icon;
                matImg.preserveAspect = true;
                matImg.color = opt.HasEnoughMaterial ? Color.white : new Color(1f, 0.62f, 0.58f, 0.72f);
                matImg.raycastTarget = false;

                var matCnt = MenuThemeFactory.CreateText("BarCount", rowRt, $"×{opt.RequiredMaterialCount}", 20f,
                    TextAlignmentOptions.MidlineLeft, opt.HasEnoughMaterial ? SoftGreenText : SoftRedText);
                matCnt.fontStyle = FontStyles.Bold;
                var mcrt = matCnt.rectTransform;
                mcrt.anchorMin = mcrt.anchorMax = new Vector2(1f, 0.5f);
                mcrt.pivot = new Vector2(0f, 0.5f);
                mcrt.anchoredPosition = new Vector2(-280f, 6f);
                mcrt.sizeDelta = new Vector2(96f, 26f);

                var ownedTxt = MenuThemeFactory.CreateText("BarOwned", rowRt, $"({opt.OwnedMaterialCount}/{opt.RequiredMaterialCount})", 13.5f,
                    TextAlignmentOptions.MidlineLeft, opt.HasEnoughMaterial ? InkMuted : SoftRedText);
                var ort = ownedTxt.rectTransform;
                ort.anchorMin = ort.anchorMax = new Vector2(1f, 0.5f);
                ort.pivot = new Vector2(0f, 0.5f);
                ort.anchoredPosition = new Vector2(-280f, -13f);
                ort.sizeDelta = new Vector2(96f, 20f);
            }

            // Far-right: Gold Cost + Coin Icon
            var priceTxt = MenuThemeFactory.CreateText("GoldCost", rowRt, opt.GoldCost.ToString("N0"), 22f,
                TextAlignmentOptions.MidlineRight, opt.HasEnoughMoney ? CurrencyGold : SoftRedText);
            priceTxt.fontStyle = FontStyles.Bold;
            var prt = priceTxt.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(1f, 0.5f);
            prt.pivot = new Vector2(1f, 0.5f);
            prt.anchoredPosition = new Vector2(-50f, 0f);
            prt.sizeDelta = new Vector2(124f, 38f);

            CreateCoinIcon(rowRt, new Vector2(-18f, 0f), 24f);
        }

        private void RefreshUpgradeFooter()
        {
            buyQtyControlsRoot.SetActive(false);
            footerSummaryText.rectTransform.offsetMax = new Vector2(-304f, -6f);

            var mgr = ToolUpgradeManager.EnsureInstance();
            if (mgr.HasActiveJob)
            {
                footerCancelBtn.gameObject.SetActive(false);
                if (mgr.HasCompletedJobReady)
                {
                    footerSummaryText.text = $"<b>{mgr.ActiveJob.toolDisplayName}</b> đã rèn xong!\nNhấn nút bên phải để nhận công cụ.";
                    footerPrimaryBtn.SetInteractable(true);
                    footerPrimaryBtn.SetLabel("NHẬN CÔNG CỤ");
                }
                else
                {
                    int rem = mgr.ActiveJob.RemainingDays(mgr.GetCurrentDaySerial());
                    footerSummaryText.text = $"Đang rèn <b>{mgr.ActiveJob.toolDisplayName}</b>\nHoàn thành sau <b>{rem} ngày</b> ({mgr.ActiveJob.completionDate}).";
                    footerPrimaryBtn.SetInteractable(false);
                    footerPrimaryBtn.SetLabel("ĐANG RÈN...");
                }
                return;
            }

            if (selectedUpgradeOption == null)
            {
                footerCancelBtn.gameObject.SetActive(false);
                footerSummaryText.text = "Chọn công cụ ở danh sách trên để xem chi tiết nâng cấp.";
                footerPrimaryBtn.SetInteractable(false);
                footerPrimaryBtn.SetLabel("XÁC NHẬN");
                return;
            }

            footerCancelBtn.gameObject.SetActive(true);
            var o = selectedUpgradeOption;
            string matStatus = o.RequiredMaterial != null
                ? $"{o.RequiredMaterial.itemName}: {o.OwnedMaterialCount}/{o.RequiredMaterialCount}"
                : "";
            footerSummaryText.text = o.CanSubmitNow
                ? $"<b>{o.TargetDisplayName}</b> • {o.GameplayBenefitSummary}\n{matStatus}  •  Phí: {o.GoldCost:N0} G  •  {o.DurationDays} ngày"
                : $"<b>{o.TargetDisplayName}</b> • <color=#B63A2B>{o.BlockReason}</color>\n{o.GameplayBenefitSummary}";

            footerPrimaryBtn.SetInteractable(o.CanSubmitNow);
            footerPrimaryBtn.SetLabel("XÁC NHẬN");
        }

        private void OnFooterPrimaryClicked()
        {
            if (CurrentMode == NPCShopWindowMode.MerchantBuy || CurrentMode == NPCShopWindowMode.BlacksmithBuyMinerals)
            {
                ExecuteSelectedBuy();
                return;
            }

            if (CurrentMode == NPCShopWindowMode.MerchantBuyAnimals)
            {
                ExecuteSelectedBuyAnimal();
                return;
            }

            if (CurrentMode == NPCShopWindowMode.MerchantSellAnimals)
            {
                RequestSelectedSellAnimal();
                return;
            }

            if (CurrentMode == NPCShopWindowMode.BlacksmithUpgrade)
            {
                var mgr = ToolUpgradeManager.EnsureInstance();
                if (mgr.HasCompletedJobReady)
                {
                    SwitchMode(NPCShopWindowMode.BlacksmithRetrieve);
                    return;
                }
                RequestSelectedToolUpgrade();
            }
        }

        private void RequestSelectedToolUpgrade()
        {
            if (selectedUpgradeOption == null || !selectedUpgradeOption.CanSubmitNow) return;
            var opt = selectedUpgradeOption;

            string body = $"Gửi <b>{opt.SourceDisplayName}</b> để nâng cấp thành <b>{opt.TargetDisplayName}</b>?\n\n" +
                          $"• Nguyên liệu: {opt.RequiredMaterial?.itemName} ×{opt.RequiredMaterialCount}\n" +
                          $"• Chi phí: {opt.GoldCost:N0} G\n" +
                          $"• Thời gian hoàn thành: {opt.DurationDays} ngày trong game\n" +
                          $"• Hiệu quả mới: {opt.GameplayBenefitSummary}";

            if (confirmDialog != null)
            {
                confirmDialog.Show(
                    "Xác nhận nâng cấp công cụ",
                    body,
                    "Gửi rèn ngay",
                    "Hủy",
                    confirmCallback: () => CommitToolUpgrade(opt),
                    dangerConfirm: false);
            }
            else
            {
                CommitToolUpgrade(opt);
            }
        }

        private void CommitToolUpgrade(ToolUpgradeOption opt)
        {
            if (Time.unscaledTime - lastTransactionTime < 0.12f) return;
            var mgr = ToolUpgradeManager.EnsureInstance();
            bool ok = mgr.TrySubmitUpgrade(playerInventory, playerWallet, opt.ToolType, opt.InventorySlotIndex, out string msg);
            lastTransactionTime = Time.unscaledTime;

            if (ok)
            {
                UIAudioController.PlayClick();
                selectedUpgradeOption = null;
                SetDialogue(activeUpgradeConfig.submittedLine + $"\n({msg})");
            }
            else
            {
                UIAudioController.PlayError();
                SetDialogue(msg);
            }

            RebuildModeTabs();
            RefreshAll();
        }

        // =====================================================================
        // BLACKSMITH RETRIEVE UPGRADED TOOL PANEL
        // =====================================================================

        private void RefreshRetrievePanel()
        {
            var mgr = ToolUpgradeManager.EnsureInstance();
            mgr.EvaluateCompletion(notifyPlayer: false);

            if (!mgr.HasCompletedJobReady)
            {
                SwitchMode(NPCShopWindowMode.BlacksmithUpgrade, playAudio: false);
                return;
            }

            var job = mgr.ActiveJob;
            retrieveToolIcon.sprite = mgr.ResolveJobIcon(job);
            retrieveToolIcon.enabled = retrieveToolIcon.sprite != null;

            retrieveTitleText.text = $"★ {job.toolDisplayName} ĐÃ RÈN XONG!";
            string benefit = ToolUpgradeConfig.GetGameplayBenefitSummary(job.toolType, job.toTier);
            bool canPickup = mgr.CanRetrieveTool(playerInventory, out string err);

            retrieveDescText.text = canPickup
                ? $"Nâng cấp hoàn tất: <b>{ToolUpgradeConfig.GetTierVietnameseName(job.fromTier)} → {ToolUpgradeConfig.GetTierVietnameseName(job.toTier)}</b>\n\nHiệu quả mới:\n{benefit}\n\nNhấn nút bên dưới để nhận lại công cụ vào túi đồ."
                : $"<color=#B63A2B>{err}</color>\n\nHiệu quả mới: {benefit}";

            retrieveConfirmBtn.SetInteractable(true);
        }

        private void ExecuteRetrieveTool()
        {
            if (Time.unscaledTime - lastTransactionTime < 0.12f) return;
            var mgr = ToolUpgradeManager.EnsureInstance();
            bool ok = mgr.TryRetrieveTool(playerInventory, out string msg);
            lastTransactionTime = Time.unscaledTime;

            if (ok)
            {
                UIAudioController.PlaySave();
                SetDialogue(activeUpgradeConfig.retrievedLine + $"\n({msg})");
                RebuildModeTabs();
                SwitchMode(NPCShopWindowMode.BlacksmithUpgrade, playAudio: false);
            }
            else
            {
                UIAudioController.PlayError();
                SetDialogue(msg);
                RefreshAll();
            }
        }

        // =====================================================================
        // INVENTORY SLOT INTERACTION
        // =====================================================================

        private void HandleInventorySlotClicked(ShopInventorySlotWidget slot)
        {
            if (slot == null || slot.Stack == null || slot.Stack.item == null) return;

            bool isSellMode = CurrentMode == NPCShopWindowMode.MerchantSell || CurrentMode == NPCShopWindowMode.BlacksmithSellMinerals;
            if (!isSellMode)
            {
                if (ShopTransactionService.CanShopBuyFromPlayer(activeCatalog, slot.Stack.item, out _, out string reason))
                {
                    SwitchMode(isBlacksmithSession ? NPCShopWindowMode.BlacksmithSellMinerals : NPCShopWindowMode.MerchantSell);
                    selectedSellSlot = slot.SlotIndex;
                    sellQuantity = 1;
                    RefreshAll();
                }
                else
                {
                    UIAudioController.PlayError();
                    SetDialogue(reason);
                }
                return;
            }

            if (!ShopTransactionService.CanShopBuyFromPlayer(activeCatalog, slot.Stack.item, out _, out string failReason))
            {
                UIAudioController.PlayError();
                SetDialogue(failReason);
                selectedSellSlot = slot.SlotIndex;
                sellQuantity = 1;
                RefreshAll();
                return;
            }

            selectedSellSlot = slot.SlotIndex;
            sellQuantity = 1;
            RefreshAll();
        }

        private void HandleInventorySlotHovered(ShopInventorySlotWidget slot)
        {
            if (slot == null || slot.Stack == null || slot.Stack.item == null) { HideTooltip(); return; }
            var item = slot.Stack.item;
            bool canSell = ShopTransactionService.CanShopBuyFromPlayer(activeCatalog, item, out _, out string reason);
            int sellPrice = ShopTransactionService.GetSellUnitPrice(activeCatalog, item);
            ShowShopItemTooltip(item, isBuyPrice: false, price: sellPrice, seasonNote: canSell ? "" : reason, outOfSeason: !canSell, stackCount: slot.Stack.quantity);
        }

        // =====================================================================
        // COMPACT NON-OBSTRUCTIVE TOOLTIP
        // =====================================================================

        private void ShowShopItemTooltip(ItemData item, bool isBuyPrice, int price, string seasonNote = "", bool outOfSeason = false, int stackCount = 0)
        {
            if (item == null || tooltipRoot == null) { HideTooltip(); return; }
            tooltipTitle.text = item.itemName;
            string groupStr = GetGroupVietnameseName(item.ResolveShopGroup());
            tooltipCategory.text = stackCount > 0 ? $"{groupStr}  (×{stackCount})" : groupStr;

            var lines = new List<string>();
            if (!string.IsNullOrWhiteSpace(item.description))
                lines.Add(item.description);
            if (!string.IsNullOrWhiteSpace(seasonNote))
                lines.Add(outOfSeason ? $"<color=#B63A2B>{seasonNote}</color>" : $"Mùa trồng: {seasonNote}");
            if (item.equipment != null)
                lines.Add(item.equipment.Stats);
            if (item.IsEdible)
                lines.Add($"<color=#3C7B2E>{item.GetEdibleSummary()}</color>");

            tooltipDesc.text = string.Join("\n", lines);
            tooltipDesc.gameObject.SetActive(lines.Count > 0);

            tooltipPriceRow.SetActive(price > 0);
            if (price > 0)
                tooltipPriceText.text = isBuyPrice ? $"Giá mua: {price:N0} G" : $"Giá bán: {price:N0} G";

            tooltipRoot.gameObject.SetActive(true);
            tooltipRoot.SetAsLastSibling();
            LayoutRebuilder.ForceRebuildLayoutImmediate(tooltipRoot);
            UpdateTooltipPosition();
        }

        private void ShowUpgradeTooltip(ToolUpgradeOption opt)
        {
            if (opt == null || tooltipRoot == null) { HideTooltip(); return; }
            tooltipTitle.text = opt.TargetDisplayName;
            tooltipCategory.text = $"{ToolUpgradeConfig.GetTierVietnameseName(opt.FromTier)} → {ToolUpgradeConfig.GetTierVietnameseName(opt.ToTier)}  •  {opt.DurationDays} ngày";
            tooltipDesc.text = $"{opt.GameplayBenefitSummary}\nNguyên liệu: {opt.RequiredMaterial?.itemName} ×{opt.RequiredMaterialCount} (có {opt.OwnedMaterialCount})";
            tooltipDesc.gameObject.SetActive(true);
            tooltipPriceRow.SetActive(true);
            tooltipPriceText.text = $"Phí rèn: {opt.GoldCost:N0} G";

            tooltipRoot.gameObject.SetActive(true);
            tooltipRoot.SetAsLastSibling();
            LayoutRebuilder.ForceRebuildLayoutImmediate(tooltipRoot);
            UpdateTooltipPosition();
        }

        private void HideTooltip()
        {
            if (tooltipRoot != null) tooltipRoot.gameObject.SetActive(false);
        }

        private void UpdateTooltipPosition()
        {
            if (tooltipRoot == null || Mouse.current == null || shopCanvas == null) return;
            var canvasRt = (RectTransform)shopCanvas.transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, Mouse.current.position.ReadValue(), null, out var pt))
                return;

            var rect = canvasRt.rect;
            float w = tooltipRoot.rect.width;
            float h = tooltipRoot.rect.height;

            // Convert local center-origin pt into top-left canvas coordinates
            float cursorX = pt.x + rect.width * 0.5f;
            float cursorY = pt.y - rect.height * 0.5f; // negative downward

            // Prefer right of cursor; flip left if it would overflow right edge
            float x = cursorX + 20f;
            if (x + w + 16f > rect.width)
                x = cursorX - w - 20f;

            // Prefer below cursor; flip above if it would hit bottom edge
            float y = cursorY - 16f;
            if (y - h < -rect.height + 16f)
                y = cursorY + h + 16f;

            x = Mathf.Clamp(x, 14f, Mathf.Max(14f, rect.width - w - 14f));
            y = Mathf.Clamp(y, -rect.height + h + 14f, -14f);
            tooltipRoot.anchoredPosition = new Vector2(x, y);
        }

        // =====================================================================
        // COZY PIXEL ART UI CONSTRUCTION
        // =====================================================================

        private void BuildUI()
        {
            shopCanvas = MenuThemeFactory.CreateOverlayCanvas("StardewNPCShopCanvas", 26000, transform);
            shopCanvas.pixelPerfect = true;
            var canvasRoot = shopCanvas.transform;

            backdropRoot = MenuThemeFactory.CreateDimBackdrop("ShopDimBackdrop", canvasRoot, new Color(0.05f, 0.03f, 0.02f, 0.58f)).gameObject;

            // Centered 1260 x 748 safe container inside 1920x1080 reference resolution:
            // Leaves generous margins on left/right so HUD toolbar & minimap never collide at 1920x1080, 1600x900, 1366x768.
            layoutAnchor = MenuThemeFactory.CreateUIObject("StardewShopLayout", backdropRoot.transform);
            layoutAnchor.anchorMin = layoutAnchor.anchorMax = layoutAnchor.pivot = new Vector2(0.5f, 0.5f);
            layoutAnchor.anchoredPosition = new Vector2(0f, -6f);
            layoutAnchor.sizeDelta = new Vector2(1260f, 748f);

            BuildLeftPortraitAndDialogueColumn();
            BuildRightMainShopWindow();
            BuildBottomGoldAndInventoryRow();
            BuildTooltip(canvasRoot);

            confirmDialog = ConfirmationDialog.Create(canvasRoot);
            confirmDialog.transform.SetAsLastSibling();
        }

        private void BuildLeftPortraitAndDialogueColumn()
        {
            // Top-left: Balanced Square Portrait with thin single wooden frame
            var portFrameRt = MenuThemeFactory.CreateUIObject("PortraitFrame", layoutAnchor);
            portFrameRt.anchorMin = portFrameRt.anchorMax = new Vector2(0f, 1f);
            portFrameRt.pivot = new Vector2(0f, 1f);
            portFrameRt.anchoredPosition = new Vector2(0f, -46f);
            portFrameRt.sizeDelta = new Vector2(252f, 252f);

            ApplyCozyFrame(portFrameRt.gameObject, shopSprites?.cozyPortraitFrame9Slice ?? shopSprites?.cozyWindowFrame9Slice, BgCream, addShadow: true);

            var portInner = MenuThemeFactory.CreateUIObject("PortraitInner", portFrameRt);
            MenuThemeFactory.StretchFull(portInner, 10f, 10f);
            var innerBg = portInner.gameObject.AddComponent<Image>();
            innerBg.color = PanelCream;
            innerBg.raycastTarget = false;
            portInner.gameObject.AddComponent<RectMask2D>();

            var portRt = MenuThemeFactory.CreateUIObject("NPCPortrait", portInner);
            MenuThemeFactory.StretchFull(portRt, 2f, 2f);
            portraitImage = portRt.gameObject.AddComponent<Image>();
            portraitImage.preserveAspect = true;
            portraitImage.raycastTarget = false;

            // Clean Nameplate directly below Portrait
            var nameBoxRt = MenuThemeFactory.CreateUIObject("NPCNamePlaque", layoutAnchor);
            nameBoxRt.anchorMin = nameBoxRt.anchorMax = new Vector2(0f, 1f);
            nameBoxRt.pivot = new Vector2(0f, 1f);
            nameBoxRt.anchoredPosition = new Vector2(0f, -304f);
            nameBoxRt.sizeDelta = new Vector2(252f, 40f);

            ApplyCozyFrame(nameBoxRt.gameObject, shopSprites?.cozySubPanel9Slice, PanelCream, addShadow: false);

            npcNameLabel = MenuThemeFactory.CreateText("NameLabel", nameBoxRt, "Sigma", 22f, TextAlignmentOptions.Center, InkDark);
            npcNameLabel.fontStyle = FontStyles.Bold;
            npcNameLabel.textWrappingMode = TextWrappingModes.NoWrap;
            npcNameLabel.enableAutoSizing = true;
            npcNameLabel.fontSizeMin = 16f;
            npcNameLabel.fontSizeMax = 22f;
            MenuThemeFactory.StretchFull(npcNameLabel.rectTransform, 10f, 4f);

            // Clean Dialogue Box aligned flush with bottom of Main Shop Window
            var dlgRt = MenuThemeFactory.CreateUIObject("DialogueBox", layoutAnchor);
            dlgRt.anchorMin = dlgRt.anchorMax = new Vector2(0f, 1f);
            dlgRt.pivot = new Vector2(0f, 1f);
            dlgRt.anchoredPosition = new Vector2(0f, -352f);
            dlgRt.sizeDelta = new Vector2(252f, 210f);

            ApplyCozyFrame(dlgRt.gameObject, shopSprites?.cozyWindowFrame9Slice, BgCream, addShadow: true);

            dialogueText = MenuThemeFactory.CreateText("DialogueText", dlgRt, "", 18.5f, TextAlignmentOptions.TopLeft, InkDark);
            dialogueText.lineSpacing = 6f;
            dialogueText.overflowMode = TextOverflowModes.Overflow;
            MenuThemeFactory.StretchFull(dialogueText.rectTransform, 18f, 16f);
        }

        private void BuildRightMainShopWindow()
        {
            // Main Cream-and-Wood Shop Window (built BEFORE tabs so active tab overlaps cleanly on top!)
            mainWindowRt = MenuThemeFactory.CreateUIObject("MainShopWindow", layoutAnchor);
            mainWindowRt.anchorMin = mainWindowRt.anchorMax = new Vector2(0f, 1f);
            mainWindowRt.pivot = new Vector2(0f, 1f);
            mainWindowRt.anchoredPosition = new Vector2(270f, -46f);
            mainWindowRt.sizeDelta = new Vector2(990f, 516f);

            var winImg = ApplyCozyFrame(mainWindowRt.gameObject, shopSprites?.cozyWindowFrame9Slice, BgCream, addShadow: true);
            winImg.raycastTarget = true;

            // Top Mode Tabs Bar seated flush atop Main Window (49px tall overlapping top wood seam cleanly)
            modeTabsBar = MenuThemeFactory.CreateUIObject("ModeTabsBar", layoutAnchor);
            modeTabsBar.anchorMin = modeTabsBar.anchorMax = new Vector2(0f, 1f);
            modeTabsBar.pivot = new Vector2(0f, 1f);
            modeTabsBar.anchoredPosition = new Vector2(282f, -3f);
            modeTabsBar.sizeDelta = new Vector2(920f, 49f);

            var tabH = modeTabsBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            tabH.spacing = 6f;
            tabH.childControlWidth = false;
            tabH.childControlHeight = true;
            tabH.childForceExpandWidth = false;
            tabH.childForceExpandHeight = true;

            // Clean Close [×] Button aligned with top-right edge of Main Window (no protruding clutter)
            closeShopBtn = ShopButtonWidget.Create(
                layoutAnchor, "CloseShopBtn", "×", ShopButtonKind.Close,
                new Vector2(40f, 40f), shopSprites, () => Close(), fontSize: 22f);
            var closeRt = closeShopBtn.RectTransform;
            closeRt.anchorMin = closeRt.anchorMax = new Vector2(0f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(1260f, -2f);

            // Inner container (clean 16px margin inside the 10px wooden frame)
            var inner = MenuThemeFactory.CreateUIObject("InnerContent", mainWindowRt);
            MenuThemeFactory.StretchFull(inner, 18f, 16f);

            // Compact Category Filter Bar (Sigma Buy Mode only)
            var catRt = MenuThemeFactory.CreateUIObject("CategoryFilterBar", inner);
            catRt.anchorMin = new Vector2(0f, 1f);
            catRt.anchorMax = new Vector2(1f, 1f);
            catRt.pivot = new Vector2(0.5f, 1f);
            catRt.anchoredPosition = Vector2.zero;
            catRt.sizeDelta = new Vector2(0f, 36f);
            categoryFilterBar = catRt.gameObject;

            var catLayout = catRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            catLayout.spacing = 6f;
            catLayout.childControlWidth = false;
            catLayout.childControlHeight = true;
            catLayout.childForceExpandWidth = false;
            catLayout.childForceExpandHeight = true;

            var categories = new (MerchantCategoryFilter f, string text, float w)[]
            {
                (MerchantCategoryFilter.All, "Tất cả", 92f),
                (MerchantCategoryFilter.Seeds, "Hạt giống", 114f),
                (MerchantCategoryFilter.Saplings, "Cây giống", 114f),
                (MerchantCategoryFilter.Crops, "Nông sản", 110f),
                (MerchantCategoryFilter.Resources, "Tài nguyên", 122f),
                (MerchantCategoryFilter.Other, "Khác", 80f)
            };
            foreach (var c in categories)
            {
                var filterVal = c.f;
                var w = ShopButtonWidget.Create(
                    catRt, $"Cat_{c.f}", c.text, ShopButtonKind.CategoryTab,
                    new Vector2(c.w, 34f), shopSprites, () => SetMerchantFilter(filterVal), fontSize: 17f);
                categoryButtons.Add((c.f, w));
            }

            // Calm Season badge pinned flush-right inside category bar
            var seasonRt = MenuThemeFactory.CreateUIObject("SeasonPill", catRt);
            var seasonLe = seasonRt.gameObject.AddComponent<LayoutElement>();
            seasonLe.ignoreLayout = true;
            seasonRt.anchorMin = new Vector2(1f, 0f);
            seasonRt.anchorMax = new Vector2(1f, 1f);
            seasonRt.pivot = new Vector2(1f, 0.5f);
            seasonRt.anchoredPosition = new Vector2(-4f, 0f);
            seasonRt.sizeDelta = new Vector2(200f, 0f);
            seasonPillText = MenuThemeFactory.CreateText("SeasonText", seasonRt, "Mùa: Xuân", 17.5f, TextAlignmentOptions.MidlineRight, SoftGreenText);
            seasonPillText.fontStyle = FontStyles.Bold;
            MenuThemeFactory.StretchFull(seasonPillText.rectTransform, 4f, 0f);

            // Scrollable Product / Upgrade List wrapped in a single clean cream sub-panel
            var scrollSecRt = MenuThemeFactory.CreateUIObject("ScrollSection", inner);
            scrollSecRt.anchorMin = new Vector2(0f, 0f);
            scrollSecRt.anchorMax = new Vector2(1f, 1f);
            scrollSecRt.offsetMin = new Vector2(0f, 76f);
            scrollSecRt.offsetMax = new Vector2(0f, -44f);
            scrollSectionRoot = scrollSecRt.gameObject;

            ApplyCozyFrame(scrollSecRt.gameObject, shopSprites?.cozySubPanel9Slice, PanelCream, addShadow: false);

            var vpRt = MenuThemeFactory.CreateUIObject("Viewport", scrollSecRt);
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(4f, 4f);
            vpRt.offsetMax = new Vector2(-34f, -4f);
            vpRt.gameObject.AddComponent<RectMask2D>();
            var vpImg = vpRt.gameObject.AddComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0.001f);

            listContentRt = MenuThemeFactory.CreateUIObject("Content", vpRt);
            listContentRt.anchorMin = new Vector2(0f, 1f);
            listContentRt.anchorMax = new Vector2(1f, 1f);
            listContentRt.pivot = new Vector2(0.5f, 1f);
            listContentRt.anchoredPosition = Vector2.zero;
            listContentRt.sizeDelta = Vector2.zero;

            var vlg = listContentRt.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 0f;
            vlg.padding = new RectOffset(0, 0, 0, 0);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = listContentRt.gameObject.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            listScrollRect = scrollSecRt.gameObject.AddComponent<ScrollRect>();
            listScrollRect.viewport = vpRt;
            listScrollRect.content = listContentRt;
            listScrollRect.horizontal = false;
            listScrollRect.vertical = true;
            listScrollRect.movementType = ScrollRect.MovementType.Clamped;
            listScrollRect.scrollSensitivity = 36f;

            BuildCozyScrollbar(scrollSecRt);

            emptyListLabel = MenuThemeFactory.CreateText("EmptyList", vpRt, "", 20f, TextAlignmentOptions.Center, InkMuted);
            MenuThemeFactory.StretchFull(emptyListLabel.rectTransform, 28f, 24f);
            emptyListLabel.gameObject.SetActive(false);

            BuildFooterActionBar(inner);
            BuildSellDetailPanel(inner);
            BuildRetrievePanel(inner);
        }

        private void BuildCozyScrollbar(RectTransform parent)
        {
            var sbCol = MenuThemeFactory.CreateUIObject("ScrollbarCol", parent);
            sbCol.anchorMin = new Vector2(1f, 0f);
            sbCol.anchorMax = new Vector2(1f, 1f);
            sbCol.pivot = new Vector2(1f, 0.5f);
            sbCol.anchoredPosition = new Vector2(-4f, 0f);
            sbCol.sizeDelta = new Vector2(26f, -8f);

            var upRt = MenuThemeFactory.CreateUIObject("ScrollUp", sbCol);
            upRt.anchorMin = upRt.anchorMax = new Vector2(0.5f, 1f);
            upRt.pivot = new Vector2(0.5f, 1f);
            upRt.sizeDelta = new Vector2(24f, 24f);
            var upImg = upRt.gameObject.AddComponent<Image>();
            upImg.sprite = shopSprites?.scrollArrowUp;
            upImg.preserveAspect = true;
            upImg.color = upImg.sprite != null ? Color.white : SelectedAccent;
            scrollUpBtn = upRt.gameObject.AddComponent<Button>();
            scrollUpBtn.targetGraphic = upImg;
            scrollUpBtn.onClick.AddListener(() => { if (listScrollRect != null) listScrollRect.verticalNormalizedPosition = Mathf.Clamp01(listScrollRect.verticalNormalizedPosition + 0.25f); });

            var dnRt = MenuThemeFactory.CreateUIObject("ScrollDown", sbCol);
            dnRt.anchorMin = dnRt.anchorMax = new Vector2(0.5f, 0f);
            dnRt.pivot = new Vector2(0.5f, 0f);
            dnRt.sizeDelta = new Vector2(24f, 24f);
            var dnImg = dnRt.gameObject.AddComponent<Image>();
            dnImg.sprite = shopSprites?.scrollArrowDown;
            dnImg.preserveAspect = true;
            dnImg.color = dnImg.sprite != null ? Color.white : SelectedAccent;
            scrollDownBtn = dnRt.gameObject.AddComponent<Button>();
            scrollDownBtn.targetGraphic = dnImg;
            scrollDownBtn.onClick.AddListener(() => { if (listScrollRect != null) listScrollRect.verticalNormalizedPosition = Mathf.Clamp01(listScrollRect.verticalNormalizedPosition - 0.25f); });

            var trackRt = MenuThemeFactory.CreateUIObject("Track", sbCol);
            trackRt.anchorMin = new Vector2(0.5f, 0f);
            trackRt.anchorMax = new Vector2(0.5f, 1f);
            trackRt.offsetMin = new Vector2(-7f, 28f);
            trackRt.offsetMax = new Vector2(7f, -28f);
            var trackImg = trackRt.gameObject.AddComponent<Image>();
            trackImg.sprite = shopSprites?.scrollTrack;
            trackImg.type = trackImg.sprite != null && trackImg.sprite.border.sqrMagnitude > 0.01f ? Image.Type.Sliced : Image.Type.Simple;
            trackImg.color = trackImg.sprite != null ? new Color(1f, 0.96f, 0.90f, 0.85f) : RowDivider;

            var slideArea = MenuThemeFactory.CreateUIObject("SlidingArea", trackRt);
            MenuThemeFactory.StretchFull(slideArea, 1f, 3f);

            var handleRt = MenuThemeFactory.CreateUIObject("Handle", slideArea);
            handleRt.sizeDelta = new Vector2(14f, 36f);
            var handleImg = handleRt.gameObject.AddComponent<Image>();
            handleImg.sprite = shopSprites?.scrollThumb;
            handleImg.type = handleImg.sprite != null && handleImg.sprite.border.sqrMagnitude > 0.01f ? Image.Type.Sliced : Image.Type.Simple;
            handleImg.color = handleImg.sprite != null ? Color.white : SelectedAccent;

            var sb = trackRt.gameObject.AddComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;
            sb.handleRect = handleRt;
            sb.targetGraphic = handleImg;
            listScrollRect.verticalScrollbar = sb;
            listScrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        }

        private void BuildFooterActionBar(RectTransform parent)
        {
            var rt = MenuThemeFactory.CreateUIObject("FooterActionBar", parent);
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, 68f);
            footerBarRoot = rt.gameObject;

            ApplyCozyFrame(rt.gameObject, shopSprites?.cozySubPanel9Slice, PanelCream, addShadow: false);

            footerSummaryText = MenuThemeFactory.CreateText("FooterSummary", rt, "", 17f, TextAlignmentOptions.MidlineLeft, InkDark);
            footerSummaryText.overflowMode = TextOverflowModes.Ellipsis;
            footerSummaryText.lineSpacing = 3f;
            var fsrt = footerSummaryText.rectTransform;
            fsrt.anchorMin = Vector2.zero; fsrt.anchorMax = Vector2.one;
            fsrt.offsetMin = new Vector2(16f, 6f); fsrt.offsetMax = new Vector2(-438f, -6f);

            // Unified Quantity Controls (−, Qty, +, +5, Max)
            var qRt = MenuThemeFactory.CreateUIObject("BuyQtyControls", rt);
            qRt.anchorMin = qRt.anchorMax = new Vector2(1f, 0.5f);
            qRt.pivot = new Vector2(1f, 0.5f);
            qRt.anchoredPosition = new Vector2(-196f, 0f);
            qRt.sizeDelta = new Vector2(236f, 40f);
            buyQtyControlsRoot = qRt.gameObject;

            var qh = qRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            qh.spacing = 4f;
            qh.childControlWidth = false;
            qh.childControlHeight = true;
            qh.childAlignment = TextAnchor.MiddleRight;

            buyMinusBtn = ShopButtonWidget.Create(qRt, "BtnMinus", "−", ShopButtonKind.Quantity,
                new Vector2(36f, 40f), shopSprites, () => { buyQuantity = Mathf.Max(1, buyQuantity - 1); RefreshBuyFooter(); }, 20f);

            var qValRt = MenuThemeFactory.CreateUIObject("QtyBox", qRt);
            qValRt.sizeDelta = new Vector2(44f, 40f);
            var qvBorder = qValRt.gameObject.AddComponent<Image>();
            qvBorder.color = QtyBoxBorder;
            var qvInner = MenuThemeFactory.CreateUIObject("Inner", qValRt);
            MenuThemeFactory.StretchFull(qvInner, 2f, 2f);
            qvInner.gameObject.AddComponent<Image>().color = QtyBoxFill;

            buyQtyValueText = MenuThemeFactory.CreateText("QtyTxt", qvInner, "1", 19f, TextAlignmentOptions.Center, InkDark);
            buyQtyValueText.fontStyle = FontStyles.Bold;
            MenuThemeFactory.StretchFull(buyQtyValueText.rectTransform);

            buyPlusBtn = ShopButtonWidget.Create(qRt, "BtnPlus", "+", ShopButtonKind.Quantity,
                new Vector2(36f, 40f), shopSprites, () => { buyQuantity = Mathf.Min(99, buyQuantity + 1); RefreshBuyFooter(); }, 20f);

            buyPlus5Btn = ShopButtonWidget.Create(qRt, "BtnPlus5", "+5", ShopButtonKind.Quantity,
                new Vector2(46f, 40f), shopSprites, () => { buyQuantity = Mathf.Min(99, buyQuantity + 5); RefreshBuyFooter(); }, 17f);

            buyMaxBtn = ShopButtonWidget.Create(qRt, "BtnMax", "Max", ShopButtonKind.Quantity,
                new Vector2(54f, 40f), shopSprites, () =>
                {
                    if (selectedBuyEntry != null)
                    {
                        int m = ShopTransactionService.ComputeMaxBuyQuantity(playerInventory, playerWallet, activeCatalog, selectedBuyEntry, 99);
                        buyQuantity = Mathf.Clamp(m, 1, 99);
                        RefreshBuyFooter();
                    }
                }, 16f);

            // Secondary Cancel button (Upgrade Mode)
            footerCancelBtn = ShopButtonWidget.Create(rt, "CancelActionBtn", "HỦY", ShopButtonKind.Secondary,
                new Vector2(92f, 42f), shopSprites, () => { selectedUpgradeOption = null; RefreshAll(); }, 18f);
            var fcrt = footerCancelBtn.RectTransform;
            fcrt.anchorMin = fcrt.anchorMax = new Vector2(1f, 0.5f);
            fcrt.pivot = new Vector2(1f, 0.5f);
            fcrt.anchoredPosition = new Vector2(-196f, 0f);

            // Prominent Primary Action Button (MUA / XÁC NHẬN / NHẬN CÔNG CỤ)
            footerPrimaryBtn = ShopButtonWidget.Create(rt, "PrimaryActionBtn", "MUA", ShopButtonKind.Primary,
                new Vector2(174f, 44f), shopSprites, OnFooterPrimaryClicked, 19f);
            var prt = footerPrimaryBtn.RectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(1f, 0.5f);
            prt.pivot = new Vector2(1f, 0.5f);
            prt.anchoredPosition = new Vector2(-12f, 0f);
        }

        private void BuildSellDetailPanel(RectTransform parent)
        {
            var rt = MenuThemeFactory.CreateUIObject("SellDetailPanel", parent);
            MenuThemeFactory.StretchFull(rt, 0f, 0f);
            sellDetailPanel = rt.gameObject;

            var card = MenuThemeFactory.CreateUIObject("SellCard", rt);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(880f, 340f);
            ApplyCozyFrame(card.gameObject, shopSprites?.cozySubPanel9Slice, PanelCream, addShadow: false);

            var iconBox = MenuThemeFactory.CreateUIObject("SellIconBox", card);
            iconBox.anchorMin = iconBox.anchorMax = new Vector2(0f, 1f);
            iconBox.pivot = new Vector2(0f, 1f);
            iconBox.anchoredPosition = new Vector2(28f, -28f);
            iconBox.sizeDelta = new Vector2(104f, 104f);
            var ibBg = iconBox.gameObject.AddComponent<Image>();
            ibBg.sprite = shopSprites?.cozySlotNormal ?? shopSprites?.itemSlotNormal;
            ibBg.type = ibBg.sprite != null && ibBg.sprite.border.sqrMagnitude > 0.01f ? Image.Type.Sliced : Image.Type.Simple;
            ibBg.pixelsPerUnitMultiplier = 1f;
            ibBg.color = Color.white;

            var iconRt = MenuThemeFactory.CreateUIObject("Icon", iconBox);
            MenuThemeFactory.StretchFull(iconRt, 14f, 14f);
            sellItemIcon = iconRt.gameObject.AddComponent<Image>();
            sellItemIcon.preserveAspect = true;
            sellItemIcon.raycastTarget = false;

            sellItemName = MenuThemeFactory.CreateText("SellName", card, "", 26f, TextAlignmentOptions.TopLeft, InkDark);
            sellItemName.fontStyle = FontStyles.Bold;
            var snrt = sellItemName.rectTransform;
            snrt.anchorMin = new Vector2(0f, 1f); snrt.anchorMax = new Vector2(1f, 1f);
            snrt.pivot = new Vector2(0f, 1f);
            snrt.offsetMin = new Vector2(154f, -72f); snrt.offsetMax = new Vector2(-28f, -28f);

            sellItemMeta = MenuThemeFactory.CreateText("SellMeta", card, "", 19f, TextAlignmentOptions.TopLeft, InkMuted);
            sellItemMeta.lineSpacing = 6f;
            var smrt = sellItemMeta.rectTransform;
            smrt.anchorMin = new Vector2(0f, 1f); smrt.anchorMax = new Vector2(1f, 1f);
            smrt.pivot = new Vector2(0f, 1f);
            smrt.offsetMin = new Vector2(154f, -184f); smrt.offsetMax = new Vector2(-28f, -78f);

            // Subtle horizontal separator above action row
            var sep = MenuThemeFactory.CreateUIObject("SellSep", card);
            sep.anchorMin = new Vector2(0f, 0f); sep.anchorMax = new Vector2(1f, 0f);
            sep.pivot = new Vector2(0.5f, 0f);
            sep.anchoredPosition = new Vector2(0f, 94f);
            sep.sizeDelta = new Vector2(-56f, 2f);
            sep.gameObject.AddComponent<Image>().color = RowDivider;

            var ctrlRow = MenuThemeFactory.CreateUIObject("SellQtyRow", card);
            ctrlRow.anchorMin = new Vector2(0f, 0f); ctrlRow.anchorMax = new Vector2(1f, 0f);
            ctrlRow.pivot = new Vector2(0.5f, 0f);
            ctrlRow.anchoredPosition = new Vector2(0f, 24f);
            ctrlRow.sizeDelta = new Vector2(-56f, 48f);

            var hl = ctrlRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8f;
            hl.childControlWidth = false;
            hl.childControlHeight = true;
            hl.childAlignment = TextAnchor.MiddleLeft;

            sellMinusBtn = ShopButtonWidget.Create(ctrlRow, "SellMinus", "−", ShopButtonKind.Quantity,
                new Vector2(44f, 44f), shopSprites, () => { sellQuantity = Mathf.Max(1, sellQuantity - 1); RefreshSellPanel(); }, 22f);

            var qBox = MenuThemeFactory.CreateUIObject("SellQtyBox", ctrlRow);
            qBox.sizeDelta = new Vector2(108f, 44f);
            qBox.gameObject.AddComponent<Image>().color = QtyBoxBorder;
            var qBoxInner = MenuThemeFactory.CreateUIObject("Inner", qBox);
            MenuThemeFactory.StretchFull(qBoxInner, 2f, 2f);
            qBoxInner.gameObject.AddComponent<Image>().color = QtyBoxFill;
            sellQtyLabel = MenuThemeFactory.CreateText("SellQtyTxt", qBoxInner, "0", 19f, TextAlignmentOptions.Center, InkDark);
            sellQtyLabel.fontStyle = FontStyles.Bold;
            MenuThemeFactory.StretchFull(sellQtyLabel.rectTransform);

            sellPlusBtn = ShopButtonWidget.Create(ctrlRow, "SellPlus", "+", ShopButtonKind.Quantity,
                new Vector2(44f, 44f), shopSprites, () => { sellQuantity++; RefreshSellPanel(); }, 22f);

            sellHalfBtn = ShopButtonWidget.Create(ctrlRow, "SellHalf", "1/2", ShopButtonKind.Quantity,
                new Vector2(58f, 44f), shopSprites, () =>
                {
                    if (selectedSellSlot >= 0 && selectedSellSlot < playerInventory.GetItems().Count && playerInventory.GetItems()[selectedSellSlot] != null)
                    {
                        sellQuantity = Mathf.Max(1, playerInventory.GetItems()[selectedSellSlot].quantity / 2);
                        RefreshSellPanel();
                    }
                }, 17f);

            sellAllBtn = ShopButtonWidget.Create(ctrlRow, "SellAll", "Tất cả", ShopButtonKind.Quantity,
                new Vector2(88f, 44f), shopSprites, () =>
                {
                    if (selectedSellSlot >= 0 && selectedSellSlot < playerInventory.GetItems().Count && playerInventory.GetItems()[selectedSellSlot] != null)
                    {
                        sellQuantity = playerInventory.GetItems()[selectedSellSlot].quantity;
                        RefreshSellPanel();
                    }
                }, 17f);

            var totRt = MenuThemeFactory.CreateUIObject("SellTotal", ctrlRow);
            totRt.sizeDelta = new Vector2(180f, 44f);
            totRt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            sellTotalLabel = MenuThemeFactory.CreateText("TotTxt", totRt, "0 G", 24f, TextAlignmentOptions.MidlineRight, SoftGreenText);
            sellTotalLabel.fontStyle = FontStyles.Bold;
            MenuThemeFactory.StretchFull(sellTotalLabel.rectTransform, 6f, 0f);

            sellConfirmBtn = ShopButtonWidget.Create(ctrlRow, "SellConfirmBtn", "BÁN", ShopButtonKind.Primary,
                new Vector2(154f, 46f), shopSprites, RequestExecuteSell, 20f);

            sellDetailPanel.SetActive(false);
        }

        private void BuildRetrievePanel(RectTransform parent)
        {
            var rt = MenuThemeFactory.CreateUIObject("RetrieveToolPanel", parent);
            MenuThemeFactory.StretchFull(rt, 0f, 0f);
            retrievePanel = rt.gameObject;

            var card = MenuThemeFactory.CreateUIObject("RetrieveCard", rt);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(820f, 356f);
            ApplyCozyFrame(card.gameObject, shopSprites?.cozySubPanel9Slice, new Color(0.96f, 0.96f, 0.85f, 1f), addShadow: false);

            var iconBox = MenuThemeFactory.CreateUIObject("RetrieveIconBox", card);
            iconBox.anchorMin = iconBox.anchorMax = new Vector2(0.5f, 1f);
            iconBox.pivot = new Vector2(0.5f, 1f);
            iconBox.anchoredPosition = new Vector2(0f, -24f);
            iconBox.sizeDelta = new Vector2(92f, 92f);
            var ib = iconBox.gameObject.AddComponent<Image>();
            ib.sprite = shopSprites?.cozySlotSelected ?? shopSprites?.cozySlotNormal;
            ib.type = ib.sprite != null && ib.sprite.border.sqrMagnitude > 0.01f ? Image.Type.Sliced : Image.Type.Simple;
            ib.pixelsPerUnitMultiplier = 1f;
            ib.color = Color.white;

            var ir = MenuThemeFactory.CreateUIObject("Icon", iconBox);
            MenuThemeFactory.StretchFull(ir, 12f, 12f);
            retrieveToolIcon = ir.gameObject.AddComponent<Image>();
            retrieveToolIcon.preserveAspect = true;
            retrieveToolIcon.raycastTarget = false;

            retrieveTitleText = MenuThemeFactory.CreateText("RetTitle", card, "", 25f, TextAlignmentOptions.Center, SoftGreenText);
            retrieveTitleText.fontStyle = FontStyles.Bold;
            var trt = retrieveTitleText.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f);
            trt.offsetMin = new Vector2(24f, -158f); trt.offsetMax = new Vector2(-24f, -120f);

            retrieveDescText = MenuThemeFactory.CreateText("RetDesc", card, "", 19f, TextAlignmentOptions.Center, InkDark);
            retrieveDescText.lineSpacing = 5f;
            var drt = retrieveDescText.rectTransform;
            drt.anchorMin = new Vector2(0f, 0f); drt.anchorMax = new Vector2(1f, 1f);
            drt.offsetMin = new Vector2(30f, 84f); drt.offsetMax = new Vector2(-30f, -162f);

            retrieveConfirmBtn = ShopButtonWidget.Create(card, "RetrieveBtn", "NHẬN CÔNG CỤ", ShopButtonKind.Primary,
                new Vector2(248f, 48f), shopSprites, ExecuteRetrieveTool, 20f);
            var brt = retrieveConfirmBtn.RectTransform;
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0f);
            brt.pivot = new Vector2(0.5f, 0f);
            brt.anchoredPosition = new Vector2(0f, 22f);

            retrievePanel.SetActive(false);
        }

        private void BuildBottomGoldAndInventoryRow()
        {
            // Compact single-row Currency Pill (aligned cleanly under Main Window left edge)
            var goldRt = MenuThemeFactory.CreateUIObject("GoldPlaque", layoutAnchor);
            goldRt.anchorMin = goldRt.anchorMax = new Vector2(0f, 1f);
            goldRt.pivot = new Vector2(0f, 1f);
            goldRt.anchoredPosition = new Vector2(270f, -576f);
            goldRt.sizeDelta = new Vector2(228f, 54f);

            ApplyCozyFrame(goldRt.gameObject, shopSprites?.cozyCurrencyPill9Slice ?? shopSprites?.cozySubPanel9Slice, PanelCream, addShadow: true);

            var coinRt = MenuThemeFactory.CreateUIObject("GoldCoin", goldRt);
            coinRt.anchorMin = coinRt.anchorMax = new Vector2(0f, 0.5f);
            coinRt.pivot = new Vector2(0f, 0.5f);
            coinRt.anchoredPosition = new Vector2(16f, 0f);
            coinRt.sizeDelta = new Vector2(28f, 28f);
            var coinImg = coinRt.gameObject.AddComponent<Image>();
            coinImg.sprite = shopSprites?.goldCoinIcon;
            coinImg.preserveAspect = true;
            coinImg.color = coinImg.sprite != null ? Color.white : new Color(0.96f, 0.78f, 0.16f, 1f);
            coinImg.raycastTarget = false;

            goldAmountText = MenuThemeFactory.CreateText("GoldDigits", goldRt, "500 G", 23f, TextAlignmentOptions.MidlineRight, CurrencyGold);
            goldAmountText.fontStyle = FontStyles.Bold;
            goldAmountText.enableAutoSizing = true;
            goldAmountText.fontSizeMin = 17f;
            goldAmountText.fontSizeMax = 23f;
            var grt = goldAmountText.rectTransform;
            grt.anchorMin = Vector2.zero; grt.anchorMax = Vector2.one;
            grt.offsetMin = new Vector2(50f, 4f); grt.offsetMax = new Vector2(-16f, -4f);

            // Subtle compact control hint under the Gold Pill
            var hintRt = MenuThemeFactory.CreateUIObject("ShopHint", layoutAnchor);
            hintRt.anchorMin = hintRt.anchorMax = new Vector2(0f, 1f);
            hintRt.pivot = new Vector2(0f, 1f);
            hintRt.anchoredPosition = new Vector2(272f, -638f);
            hintRt.sizeDelta = new Vector2(226f, 54f);
            var hintTxt = MenuThemeFactory.CreateText("HintText", hintRt, "ESC: Đóng cửa hàng\nNhấp ô túi đồ để bán nhanh", 14.5f,
                TextAlignmentOptions.TopLeft, new Color(0.98f, 0.94f, 0.84f, 0.96f));
            hintTxt.lineSpacing = 4f;
            hintTxt.outlineWidth = 0.24f;
            hintTxt.outlineColor = new Color(0.14f, 0.08f, 0.03f, 0.95f);
            MenuThemeFactory.StretchFull(hintTxt.rectTransform);

            // Clean Wooden-Framed Live Player Inventory Tray (10x2 = 20 uniform slots, right-aligned with Main Window)
            var invBoxRt = MenuThemeFactory.CreateUIObject("PlayerInventoryPanel", layoutAnchor);
            invBoxRt.anchorMin = invBoxRt.anchorMax = new Vector2(0f, 1f);
            invBoxRt.pivot = new Vector2(0f, 1f);
            invBoxRt.anchoredPosition = new Vector2(512f, -576f);
            invBoxRt.sizeDelta = new Vector2(748f, 172f);

            ApplyCozyFrame(invBoxRt.gameObject, shopSprites?.cozyWindowFrame9Slice, BgCream, addShadow: true);

            invGridRoot = MenuThemeFactory.CreateUIObject("SlotGrid", invBoxRt);
            MenuThemeFactory.StretchFull(invGridRoot, 16f, 16f);

            var grid = invGridRoot.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(66f, 66f);
            grid.spacing = new Vector2(6f, 6f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 10;
            grid.childAlignment = TextAnchor.MiddleCenter;
        }

        private void BuildTooltip(Transform canvasRoot)
        {
            tooltipRoot = MenuThemeFactory.CreateUIObject("StardewShopTooltip", canvasRoot);
            tooltipRoot.anchorMin = tooltipRoot.anchorMax = new Vector2(0f, 1f);
            tooltipRoot.pivot = new Vector2(0f, 1f);
            tooltipRoot.sizeDelta = new Vector2(296f, 120f);

            var bg = ApplyCozyFrame(tooltipRoot.gameObject, shopSprites?.cozyTooltip9Slice ?? shopSprites?.cozySubPanel9Slice, PanelCream, addShadow: true);
            bg.raycastTarget = false;

            var v = tooltipRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(14, 14, 12, 12);
            v.spacing = 4f;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            var fitter = tooltipRoot.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            tooltipTitle = MenuThemeFactory.CreateText("TTTitle", tooltipRoot, "", 20f, TextAlignmentOptions.TopLeft, InkDark);
            tooltipTitle.fontStyle = FontStyles.Bold;

            tooltipCategory = MenuThemeFactory.CreateText("TTCategory", tooltipRoot, "", 15.5f, TextAlignmentOptions.TopLeft, SelectedAccent);
            tooltipCategory.fontStyle = FontStyles.Bold;

            var sep = MenuThemeFactory.CreateUIObject("TTSep", tooltipRoot);
            sep.gameObject.AddComponent<LayoutElement>().preferredHeight = 2f;
            var sepImg = sep.gameObject.AddComponent<Image>();
            sepImg.color = RowDivider;
            sepImg.raycastTarget = false;

            tooltipDesc = MenuThemeFactory.CreateText("TTDesc", tooltipRoot, "", 16f, TextAlignmentOptions.TopLeft, InkMuted);
            tooltipDesc.lineSpacing = 3f;

            var pRow = MenuThemeFactory.CreateUIObject("TTPriceRow", tooltipRoot);
            pRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;
            tooltipPriceRow = pRow.gameObject;
            var ph = pRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            ph.spacing = 6f;
            ph.childControlWidth = false;
            ph.childControlHeight = true;
            ph.childAlignment = TextAnchor.MiddleLeft;

            var coinRt = MenuThemeFactory.CreateUIObject("TTCoin", pRow);
            coinRt.sizeDelta = new Vector2(20f, 20f);
            var coinImg = coinRt.gameObject.AddComponent<Image>();
            coinImg.sprite = shopSprites?.goldCoinIcon;
            coinImg.preserveAspect = true;
            coinImg.color = coinImg.sprite != null ? Color.white : new Color(0.96f, 0.78f, 0.16f, 1f);
            coinImg.raycastTarget = false;

            tooltipPriceText = MenuThemeFactory.CreateText("TTPrice", pRow, "", 17f, TextAlignmentOptions.MidlineLeft, CurrencyGold);
            tooltipPriceText.fontStyle = FontStyles.Bold;
            tooltipPriceText.rectTransform.sizeDelta = new Vector2(220f, 24f);

            tooltipRoot.gameObject.SetActive(false);
        }

        // =====================================================================
        // DYNAMIC MODE TABS
        // =====================================================================

        private void RebuildModeTabs()
        {
            for (int i = modeTabsBar.childCount - 1; i >= 0; i--)
                Destroy(modeTabsBar.GetChild(i).gameObject);
            modeTabs.Clear();

            if (!isBlacksmithSession)
            {
                AddModeTab(NPCShopWindowMode.MerchantBuy, "Mua hàng", 152f, false);
                AddModeTab(NPCShopWindowMode.MerchantSell, "Bán đồ", 136f, false);
                AddModeTab(NPCShopWindowMode.MerchantBuyAnimals, "Mua vật nuôi", 186f, false);
                AddModeTab(NPCShopWindowMode.MerchantSellAnimals, "Bán vật nuôi", 186f, false);
            }
            else
            {
                AddModeTab(NPCShopWindowMode.BlacksmithUpgrade, "Nâng cấp công cụ", 218f, false);
                AddModeTab(NPCShopWindowMode.BlacksmithBuyMinerals, "Mua khoáng sản", 196f, false);
                AddModeTab(NPCShopWindowMode.BlacksmithSellMinerals, "Bán khoáng sản", 196f, false);

                if (ToolUpgradeManager.EnsureInstance().HasCompletedJobReady)
                    AddModeTab(NPCShopWindowMode.BlacksmithRetrieve, "Nhận công cụ", 184f, showStarBadge: true);
            }

            UpdateModeTabVisuals();
        }

        private void AddModeTab(NPCShopWindowMode mode, string title, float width, bool showStarBadge)
        {
            var widget = ShopButtonWidget.Create(
                modeTabsBar, $"Tab_{mode}", title, ShopButtonKind.Tab,
                new Vector2(width, 48f), shopSprites, () => SwitchMode(mode), fontSize: 19f);

            if (showStarBadge)
                widget.AttachStarBadge(shopSprites?.goldStar ?? menuSprites?.goldStar);

            modeTabs.Add((mode, widget));
        }

        private void UpdateModeTabVisuals()
        {
            foreach (var t in modeTabs)
                t.widget.SetSelected(t.mode == CurrentMode);
        }

        // =====================================================================
        // HELPERS
        // =====================================================================

        private void EnsureInventorySlots(int count)
        {
            var normalSp = shopSprites?.cozySlotNormal ?? shopSprites?.itemSlotNormal ?? menuSprites?.itemSlotNormal;
            var selSp = shopSprites?.cozySlotSelected ?? shopSprites?.itemSlotSelected ?? menuSprites?.itemSlotSelected;

            while (invSlots.Count < count)
            {
                var slot = ShopInventorySlotWidget.Create(invGridRoot, invSlots.Count, 66f, normalSp, selSp);
                slot.Clicked += HandleInventorySlotClicked;
                slot.Hovered += HandleInventorySlotHovered;
                slot.Unhovered += _ => HideTooltip();
                invSlots.Add(slot);
            }
        }

        private static Image ApplyCozyFrame(GameObject go, Sprite sprite, Color fallbackColor, bool addShadow)
        {
            var img = go.GetComponent<Image>();
            if (img == null) img = go.AddComponent<Image>();

            img.sprite = sprite;
            if (sprite != null)
            {
                img.type = sprite.border.sqrMagnitude > 0.01f ? Image.Type.Sliced : Image.Type.Simple;
                img.pixelsPerUnitMultiplier = 1f;
                img.color = Color.white;
            }
            else
            {
                img.type = Image.Type.Simple;
                img.color = fallbackColor;
            }

            if (addShadow) AddShadow(go);
            return img;
        }

        private static void CreateRowDivider(RectTransform rowRt)
        {
            var div = MenuThemeFactory.CreateUIObject("Divider", rowRt);
            div.anchorMin = new Vector2(0f, 0f);
            div.anchorMax = new Vector2(1f, 0f);
            div.pivot = new Vector2(0.5f, 0f);
            div.anchoredPosition = Vector2.zero;
            div.sizeDelta = new Vector2(-16f, 2f);
            var img = div.gameObject.AddComponent<Image>();
            img.color = RowDivider;
            img.raycastTarget = false;
        }

        private static void CreateSelectedLeftAccent(RectTransform rowRt, Color? accentColor = null)
        {
            var bar = MenuThemeFactory.CreateUIObject("SelectAccent", rowRt);
            bar.anchorMin = new Vector2(0f, 0f);
            bar.anchorMax = new Vector2(0f, 1f);
            bar.pivot = new Vector2(0f, 0.5f);
            bar.anchoredPosition = Vector2.zero;
            bar.sizeDelta = new Vector2(5f, 0f);
            var img = bar.gameObject.AddComponent<Image>();
            img.color = accentColor ?? SelectedAccent;
            img.raycastTarget = false;
        }

        private static int GroupSortRank(ShopItemGroup g) => g switch
        {
            ShopItemGroup.Seed => 0,
            ShopItemGroup.Sapling => 1,
            ShopItemGroup.Crop => 2,
            ShopItemGroup.Flower => 3,
            ShopItemGroup.Resource => 4,
            ShopItemGroup.Other => 5,
            ShopItemGroup.Food => 6,
            ShopItemGroup.Ore => 7,
            ShopItemGroup.Mineral => 8,
            ShopItemGroup.MetalBar => 9,
            _ => 10
        };

        private void CreateCoinIcon(RectTransform parent, Vector2 anchoredPos, float size)
        {
            var rt = MenuThemeFactory.CreateUIObject("CoinIcon", parent);
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(size, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = shopSprites?.goldCoinIcon;
            img.preserveAspect = true;
            img.color = img.sprite != null ? Color.white : new Color(0.96f, 0.78f, 0.16f, 1f);
            img.raycastTarget = false;
        }

        private static void AddRowHoverEvents(GameObject rowObj, Image bg, bool isSelected, Color baseColor, Action onEnter, Action onExit)
        {
            var trig = rowObj.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ =>
            {
                if (!isSelected) bg.color = RowHoverBg;
                UIAudioController.PlayHover();
                onEnter?.Invoke();
            });
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ =>
            {
                bg.color = baseColor;
                onExit?.Invoke();
            });
            trig.triggers.Add(enter);
            trig.triggers.Add(exit);
        }

        private static void AddShadow(GameObject go)
        {
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0.06f, 0.03f, 0.01f, 0.42f);
            sh.effectDistance = new Vector2(4f, -4f);
        }

        private void ClearListContent()
        {
            for (int i = listContentRt.childCount - 1; i >= 0; i--)
            {
                var child = listContentRt.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }

        private void ShowEmptyListMessage(string msg)
        {
            if (emptyListLabel == null) return;
            emptyListLabel.text = msg;
            emptyListLabel.gameObject.SetActive(true);
        }

        private void HideEmptyListMessage()
        {
            if (emptyListLabel != null) emptyListLabel.gameObject.SetActive(false);
        }

        public static string GetGroupVietnameseName(ShopItemGroup group) => group switch
        {
            ShopItemGroup.Seed => "Hạt giống",
            ShopItemGroup.Sapling => "Cây giống",
            ShopItemGroup.Crop => "Nông sản",
            ShopItemGroup.Resource => "Tài nguyên",
            ShopItemGroup.Mineral => "Khoáng sản",
            ShopItemGroup.Ore => "Quặng",
            ShopItemGroup.MetalBar => "Thỏi kim loại",
            ShopItemGroup.Flower => "Hoa",
            ShopItemGroup.Food => "Thực phẩm",
            ShopItemGroup.Tool => "Công cụ",
            _ => "Vật phẩm nông nghiệp"
        };
    }
}
