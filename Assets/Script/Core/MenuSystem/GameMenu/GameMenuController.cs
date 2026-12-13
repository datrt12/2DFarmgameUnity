// ============================================================================
// [CHỨC NĂNG]: Giao diện Game Menu Stardew (Phím TAB)
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Quản lý cửa sổ tổng hợp gồm các tab Túi đồ, Kỹ năng, Chế tạo, Bộ sưu tập và Hệ thống.
// ============================================================================
using System;
using FarmDungeon;
using FarmGame.Skills;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FarmGame.MenuSystem
{
    public enum GameMenuTab
    {
        Inventory = 0,
        Skills = 1,
        Social = 2,
        Map = 3,
        Crafting = 4,
        Collections = 5,
        Settings = 6,
        Exit = 7
    }

    /// <summary>
    /// Unified Stardew Valley style Character Management, Inventory, Skills & Pause Menu controller.
    /// Single framed wooden window with 8 Top Navigation Tabs, shared Stardew Tooltip,
    /// right-side Close button & Trash Can, shared ConfirmationDialog & LoadGamePanelUI,
    /// and always-on SkillNotificationOverlay (EXP toast, Level Up popup, Lv5/Lv10 Specialization modal).
    /// </summary>
    [DefaultExecutionOrder(450)]
    public sealed class GameMenuController : MonoBehaviour
    {
        public static GameMenuController Instance { get; private set; }
        public static bool IsMenuOpen => Instance != null && Instance.IsOpen;

        public bool IsOpen { get; private set; }
        public GameMenuTab ActiveTab { get; private set; } = GameMenuTab.Inventory;

        private StardewMenuSprites sprites;
        private Canvas menuCanvas;
        private GameObject menuBackdrop;
        private RectTransform windowRoot;

        // 8 Top Tabs
        private readonly Button[] tabButtons = new Button[8];
        private readonly RectTransform[] tabRects = new RectTransform[8];
        private Image skillsTabPortraitHead;
        private GameObject skillsTabPendingDot;

        // Right-side widgets
        private GameObject trashCanRoot;

        // Tab content views
        private InventoryTabView inventoryTab;
        private SkillsTabView skillsTab;
        private SecondaryTabsView secondaryTabs;

        // Shared Tooltip
        private RectTransform tooltipRoot;
        private ContentSizeFitter tooltipFitter;
        private TextMeshProUGUI tooltipTitle;
        private GameObject tooltipSeparator;
        private TextMeshProUGUI tooltipBody;

        // Shared Dialogs & Notifications
        private ConfirmationDialog dialog;
        private LoadGamePanelUI loadGamePanel;
        private SkillNotificationOverlay skillOverlay;

        private float savedTimeScale = 1f;
        private float tabYSelected = -10f;
        private float tabYUnselected = 0f;

        private static readonly string[] TabLocKeys =
        {
            "tab.inventory", "tab.skills", "tab.social", "tab.map",
            "tab.crafting", "tab.collections", "tab.settings", "tab.exit"
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap() => EnsureInstance();

        public static GameMenuController EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("GameMenuController");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameMenuController>();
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
            sprites = StardewMenuSprites.Load();
            BuildUI();
            ForceCloseQuietly();
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            SkillManager.OnSkillsChanged += OnSkillsChanged;
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
            SkillManager.OnSkillsChanged -= OnSkillsChanged;
        }

        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        private void OnDestroy()
        {
            if (Instance == this)
            {
                if (IsOpen)
                {
                    Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
                    PauseMenuController.SyncPausedState(false);
                }
                IsOpen = false;
                Instance = null;
            }
        }

        private void OnSceneLoaded(Scene s, LoadSceneMode m)
        {
            if (IsOpen) Close(quiet: true);
        }

        private void OnLanguageChanged(GameLanguage _)
        {
            if (IsOpen) RefreshActiveTab();
        }

        private void OnSkillsChanged()
        {
            RefreshPendingSkillBadge();
            if (IsOpen && ActiveTab == GameMenuTab.Inventory)
                inventoryTab?.RefreshProfile();
        }

        // =========================================================================
        // INPUT HANDLING (ESC, TAB, K)
        // =========================================================================

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (tooltipRoot != null && tooltipRoot.gameObject.activeSelf)
                UpdateTooltipPosition();

            var keys = Keyboard.current;
            if (keys == null || UIStateManager.IsMainMenuScene || UIStateManager.IsLoadingScene) return;

            // Mandatory Specialization Modal blocks ESC dismissal (player must choose A or B)
            if (SkillNotificationOverlay.IsSpecializationModalOpen) return;

            // Keybinding capture in Settings owns all keyboard input until completed or ESC-cancelled
            if (KeybindingUtils.IsCapturing) return;

            // Level Up popup can be dismissed cleanly with ESC or Enter/Space
            if (SkillNotificationOverlay.IsLevelUpPopupOpen)
            {
                if (keys.escapeKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame)
                {
                    skillOverlay?.DismissLevelUpPopup();
                    UIStateManager.ConsumeEscapeThisFrame();
                }
                return;
            }

            if (keys.escapeKey.wasPressedThisFrame)
            {
                HandleEscapeKey();
                return;
            }

            if (keys.tabKey.wasPressedThisFrame)
            {
                HandleTabKey();
                return;
            }

            if (KeybindingUtils.IsKeyPressedThisFrame(keys, SettingsManager.GetSkillsMenuKey()))
            {
                HandleSkillsKey();
            }
        }

        private void HandleEscapeKey()
        {
            if (IsOpen)
            {
                if (dialog != null && dialog.IsOpen)
                {
                    dialog.CancelByEscape();
                    return;
                }
                if (loadGamePanel != null && loadGamePanel.IsOpen)
                {
                    loadGamePanel.Close();
                    return;
                }
                Close();
                UIStateManager.ConsumeEscapeThisFrame();
                return;
            }

            if (UIStateManager.HadGameplayModalAtFrameStart || UIStateManager.WasEscapeConsumedThisFrame) return;
            if (!CanOpenMenu()) return;

            Open(GameMenuTab.Inventory);
            UIStateManager.ConsumeEscapeThisFrame();
        }

        private void HandleTabKey()
        {
            if (IsOpen)
            {
                if (dialog != null && dialog.IsOpen) return;
                if (loadGamePanel != null && loadGamePanel.IsOpen) return;
                if (ActiveTab == GameMenuTab.Inventory) Close();
                else SelectTab(GameMenuTab.Inventory);
                return;
            }

            if (!CanOpenMenu()) return;
            Open(GameMenuTab.Inventory);
        }

        private void HandleSkillsKey()
        {
            if (IsOpen)
            {
                if (dialog != null && dialog.IsOpen) return;
                if (loadGamePanel != null && loadGamePanel.IsOpen) return;
                if (ActiveTab == GameMenuTab.Skills) Close();
                else SelectTab(GameMenuTab.Skills);
                return;
            }

            if (!CanOpenMenu()) return;
            Open(GameMenuTab.Skills);
        }

        private static bool CanOpenMenu()
        {
            if (UIStateManager.IsMainMenuScene || UIStateManager.IsLoadingScene) return false;
            if (FarmGame.Fishing.PlayerFishingController.IsFishingActive) return false;
            if (GameTestMenu.BlocksInput || CalendarUI.IsOpen || TradingUI.AnyOpen || FarmGame.NPCShop.NPCShopState.AnyOpen || PlayerHUDController.ModalOpen) return false;
            if (DungeonPlayer.DungeonModalOpen || SceneTransition.IsTransitioning) return false;
            if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueOpen()) return false;
            if (DungeonPlayer.Instance == null || !DungeonPlayer.Instance.Ready) return false;
            if (DungeonPlayer.Instance.Recovering || DungeonPlayer.Instance.Stats.Dead) return false;
            return true;
        }

        // =========================================================================
        // OPEN / CLOSE / TAB SWITCHING
        // =========================================================================

        public void Open(GameMenuTab tab = GameMenuTab.Inventory)
        {
            if (UIStateManager.IsMainMenuScene || UIStateManager.IsLoadingScene) return;

            if (!IsOpen)
            {
                IsOpen = true;
                savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
                Time.timeScale = 0f;
                PauseMenuController.SyncPausedState(true);

                InventorySlotUI.CancelDrag();
                StardewInventorySlotUI.CancelDrag();
                DungeonPlayer.Instance?.Tools?.Cancel();
                DungeonPlayer.Instance?.Combat?.CancelAttack();
                DungeonPlayer.Instance?.GetComponent<PlayerFarmActions>()?.CancelAction();

                menuBackdrop.SetActive(true);
                dialog?.HideQuiet();
                loadGamePanel?.HideQuiet();
                HideTooltip();
                CozyButtonFeedback.ResetCursor();
                UIAudioController.PlayOpen();
            }

            RefreshSkillsTabPortrait();
            RefreshPendingSkillBadge();
            SelectTab(tab, playAudio: false);
        }

        public void Close(bool quiet = false)
        {
            if (!IsOpen && (menuBackdrop == null || !menuBackdrop.activeSelf)) return;

            IsOpen = false;
            StardewInventorySlotUI.CancelDrag();
            InventorySlotUI.CancelDrag();
            HideTooltip();
            secondaryTabs?.RevertUnsavedSettingsPreview();

            if (!SkillNotificationOverlay.IsSpecializationModalOpen)
            {
                Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
            }
            PauseMenuController.SyncPausedState(false);

            if (menuBackdrop != null) menuBackdrop.SetActive(false);
            dialog?.HideQuiet();
            loadGamePanel?.HideQuiet();
            if (!quiet) UIAudioController.PlayClose();
        }

        public void ForceCloseQuietly()
        {
            IsOpen = false;
            PauseMenuController.SyncPausedState(false);
            StardewInventorySlotUI.CancelDrag();
            HideTooltip();
            if (menuBackdrop != null) menuBackdrop.SetActive(false);
            dialog?.HideQuiet();
            loadGamePanel?.HideQuiet();
        }

        public void SelectTab(GameMenuTab tab, bool playAudio = true)
        {
            ActiveTab = tab;
            HideTooltip();
            if (playAudio) UIAudioController.PlayClick();

            // Update visual tab positions (selected tab drops slightly into frame just like Stardew Valley)
            for (int i = 0; i < tabRects.Length; i++)
            {
                if (tabRects[i] == null) continue;
                bool selected = i == (int)tab;
                var pos = tabRects[i].anchoredPosition;
                pos.y = selected ? tabYSelected : tabYUnselected;
                tabRects[i].anchoredPosition = pos;
                var img = tabButtons[i]?.GetComponent<Image>();
                if (img != null) img.color = selected ? Color.white : new Color(0.92f, 0.87f, 0.80f, 1f);
            }

            inventoryTab.gameObject.SetActive(tab == GameMenuTab.Inventory);
            skillsTab.gameObject.SetActive(tab == GameMenuTab.Skills);
            secondaryTabs.HideAll();
            if (trashCanRoot != null) trashCanRoot.SetActive(tab == GameMenuTab.Inventory);

            switch (tab)
            {
                case GameMenuTab.Social: secondaryTabs.SocialPage.SetActive(true); break;
                case GameMenuTab.Map: secondaryTabs.MapPage.SetActive(true); break;
                case GameMenuTab.Crafting: secondaryTabs.CraftingPage.SetActive(true); break;
                case GameMenuTab.Collections: secondaryTabs.CollectionsPage.SetActive(true); break;
                case GameMenuTab.Settings: secondaryTabs.SettingsPage.SetActive(true); break;
                case GameMenuTab.Exit: secondaryTabs.ExitPage.SetActive(true); break;
            }

            RefreshActiveTab();
        }

        private void RefreshActiveTab()
        {
            switch (ActiveTab)
            {
                case GameMenuTab.Inventory: inventoryTab?.BindRuntimeData(); break;
                case GameMenuTab.Skills: skillsTab?.Refresh(); break;
                case GameMenuTab.Social: secondaryTabs?.RefreshSocial(); break;
                case GameMenuTab.Map: secondaryTabs?.RefreshMap(); break;
                case GameMenuTab.Crafting: secondaryTabs?.RefreshCrafting(); break;
                case GameMenuTab.Collections: secondaryTabs?.RefreshCollections(); break;
                case GameMenuTab.Settings: secondaryTabs?.RefreshSettings(); break;
                case GameMenuTab.Exit: secondaryTabs?.RefreshExit(); break;
            }
        }

        private void RefreshSkillsTabPortrait()
        {
            if (skillsTabPortraitHead == null) return;
            var sprite = InventoryTabView.ResolveFarmerPortrait(DungeonPlayer.Instance, SaveGameManager.Instance?.ActiveMetadata);
            skillsTabPortraitHead.sprite = sprite;
            skillsTabPortraitHead.enabled = sprite != null;
        }

        private void RefreshPendingSkillBadge()
        {
            if (skillsTabPendingDot == null) return;
            bool hasPending = SkillManager.Instance != null && SkillManager.Instance.TryPeekPendingSpecialization(out _);
            skillsTabPendingDot.SetActive(hasPending);
        }

        // =========================================================================
        // UI CONSTRUCTION
        // =========================================================================

        private void BuildUI()
        {
            menuCanvas = MenuThemeFactory.CreateOverlayCanvas("StardewGameMenuCanvas", 25000, transform);
            menuCanvas.pixelPerfect = true;
            var canvasRoot = menuCanvas.transform;

            menuBackdrop = MenuThemeFactory.CreateDimBackdrop("MenuDimBackdrop", canvasRoot, new Color(0.04f, 0.03f, 0.06f, 0.62f)).gameObject;

            // Main Stardew Wooden Window (bold, comfortable 1180x790 at 1920x1080)
            windowRoot = MenuThemeFactory.CreateUIObject("StardewMenuWindow", menuBackdrop.transform);
            windowRoot.anchorMin = windowRoot.anchorMax = windowRoot.pivot = new Vector2(0.5f, 0.5f);
            windowRoot.anchoredPosition = new Vector2(0f, -34f);
            windowRoot.sizeDelta = new Vector2(1180f, 790f);

            var windowImg = windowRoot.gameObject.AddComponent<Image>();
            windowImg.sprite = sprites?.menuWindow9Slice;
            windowImg.type = windowImg.sprite != null && windowImg.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            windowImg.pixelsPerUnitMultiplier = 0.85f;
            windowImg.color = windowImg.sprite != null ? Color.white : MenuThemeFactory.ParchmentBg;
            windowImg.raycastTarget = true;

            var shadow = windowRoot.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.05f, 0.02f, 0.01f, 0.70f);
            shadow.effectDistance = new Vector2(7f, -7f);

            windowRoot.gameObject.AddComponent<CanvasGroup>();
            windowRoot.gameObject.AddComponent<CozyPanelAnimator>();

            BuildTopNavigationTabs();
            BuildRightSideControls();

            // Shared dialogs
            dialog = ConfirmationDialog.Create(canvasRoot);
            loadGamePanel = LoadGamePanelUI.Create(canvasRoot, dialog);

            // Tab Content Container inside wooden frame (36px inset clears exact ~33px trimmed wooden rails cleanly)
            var contentArea = MenuThemeFactory.CreateUIObject("ContentArea", windowRoot);
            MenuThemeFactory.StretchFull(contentArea, 36f, 36f);

            inventoryTab = InventoryTabView.Create(contentArea, sprites, ShowItemTooltip, HideTooltip);
            skillsTab = SkillsTabView.Create(contentArea, sprites, (skill, milestone) =>
            {
                skillOverlay?.OpenSpecializationModal(skill, milestone);
            });
            secondaryTabs = SecondaryTabsView.Create(
                contentArea,
                sprites,
                dialog,
                onResume: () => Close(),
                onSaveGame: HandleSaveGame,
                onOpenLoadGame: HandleOpenLoadGame,
                onReturnToMenu: HandleReturnToMenu,
                onQuitGame: HandleQuitGame);

            BuildTooltip(canvasRoot);
            dialog.transform.SetAsLastSibling();

            // Always-on Skill Notification & Specialization Overlay (separate higher sorting canvas)
            skillOverlay = SkillNotificationOverlay.Create(transform, sprites);
        }

        private void BuildTopNavigationTabs()
        {
            // Seated directly flush on the top edge of StardewMenuWindow (0px floating gap!)
            var tabsBar = MenuThemeFactory.CreateUIObject("TopTabsBar", windowRoot);
            tabsBar.anchorMin = new Vector2(0f, 1f);
            tabsBar.anchorMax = new Vector2(0f, 1f);
            tabsBar.pivot = new Vector2(0f, 0f);
            tabsBar.anchoredPosition = new Vector2(36f, -4f);
            tabsBar.sizeDelta = new Vector2(660f, 80f);

            const float tabSize = 76f;
            const float tabStep = 78f;

            for (int i = 0; i < 8; i++)
            {
                int tabIndex = i;
                var tabRt = MenuThemeFactory.CreateUIObject($"Tab_{(GameMenuTab)i}", tabsBar);
                tabRt.anchorMin = tabRt.anchorMax = new Vector2(0f, 0f);
                tabRt.pivot = new Vector2(0f, 0f);
                tabRt.anchoredPosition = new Vector2(i * tabStep, tabYUnselected);
                tabRt.sizeDelta = new Vector2(tabSize, tabSize);

                var img = tabRt.gameObject.AddComponent<Image>();
                img.sprite = sprites?.GetTabSprite(i);
                img.color = img.sprite != null ? Color.white : MenuThemeFactory.ParchmentRow;
                img.raycastTarget = true;

                var btn = tabRt.gameObject.AddComponent<Button>();
                btn.targetGraphic = img;
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => SelectTab((GameMenuTab)tabIndex));

                // Hover tooltip on tabs
                var trigger = tabRt.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                var enter = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
                enter.callback.AddListener(_ =>
                {
                    UIAudioController.PlayHover();
                    ShowTextTooltip(LocalizationManager.Get(TabLocKeys[tabIndex]), null);
                });
                var exit = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
                exit.callback.AddListener(_ => HideTooltip());
                trigger.triggers.Add(enter);
                trigger.triggers.Add(exit);

                // Tab 1 (Skills): Composite Farmer Portrait Head inside the blank Stardew tab!
                if (i == (int)GameMenuTab.Skills)
                {
                    var maskRt = MenuThemeFactory.CreateUIObject("HeadMask", tabRt);
                    maskRt.anchorMin = new Vector2(0.15f, 0.15f);
                    maskRt.anchorMax = new Vector2(0.85f, 0.85f);
                    maskRt.offsetMin = maskRt.offsetMax = Vector2.zero;
                    maskRt.gameObject.AddComponent<RectMask2D>();

                    var headRt = MenuThemeFactory.CreateUIObject("FarmerHead", maskRt);
                    headRt.anchorMin = headRt.anchorMax = headRt.pivot = new Vector2(0.5f, 1f);
                    headRt.anchoredPosition = new Vector2(0f, 8f);
                    headRt.sizeDelta = new Vector2(54f, 80f);
                    skillsTabPortraitHead = headRt.gameObject.AddComponent<Image>();
                    skillsTabPortraitHead.preserveAspect = true;
                    skillsTabPortraitHead.raycastTarget = false;

                    var dotRt = MenuThemeFactory.CreateUIObject("PendingStar", tabRt);
                    dotRt.anchorMin = dotRt.anchorMax = dotRt.pivot = new Vector2(1f, 1f);
                    dotRt.anchoredPosition = new Vector2(4f, 4f);
                    dotRt.sizeDelta = new Vector2(24f, 24f);
                    var dotImg = dotRt.gameObject.AddComponent<Image>();
                    dotImg.sprite = sprites?.smallGoldStar;
                    dotImg.color = dotImg.sprite != null ? Color.white : new Color(1f, 0.85f, 0.18f, 1f);
                    dotImg.raycastTarget = false;
                    skillsTabPendingDot = dotRt.gameObject;
                    skillsTabPendingDot.SetActive(false);
                }

                tabButtons[i] = btn;
                tabRects[i] = tabRt;
            }
        }

        private void BuildRightSideControls()
        {
            // Close [X] button docked cleanly outside top-right corner of window
            var closeRt = MenuThemeFactory.CreateUIObject("CloseMenuBtn", windowRoot);
            closeRt.anchorMin = closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(0f, 1f);
            closeRt.anchoredPosition = new Vector2(12f, 0f);
            closeRt.sizeDelta = new Vector2(54f, 54f);

            var closeImg = closeRt.gameObject.AddComponent<Image>();
            closeImg.sprite = sprites?.closeButton;
            closeImg.color = closeImg.sprite != null ? Color.white : new Color(0.84f, 0.25f, 0.18f, 1f);
            var closeBtn = closeRt.gameObject.AddComponent<Button>();
            closeBtn.targetGraphic = closeImg;
            closeRt.gameObject.AddComponent<CozyButtonFeedback>();
            closeBtn.onClick.AddListener(() => Close());

            // Trash Can docked cleanly beside lower-right of Inventory window
            var trashRt = MenuThemeFactory.CreateUIObject("TrashCan", windowRoot);
            trashRt.anchorMin = trashRt.anchorMax = new Vector2(1f, 0.22f);
            trashRt.pivot = new Vector2(0f, 0.5f);
            trashRt.anchoredPosition = new Vector2(20f, 0f);
            trashRt.sizeDelta = new Vector2(76f, 106f);

            var trashImg = trashRt.gameObject.AddComponent<Image>();
            trashImg.sprite = sprites?.trashCan;
            trashImg.preserveAspect = true;
            trashImg.color = trashImg.sprite != null ? Color.white : new Color(0.55f, 0.45f, 0.65f, 1f);
            trashImg.raycastTarget = true;

            var dropTarget = trashRt.gameObject.AddComponent<StardewTrashCanDropTarget>();
            dropTarget.OnItemDropped += HandleTrashDrop;
            dropTarget.OnHoverChanged += hovered =>
            {
                if (hovered)
                {
                    var mgr = FarmGame.NPCShop.ToolUpgradeManager.Instance;
                    var tier = mgr != null ? mgr.TrashCanTier : FarmGame.NPCShop.ToolUpgradeTier.Basic;
                    int pct = Mathf.RoundToInt(FarmGame.NPCShop.ToolUpgradeConfig.GetTrashCanRefundFraction(tier) * 100f);
                    string hint = pct > 0
                        ? $"{FarmGame.NPCShop.ToolUpgradeConfig.GetToolDisplayName(FarmGame.NPCShop.UpgradeableToolType.TrashCan, tier)} (Hoàn lại {pct}% giá bán)"
                        : LocalizationManager.Get("inv.trash_hint");
                    ShowTextTooltip(hint, null);
                }
                else HideTooltip();
            };

            trashCanRoot = trashRt.gameObject;
        }

        private void BuildTooltip(Transform canvasRoot)
        {
            tooltipRoot = MenuThemeFactory.CreateUIObject("StardewTooltip", canvasRoot);
            tooltipRoot.anchorMin = tooltipRoot.anchorMax = new Vector2(0f, 1f);
            tooltipRoot.pivot = new Vector2(0f, 1f);
            tooltipRoot.sizeDelta = new Vector2(390f, 140f);

            // Unified opaque Stardew wooden-cream frame (matches main menu, never murky/transparent!)
            var bg = tooltipRoot.gameObject.AddComponent<Image>();
            bg.sprite = sprites?.menuWindow9Slice ?? sprites?.woodFrame9Slice;
            bg.type = bg.sprite != null && bg.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            bg.pixelsPerUnitMultiplier = 1.65f;
            bg.color = Color.white;
            bg.raycastTarget = false;

            var sh = tooltipRoot.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0.04f, 0.02f, 0.01f, 0.65f);
            sh.effectDistance = new Vector2(5f, -5f);

            var v = tooltipRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(26, 26, 20, 20);
            v.spacing = 8f;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            tooltipFitter = tooltipRoot.gameObject.AddComponent<ContentSizeFitter>();
            tooltipFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            tooltipFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            tooltipTitle = MenuThemeFactory.CreateText("TooltipTitle", tooltipRoot, "", 24f,
                TextAlignmentOptions.TopLeft, MenuThemeFactory.InkDark);
            tooltipTitle.fontStyle = FontStyles.Bold;

            var sepRt = MenuThemeFactory.CreateUIObject("TooltipSep", tooltipRoot);
            sepRt.gameObject.AddComponent<LayoutElement>().preferredHeight = 3f;
            var sepImg = sepRt.gameObject.AddComponent<Image>();
            sepImg.color = new Color(0.56f, 0.31f, 0.12f, 0.65f);
            sepImg.raycastTarget = false;
            tooltipSeparator = sepRt.gameObject;

            tooltipBody = MenuThemeFactory.CreateText("TooltipBody", tooltipRoot, "", 20f,
                TextAlignmentOptions.TopLeft, new Color(0.32f, 0.20f, 0.12f, 1f));

            tooltipRoot.gameObject.SetActive(false);
        }

        private void ShowItemTooltip(ItemStack stack, Vector2 _)
        {
            if (!SettingsManager.TooltipsEnabled || stack == null || stack.item == null) { HideTooltip(); return; }
            var item = stack.item;
            var lines = new System.Collections.Generic.List<string>();

            if (item.equipment != null)
            {
                lines.Add(item.equipment.Stats);
            }
            else if (item is WeaponData w)
            {
                lines.Add($"ATK: {w.EffectiveDamage}  •  Crit: {w.criticalChance:P0}");
            }
            else if (item.IsEdible)
            {
                lines.Add($"<color=#3C7B2E>{item.GetEdibleSummary()}</color>");
            }

            if (!string.IsNullOrWhiteSpace(item.description))
                lines.Add(item.description);

            lines.Add(LocalizationManager.Format("inv.stack_info", stack.quantity, Mathf.Max(1, item.maxStack)));
            if (item.SellPrice > 0)
                lines.Add(LocalizationManager.Format("inv.sell_price", item.SellPrice));

            // Ensure crisp dark legibility on warm cream background (never white-on-cream!)
            Color titleColor = MenuThemeFactory.InkDark;
            if (item.equipment != null)
            {
                Color r = item.equipment.rarity;
                float lum = 0.299f * r.r + 0.587f * r.g + 0.114f * r.b;
                titleColor = lum > 0.62f ? MenuThemeFactory.InkDark : Color.Lerp(r, MenuThemeFactory.InkDark, 0.28f);
            }
            tooltipTitle.color = titleColor;
            ShowTextTooltip(item.itemName, string.Join("\n", lines));
        }

        private void ShowTextTooltip(string title, string body)
        {
            if (tooltipRoot == null || string.IsNullOrEmpty(title)) { HideTooltip(); return; }
            bool hasBody = !string.IsNullOrEmpty(body);
            if (!hasBody) tooltipTitle.color = MenuThemeFactory.InkDark;

            tooltipTitle.text = title;
            tooltipTitle.textWrappingMode = hasBody ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            if (tooltipSeparator != null) tooltipSeparator.SetActive(hasBody);
            tooltipBody.gameObject.SetActive(hasBody);
            tooltipBody.text = body ?? "";

            if (tooltipFitter != null)
            {
                tooltipFitter.horizontalFit = hasBody
                    ? ContentSizeFitter.FitMode.Unconstrained
                    : ContentSizeFitter.FitMode.PreferredSize;
            }
            if (hasBody)
                tooltipRoot.sizeDelta = new Vector2(400f, tooltipRoot.sizeDelta.y);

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
            if (tooltipRoot == null || Mouse.current == null || menuCanvas == null) return;
            var canvasRt = (RectTransform)menuCanvas.transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, Mouse.current.position.ReadValue(), null, out var pt))
                return;

            var rect = canvasRt.rect;
            float w = tooltipRoot.rect.width;
            float h = tooltipRoot.rect.height;
            float x = pt.x + rect.width * 0.5f + 22f;
            float y = pt.y - rect.height * 0.5f - 18f;

            x = Mathf.Clamp(x, 12f, Mathf.Max(12f, rect.width - w - 12f));
            y = Mathf.Clamp(y, -rect.height + h + 12f, -12f);
            tooltipRoot.anchoredPosition = new Vector2(x, y);
        }

        // =========================================================================
        // ACTIONS (TRASH, SAVE, LOAD, MAIN MENU, QUIT)
        // =========================================================================

        private void HandleTrashDrop(int slotIndex, ItemStack stack, Inventory owner)
        {
            if (stack == null || stack.item == null || owner == null) return;

            if (stack.item.IsProtectedFromSale)
            {
                UIAudioController.PlayError();
                DungeonPlayer.Instance?.HUD?.Toast(LocalizationManager.Get("inv.cannot_discard_tool"));
                return;
            }

            var upgradeMgr = FarmGame.NPCShop.ToolUpgradeManager.Instance;
            float refundFraction = upgradeMgr != null ? upgradeMgr.TrashCanRefundFraction : 0f;
            int refundGold = refundFraction > 0f && stack.item.SellPrice > 0
                ? Mathf.FloorToInt(stack.item.SellPrice * stack.quantity * refundFraction)
                : 0;

            void ApplyDiscard()
            {
                if (owner.DiscardSlot(slotIndex))
                {
                    if (refundGold > 0 && DungeonPlayer.Instance != null && DungeonPlayer.Instance.Currency != null)
                    {
                        DungeonPlayer.Instance.Currency.AddMoney(refundGold);
                        DungeonPlayer.Instance.HUD?.Toast($"Hoàn lại +{refundGold:N0}G từ Thùng rác!");
                    }
                    UIAudioController.PlayClick();
                    inventoryTab?.RefreshAll();
                }
            }

            if (dialog != null)
            {
                string body = LocalizationManager.Format("inv.discard_confirm", stack.item.itemName, stack.quantity);
                if (refundGold > 0)
                    body += $"\n\nHoàn lại: +{refundGold:N0}G ({Mathf.RoundToInt(refundFraction * 100f)}%)";

                dialog.Show(
                    LocalizationManager.Get("inv.discard_title"),
                    body,
                    LocalizationManager.Get("common.confirm"),
                    LocalizationManager.Get("common.cancel"),
                    confirmCallback: ApplyDiscard,
                    dangerConfirm: true);
            }
            else
            {
                ApplyDiscard();
            }
        }

        private void HandleSaveGame()
        {
            SaveGameManager.EnsureInstance().SaveActiveGameManual();
            secondaryTabs?.RefreshExit();
        }

        private void HandleOpenLoadGame()
        {
            windowRoot.gameObject.SetActive(false);
            loadGamePanel.Open(
                closeCallback: () =>
                {
                    if (IsOpen && windowRoot != null) windowRoot.gameObject.SetActive(true);
                },
                askIfUnsaved: true);
        }

        private void HandleReturnToMenu(bool saveFirst)
        {
            if (saveFirst && !SaveGameManager.EnsureInstance().SaveActiveGameManual())
                return;
            Close(quiet: true);
            SaveGameManager.EnsureInstance().ReturnToMainMenu(saveFirst: false);
        }

        private void HandleQuitGame(bool saveFirst)
        {
            if (saveFirst && !SaveGameManager.EnsureInstance().SaveActiveGameManual())
                return;
            Time.timeScale = 1f;
            IsOpen = false;
            PauseMenuController.SyncPausedState(false);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
