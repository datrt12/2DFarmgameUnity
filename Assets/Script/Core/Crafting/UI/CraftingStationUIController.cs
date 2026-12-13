// ============================================================================
// [CHỨC NĂNG]: Giao diện Trạm Chế tạo (Lò / Bếp)
// [MODULE]:    Assets/Script/Core/Crafting/
// [MÔ TẢ]:     Hiển thị danh sách công thức, bộ lọc món, kiểm tra nguyên liệu và nút chế tạo.
// ============================================================================
using System;
using System.Collections.Generic;
using FarmDungeon;
using FarmGame.MenuSystem;
using FarmGame.NPCShop;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FarmGame.Crafting
{
    /// <summary>
    /// Cozy Pixel Art – Rustic Farm UI for both the Smelting Furnace (Craftables._9)
    /// and the Cooking Oven (Craftables._17).
    /// Matches NPCShopUIController styling 1:1 with recipe list, category filters,
    /// live owned/required ingredient badges, batch quantity controls, and live smelting progress bar.
    /// </summary>
    [DefaultExecutionOrder(465)]
    public sealed class CraftingStationUIController : MonoBehaviour
    {
        public static CraftingStationUIController Instance { get; private set; }
        public bool IsOpen { get; private set; }
        public CraftingStationKind ActiveKind { get; private set; }
        public string ActiveStationId { get; private set; }

        private StardewShopSprites shopSprites;
        private StardewMenuSprites menuSprites;
        private CraftingStationDatabase database;

        private Canvas uiCanvas;
        private GameObject backdropRoot;
        private RectTransform windowRoot;

        // Header
        private Image headerIcon;
        private TextMeshProUGUI headerTitle;
        private TextMeshProUGUI headerSubtitle;
        private ShopButtonWidget closeBtn;

        // Smelting Active Job Banner (visible only in SmeltingFurnace mode)
        private GameObject jobBannerRoot;
        private Image jobOutputIcon;
        private TextMeshProUGUI jobTitleText;
        private TextMeshProUGUI jobProgressText;
        private Image jobProgressFill;
        private Sprite whiteFillSprite;
        private ShopButtonWidget jobCollectBtn;
        private ShopButtonWidget jobCancelBtn;

        // Cooking Category Filter Bar (visible only in CookingOven mode)
        private GameObject filterBarRoot;
        private readonly List<(CookingRecipeCategory cat, ShopButtonWidget btn)> filterButtons = new();
        private CookingRecipeCategory activeCookingFilter = CookingRecipeCategory.All;

        // Recipe List
        private ScrollRect listScrollRect;
        private RectTransform listContentRt;
        private TextMeshProUGUI emptyLabel;
        private readonly List<GameObject> spawnedRows = new();

        // Right Detail + Footer Action Panel
        private Image detailIcon;
        private TextMeshProUGUI detailNameText;
        private TextMeshProUGUI detailStatsText;
        private TextMeshProUGUI detailDescText;
        private TextMeshProUGUI detailIngredientsText;
        private TextMeshProUGUI detailStatusText;

        private TextMeshProUGUI qtyValueText;
        private ShopButtonWidget qtyMinusBtn, qtyPlusBtn, qtyPlus5Btn, qtyMaxBtn;
        private ShopButtonWidget primaryActionBtn;

        private Inventory playerInventory;
        private MonoBehaviour stationOwner;
        private Action onClosedCallback;
        private CraftingRecipeEntry selectedRecipe;
        private int selectedQuantity = 1;
        private float nextLiveRefresh;

        // Cozy Rustic Farm Palette (matches NPCShopUIController)
        private static readonly Color BgCream = new(0.957f, 0.890f, 0.757f, 1f);
        private static readonly Color PanelCream = new(0.980f, 0.941f, 0.847f, 1f);
        private static readonly Color RowEvenBg = new(0.984f, 0.949f, 0.863f, 1f);
        private static readonly Color RowOddBg = new(0.961f, 0.914f, 0.808f, 1f);
        private static readonly Color RowSelectedBg = new(0.973f, 0.855f, 0.565f, 1f);
        private static readonly Color RowDisabledBg = new(0.910f, 0.867f, 0.776f, 1f);
        private static readonly Color InkDark = new(0.239f, 0.129f, 0.059f, 1f);
        private static readonly Color InkMuted = new(0.435f, 0.318f, 0.231f, 1f);
        private static readonly Color CurrencyGold = new(0.675f, 0.427f, 0.067f, 1f);
        private static readonly Color SoftGreen = new(0.235f, 0.482f, 0.180f, 1f);
        private static readonly Color SoftRed = new(0.714f, 0.227f, 0.169f, 1f);
        private static readonly Color FlameOrange = new(0.86f, 0.43f, 0.10f, 1f);
        private static readonly Color BarBg = new(0.28f, 0.18f, 0.11f, 1f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            CraftingStationState.AnyOpen = false;
        }

        public static CraftingStationUIController EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("CraftingStationUIController");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<CraftingStationUIController>();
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
            database = CraftingStationDatabase.LoadDefault();
            BuildUI();
            ForceCloseQuiet();
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            SceneManager.activeSceneChanged += OnSceneChanged;
            CraftingStationManager.OnJobsChanged += OnJobsChanged;
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= OnSceneChanged;
            CraftingStationManager.OnJobsChanged -= OnJobsChanged;
            if (IsOpen) Close(quiet: true);
        }

        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        private void OnDestroy()
        {
            if (whiteFillSprite != null)
            {
                if (Application.isPlaying) Destroy(whiteFillSprite);
                else DestroyImmediate(whiteFillSprite);
                whiteFillSprite = null;
            }
            if (Instance == this)
            {
                CraftingStationState.AnyOpen = false;
                Instance = null;
            }
        }

        private void OnSceneChanged(Scene prev, Scene next)
        {
            if (IsOpen) Close(quiet: true);
        }

        private void OnJobsChanged()
        {
            if (IsOpen) RefreshAll();
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (!IsOpen) return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Close(quiet: false);
                UIStateManager.ConsumeEscapeThisFrame();
                return;
            }

            // Close automatically if player somehow moved far away
            if (stationOwner != null && DungeonPlayer.Instance != null)
            {
                float d = Vector2.Distance(DungeonPlayer.Instance.transform.position, stationOwner.transform.position);
                if (d > 4.2f)
                {
                    Close(quiet: true);
                    return;
                }
            }

            if (ActiveKind == CraftingStationKind.SmeltingFurnace && Time.unscaledTime >= nextLiveRefresh)
            {
                nextLiveRefresh = Time.unscaledTime + 0.25f;
                RefreshActiveJobBanner();
            }
        }

        // =====================================================================
        // PUBLIC OPEN / CLOSE API
        // =====================================================================

        public bool Open(string stationId, CraftingStationKind kind, MonoBehaviour owner = null, Action onClosed = null)
        {
            var dp = DungeonPlayer.Instance;
            if (dp == null || dp.Inventory == null) return false;
            if (database == null) database = CraftingStationDatabase.LoadDefault();
            if (database == null)
            {
                Debug.LogError("[CraftingStationUIController] CraftingStationDatabase missing in Resources!");
                return false;
            }

            if (IsOpen) Close(quiet: true);

            ActiveStationId = string.IsNullOrWhiteSpace(stationId) ? "default_station" : stationId;
            ActiveKind = kind;
            playerInventory = dp.Inventory;
            stationOwner = owner;
            onClosedCallback = onClosed;
            activeCookingFilter = CookingRecipeCategory.All;
            selectedRecipe = null;
            selectedQuantity = 1;

            playerInventory.OnInventoryChanged -= HandleInventoryChanged;
            playerInventory.OnInventoryChanged += HandleInventoryChanged;

            IsOpen = true;
            CraftingStationState.AnyOpen = true;
            backdropRoot.SetActive(true);
            backdropRoot.transform.SetAsLastSibling();

            var recipes = database.GetRecipes(kind);
            if (recipes != null && recipes.Count > 0)
                selectedRecipe = recipes[0];

            ConfigureModeChrome();
            RefreshAll();
            UIAudioController.PlayOpen();
            return true;
        }

        public void Close(bool quiet = false)
        {
            if (!IsOpen) return;
            IsOpen = false;
            CraftingStationState.AnyOpen = false;
            if (playerInventory != null)
                playerInventory.OnInventoryChanged -= HandleInventoryChanged;

            if (backdropRoot != null) backdropRoot.SetActive(false);
            if (!quiet) UIAudioController.PlayCancel();

            var cb = onClosedCallback;
            onClosedCallback = null;
            stationOwner = null;
            cb?.Invoke();
        }

        private void ForceCloseQuiet()
        {
            IsOpen = false;
            CraftingStationState.AnyOpen = false;
            if (backdropRoot != null) backdropRoot.SetActive(false);
        }

        private void HandleInventoryChanged()
        {
            if (IsOpen) RefreshAll();
        }

        // =====================================================================
        // UI CONSTRUCTION
        // =====================================================================

        private void BuildUI()
        {
            uiCanvas = MenuThemeFactory.CreateOverlayCanvas("CraftingStationCanvas", 26450, transform);

            var bdRt = MenuThemeFactory.CreateUIObject("Backdrop", uiCanvas.transform);
            MenuThemeFactory.StretchFull(bdRt);
            var bdImg = bdRt.gameObject.AddComponent<Image>();
            bdImg.color = new Color(0.05f, 0.03f, 0.02f, 0.62f);
            backdropRoot = bdRt.gameObject;

            windowRoot = MenuThemeFactory.CreateUIObject("CraftingWindow", bdRt);
            windowRoot.anchorMin = windowRoot.anchorMax = new Vector2(0.5f, 0.5f);
            windowRoot.pivot = new Vector2(0.5f, 0.5f);
            windowRoot.sizeDelta = new Vector2(1180f, 760f);

            var winBg = windowRoot.gameObject.AddComponent<Image>();
            ApplyFrame(winBg, shopSprites?.cozyWindowFrame9Slice ?? menuSprites?.woodFrame9Slice, BgCream);
            var winShadow = windowRoot.gameObject.AddComponent<Shadow>();
            winShadow.effectColor = new Color(0.04f, 0.02f, 0.01f, 0.7f);
            winShadow.effectDistance = new Vector2(6f, -6f);

            var rootVlg = windowRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            rootVlg.padding = new RectOffset(28, 28, 22, 22);
            rootVlg.spacing = 12f;
            rootVlg.childControlWidth = true;
            rootVlg.childControlHeight = true;
            rootVlg.childForceExpandWidth = true;
            rootVlg.childForceExpandHeight = false;

            BuildHeader(windowRoot);
            BuildActiveJobBanner(windowRoot);
            BuildCookingFilterBar(windowRoot);
            BuildBodySplit(windowRoot);
        }

        private void BuildHeader(Transform parent)
        {
            var row = MenuThemeFactory.CreateUIObject("HeaderRow", parent);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 68f;
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 14f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;

            var iconFrame = MenuThemeFactory.CreateUIObject("HeaderIconFrame", row);
            var iconLe = iconFrame.gameObject.AddComponent<LayoutElement>();
            iconLe.preferredWidth = 60f;
            iconLe.preferredHeight = 60f;
            var iconFrameImg = iconFrame.gameObject.AddComponent<Image>();
            ApplyFrame(iconFrameImg, shopSprites?.cozySubPanel9Slice, PanelCream);

            var iconRt = MenuThemeFactory.CreateUIObject("Icon", iconFrame);
            MenuThemeFactory.StretchFull(iconRt, 6f, 6f);
            headerIcon = iconRt.gameObject.AddComponent<Image>();
            headerIcon.preserveAspect = true;
            headerIcon.raycastTarget = false;

            var titleCol = MenuThemeFactory.CreateUIObject("TitleCol", row);
            var tcLe = titleCol.gameObject.AddComponent<LayoutElement>();
            tcLe.flexibleWidth = 1f;
            tcLe.preferredHeight = 60f;
            var tv = titleCol.gameObject.AddComponent<VerticalLayoutGroup>();
            tv.spacing = 2f;
            tv.childAlignment = TextAnchor.MiddleLeft;
            tv.childControlWidth = true;
            tv.childControlHeight = true;

            headerTitle = MenuThemeFactory.CreateText("Title", titleCol, "LÒ NUNG QUẶNG", 28f, TextAlignmentOptions.MidlineLeft, InkDark);
            headerTitle.fontStyle = FontStyles.Bold;
            headerTitle.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;

            headerSubtitle = MenuThemeFactory.CreateText("Subtitle", titleCol, "", 16.5f, TextAlignmentOptions.MidlineLeft, InkMuted);
            headerSubtitle.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            closeBtn = ShopButtonWidget.Create(row, "CloseBtn", "×", ShopButtonKind.Close, new Vector2(46f, 46f), shopSprites, () => Close(false), 24f);
            var clLe = closeBtn.gameObject.AddComponent<LayoutElement>();
            clLe.preferredWidth = 46f;
            clLe.preferredHeight = 46f;
        }

        private void BuildActiveJobBanner(Transform parent)
        {
            var rt = MenuThemeFactory.CreateUIObject("ActiveJobBanner", parent);
            rt.gameObject.AddComponent<LayoutElement>().preferredHeight = 76f;
            var bg = rt.gameObject.AddComponent<Image>();
            ApplyFrame(bg, shopSprites?.cozySubPanel9Slice, PanelCream);

            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(14, 14, 10, 10);
            h.spacing = 12f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;

            var iconRt = MenuThemeFactory.CreateUIObject("JobIcon", rt);
            var ile = iconRt.gameObject.AddComponent<LayoutElement>();
            ile.preferredWidth = 46f;
            ile.preferredHeight = 46f;
            jobOutputIcon = iconRt.gameObject.AddComponent<Image>();
            jobOutputIcon.preserveAspect = true;
            jobOutputIcon.raycastTarget = false;

            var mid = MenuThemeFactory.CreateUIObject("JobMid", rt);
            var mle = mid.gameObject.AddComponent<LayoutElement>();
            mle.flexibleWidth = 1f;
            mle.preferredHeight = 56f;
            var mv = mid.gameObject.AddComponent<VerticalLayoutGroup>();
            mv.spacing = 4f;
            mv.childControlWidth = true;
            mv.childControlHeight = true;

            var topRow = MenuThemeFactory.CreateUIObject("TopRow", mid);
            topRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;
            var th = topRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            th.childControlWidth = true;
            th.childControlHeight = true;
            th.childForceExpandWidth = true;

            jobTitleText = MenuThemeFactory.CreateText("JobTitle", topRow, "Lò nung đang sẵn sàng", 18f, TextAlignmentOptions.MidlineLeft, InkDark);
            jobTitleText.fontStyle = FontStyles.Bold;

            jobProgressText = MenuThemeFactory.CreateText("JobPct", topRow, "", 16f, TextAlignmentOptions.MidlineRight, FlameOrange);
            jobProgressText.fontStyle = FontStyles.Bold;

            var barFrame = MenuThemeFactory.CreateUIObject("ProgressBar", mid);
            barFrame.gameObject.AddComponent<LayoutElement>().preferredHeight = 16f;
            var bfImg = barFrame.gameObject.AddComponent<Image>();
            bfImg.color = BarBg;

            var fillRt = MenuThemeFactory.CreateUIObject("Fill", barFrame);
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = new Vector2(2f, 2f);
            fillRt.offsetMax = new Vector2(-2f, -2f);
            jobProgressFill = fillRt.gameObject.AddComponent<Image>();
            jobProgressFill.color = FlameOrange;
            jobProgressFill.type = Image.Type.Filled;
            jobProgressFill.fillMethod = Image.FillMethod.Horizontal;
            jobProgressFill.fillOrigin = 0;
            whiteFillSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), Vector2.one * 0.5f);
            jobProgressFill.sprite = whiteFillSprite;

            jobCollectBtn = ShopButtonWidget.Create(rt, "CollectBtn", "Thu hoạch", ShopButtonKind.Primary, new Vector2(146f, 44f), shopSprites, HandleCollectJob, 18f);
            var cbLe = jobCollectBtn.gameObject.AddComponent<LayoutElement>();
            cbLe.preferredWidth = 146f;
            cbLe.preferredHeight = 44f;

            jobCancelBtn = ShopButtonWidget.Create(rt, "CancelJobBtn", "Hủy & Hoàn", ShopButtonKind.Secondary, new Vector2(138f, 44f), shopSprites, HandleCancelJob, 16.5f);
            var xLe = jobCancelBtn.gameObject.AddComponent<LayoutElement>();
            xLe.preferredWidth = 138f;
            xLe.preferredHeight = 44f;

            jobBannerRoot = rt.gameObject;
        }

        private void BuildCookingFilterBar(Transform parent)
        {
            var rt = MenuThemeFactory.CreateUIObject("FilterBar", parent);
            rt.gameObject.AddComponent<LayoutElement>().preferredHeight = 42f;
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 8f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;

            var defs = new (CookingRecipeCategory cat, string label, float w)[]
            {
                (CookingRecipeCategory.All, "Tất cả (16)", 128f),
                (CookingRecipeCategory.Crops, "Nông sản", 122f),
                (CookingRecipeCategory.Ranching, "Trứng & Sữa", 136f),
                (CookingRecipeCategory.Seafood, "Hải sản", 116f),
                (CookingRecipeCategory.DungeonFeast, "Tiệc Hầm Ngục", 162f)
            };

            filterButtons.Clear();
            foreach (var d in defs)
            {
                var catCopy = d.cat;
                var btn = ShopButtonWidget.Create(rt, $"Filter_{d.cat}", d.label, ShopButtonKind.CategoryTab, new Vector2(d.w, 38f), shopSprites, () =>
                {
                    activeCookingFilter = catCopy;
                    UIAudioController.PlayClick();
                    RefreshRecipeList();
                    RefreshDetailPanel();
                }, 16f);
                var le = btn.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = d.w;
                le.preferredHeight = 38f;
                filterButtons.Add((catCopy, btn));
            }

            filterBarRoot = rt.gameObject;
        }

        private void BuildBodySplit(Transform parent)
        {
            var body = MenuThemeFactory.CreateUIObject("BodySplit", parent);
            var ble = body.gameObject.AddComponent<LayoutElement>();
            ble.flexibleHeight = 1f;
            ble.preferredHeight = 520f;

            var h = body.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 16f;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;

            // Left: Recipe List Scroll View
            var listPanel = MenuThemeFactory.CreateUIObject("RecipeListPanel", body);
            var lple = listPanel.gameObject.AddComponent<LayoutElement>();
            lple.preferredWidth = 650f;
            lple.flexibleHeight = 1f;
            var lpBg = listPanel.gameObject.AddComponent<Image>();
            ApplyFrame(lpBg, shopSprites?.cozySubPanel9Slice, PanelCream);

            var scrollRt = MenuThemeFactory.CreateUIObject("ScrollView", listPanel);
            MenuThemeFactory.StretchFull(scrollRt, 10f, 10f);
            listScrollRect = scrollRt.gameObject.AddComponent<ScrollRect>();
            listScrollRect.horizontal = false;
            listScrollRect.vertical = true;
            listScrollRect.scrollSensitivity = 32f;
            listScrollRect.movementType = ScrollRect.MovementType.Clamped;

            var viewport = MenuThemeFactory.CreateUIObject("Viewport", scrollRt);
            MenuThemeFactory.StretchFull(viewport);
            var vpImg = viewport.gameObject.AddComponent<Image>();
            vpImg.color = Color.white;
            var mask = viewport.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            listContentRt = MenuThemeFactory.CreateUIObject("Content", viewport);
            listContentRt.anchorMin = new Vector2(0f, 1f);
            listContentRt.anchorMax = new Vector2(1f, 1f);
            listContentRt.pivot = new Vector2(0.5f, 1f);
            listContentRt.anchoredPosition = Vector2.zero;
            listContentRt.sizeDelta = new Vector2(0f, 0f);

            var cv = listContentRt.gameObject.AddComponent<VerticalLayoutGroup>();
            cv.spacing = 6f;
            cv.padding = new RectOffset(4, 4, 4, 4);
            cv.childControlWidth = true;
            cv.childControlHeight = true;
            cv.childForceExpandWidth = true;
            cv.childForceExpandHeight = false;

            var csf = listContentRt.gameObject.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            listScrollRect.viewport = viewport;
            listScrollRect.content = listContentRt;

            emptyLabel = MenuThemeFactory.CreateText("EmptyLabel", listPanel, "Không có công thức phù hợp.", 20f, TextAlignmentOptions.Center, InkMuted);
            MenuThemeFactory.StretchFull(emptyLabel.rectTransform, 20f, 20f);
            emptyLabel.gameObject.SetActive(false);

            // Right: Selected Recipe Detail & Action Panel
            var detailPanel = MenuThemeFactory.CreateUIObject("DetailPanel", body);
            var dple = detailPanel.gameObject.AddComponent<LayoutElement>();
            dple.flexibleWidth = 1f;
            dple.flexibleHeight = 1f;
            var dpBg = detailPanel.gameObject.AddComponent<Image>();
            ApplyFrame(dpBg, shopSprites?.cozySubPanel9Slice, PanelCream);

            var dv = detailPanel.gameObject.AddComponent<VerticalLayoutGroup>();
            dv.padding = new RectOffset(18, 18, 16, 16);
            dv.spacing = 10f;
            dv.childControlWidth = true;
            dv.childControlHeight = true;
            dv.childForceExpandWidth = true;
            dv.childForceExpandHeight = false;

            // Top item preview
            var topPreview = MenuThemeFactory.CreateUIObject("TopPreview", detailPanel);
            topPreview.gameObject.AddComponent<LayoutElement>().preferredHeight = 76f;
            var tph = topPreview.gameObject.AddComponent<HorizontalLayoutGroup>();
            tph.spacing = 12f;
            tph.childAlignment = TextAnchor.MiddleLeft;
            tph.childControlWidth = true;
            tph.childControlHeight = true;
            tph.childForceExpandWidth = false;

            var dIconBox = MenuThemeFactory.CreateUIObject("DetailIconBox", topPreview);
            var dible = dIconBox.gameObject.AddComponent<LayoutElement>();
            dible.preferredWidth = 68f;
            dible.preferredHeight = 68f;
            var dibImg = dIconBox.gameObject.AddComponent<Image>();
            ApplyFrame(dibImg, shopSprites?.cozySlotNormal ?? menuSprites?.itemSlotNormal, BgCream);

            var dIconRt = MenuThemeFactory.CreateUIObject("Icon", dIconBox);
            MenuThemeFactory.StretchFull(dIconRt, 8f, 8f);
            detailIcon = dIconRt.gameObject.AddComponent<Image>();
            detailIcon.preserveAspect = true;
            detailIcon.raycastTarget = false;

            var nameCol = MenuThemeFactory.CreateUIObject("NameCol", topPreview);
            var ncle = nameCol.gameObject.AddComponent<LayoutElement>();
            ncle.flexibleWidth = 1f;
            ncle.preferredHeight = 68f;
            var ncv = nameCol.gameObject.AddComponent<VerticalLayoutGroup>();
            ncv.spacing = 4f;
            ncv.childAlignment = TextAnchor.MiddleLeft;
            ncv.childControlWidth = true;
            ncv.childControlHeight = true;

            detailNameText = MenuThemeFactory.CreateText("DetailName", nameCol, "", 22f, TextAlignmentOptions.MidlineLeft, InkDark);
            detailNameText.fontStyle = FontStyles.Bold;
            detailNameText.enableAutoSizing = true;
            detailNameText.fontSizeMin = 16f;
            detailNameText.fontSizeMax = 22f;
            detailNameText.gameObject.AddComponent<LayoutElement>().preferredHeight = 30f;

            detailStatsText = MenuThemeFactory.CreateText("DetailStats", nameCol, "", 16.5f, TextAlignmentOptions.MidlineLeft, SoftGreen);
            detailStatsText.fontStyle = FontStyles.Bold;
            detailStatsText.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;

            detailDescText = MenuThemeFactory.CreateText("DetailDesc", detailPanel, "", 16f, TextAlignmentOptions.TopLeft, InkMuted);
            detailDescText.gameObject.AddComponent<LayoutElement>().preferredHeight = 52f;

            var ingHeader = MenuThemeFactory.CreateText("IngHeader", detailPanel, "NGUYÊN LIỆU YÊU CẦU", 16f, TextAlignmentOptions.MidlineLeft, InkDark);
            ingHeader.fontStyle = FontStyles.Bold;
            ingHeader.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            var ingBox = MenuThemeFactory.CreateUIObject("IngBox", detailPanel);
            var ingBoxLe = ingBox.gameObject.AddComponent<LayoutElement>();
            ingBoxLe.flexibleHeight = 1f;
            ingBoxLe.minHeight = 135f;
            var ingBoxImg = ingBox.gameObject.AddComponent<Image>();
            ingBoxImg.color = new Color(0.945f, 0.885f, 0.765f, 1f);

            detailIngredientsText = MenuThemeFactory.CreateText("DetailIngredients", ingBox, "", 17f, TextAlignmentOptions.TopLeft, InkDark);
            MenuThemeFactory.StretchFull(detailIngredientsText.rectTransform, 12f, 10f);

            detailStatusText = MenuThemeFactory.CreateText("DetailStatus", detailPanel, "", 16f, TextAlignmentOptions.Center, InkMuted);
            detailStatusText.fontStyle = FontStyles.Bold;
            detailStatusText.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;

            // Quantity Bar
            var qtyRow = MenuThemeFactory.CreateUIObject("QtyRow", detailPanel);
            qtyRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 42f;
            var qh = qtyRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            qh.spacing = 6f;
            qh.childAlignment = TextAnchor.MiddleCenter;
            qh.childControlWidth = true;
            qh.childControlHeight = true;
            qh.childForceExpandWidth = false;

            qtyMinusBtn = CreateQtyBtn(qtyRow, "QtyMinus", "-", 44f, () => SetQuantity(selectedQuantity - 1));
            var qtyBox = MenuThemeFactory.CreateUIObject("QtyValue", qtyRow);
            var qble = qtyBox.gameObject.AddComponent<LayoutElement>();
            qble.preferredWidth = 74f;
            qble.preferredHeight = 40f;
            var qbImg = qtyBox.gameObject.AddComponent<Image>();
            qbImg.color = new Color(0.996f, 0.973f, 0.910f, 1f);
            qtyValueText = MenuThemeFactory.CreateText("Val", qtyBox, "×1", 19f, TextAlignmentOptions.Center, InkDark);
            qtyValueText.fontStyle = FontStyles.Bold;
            MenuThemeFactory.StretchFull(qtyValueText.rectTransform);

            qtyPlusBtn = CreateQtyBtn(qtyRow, "QtyPlus", "+", 44f, () => SetQuantity(selectedQuantity + 1));
            qtyPlus5Btn = CreateQtyBtn(qtyRow, "QtyPlus5", "+5", 58f, () => SetQuantity(selectedQuantity + 5));
            qtyMaxBtn = CreateQtyBtn(qtyRow, "QtyMax", "Tối đa", 88f, SetMaxQuantity);

            // Primary Craft/Smelt Button
            primaryActionBtn = ShopButtonWidget.Create(detailPanel, "PrimaryActionBtn", "BẮT ĐẦU NUNG", ShopButtonKind.Primary, new Vector2(360f, 52f), shopSprites, HandlePrimaryAction, 21f);
            primaryActionBtn.gameObject.AddComponent<LayoutElement>().preferredHeight = 52f;
        }

        private ShopButtonWidget CreateQtyBtn(Transform parent, string name, string label, float width, Action onClick)
        {
            var btn = ShopButtonWidget.Create(parent, name, label, ShopButtonKind.Quantity, new Vector2(width, 40f), shopSprites, () =>
            {
                UIAudioController.PlayClick();
                onClick?.Invoke();
            }, 17f);
            var le = btn.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = 40f;
            return btn;
        }

        // =====================================================================
        // REFRESH LOGIC
        // =====================================================================

        private void ConfigureModeChrome()
        {
            bool isSmelt = ActiveKind == CraftingStationKind.SmeltingFurnace;
            if (headerIcon != null && database != null)
                headerIcon.sprite = isSmelt ? database.furnaceIdleSprite : database.cookingOvenSprite;

            headerTitle.text = isSmelt ? "LÒ NUNG QUẶNG" : "LÒ NẤU ĂN";
            headerSubtitle.text = isSmelt
                ? "Nung nóng quặng khoáng sản cùng Than đá thành phôi thỏi dùng để rèn và nâng cấp công cụ."
                : "Chế biến nông sản, trứng sữa và hải sản thành món ăn hồi Máu/Thể lực trong Hầm Ngục [R] hoặc bán cho NPC Sigma.";

            if (jobBannerRoot != null) jobBannerRoot.SetActive(isSmelt);
            if (filterBarRoot != null) filterBarRoot.SetActive(!isSmelt);
        }

        private void RefreshAll()
        {
            RefreshActiveJobBanner();
            RefreshRecipeList();
            RefreshDetailPanel();
        }

        private void RefreshActiveJobBanner()
        {
            if (ActiveKind != CraftingStationKind.SmeltingFurnace || jobBannerRoot == null) return;
            var mgr = CraftingStationManager.EnsureInstance();
            var job = mgr.GetJob(ActiveStationId);

            if (job == null)
            {
                jobOutputIcon.sprite = database?.furnaceIdleSprite;
                jobTitleText.text = "Lò nung đang trống — Chọn công thức bên dưới để nung phôi";
                jobProgressText.text = "Sẵn sàng";
                jobProgressText.color = SoftGreen;
                jobProgressFill.fillAmount = 0f;
                jobCollectBtn.gameObject.SetActive(false);
                jobCancelBtn.gameObject.SetActive(false);
                return;
            }

            var outItem = mgr.ResolveItem(job.outputItemId);
            string outName = outItem != null ? outItem.itemName : job.outputItemId;
            float progress = job.GetProgress(mgr.CurrentGameMinute);
            bool done = job.IsCompleted(mgr.CurrentGameMinute);

            jobOutputIcon.sprite = outItem != null ? outItem.icon : database?.furnaceLitSprite;
            jobProgressFill.fillAmount = progress;
            jobProgressFill.color = done ? SoftGreen : FlameOrange;

            if (done)
            {
                jobTitleText.text = $"★ Đã nung xong: {outName} ×{job.outputAmount}!";
                jobProgressText.text = "100% · Sẵn sàng nhận";
                jobProgressText.color = SoftGreen;
                jobCollectBtn.gameObject.SetActive(true);
                jobCollectBtn.SetInteractable(true);
                jobCancelBtn.gameObject.SetActive(false);
            }
            else
            {
                int rem = Mathf.Max(1, Mathf.CeilToInt((float)job.GetRemainingMinutes(mgr.CurrentGameMinute)));
                jobTitleText.text = $"Đang nung: {outName} ×{job.outputAmount}";
                jobProgressText.text = $"{Mathf.RoundToInt(progress * 100f)}% (còn {rem} phút)";
                jobProgressText.color = FlameOrange;
                jobCollectBtn.gameObject.SetActive(false);
                jobCancelBtn.gameObject.SetActive(true);
                jobCancelBtn.SetInteractable(true);
            }
        }

        private void RefreshRecipeList()
        {
            for (int i = 0; i < spawnedRows.Count; i++)
                if (spawnedRows[i] != null) Destroy(spawnedRows[i]);
            spawnedRows.Clear();

            foreach (var (cat, btn) in filterButtons)
                btn.SetSelected(cat == activeCookingFilter);

            var all = database != null ? database.GetRecipes(ActiveKind) : null;
            var filtered = new List<CraftingRecipeEntry>();
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    var r = all[i];
                    if (r == null || !r.IsValid) continue;
                    if (ActiveKind == CraftingStationKind.CookingOven &&
                        activeCookingFilter != CookingRecipeCategory.All &&
                        r.cookingCategory != activeCookingFilter)
                        continue;
                    filtered.Add(r);
                }
            }

            if (selectedRecipe == null || !filtered.Contains(selectedRecipe))
            {
                selectedRecipe = filtered.Count > 0 ? filtered[0] : null;
                selectedQuantity = 1;
            }

            emptyLabel.gameObject.SetActive(filtered.Count == 0);

            for (int i = 0; i < filtered.Count; i++)
            {
                var recipe = filtered[i];
                var rowGo = CreateRecipeRow(recipe, i);
                spawnedRows.Add(rowGo);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(listContentRt);
        }

        private GameObject CreateRecipeRow(CraftingRecipeEntry recipe, int index)
        {
            var go = new GameObject($"RecipeRow_{recipe.recipeId}", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(listContentRt, false);
            go.AddComponent<LayoutElement>().preferredHeight = 68f;

            bool isSelected = recipe == selectedRecipe;
            int maxMake = CraftingStationManager.ComputeMaxCraftCount(playerInventory, recipe);
            bool canMake = maxMake > 0;

            var bg = go.GetComponent<Image>();
            bg.color = isSelected
                ? RowSelectedBg
                : canMake
                    ? (index % 2 == 0 ? RowEvenBg : RowOddBg)
                    : RowDisabledBg;

            var btn = go.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                selectedRecipe = recipe;
                selectedQuantity = 1;
                UIAudioController.PlayClick();
                RefreshRecipeList();
                RefreshDetailPanel();
            });

            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(10, 12, 6, 6);
            h.spacing = 10f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;

            var iconRt = MenuThemeFactory.CreateUIObject("Icon", go.transform);
            var ile = iconRt.gameObject.AddComponent<LayoutElement>();
            ile.preferredWidth = 46f;
            ile.preferredHeight = 46f;
            var iconImg = iconRt.gameObject.AddComponent<Image>();
            iconImg.sprite = recipe.outputItem.icon;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            var textCol = MenuThemeFactory.CreateUIObject("TextCol", go.transform);
            var tcle = textCol.gameObject.AddComponent<LayoutElement>();
            tcle.flexibleWidth = 1f;
            tcle.preferredHeight = 56f;
            var tv = textCol.gameObject.AddComponent<VerticalLayoutGroup>();
            tv.spacing = 2f;
            tv.childAlignment = TextAnchor.MiddleLeft;
            tv.childControlWidth = true;
            tv.childControlHeight = true;

            string title = recipe.outputAmount > 1
                ? $"{recipe.displayName} (×{recipe.outputAmount})"
                : recipe.displayName;
            var nameTxt = MenuThemeFactory.CreateText("Name", textCol, title, 18.5f, TextAlignmentOptions.MidlineLeft, canMake ? InkDark : InkMuted);
            nameTxt.fontStyle = FontStyles.Bold;
            nameTxt.textWrappingMode = TextWrappingModes.NoWrap;
            nameTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;

            // Compact inline ingredient summary
            var parts = new List<string>(recipe.ingredients.Count);
            for (int k = 0; k < recipe.ingredients.Count; k++)
            {
                var ing = recipe.ingredients[k];
                if (ing?.item == null) continue;
                int owned = CraftingStationManager.CountOwned(playerInventory, ing.item);
                string col = owned >= ing.amount ? "#3C7B2E" : "#B63A2B";
                parts.Add($"<color={col}>{ing.item.itemName} {owned}/{ing.amount}</color>");
            }
            var subTxt = MenuThemeFactory.CreateText("Sub", textCol, string.Join("  •  ", parts), 14f, TextAlignmentOptions.MidlineLeft, InkMuted);
            subTxt.textWrappingMode = TextWrappingModes.NoWrap;
            subTxt.overflowMode = TextOverflowModes.Ellipsis;
            subTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 22f;

            // Right meta column (Time or HP/EN + Sell Price)
            var rightCol = MenuThemeFactory.CreateUIObject("RightMeta", go.transform);
            var rcle = rightCol.gameObject.AddComponent<LayoutElement>();
            rcle.preferredWidth = 148f;
            rcle.preferredHeight = 54f;
            var rv = rightCol.gameObject.AddComponent<VerticalLayoutGroup>();
            rv.spacing = 2f;
            rv.childAlignment = TextAnchor.MiddleRight;
            rv.childControlWidth = true;
            rv.childControlHeight = true;

            string topMeta = ActiveKind == CraftingStationKind.SmeltingFurnace
                ? $"{recipe.processGameMinutes} phút"
                : $"+{recipe.outputItem.RestoreHealth} HP • +{recipe.outputItem.RestoreEnergy} EN";
            var topMetaTxt = MenuThemeFactory.CreateText("TopMeta", rightCol, topMeta, 14f, TextAlignmentOptions.MidlineRight,
                ActiveKind == CraftingStationKind.SmeltingFurnace ? FlameOrange : SoftGreen);
            topMetaTxt.fontStyle = FontStyles.Bold;
            topMetaTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            string botMeta = recipe.outputItem.SellPrice > 0 ? $"Bán: {recipe.outputItem.SellPrice:N0}G" : "";
            var botMetaTxt = MenuThemeFactory.CreateText("BotMeta", rightCol, botMeta, 14.5f, TextAlignmentOptions.MidlineRight, CurrencyGold);
            botMetaTxt.fontStyle = FontStyles.Bold;
            botMetaTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 22f;

            return go;
        }

        private void RefreshDetailPanel()
        {
            if (selectedRecipe == null || !selectedRecipe.IsValid)
            {
                detailIcon.enabled = false;
                detailNameText.text = "Chưa chọn công thức";
                detailStatsText.text = "";
                detailDescText.text = "";
                detailIngredientsText.text = "";
                detailStatusText.text = "";
                primaryActionBtn.SetInteractable(false);
                return;
            }

            var mgr = CraftingStationManager.EnsureInstance();
            int maxMake = CraftingStationManager.ComputeMaxCraftCount(playerInventory, selectedRecipe);
            selectedQuantity = Mathf.Clamp(selectedQuantity, 1, Mathf.Max(1, maxMake));

            var outItem = selectedRecipe.outputItem;
            detailIcon.sprite = outItem.icon;
            detailIcon.enabled = outItem.icon != null;
            int totalOut = selectedRecipe.outputAmount * selectedQuantity;
            detailNameText.text = totalOut > 1 ? $"{selectedRecipe.displayName} (×{totalOut})" : selectedRecipe.displayName;

            if (ActiveKind == CraftingStationKind.SmeltingFurnace)
            {
                int dur = CraftingStationManager.ComputeBatchDurationMinutes(selectedRecipe, selectedQuantity);
                detailStatsText.text = $"Thời gian nung: {dur} phút  •  Giá bán: {outItem.SellPrice:N0}G/cái";
                detailStatsText.color = FlameOrange;
            }
            else
            {
                detailStatsText.text = $"+{outItem.RestoreHealth} Máu • +{outItem.RestoreEnergy} Thể lực • Bán Sigma: {outItem.SellPrice:N0}G";
                detailStatsText.color = SoftGreen;
            }

            detailDescText.text = string.IsNullOrWhiteSpace(selectedRecipe.description) ? outItem.description : selectedRecipe.description;

            var ingLines = new List<string>();
            for (int i = 0; i < selectedRecipe.ingredients.Count; i++)
            {
                var ing = selectedRecipe.ingredients[i];
                if (ing?.item == null) continue;
                int need = ing.amount * selectedQuantity;
                int owned = CraftingStationManager.CountOwned(playerInventory, ing.item);
                string hex = owned >= need ? "#3C7B2E" : "#B63A2B";
                string check = owned >= need ? "✓" : "✗";
                ingLines.Add($"<color={hex}>{check}  {ing.item.itemName}:  <b>{owned} / {need}</b></color>");
            }
            detailIngredientsText.text = string.Join("\n", ingLines);

            qtyValueText.text = $"×{selectedQuantity}";
            qtyMinusBtn.SetInteractable(selectedQuantity > 1);
            qtyPlusBtn.SetInteractable(selectedQuantity < maxMake);
            qtyPlus5Btn.SetInteractable(maxMake > 1 && selectedQuantity < maxMake);
            qtyMaxBtn.SetInteractable(maxMake > 1 && selectedQuantity < maxMake);

            bool canExec;
            string reason;
            if (ActiveKind == CraftingStationKind.SmeltingFurnace)
            {
                canExec = mgr.CanStartSmelting(ActiveStationId, playerInventory, selectedRecipe, selectedQuantity, out reason);
                primaryActionBtn.SetLabel($"BẮT ĐẦU NUNG (×{totalOut})");
            }
            else
            {
                canExec = mgr.CanCook(playerInventory, selectedRecipe, selectedQuantity, out reason);
                primaryActionBtn.SetLabel($"NẤU NGAY (×{totalOut})");
            }

            primaryActionBtn.SetInteractable(canExec);
            if (canExec)
            {
                detailStatusText.text = ActiveKind == CraftingStationKind.SmeltingFurnace
                    ? "Đủ nguyên liệu — Sẵn sàng nung!"
                    : "Đủ nguyên liệu — Có thể nấu ngay!";
                detailStatusText.color = SoftGreen;
            }
            else
            {
                detailStatusText.text = reason;
                detailStatusText.color = SoftRed;
            }
        }

        // =====================================================================
        // BUTTON ACTIONS
        // =====================================================================

        private void SetQuantity(int next)
        {
            if (selectedRecipe == null) return;
            int maxMake = CraftingStationManager.ComputeMaxCraftCount(playerInventory, selectedRecipe);
            selectedQuantity = Mathf.Clamp(next, 1, Mathf.Max(1, maxMake));
            RefreshDetailPanel();
        }

        private void SetMaxQuantity()
        {
            if (selectedRecipe == null) return;
            int maxMake = CraftingStationManager.ComputeMaxCraftCount(playerInventory, selectedRecipe);
            selectedQuantity = Mathf.Max(1, maxMake);
            RefreshDetailPanel();
        }

        private void HandlePrimaryAction()
        {
            if (selectedRecipe == null || playerInventory == null) return;
            var mgr = CraftingStationManager.EnsureInstance();

            bool ok;
            string msg;
            if (ActiveKind == CraftingStationKind.SmeltingFurnace)
                ok = mgr.StartSmelting(ActiveStationId, playerInventory, selectedRecipe, selectedQuantity, out msg);
            else
                ok = mgr.CookInstant(playerInventory, selectedRecipe, selectedQuantity, out msg);

            if (ok)
            {
                UIAudioController.PlayConfirm();
                DungeonPlayer.Instance?.HUD?.Toast(msg);
                selectedQuantity = 1;
            }
            else
            {
                UIAudioController.PlayError();
                DungeonPlayer.Instance?.HUD?.Toast(msg);
            }
            RefreshAll();
        }

        private void HandleCollectJob()
        {
            if (playerInventory == null) return;
            var mgr = CraftingStationManager.EnsureInstance();
            if (mgr.CollectSmeltingResult(ActiveStationId, playerInventory, out string msg))
            {
                UIAudioController.PlayConfirm();
                DungeonPlayer.Instance?.HUD?.Toast(msg);
            }
            else
            {
                UIAudioController.PlayError();
                DungeonPlayer.Instance?.HUD?.Toast(msg);
            }
            RefreshAll();
        }

        private void HandleCancelJob()
        {
            if (playerInventory == null) return;
            var mgr = CraftingStationManager.EnsureInstance();
            if (mgr.CancelSmelting(ActiveStationId, playerInventory, out string msg))
            {
                UIAudioController.PlayCancel();
                DungeonPlayer.Instance?.HUD?.Toast(msg);
            }
            else
            {
                UIAudioController.PlayError();
                DungeonPlayer.Instance?.HUD?.Toast(msg);
            }
            RefreshAll();
        }

        private static void ApplyFrame(Image img, Sprite sprite, Color fallbackColor)
        {
            if (img == null) return;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = sprite.border.sqrMagnitude > 0.01f ? Image.Type.Sliced : Image.Type.Simple;
                img.pixelsPerUnitMultiplier = 1f;
                img.color = Color.white;
            }
            else
            {
                img.sprite = null;
                img.type = Image.Type.Simple;
                img.color = fallbackColor;
            }
        }
    }
}
