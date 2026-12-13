// ============================================================================
// [CHỨC NĂNG]: DungeonMenuView — Hệ thống Hầm ngục 100 Tầng & Chiến đấu
// [MODULE]:    Assets/Script/Core/Dungeon/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Hầm ngục 100 Tầng & Chiến đấu trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using FarmGame.MenuSystem;
using FarmGame.NPCShop;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FarmDungeon
{
    public enum DungeonMenuMode
    {
        None = 0,
        Entrance = 1,
        Elevator = 2,
        Ladder = 3,
        Reward = 4
    }

    public enum DungeonEntranceTab
    {
        Overview = 0,
        Elevator = 1,
        Guide = 2
    }

    /// <summary>
    /// Unified Cozy Rustic Farm / Stardew Valley pixel-art modal UI for all Deep Mine screens:
    /// - Mine Entrance Menu (Overview, 21-Stop Elevator Grid, 4-Tier Floor Guide + live progress & ready gear)
    /// - In-Dungeon Standalone Elevator Panel
    /// - Exit Ladder Dialog (Ascend / Return to Farm / Stay)
    /// - Red Sanctuary Treasure Reward Showcase
    /// - Unconscious / Defeat Fallback Overlay
    /// Reuses StardewShopSprites, StardewMenuSprites, DungeonContent, ToolUpgradeDatabase,
    /// ShopButtonWidget, MenuThemeFactory, UIAudioController, and LocalizationManager.
    /// </summary>
    public sealed class DungeonMenuView : MonoBehaviour
    {
        public bool IsOpen => modalBackdrop != null && modalBackdrop.activeSelf;
        public bool IsDeathVisible => deathRoot != null && deathRoot.activeSelf;
        public DungeonMenuMode ActiveMode { get; private set; } = DungeonMenuMode.None;
        public DungeonEntranceTab ActiveEntranceTab { get; private set; } = DungeonEntranceTab.Overview;

        private DungeonPlayer player;
        private StardewShopSprites shopSprites;
        private StardewMenuSprites menuSprites;

        private Canvas modalCanvas;
        private GameObject modalBackdrop;
        private RectTransform contentHost;
        private GameObject deathRoot;
        private TextMeshProUGUI deathTitleText;
        private TextMeshProUGUI deathBodyText;
        private TextMeshProUGUI deathFooterText;

        private Action onCloseRequested;
        private bool currentElevatorFromEntrance;
        private string lastRewardMessage;
        private Sprite lastRewardIcon;

        // Cached references for entrance tab switching without tearing down the left showcase column
        private RectTransform entranceRightBody;
        private readonly List<(DungeonEntranceTab tab, ShopButtonWidget widget)> entranceTabWidgets = new();

        // Cozy Rustic Farm Palette — matches NPCShopUIController & GameMenuController 1:1
        private static readonly Color BgCream = new(0.957f, 0.890f, 0.757f, 1f);          // #F4E3C1
        private static readonly Color PanelCream = new(0.980f, 0.941f, 0.847f, 1f);       // #FAF0D8
        private static readonly Color RowEvenBg = new(0.984f, 0.949f, 0.863f, 1f);        // #FBF2DC
        private static readonly Color RowOddBg = new(0.953f, 0.902f, 0.788f, 1f);         // #F3E6C9
        private static readonly Color DividerLine = new(0.820f, 0.714f, 0.545f, 0.90f);   // #D1B68B
        private static readonly Color InkDark = new(0.239f, 0.129f, 0.059f, 1f);          // #3D210F
        private static readonly Color InkMuted = new(0.435f, 0.318f, 0.231f, 1f);         // #6F513B
        private static readonly Color InkGold = new(0.675f, 0.427f, 0.067f, 1f);          // #AC6D11
        private static readonly Color CavernBg = new(0.145f, 0.118f, 0.155f, 1f);         // #251E27
        private static readonly Color KeycapBg = new(0.914f, 0.816f, 0.620f, 1f);         // #E9D09E
        private static readonly Color KeycapBorder = new(0.561f, 0.369f, 0.184f, 1f);     // #8F5E2F
        private static readonly Color ProgressTrack = new(0.847f, 0.749f, 0.580f, 1f);
        private static readonly Color ProgressFill = new(0.369f, 0.620f, 0.290f, 1f);

        // Difficulty tier accents
        private static readonly Color TierEasyColor = new(0.267f, 0.565f, 0.251f, 1f);     // Forest green
        private static readonly Color TierHardColor = new(0.769f, 0.490f, 0.118f, 1f);     // Warm amber
        private static readonly Color TierVeryHardColor = new(0.784f, 0.318f, 0.157f, 1f); // Burnt orange
        private static readonly Color TierNightmareColor = new(0.580f, 0.169f, 0.345f, 1f);// Deep crimson-violet

        private static readonly int[] ElevatorFloors =
        {
            1, 5, 10, 15, 20, 25, 30,
            35, 40, 45, 50, 55, 60, 65,
            70, 75, 80, 85, 90, 95, 100
        };

        private static readonly int[] MilestoneFloors = { 25, 50, 75, 100 };

        public void Initialize(DungeonPlayer owner, Action closeCallback)
        {
            player = owner;
            onCloseRequested = closeCallback;
            shopSprites = StardewShopSprites.Load();
            menuSprites = StardewMenuSprites.Load();

            modalCanvas = MenuThemeFactory.CreateOverlayCanvas("DungeonMenuCanvas", 26500, transform);
            modalCanvas.pixelPerfect = true;

            var backdropImg = MenuThemeFactory.CreateDimBackdrop("DungeonMenuBackdrop", modalCanvas.transform, new Color(0.05f, 0.03f, 0.02f, 0.62f));
            modalBackdrop = backdropImg.gameObject;

            // Dedicated behind-window click catcher so clicking outside the frame closes the menu safely
            var clickCatcher = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("BackdropClickCatcher", modalBackdrop.transform));
            var catcherImg = clickCatcher.gameObject.AddComponent<Image>();
            catcherImg.color = Color.clear;
            catcherImg.raycastTarget = true;
            var catcherBtn = clickCatcher.gameObject.AddComponent<Button>();
            catcherBtn.transition = Selectable.Transition.None;
            catcherBtn.onClick.AddListener(() => onCloseRequested?.Invoke());

            contentHost = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("ModalContentHost", modalBackdrop.transform));
            modalBackdrop.SetActive(false);

            BuildDeathOverlay(modalCanvas.transform);
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        }

        private void OnLanguageChanged(GameLanguage _)
        {
            RefreshDeathText();
            if (!IsOpen) return;

            switch (ActiveMode)
            {
                case DungeonMenuMode.Entrance:
                    ShowEntrance(ActiveEntranceTab, playAudio: false);
                    break;
                case DungeonMenuMode.Elevator:
                    ShowElevator(currentElevatorFromEntrance, playAudio: false);
                    break;
                case DungeonMenuMode.Ladder:
                    ShowLadder(playAudio: false);
                    break;
                case DungeonMenuMode.Reward:
                    ShowReward(lastRewardMessage, lastRewardIcon, playAudio: false);
                    break;
            }
        }

        // =====================================================================
        // PUBLIC MODAL ENTRY POINTS
        // =====================================================================

        public void ShowEntrance(DungeonEntranceTab initialTab = DungeonEntranceTab.Overview, bool playAudio = true)
        {
            RefreshSpriteCatalogs();
            ActiveMode = DungeonMenuMode.Entrance;
            ActiveEntranceTab = initialTab;
            currentElevatorFromEntrance = true;

            ClearContent();
            modalBackdrop.SetActive(true);
            modalBackdrop.transform.SetAsLastSibling();

            BuildEntranceWindow(initialTab);
            if (playAudio) UIAudioController.PlayOpen();
        }

        public void ShowElevator(bool fromEntrance, bool playAudio = true)
        {
            RefreshSpriteCatalogs();
            currentElevatorFromEntrance = fromEntrance;

            if (fromEntrance)
            {
                ShowEntrance(DungeonEntranceTab.Elevator, playAudio);
                return;
            }

            ActiveMode = DungeonMenuMode.Elevator;
            ClearContent();
            modalBackdrop.SetActive(true);
            modalBackdrop.transform.SetAsLastSibling();

            BuildStandaloneElevatorWindow();
            if (playAudio) UIAudioController.PlayOpen();
        }

        public void ShowLadder(bool playAudio = true)
        {
            RefreshSpriteCatalogs();
            ActiveMode = DungeonMenuMode.Ladder;

            ClearContent();
            modalBackdrop.SetActive(true);
            modalBackdrop.transform.SetAsLastSibling();

            BuildLadderWindow();
            if (playAudio) UIAudioController.PlayOpen();
        }

        public void ShowReward(string message, Sprite icon, bool playAudio = true)
        {
            RefreshSpriteCatalogs();
            ActiveMode = DungeonMenuMode.Reward;
            lastRewardMessage = message;
            lastRewardIcon = icon;

            ClearContent();
            modalBackdrop.SetActive(true);
            modalBackdrop.transform.SetAsLastSibling();

            BuildRewardWindow(message, icon);
            if (playAudio) UIAudioController.PlayConfirm();
        }

        public void Close(bool playAudio = false)
        {
            bool wasOpen = IsOpen;
            ActiveMode = DungeonMenuMode.None;
            entranceRightBody = null;
            entranceTabWidgets.Clear();
            ClearContent();
            if (modalBackdrop != null) modalBackdrop.SetActive(false);
            if (wasOpen && playAudio) UIAudioController.PlayClose();
        }

        public void ShowDeath(bool show)
        {
            if (deathRoot == null) return;
            if (show)
            {
                Close(playAudio: false);
                RefreshDeathText();
                deathRoot.SetActive(true);
                deathRoot.transform.SetAsLastSibling();
            }
            else
            {
                deathRoot.SetActive(false);
            }
        }

        // =====================================================================
        // 1. MINE ENTRANCE WINDOW (Unified Compact Cozy Stardew Window with 3 Tabs)
        // =====================================================================

        private void BuildEntranceWindow(DungeonEntranceTab initialTab)
        {
            // Single cohesive 840 x 548 wooden-framed window (eliminates fragmented two-column layout & controls clutter)
            var anchor = MenuThemeFactory.CreateUIObject("MineEntranceLayout", contentHost);
            anchor.anchorMin = anchor.anchorMax = anchor.pivot = new Vector2(0.5f, 0.5f);
            anchor.anchoredPosition = new Vector2(0f, -8f);
            anchor.sizeDelta = new Vector2(840f, 548f);
            anchor.gameObject.AddComponent<CanvasGroup>();
            anchor.gameObject.AddComponent<CozyPanelAnimator>();

            // Main Cream-and-Wood Window (built BEFORE top tabs so active tab blends flush into top rim!)
            var mainWin = MenuThemeFactory.CreateUIObject("MainMineWindow", anchor);
            mainWin.anchorMin = mainWin.anchorMax = new Vector2(0f, 1f);
            mainWin.pivot = new Vector2(0f, 1f);
            mainWin.anchoredPosition = new Vector2(0f, -46f);
            mainWin.sizeDelta = new Vector2(840f, 502f);
            var winBg = ApplyCozyFrame(mainWin.gameObject, shopSprites?.cozyWindowFrame9Slice, BgCream, addShadow: true);
            winBg.raycastTarget = true;

            // Top Tabs Bar (flush with top wooden rim)
            var tabsBar = MenuThemeFactory.CreateUIObject("MineModeTabsBar", anchor);
            tabsBar.anchorMin = tabsBar.anchorMax = new Vector2(0f, 1f);
            tabsBar.pivot = new Vector2(0f, 1f);
            tabsBar.anchoredPosition = new Vector2(18f, -1f);
            tabsBar.sizeDelta = new Vector2(740f, 48f);
            var tabH = tabsBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            tabH.spacing = 6f;
            tabH.childControlWidth = false;
            tabH.childControlHeight = true;
            tabH.childForceExpandWidth = false;
            tabH.childForceExpandHeight = true;

            entranceTabWidgets.Clear();
            AddEntranceTab(tabsBar, DungeonEntranceTab.Overview, LocalizationManager.Get("dungeon.tab_overview"), 172f);
            AddEntranceTab(tabsBar, DungeonEntranceTab.Elevator, LocalizationManager.Get("dungeon.tab_elevator"), 172f);
            AddEntranceTab(tabsBar, DungeonEntranceTab.Guide, LocalizationManager.Get("dungeon.tab_guide"), 208f);

            // Top-Right Close [×] Button aligned flush with Main Window right edge
            var closeBtn = ShopButtonWidget.Create(
                anchor, "CloseDungeonMenuBtn", "×", ShopButtonKind.Close,
                new Vector2(42f, 42f), shopSprites, () => onCloseRequested?.Invoke(), fontSize: 22f);
            var closeRt = closeBtn.RectTransform;
            closeRt.anchorMin = closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(0f, -1f);

            // Inner body container (796 x 462)
            entranceRightBody = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("TabBody", mainWin), 22f, 20f);

            SwitchEntranceTab(initialTab, playAudio: false);
        }

        private void AddEntranceTab(Transform parent, DungeonEntranceTab tab, string label, float width)
        {
            var widget = ShopButtonWidget.Create(
                parent, $"Tab_{tab}", label, ShopButtonKind.Tab,
                new Vector2(width, 48f), shopSprites,
                () => SwitchEntranceTab(tab, playAudio: true), fontSize: 18.5f, bold: true);
            var le = widget.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.minWidth = width;
            entranceTabWidgets.Add((tab, widget));
        }

        public void SwitchEntranceTab(DungeonEntranceTab tab, bool playAudio = true)
        {
            if (entranceRightBody == null) return;
            ActiveEntranceTab = tab;
            if (playAudio) UIAudioController.PlayClick();

            foreach (var entry in entranceTabWidgets)
                entry.widget.SetSelected(entry.tab == tab);

            ClearChildrenImmediateSafe(entranceRightBody);
            var tabContent = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject($"TabContent_{tab}", entranceRightBody));

            switch (tab)
            {
                case DungeonEntranceTab.Overview:
                    BuildOverviewTabBody(tabContent);
                    break;
                case DungeonEntranceTab.Elevator:
                    BuildElevatorTabBody(tabContent, fromEntrance: true);
                    break;
                case DungeonEntranceTab.Guide:
                    BuildFloorGuideTabBody(tabContent);
                    break;
            }
        }

        // ---------------------------------------------------------------------
        // TAB 1: KHÁM PHÁ (OVERVIEW — Clean, Streamlined, Zero Controls Footer)
        // ---------------------------------------------------------------------

        private void BuildOverviewTabBody(RectTransform parent)
        {
            var content = GetContent();
            var data = player != null ? player.Data : null;
            int deepest = data != null ? Mathf.Clamp(data.deepest, 0, 100) : 0;
            int resumeFloor = data != null ? Mathf.Clamp(data.currentFloor, 1, 100) : 1;
            int unlockedStops = CountUnlockedElevatorStops(data);
            int highestElevator = GetHighestUnlockedElevator(data);
            int claimedChests = CountClaimedChests(data);
            int previewFloor = deepest > 0 ? resumeFloor : 1;
            var diff = EvaluateDifficulty(content, previewFloor);
            bool isEn = LocalizationManager.CurrentLanguage == GameLanguage.English;

            var v = parent.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 14f;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            // 1. Unified Mine Header & Progress Card (124px)
            var headerCard = MenuThemeFactory.CreateUIObject("MineHeaderCard", parent);
            headerCard.gameObject.AddComponent<LayoutElement>().preferredHeight = 124f;
            ApplyCozyFrame(headerCard.gameObject, shopSprites?.cozySubPanel9Slice, PanelCream, addShadow: false);

            var hh = headerCard.gameObject.AddComponent<HorizontalLayoutGroup>();
            hh.padding = new RectOffset(16, 16, 12, 12);
            hh.spacing = 16f;
            hh.childAlignment = TextAnchor.MiddleLeft;
            hh.childControlWidth = true;
            hh.childControlHeight = true;
            hh.childForceExpandWidth = false;
            hh.childForceExpandHeight = false;

            // Compact framed Mine Gate emblem (92 x 92)
            var gateSlot = MenuThemeFactory.CreateUIObject("MineGateEmblem", headerCard);
            var gsLe = gateSlot.gameObject.AddComponent<LayoutElement>();
            gsLe.preferredWidth = 92f;
            gsLe.preferredHeight = 92f;
            ApplyCozyFrame(gateSlot.gameObject, shopSprites?.cozySlotNormal, CavernBg, addShadow: false);
            var gateInner = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("GateBg", gateSlot), 6f, 6f);
            var gateBgImg = gateInner.gameObject.AddComponent<Image>();
            gateBgImg.color = CavernBg;
            gateBgImg.raycastTarget = false;
            var gateSprite = content != null && content.entrance != null
                ? content.entrance
                : (content != null && content.entranceFrames != null && content.entranceFrames.Length > 0 ? content.entranceFrames[0] : null);
            var gateIconRt = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("GateSprite", gateInner), 4f, 4f);
            var gateImg = gateIconRt.gameObject.AddComponent<Image>();
            gateImg.sprite = gateSprite;
            gateImg.preserveAspect = true;
            gateImg.raycastTarget = false;
            gateImg.enabled = gateSprite != null;

            // Header Info Column (Title + Difficulty Pill + Progress Summary + Progress Bar)
            var infoCol = MenuThemeFactory.CreateUIObject("MineInfoCol", headerCard);
            var icLe = infoCol.gameObject.AddComponent<LayoutElement>();
            icLe.flexibleWidth = 1f;
            icLe.preferredHeight = 96f;
            var icv = infoCol.gameObject.AddComponent<VerticalLayoutGroup>();
            icv.spacing = 7f;
            icv.childAlignment = TextAnchor.MiddleLeft;
            icv.childControlWidth = true;
            icv.childControlHeight = true;
            icv.childForceExpandWidth = true;
            icv.childForceExpandHeight = false;

            // Title row: Mine Name + inline Difficulty Pill
            var titleRow = MenuThemeFactory.CreateUIObject("TitleRow", infoCol);
            titleRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;
            var trH = titleRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            trH.spacing = 12f;
            trH.childAlignment = TextAnchor.MiddleLeft;
            trH.childControlWidth = true;
            trH.childControlHeight = true;
            trH.childForceExpandWidth = false;
            trH.childForceExpandHeight = false;

            var mineTitle = CreateLabel("MineTitle", titleRow, LocalizationManager.Get("dungeon.title"),
                24f, TextAlignmentOptions.MidlineLeft, InkDark, bold: true, autoSizeMin: 17f);
            mineTitle.gameObject.AddComponent<LayoutElement>().preferredWidth = 280f;

            CreateDifficultyPill(titleRow, diff, 118f, 26f);

            // Clean one-line progress metrics
            string statLine = isEn
                ? $"Deepest: Floor {deepest}/100   •   Elevator: {unlockedStops}/21   •   Chests: {claimedChests}/4"
                : $"Sâu nhất: Tầng {deepest}/100   •   Thang máy: {unlockedStops}/21   •   Rương báu: {claimedChests}/4";
            var statsTxt = CreateLabel("ProgressLine", infoCol, statLine,
                16.5f, TextAlignmentOptions.MidlineLeft, InkMuted, bold: true, autoSizeMin: 13f);
            statsTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            // Sleek Depth Progress Bar
            var barTrack = MenuThemeFactory.CreateUIObject("DepthBarTrack", infoCol);
            barTrack.gameObject.AddComponent<LayoutElement>().preferredHeight = 14f;
            var trackImg = barTrack.gameObject.AddComponent<Image>();
            trackImg.color = ProgressTrack;
            trackImg.raycastTarget = false;
            var barInner = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("DepthBarInner", barTrack), 2f, 2f);
            var barFillRt = MenuThemeFactory.CreateUIObject("DepthBarFill", barInner);
            barFillRt.anchorMin = new Vector2(0f, 0f);
            barFillRt.anchorMax = new Vector2(Mathf.Clamp01(deepest / 100f), 1f);
            barFillRt.offsetMin = Vector2.zero;
            barFillRt.offsetMax = Vector2.zero;
            var fillImg = barFillRt.gameObject.AddComponent<Image>();
            fillImg.color = ProgressFill;
            fillImg.raycastTarget = false;
            fillImg.enabled = deepest > 0;

            // 2. Target Floor & Ready Gear Split Card (142px)
            var detailCard = MenuThemeFactory.CreateUIObject("FloorAndGearCard", parent);
            detailCard.gameObject.AddComponent<LayoutElement>().preferredHeight = 142f;
            ApplyCozyFrame(detailCard.gameObject, shopSprites?.cozySubPanel9Slice, PanelCream, addShadow: false);

            var dh = detailCard.gameObject.AddComponent<HorizontalLayoutGroup>();
            dh.padding = new RectOffset(18, 18, 14, 14);
            dh.spacing = 16f;
            dh.childAlignment = TextAnchor.MiddleLeft;
            dh.childControlWidth = true;
            dh.childControlHeight = true;
            dh.childForceExpandWidth = false;
            dh.childForceExpandHeight = false;

            // Left: Next Floor Preview (ore, pickaxe requirement, preview icons)
            var targetCol = MenuThemeFactory.CreateUIObject("TargetFloorCol", detailCard);
            var tcLe = targetCol.gameObject.AddComponent<LayoutElement>();
            tcLe.flexibleWidth = 1f;
            tcLe.preferredHeight = 112f;
            var tv = targetCol.gameObject.AddComponent<VerticalLayoutGroup>();
            tv.spacing = 6f;
            tv.childAlignment = TextAnchor.MiddleLeft;
            tv.childControlWidth = true;
            tv.childControlHeight = true;
            tv.childForceExpandWidth = true;
            tv.childForceExpandHeight = false;

            var band = GetMiningBand(content, previewFloor);
            string oreName = band != null && !string.IsNullOrWhiteSpace(band.displayName)
                ? band.displayName
                : (band?.ore != null ? GameText.Format(band.ore.itemName) : (isEn ? "Copper Ore" : "Quặng Đồng"));
            string minPick = band != null ? GetTierName(band.minimumPickaxe) : GetTierName(EquipmentTier.Wood);

            string targetHeader = deepest > 0
                ? (isEn ? $"NEXT TARGET  •  FLOOR {previewFloor}" : $"MỤC TIÊU TIẾP THEO  •  TẦNG {previewFloor}")
                : (isEn ? "FIRST EXPEDITION  •  FLOOR 1" : "CHUYẾN KHÁM PHÁ ĐẦU TIÊN  •  TẦNG 1");
            var tgtHead = CreateLabel("TargetHeader", targetCol, targetHeader,
                15.5f, TextAlignmentOptions.MidlineLeft, InkGold, bold: true, autoSizeMin: 13f);
            tgtHead.gameObject.AddComponent<LayoutElement>().preferredHeight = 22f;

            var tgtBody = CreateLabel("TargetOre", targetCol,
                LocalizationManager.Format("dungeon.overview_floor_preview", oreName, minPick),
                17f, TextAlignmentOptions.MidlineLeft, InkDark, bold: true, autoSizeMin: 13.5f);
            tgtBody.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;

            // Target floor Ore + Monster mini preview strip
            var prevIcons = MenuThemeFactory.CreateUIObject("TargetPreviewRow", targetCol);
            prevIcons.gameObject.AddComponent<LayoutElement>().preferredHeight = 52f;
            var pih = prevIcons.gameObject.AddComponent<HorizontalLayoutGroup>();
            pih.spacing = 10f;
            pih.childAlignment = TextAnchor.MiddleLeft;
            pih.childControlWidth = false;
            pih.childControlHeight = false;

            Sprite oreIcon = band?.ore?.icon ?? band?.nodeSprite ?? content?.ore;
            Sprite foeIcon = GetSignatureEnemySprite(content, previewFloor);
            BuildGearSlot(prevIcons, oreIcon, oreIcon != null, "", 50f);
            BuildGearSlot(prevIcons, foeIcon, foeIcon != null, "", 50f);

            // Subtle vertical divider between Floor Preview & Ready Gear
            var vDiv = MenuThemeFactory.CreateUIObject("VDivider", detailCard);
            var vdLe = vDiv.gameObject.AddComponent<LayoutElement>();
            vdLe.preferredWidth = 2f;
            vdLe.preferredHeight = 104f;
            var vdImg = vDiv.gameObject.AddComponent<Image>();
            vdImg.color = DividerLine;
            vdImg.raycastTarget = false;

            // Right: Player Ready Gear (Sword, Pickaxe, Rations)
            var gearCol = MenuThemeFactory.CreateUIObject("ReadyGearCol", detailCard);
            var gcLe = gearCol.gameObject.AddComponent<LayoutElement>();
            gcLe.preferredWidth = 250f;
            gcLe.preferredHeight = 112f;
            var gv = gearCol.gameObject.AddComponent<VerticalLayoutGroup>();
            gv.spacing = 8f;
            gv.childAlignment = TextAnchor.MiddleCenter;
            gv.childControlWidth = true;
            gv.childControlHeight = true;
            gv.childForceExpandWidth = true;
            gv.childForceExpandHeight = false;

            var gearHead = CreateLabel("GearHeader", gearCol, LocalizationManager.Get("dungeon.gear_header"),
                15.5f, TextAlignmentOptions.Center, InkGold, bold: true, autoSizeMin: 12.5f);
            gearHead.gameObject.AddComponent<LayoutElement>().preferredHeight = 22f;

            FindPlayerReadyGear(out ItemData bestSword, out ItemData bestPickaxe, out int carrotCount);

            var gearRow = MenuThemeFactory.CreateUIObject("ReadyGearSlots", gearCol);
            gearRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 72f;
            var gh = gearRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            gh.spacing = 10f;
            gh.childAlignment = TextAnchor.MiddleCenter;
            gh.childControlWidth = false;
            gh.childControlHeight = false;

            BuildGearSlot(gearRow, bestSword?.icon ?? menuSprites?.skillCombat, bestSword != null,
                bestSword is WeaponData w ? $"{w.EffectiveDamage}" : "", 70f);
            BuildGearSlot(gearRow, bestPickaxe?.icon ?? menuSprites?.skillMining, bestPickaxe != null,
                bestPickaxe?.equipment != null ? $"T{(int)bestPickaxe.equipment.tier + 1}" : "", 70f);
            BuildGearSlot(gearRow, content?.ration?.icon, carrotCount > 0,
                carrotCount > 0 ? carrotCount.ToString() : "0", 70f);

            // 3. Clean Action Buttons Area (164px — spacious, balanced, ZERO controls box!)
            var actionsBox = MenuThemeFactory.CreateUIObject("ActionButtonsBox", parent);
            actionsBox.gameObject.AddComponent<LayoutElement>().preferredHeight = 164f;
            var av = actionsBox.gameObject.AddComponent<VerticalLayoutGroup>();
            av.spacing = 14f;
            av.padding = new RectOffset(0, 0, 14, 4);
            av.childAlignment = TextAnchor.MiddleCenter;
            av.childControlWidth = false;
            av.childControlHeight = false;

            bool hasResume = deepest > 0 && resumeFloor > 1;
            int primaryFloor = hasResume ? resumeFloor : 1;
            string primaryLabel = hasResume
                ? LocalizationManager.Format("dungeon.btn_continue", primaryFloor)
                : LocalizationManager.Get("dungeon.btn_start_floor1");

            var btnPrimary = ShopButtonWidget.Create(
                actionsBox, hasResume ? "BtnContinueFloor" : "BtnStartFloor1",
                primaryLabel, ShopButtonKind.Primary, new Vector2(640f, 62f), shopSprites,
                () => EnterFloorFromMenu(primaryFloor), fontSize: 22f, bold: true);
            AttachIconToButton(btnPrimary, content?.stairs, 30f);

            // Secondary horizontal row (2 crisp side-by-side buttons)
            var secRow = MenuThemeFactory.CreateUIObject("SecondaryButtonsRow", actionsBox);
            secRow.sizeDelta = new Vector2(640f, 54f);
            var sh = secRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            sh.spacing = 16f;
            sh.childAlignment = TextAnchor.MiddleCenter;
            sh.childControlWidth = false;
            sh.childControlHeight = false;

            if (hasResume)
            {
                var btnStart1 = ShopButtonWidget.Create(
                    secRow, "BtnStartFloor1",
                    LocalizationManager.Get("dungeon.btn_start_floor1"),
                    ShopButtonKind.Quantity, new Vector2(312f, 52f), shopSprites,
                    () => EnterFloorFromMenu(1), fontSize: 16.5f, bold: true);
                AttachIconToButton(btnStart1, menuSprites?.skillMining, 22f);
            }
            else if (highestElevator >= 5)
            {
                int jumpTarget = highestElevator;
                var btnJump = ShopButtonWidget.Create(
                    secRow, "BtnQuickElevator",
                    LocalizationManager.Format("dungeon.btn_continue", jumpTarget),
                    ShopButtonKind.Quantity, new Vector2(312f, 52f), shopSprites,
                    () => EnterFloorFromMenu(jumpTarget), fontSize: 16.5f, bold: true);
                AttachIconToButton(btnJump, content?.elevator, 22f);
            }

            float elevWidth = (hasResume || highestElevator >= 5) ? 312f : 640f;
            var btnElev = ShopButtonWidget.Create(
                secRow, "BtnOpenElevator",
                LocalizationManager.Format("dungeon.btn_open_elevator", unlockedStops),
                ShopButtonKind.Quantity, new Vector2(elevWidth, 52f), shopSprites,
                () => SwitchEntranceTab(DungeonEntranceTab.Elevator, playAudio: true), fontSize: 16.5f, bold: true);
            AttachIconToButton(btnElev, content?.elevator, 22f);
        }

        // ---------------------------------------------------------------------
        // TAB 2: THANG MÁY (ELEVATOR) — Shared between Entrance Tab & Standalone
        // ---------------------------------------------------------------------

        private void BuildElevatorTabBody(RectTransform parent, bool fromEntrance)
        {
            var content = GetContent();
            var data = player != null ? player.Data : null;
            int activeFloor = !fromEntrance && DungeonManager.Instance != null && DungeonManager.Instance.Data != null
                ? DungeonManager.Instance.Data.floor
                : -1;

            var v = parent.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 12f;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            // Header strip with Elevator sprite
            var headerRow = MenuThemeFactory.CreateUIObject("ElevatorHeader", parent);
            headerRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 56f;
            var hh = headerRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hh.spacing = 12f;
            hh.childAlignment = TextAnchor.MiddleLeft;
            hh.childControlWidth = true;
            hh.childControlHeight = true;
            hh.childForceExpandWidth = false;
            hh.childForceExpandHeight = false;

            var iconBox = MenuThemeFactory.CreateUIObject("ElevatorIconBox", headerRow);
            var ibLe = iconBox.gameObject.AddComponent<LayoutElement>();
            ibLe.preferredWidth = 52f;
            ibLe.preferredHeight = 52f;
            ApplyCozyFrame(iconBox.gameObject, shopSprites?.cozySlotNormal, PanelCream, addShadow: false);
            var eIconRt = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("Icon", iconBox), 6f, 6f);
            var eIconImg = eIconRt.gameObject.AddComponent<Image>();
            eIconImg.sprite = content?.elevator ?? menuSprites?.skillMining;
            eIconImg.preserveAspect = true;
            eIconImg.raycastTarget = false;

            var hTextCol = MenuThemeFactory.CreateUIObject("HeaderTexts", headerRow);
            var htLe = hTextCol.gameObject.AddComponent<LayoutElement>();
            htLe.flexibleWidth = 1f;
            htLe.preferredHeight = 54f;
            var htv = hTextCol.gameObject.AddComponent<VerticalLayoutGroup>();
            htv.spacing = 2f;
            htv.childAlignment = TextAnchor.MiddleLeft;
            htv.childControlWidth = true;
            htv.childControlHeight = true;
            htv.childForceExpandWidth = true;
            htv.childForceExpandHeight = false;

            var hTitle = CreateLabel("ElevTitle", hTextCol, LocalizationManager.Get("dungeon.elevator_title"),
                22f, TextAlignmentOptions.MidlineLeft, InkDark, bold: true);
            hTitle.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;

            var hSub = CreateLabel("ElevSubtitle", hTextCol, LocalizationManager.Get("dungeon.elevator_subtitle"),
                15.5f, TextAlignmentOptions.MidlineLeft, InkMuted, bold: false, autoSizeMin: 12f);
            hSub.gameObject.AddComponent<LayoutElement>().preferredHeight = 22f;

            if (activeFloor > 0)
            {
                var curPill = MenuThemeFactory.CreateUIObject("CurrentFloorPill", headerRow);
                var cpLe = curPill.gameObject.AddComponent<LayoutElement>();
                cpLe.preferredWidth = 166f;
                cpLe.preferredHeight = 36f;
                ApplyCozyFrame(curPill.gameObject, shopSprites?.cozyCurrencyPill9Slice ?? shopSprites?.cozySubPanel9Slice, PanelCream, addShadow: false);
                var cpTxt = CreateLabel("CurFloorTxt", curPill, LocalizationManager.Format("dungeon.elevator_current", activeFloor),
                    16.5f, TextAlignmentOptions.Center, InkGold, bold: true, autoSizeMin: 13f);
                MenuThemeFactory.StretchFull(cpTxt.rectTransform, 8f, 2f);
            }

            // 7 x 3 Elevator Floor Grid inside Inset Sub-Panel (compactly fitted to 796 x 462 body)
            var gridPanel = MenuThemeFactory.CreateUIObject("ElevatorGridPanel", parent);
            gridPanel.gameObject.AddComponent<LayoutElement>().preferredHeight = 310f;
            ApplyCozyFrame(gridPanel.gameObject, shopSprites?.cozySubPanel9Slice, PanelCream, addShadow: false);

            var gridHost = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("ElevatorGrid", gridPanel), 14f, 14f);
            var grid = gridHost.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(96f, 84f);
            grid.spacing = new Vector2(10f, 10f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 7;
            grid.childAlignment = TextAnchor.MiddleCenter;

            foreach (int floor in ElevatorFloors)
            {
                bool unlocked = data != null ? data.CanElevate(floor) : (floor == 1);
                bool isCurrent = floor == activeFloor;
                bool isMilestone = Array.IndexOf(MilestoneFloors, floor) >= 0;
                bool chestClaimed = isMilestone && data != null && data.chests != null && data.chests.Exists(c => c.floor == floor && c.claimed);
                var tierDiff = EvaluateDifficulty(content, floor);

                BuildElevatorFloorTile(gridHost, floor, unlocked, isCurrent, isMilestone, chestClaimed, tierDiff, fromEntrance);
            }

            // Bottom Tier Legend (compact single strip)
            var pillsRow = MenuThemeFactory.CreateUIObject("TierLegendRow", parent);
            pillsRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
            var ph = pillsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            ph.spacing = 10f;
            ph.childAlignment = TextAnchor.MiddleCenter;
            ph.childControlWidth = true;
            ph.childControlHeight = true;
            ph.childForceExpandWidth = false;
            ph.childForceExpandHeight = false;

            BuildTierLegendPill(pillsRow, "1–20", DungeonDifficulty.EASY);
            BuildTierLegendPill(pillsRow, "21–50", DungeonDifficulty.HARD);
            BuildTierLegendPill(pillsRow, "51–80", DungeonDifficulty.VERY_HARD);
            BuildTierLegendPill(pillsRow, "81–100", DungeonDifficulty.NIGHTMARE);
        }

        private void BuildElevatorFloorTile(
            Transform parent,
            int floor,
            bool unlocked,
            bool isCurrent,
            bool isMilestone,
            bool chestClaimed,
            DungeonDifficulty diff,
            bool fromEntrance)
        {
            int targetFloor = floor;
            var tileGo = new GameObject($"ElevatorFloor_{floor}", typeof(RectTransform), typeof(Image), typeof(Button));
            tileGo.transform.SetParent(parent, false);
            var rt = tileGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(96f, 84f);

            var bg = tileGo.GetComponent<Image>();
            var btn = tileGo.GetComponent<Button>();
            btn.targetGraphic = bg;
            btn.interactable = unlocked;

            Sprite normalSprite = unlocked
                ? (isCurrent ? shopSprites?.cozySlotSelected ?? shopSprites?.btnQtyHover : shopSprites?.btnQtyNormal)
                : (shopSprites?.btnQtyDisabled ?? menuSprites?.itemSlotLocked);
            Sprite hoverSprite = shopSprites?.btnQtyHover ?? normalSprite;
            Sprite pressedSprite = shopSprites?.btnQtyPressed ?? normalSprite;

            bg.sprite = normalSprite;
            if (normalSprite != null)
            {
                bg.type = normalSprite.border.sqrMagnitude > 0.01f ? Image.Type.Sliced : Image.Type.Simple;
                bg.pixelsPerUnitMultiplier = 1f;
                bg.color = unlocked ? Color.white : new Color(0.84f, 0.80f, 0.74f, 0.92f);
            }
            else
            {
                bg.type = Image.Type.Simple;
                bg.color = unlocked ? (isCurrent ? new Color(0.96f, 0.82f, 0.45f) : new Color(0.91f, 0.81f, 0.62f)) : new Color(0.76f, 0.72f, 0.65f, 0.85f);
            }

            if (unlocked && normalSprite != null && hoverSprite != null)
            {
                btn.transition = Selectable.Transition.SpriteSwap;
                btn.spriteState = new SpriteState
                {
                    highlightedSprite = hoverSprite,
                    pressedSprite = pressedSprite,
                    selectedSprite = hoverSprite,
                    disabledSprite = shopSprites?.btnQtyDisabled ?? normalSprite
                };
            }
            else
            {
                btn.transition = Selectable.Transition.ColorTint;
            }

            if (unlocked)
            {
                tileGo.AddComponent<CozyButtonFeedback>();
                btn.onClick.AddListener(() =>
                {
                    if (fromEntrance)
                    {
                        UIAudioController.PlayConfirm();
                        DungeonEntrance.Enter(targetFloor);
                    }
                    else if (isCurrent)
                    {
                        onCloseRequested?.Invoke();
                    }
                    else if (DungeonManager.Instance != null)
                    {
                        UIAudioController.PlayConfirm();
                        if (!DungeonManager.Instance.Elevate(targetFloor))
                            onCloseRequested?.Invoke();
                    }
                    else
                    {
                        onCloseRequested?.Invoke();
                    }
                });
            }

            // Top difficulty color stripe
            var stripe = MenuThemeFactory.CreateUIObject("TierStripe", rt);
            stripe.anchorMin = new Vector2(0f, 1f);
            stripe.anchorMax = new Vector2(1f, 1f);
            stripe.pivot = new Vector2(0.5f, 1f);
            stripe.offsetMin = new Vector2(6f, -12f);
            stripe.offsetMax = new Vector2(-6f, -6f);
            var sImg = stripe.gameObject.AddComponent<Image>();
            Color tierCol = GetDifficultyColor(diff);
            sImg.color = unlocked ? tierCol : Color.Lerp(tierCol, new Color(0.55f, 0.52f, 0.48f, 1f), 0.65f);
            sImg.raycastTarget = false;

            // Prominent floor number
            var numTxt = CreateLabel("FloorNumber", rt, floor.ToString(),
                28f, TextAlignmentOptions.Center, unlocked ? InkDark : new Color(0.47f, 0.42f, 0.36f, 0.9f), bold: true);
            numTxt.rectTransform.anchorMin = new Vector2(0f, 0.28f);
            numTxt.rectTransform.anchorMax = new Vector2(1f, 0.86f);
            numTxt.rectTransform.offsetMin = new Vector2(4f, 0f);
            numTxt.rectTransform.offsetMax = new Vector2(-4f, 0f);

            // Bottom badge (Milestone chest / Current / Locked) — strictly uses glyphs supported by FarmPixel.ttf
            bool isEn = LocalizationManager.CurrentLanguage == GameLanguage.English;
            string subText = isCurrent
                ? (isEn ? "Here" : "Hiện tại")
                : (isMilestone
                    ? (chestClaimed ? (isEn ? "Opened" : "Đã mở") : (isEn ? "Chest" : "Rương"))
                    : (unlocked ? (isEn ? "Floor" : "Tầng") : "—"));
            Color subCol = isCurrent
                ? TierEasyColor
                : (isMilestone ? (chestClaimed ? InkMuted : InkGold) : (unlocked ? InkMuted : new Color(0.52f, 0.47f, 0.42f, 0.85f)));

            var subLbl = CreateLabel("FloorSub", rt, subText, 13.5f, TextAlignmentOptions.Center, subCol, bold: isMilestone || isCurrent, autoSizeMin: 10.5f);
            subLbl.rectTransform.anchorMin = new Vector2(0f, 0.06f);
            subLbl.rectTransform.anchorMax = new Vector2(1f, 0.30f);
            subLbl.rectTransform.offsetMin = new Vector2(4f, 0f);
            subLbl.rectTransform.offsetMax = new Vector2(-4f, 0f);

            // Tiny pixel gold star sprite in top-right corner for milestone floors
            if (isMilestone && (shopSprites?.goldStar ?? menuSprites?.smallGoldStar) != null)
            {
                var starRt = MenuThemeFactory.CreateUIObject("MilestoneStar", rt);
                starRt.anchorMin = starRt.anchorMax = new Vector2(1f, 1f);
                starRt.pivot = new Vector2(1f, 1f);
                starRt.anchoredPosition = new Vector2(-6f, -14f);
                starRt.sizeDelta = new Vector2(16f, 16f);
                var starImg = starRt.gameObject.AddComponent<Image>();
                starImg.sprite = shopSprites?.goldStar ?? menuSprites?.smallGoldStar;
                starImg.preserveAspect = true;
                starImg.color = chestClaimed ? new Color(1f, 1f, 1f, 0.45f) : (unlocked ? Color.white : new Color(0.85f, 0.85f, 0.85f, 0.55f));
                starImg.raycastTarget = false;
            }
        }

        // ---------------------------------------------------------------------
        // TAB 3: CẨM NANG TẦNG (4-TIER FLOOR GUIDE)
        // ---------------------------------------------------------------------

        private void BuildFloorGuideTabBody(RectTransform parent)
        {
            var content = GetContent();
            var data = player != null ? player.Data : null;

            var v = parent.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 8f;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            var sub = CreateLabel("GuideSubtitle", parent, LocalizationManager.Get("dungeon.guide_subtitle"),
                15.5f, TextAlignmentOptions.MidlineLeft, InkMuted, bold: false, autoSizeMin: 12.5f);
            sub.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            var bands = content != null && content.difficulty != null && content.difficulty.bands != null && content.difficulty.bands.Length > 0
                ? content.difficulty.bands
                : new[]
                {
                    new DifficultyBand(1, 20, DungeonDifficulty.EASY, new Vector2(15, 55), new Vector2(2, 8)),
                    new DifficultyBand(21, 50, DungeonDifficulty.HARD, new Vector2(57, 160), new Vector2(8, 18)),
                    new DifficultyBand(51, 80, DungeonDifficulty.VERY_HARD, new Vector2(164, 350), new Vector2(18, 32)),
                    new DifficultyBand(81, 100, DungeonDifficulty.NIGHTMARE, new Vector2(357, 750), new Vector2(33, 65))
                };

            int[] sampleFloors = { 10, 35, 65, 95 };
            for (int i = 0; i < Mathf.Min(4, bands.Length); i++)
            {
                var b = bands[i];
                int milestone = MilestoneFloors[Mathf.Clamp(i, 0, MilestoneFloors.Length - 1)];
                int sampleFloor = sampleFloors[Mathf.Clamp(i, 0, sampleFloors.Length - 1)];
                BuildTierGuideCard(parent, b, sampleFloor, milestone, content, data, i % 2 == 0);
            }
        }

        private void BuildTierGuideCard(
            Transform parent,
            DifficultyBand band,
            int sampleFloor,
            int milestoneFloor,
            DungeonContent content,
            DungeonSaveData data,
            bool evenRow)
        {
            var card = MenuThemeFactory.CreateUIObject($"TierCard_{band.difficulty}", parent);
            card.gameObject.AddComponent<LayoutElement>().preferredHeight = 98f;
            var cardBg = ApplyCozyFrame(card.gameObject, shopSprites?.cozySubPanel9Slice, evenRow ? RowEvenBg : RowOddBg, addShadow: false);
            if (shopSprites?.cozySubPanel9Slice != null && !evenRow)
                cardBg.color = new Color(0.97f, 0.94f, 0.89f, 1f);

            var h = card.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(14, 14, 8, 8);
            h.spacing = 12f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;

            // Left vertical difficulty stripe
            var stripe = MenuThemeFactory.CreateUIObject("AccentBar", card);
            var stLe = stripe.gameObject.AddComponent<LayoutElement>();
            stLe.preferredWidth = 8f;
            stLe.preferredHeight = 78f;
            var stImg = stripe.gameObject.AddComponent<Image>();
            stImg.color = GetDifficultyColor(band.difficulty);
            stImg.raycastTarget = false;

            // Middle text column
            var mid = MenuThemeFactory.CreateUIObject("BandInfo", card);
            var midLe = mid.gameObject.AddComponent<LayoutElement>();
            midLe.flexibleWidth = 1f;
            midLe.preferredHeight = 80f;
            var mv = mid.gameObject.AddComponent<VerticalLayoutGroup>();
            mv.spacing = 3f;
            mv.childAlignment = TextAnchor.MiddleLeft;
            mv.childControlWidth = true;
            mv.childControlHeight = true;
            mv.childForceExpandWidth = true;
            mv.childForceExpandHeight = false;

            // Row 1: Floor range + Difficulty pill + Claimed indicator
            var topRow = MenuThemeFactory.CreateUIObject("BandTopRow", mid);
            topRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;
            var th = topRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            th.spacing = 10f;
            th.childAlignment = TextAnchor.MiddleLeft;
            th.childControlWidth = false;
            th.childControlHeight = true;

            var rangeTxt = CreateLabel("Range", topRow, LocalizationManager.Format("dungeon.guide_band_title", band.first, band.last),
                19.5f, TextAlignmentOptions.MidlineLeft, InkDark, bold: true, autoSizeMin: 14f);
            rangeTxt.rectTransform.sizeDelta = new Vector2(188f, 28f);
            rangeTxt.gameObject.AddComponent<LayoutElement>().preferredWidth = 188f;

            CreateDifficultyPill(topRow, band.difficulty, 124f, 24f);

            bool claimed = data != null && data.chests != null && data.chests.Exists(c => c.floor == milestoneFloor && c.claimed);
            if (claimed)
            {
                var claimLbl = CreateLabel("ClaimedTag", topRow, $"[{LocalizationManager.Get("dungeon.guide_claimed")}]",
                    14.5f, TextAlignmentOptions.MidlineLeft, TierEasyColor, bold: true);
                claimLbl.gameObject.AddComponent<LayoutElement>().preferredWidth = 104f;
            }

            // Row 2: Enemy HP/DMG + Min Pickaxe
            var mineBand = GetMiningBand(content, sampleFloor);
            string minPick = mineBand != null ? GetTierName(mineBand.minimumPickaxe) : GetTierName(EquipmentTier.Wood);
            var statsTxt = CreateLabel("BandStats", mid,
                LocalizationManager.Format("dungeon.guide_stats",
                    Mathf.RoundToInt(band.health.x), Mathf.RoundToInt(band.health.y),
                    Mathf.RoundToInt(band.damage.x), Mathf.RoundToInt(band.damage.y),
                    minPick),
                15.5f, TextAlignmentOptions.MidlineLeft, InkMuted, bold: false, autoSizeMin: 12.5f);
            statsTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            // Row 3: Milestone chest reward summary
            var moneyRange = DungeonContent.MoneyRange(milestoneFloor);
            WeaponData rewardSword = null;
            try { rewardSword = content?.Reward(milestoneFloor); } catch { /* safe fallback */ }
            string swordName = rewardSword != null ? GameText.Format(rewardSword.itemName) : "Kiếm Hầm Mỏ";
            var rewardTxt = CreateLabel("BandReward", mid,
                LocalizationManager.Format("dungeon.guide_reward", milestoneFloor, moneyRange.x, moneyRange.y, swordName),
                15.5f, TextAlignmentOptions.MidlineLeft, InkGold, bold: true, autoSizeMin: 12.5f);
            rewardTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            // Right: 3 visual preview slots (Ore, Enemy, Milestone Sword)
            var iconsRow = MenuThemeFactory.CreateUIObject("BandIcons", card);
            var irLe = iconsRow.gameObject.AddComponent<LayoutElement>();
            irLe.preferredWidth = 178f;
            irLe.preferredHeight = 60f;
            var ih = iconsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            ih.spacing = 6f;
            ih.childAlignment = TextAnchor.MiddleRight;
            ih.childControlWidth = false;
            ih.childControlHeight = false;

            Sprite oreSprite = mineBand?.ore?.icon ?? mineBand?.nodeSprite ?? content?.ore;
            Sprite enemySprite = GetSignatureEnemySprite(content, band.first);
            Sprite swordSprite = rewardSword?.icon ?? menuSprites?.skillCombat;

            BuildGearSlot(iconsRow, oreSprite, oreSprite != null, "", 54f);
            BuildGearSlot(iconsRow, enemySprite, enemySprite != null, "", 54f);
            BuildGearSlot(iconsRow, swordSprite, swordSprite != null, "", 54f);
        }

        // =====================================================================
        // 2. STANDALONE IN-DUNGEON ELEVATOR WINDOW
        // =====================================================================

        private void BuildStandaloneElevatorWindow()
        {
            var win = MenuThemeFactory.CreateUIObject("StandaloneElevatorWindow", contentHost);
            win.anchorMin = win.anchorMax = win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(840f, 510f);
            var bg = ApplyCozyFrame(win.gameObject, shopSprites?.cozyWindowFrame9Slice, BgCream, addShadow: true);
            bg.raycastTarget = true;
            win.gameObject.AddComponent<CanvasGroup>();
            win.gameObject.AddComponent<CozyPanelAnimator>();

            var closeBtn = ShopButtonWidget.Create(
                win, "CloseElevatorBtn", "×", ShopButtonKind.Close,
                new Vector2(42f, 42f), shopSprites, () => onCloseRequested?.Invoke(), fontSize: 22f);
            var closeRt = closeBtn.RectTransform;
            closeRt.anchorMin = closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(0f, 1f);
            closeRt.anchoredPosition = new Vector2(10f, 0f);

            var inner = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("Inner", win), 24f, 22f);
            BuildElevatorTabBody(inner, fromEntrance: false);
        }

        // =====================================================================
        // 3. EXIT LADDER WINDOW (Inside Dungeon)
        // =====================================================================

        private void BuildLadderWindow()
        {
            var content = GetContent();
            int currentFloor = DungeonManager.Instance != null && DungeonManager.Instance.Data != null
                ? DungeonManager.Instance.Data.floor
                : (player?.Data?.currentFloor ?? 1);
            var diff = EvaluateDifficulty(content, currentFloor);
            bool canAscend = currentFloor > 1;

            var win = MenuThemeFactory.CreateUIObject("LadderWindow", contentHost);
            win.anchorMin = win.anchorMax = win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(640f, canAscend ? 462f : 396f);
            var bg = ApplyCozyFrame(win.gameObject, shopSprites?.cozyWindowFrame9Slice, BgCream, addShadow: true);
            bg.raycastTarget = true;
            win.gameObject.AddComponent<CanvasGroup>();
            win.gameObject.AddComponent<CozyPanelAnimator>();

            var closeBtn = ShopButtonWidget.Create(
                win, "CloseLadderBtn", "×", ShopButtonKind.Close,
                new Vector2(42f, 42f), shopSprites, () => onCloseRequested?.Invoke(), fontSize: 22f);
            var closeRt = closeBtn.RectTransform;
            closeRt.anchorMin = closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(0f, 1f);
            closeRt.anchoredPosition = new Vector2(10f, 0f);

            var inner = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("Inner", win), 28f, 24f);
            var v = inner.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 14f;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            // Header with stairs icon
            var head = MenuThemeFactory.CreateUIObject("LadderHeader", inner);
            head.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
            var hh = head.gameObject.AddComponent<HorizontalLayoutGroup>();
            hh.spacing = 14f;
            hh.childAlignment = TextAnchor.MiddleCenter;
            hh.childControlWidth = false;
            hh.childControlHeight = false;

            BuildGearSlot(head, content?.stairs ?? menuSprites?.skillMining, true, "", 58f);

            var headTxtCol = MenuThemeFactory.CreateUIObject("HeadTexts", head);
            headTxtCol.sizeDelta = new Vector2(400f, 60f);
            var hv = headTxtCol.gameObject.AddComponent<VerticalLayoutGroup>();
            hv.spacing = 4f;
            hv.childAlignment = TextAnchor.MiddleLeft;
            hv.childControlWidth = true;
            hv.childControlHeight = true;
            hv.childForceExpandWidth = true;
            hv.childForceExpandHeight = false;

            var title = CreateLabel("Title", headTxtCol, LocalizationManager.Get("dungeon.ladder_title"),
                26f, TextAlignmentOptions.MidlineLeft, InkDark, bold: true);
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;

            var sub = CreateLabel("Subtitle", headTxtCol,
                LocalizationManager.Format("dungeon.ladder_subtitle", currentFloor, GetDifficultyLabel(diff)),
                17f, TextAlignmentOptions.MidlineLeft, InkGold, bold: true);
            sub.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            // Info inset card
            var infoCard = MenuThemeFactory.CreateUIObject("LadderInfoCard", inner);
            infoCard.gameObject.AddComponent<LayoutElement>().preferredHeight = 82f;
            ApplyCozyFrame(infoCard.gameObject, shopSprites?.cozySubPanel9Slice, PanelCream, addShadow: false);
            var infoTxt = CreateLabel("InfoDesc", infoCard, LocalizationManager.Get("dungeon.ladder_desc"),
                17.5f, TextAlignmentOptions.Center, InkMuted, bold: false);
            MenuThemeFactory.StretchFull(infoTxt.rectTransform, 18f, 10f);

            // Buttons stack
            var btnStack = MenuThemeFactory.CreateUIObject("LadderButtons", inner);
            btnStack.gameObject.AddComponent<LayoutElement>().preferredHeight = canAscend ? 210f : 144f;
            var bv = btnStack.gameObject.AddComponent<VerticalLayoutGroup>();
            bv.spacing = 12f;
            bv.childAlignment = TextAnchor.MiddleCenter;
            bv.childControlWidth = false;
            bv.childControlHeight = false;

            if (canAscend)
            {
                ShopButtonWidget.Create(
                    btnStack, "BtnAscendFloor",
                    LocalizationManager.Format("dungeon.ladder_ascend", currentFloor - 1),
                    ShopButtonKind.Quantity, new Vector2(460f, 56f), shopSprites,
                    () =>
                    {
                        UIAudioController.PlayConfirm();
                        Close(playAudio: false);
                        DungeonManager.Instance?.Ascend();
                    }, fontSize: 20f, bold: true);
            }

            ShopButtonWidget.Create(
                btnStack, "BtnExitMine",
                LocalizationManager.Get("dungeon.ladder_exit"),
                ShopButtonKind.Primary, new Vector2(460f, 58f), shopSprites,
                () =>
                {
                    UIAudioController.PlayConfirm();
                    if (DungeonManager.Instance != null) DungeonManager.Instance.Exit();
                    else onCloseRequested?.Invoke();
                }, fontSize: 21f, bold: true);

            ShopButtonWidget.Create(
                btnStack, "BtnStayMine",
                LocalizationManager.Get("dungeon.ladder_stay"),
                ShopButtonKind.Secondary, new Vector2(300f, 48f), shopSprites,
                () => onCloseRequested?.Invoke(), fontSize: 18.5f, bold: true);
        }

        // =====================================================================
        // 4. TREASURE REWARD WINDOW (Red Sanctuary Chest)
        // =====================================================================

        private void BuildRewardWindow(string message, Sprite icon)
        {
            var content = GetContent();

            var win = MenuThemeFactory.CreateUIObject("TreasureRewardWindow", contentHost);
            win.anchorMin = win.anchorMax = win.pivot = new Vector2(0.5f, 0.5f);
            win.sizeDelta = new Vector2(660f, 486f);
            var bg = ApplyCozyFrame(win.gameObject, shopSprites?.cozyWindowFrame9Slice, BgCream, addShadow: true);
            bg.raycastTarget = true;
            win.gameObject.AddComponent<CanvasGroup>();
            win.gameObject.AddComponent<CozyPanelAnimator>();

            var closeBtn = ShopButtonWidget.Create(
                win, "CloseRewardBtn", "×", ShopButtonKind.Close,
                new Vector2(42f, 42f), shopSprites, () => onCloseRequested?.Invoke(), fontSize: 22f);
            var closeRt = closeBtn.RectTransform;
            closeRt.anchorMin = closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(0f, 1f);
            closeRt.anchoredPosition = new Vector2(10f, 0f);

            var inner = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("Inner", win), 28f, 24f);
            var v = inner.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 14f;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            // Golden Title Banner flanked by gold stars
            var titleRow = MenuThemeFactory.CreateUIObject("RewardTitleRow", inner);
            titleRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 42f;
            var th = titleRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            th.spacing = 12f;
            th.childAlignment = TextAnchor.MiddleCenter;
            th.childControlWidth = false;
            th.childControlHeight = false;

            Sprite starSprite = shopSprites?.goldStar ?? menuSprites?.goldStar;
            AddIcon(titleRow, starSprite, 28f);
            var titleTxt = CreateLabel("RewardTitle", titleRow, LocalizationManager.Get("dungeon.reward_title"),
                28f, TextAlignmentOptions.Center, InkGold, bold: true);
            var titleLe = titleTxt.gameObject.AddComponent<LayoutElement>();
            titleLe.preferredWidth = 370f;
            titleLe.preferredHeight = 40f;
            titleTxt.rectTransform.sizeDelta = new Vector2(370f, 40f);
            AddIcon(titleRow, starSprite, 28f);

            var subTxt = CreateLabel("RewardSub", inner, LocalizationManager.Get("dungeon.reward_subtitle"),
                16.5f, TextAlignmentOptions.Center, InkMuted, bold: false);
            subTxt.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            // Showcase row: Opened chest + Reward Weapon portrait
            var showcase = MenuThemeFactory.CreateUIObject("RewardShowcase", inner);
            showcase.gameObject.AddComponent<LayoutElement>().preferredHeight = 124f;
            var sh = showcase.gameObject.AddComponent<HorizontalLayoutGroup>();
            sh.spacing = 20f;
            sh.childAlignment = TextAnchor.MiddleCenter;
            sh.childControlWidth = false;
            sh.childControlHeight = false;

            Sprite openChest = content != null && content.chestFrames != null && content.chestFrames.Length > 0
                ? content.chestFrames[content.chestFrames.Length - 1]
                : null;
            if (openChest != null) BuildGearSlot(showcase, openChest, true, "", 96f);
            BuildRewardPortrait(showcase, icon ?? starSprite, 118f);
            if (shopSprites?.goldCoinIcon != null) BuildGearSlot(showcase, shopSprites.goldCoinIcon, true, "", 96f);

            // Reward breakdown card
            var msgCard = MenuThemeFactory.CreateUIObject("RewardDetailsCard", inner);
            msgCard.gameObject.AddComponent<LayoutElement>().preferredHeight = 128f;
            ApplyCozyFrame(msgCard.gameObject, shopSprites?.cozySubPanel9Slice, PanelCream, addShadow: false);

            string formattedMsg = string.IsNullOrWhiteSpace(message) ? "" : GameText.Format(message);
            var msgTxt = CreateLabel("RewardMessage", msgCard, formattedMsg,
                21f, TextAlignmentOptions.Center, InkDark, bold: true, autoSizeMin: 15f);
            msgTxt.lineSpacing = 6f;
            MenuThemeFactory.StretchFull(msgTxt.rectTransform, 18f, 12f);

            // Confirm button
            var btnRow = MenuThemeFactory.CreateUIObject("RewardBtnRow", inner);
            btnRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 60f;
            var bh = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            bh.childAlignment = TextAnchor.MiddleCenter;
            bh.childControlWidth = false;
            bh.childControlHeight = false;

            ShopButtonWidget.Create(
                btnRow, "BtnCollectReward",
                LocalizationManager.Get("dungeon.reward_btn_ok"),
                ShopButtonKind.Primary, new Vector2(300f, 56f), shopSprites,
                () => onCloseRequested?.Invoke(), fontSize: 21f, bold: true);
        }

        // =====================================================================
        // 5. DEATH / UNCONSCIOUS FALLBACK OVERLAY
        // =====================================================================

        private void BuildDeathOverlay(Transform parent)
        {
            var backdrop = MenuThemeFactory.CreateDimBackdrop("DungeonDeathOverlay", parent, new Color(0.05f, 0.02f, 0.03f, 0.90f));
            deathRoot = backdrop.gameObject;

            var card = MenuThemeFactory.CreateUIObject("DeathCard", deathRoot.transform);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(680f, 320f);
            ApplyCozyFrame(card.gameObject, shopSprites?.cozyWindowFrame9Slice, BgCream, addShadow: true);

            var inner = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("Inner", card), 34f, 28f);
            var v = inner.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 14f;
            v.childAlignment = TextAnchor.MiddleCenter;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;

            deathTitleText = CreateLabel("DeathTitle", inner, LocalizationManager.Get("dungeon.death_title"),
                32f, TextAlignmentOptions.Center, new Color(0.68f, 0.16f, 0.14f, 1f), bold: true);
            deathTitleText.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;

            var bodyBox = MenuThemeFactory.CreateUIObject("DeathBodyBox", inner);
            bodyBox.gameObject.AddComponent<LayoutElement>().preferredHeight = 120f;
            ApplyCozyFrame(bodyBox.gameObject, shopSprites?.cozySubPanel9Slice, PanelCream, addShadow: false);

            deathBodyText = CreateLabel("DeathBody", bodyBox, LocalizationManager.Get("dungeon.death_body"),
                20f, TextAlignmentOptions.Center, InkDark, bold: false);
            deathBodyText.lineSpacing = 8f;
            MenuThemeFactory.StretchFull(deathBodyText.rectTransform, 18f, 12f);

            deathFooterText = CreateLabel("DeathFooter", inner, LocalizationManager.Get("dungeon.death_returning"),
                17.5f, TextAlignmentOptions.Center, InkMuted, bold: true);
            deathFooterText.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;

            deathRoot.SetActive(false);
        }

        private void RefreshDeathText()
        {
            if (deathTitleText != null) deathTitleText.text = LocalizationManager.Get("dungeon.death_title");
            if (deathBodyText != null) deathBodyText.text = LocalizationManager.Get("dungeon.death_body");
            if (deathFooterText != null) deathFooterText.text = LocalizationManager.Get("dungeon.death_returning");
        }

        // =====================================================================
        // HELPER WIDGET BUILDERS
        // =====================================================================

        private void EnterFloorFromMenu(int floor)
        {
            UIAudioController.PlayConfirm();
            DungeonEntrance.Enter(floor);
        }

        private void BuildGearSlot(Transform parent, Sprite sprite, bool active, string badge, float size)
        {
            var slot = MenuThemeFactory.CreateUIObject("GearSlot", parent);
            slot.sizeDelta = new Vector2(size, size);
            var le = slot.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = size;
            le.preferredHeight = size;

            var bg = ApplyCozyFrame(slot.gameObject, shopSprites?.cozySlotNormal ?? menuSprites?.itemSlotNormal, PanelCream, addShadow: false);
            bg.raycastTarget = false;

            var iconRt = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("Icon", slot), 10f, 10f);
            var iconImg = iconRt.gameObject.AddComponent<Image>();
            iconImg.sprite = sprite;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            iconImg.enabled = sprite != null;
            iconImg.color = active ? Color.white : new Color(0.55f, 0.50f, 0.45f, 0.38f);

            if (!string.IsNullOrEmpty(badge))
            {
                var qty = CreateLabel("Badge", slot, badge, 17f, TextAlignmentOptions.BottomRight, Color.white, bold: true);
                qty.textWrappingMode = TextWrappingModes.NoWrap;
                StardewInventorySlotUI.ApplyCrispQuantityStyle(qty);
                var qrt = qty.rectTransform;
                qrt.anchorMin = Vector2.zero;
                qrt.anchorMax = Vector2.one;
                qrt.offsetMin = new Vector2(4f, 3f);
                qrt.offsetMax = new Vector2(-5f, -3f);
            }
        }

        private void BuildRewardPortrait(Transform parent, Sprite sprite, float size)
        {
            var frame = MenuThemeFactory.CreateUIObject("RewardSwordFrame", parent);
            frame.sizeDelta = new Vector2(size, size);
            var le = frame.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = size;
            le.preferredHeight = size;

            ApplyCozyFrame(frame.gameObject, shopSprites?.cozyPortraitFrame9Slice ?? shopSprites?.cozySlotSelected, PanelCream, addShadow: true);
            var iconRt = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("Icon", frame), 16f, 16f);
            var img = iconRt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.enabled = sprite != null;
        }

        private void CreateDifficultyPill(Transform parent, DungeonDifficulty diff, float width, float height)
        {
            var pill = MenuThemeFactory.CreateUIObject("DiffPill", parent);
            var le = pill.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;

            var img = pill.gameObject.AddComponent<Image>();
            img.color = GetDifficultyColor(diff);
            img.raycastTarget = false;

            var txt = CreateLabel("DiffLabel", pill, GetDifficultyLabel(diff).ToUpperInvariant(),
                13.5f, TextAlignmentOptions.Center, Color.white, bold: true, autoSizeMin: 11f);
            MenuThemeFactory.StretchFull(txt.rectTransform, 6f, 1f);
        }

        private void BuildTierLegendPill(Transform parent, string floorRange, DungeonDifficulty diff)
        {
            var pill = MenuThemeFactory.CreateUIObject($"Legend_{diff}", parent);
            pill.sizeDelta = new Vector2(186f, 32f);
            var le = pill.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 186f;
            le.preferredHeight = 32f;

            ApplyCozyFrame(pill.gameObject, shopSprites?.cozySubPanel9Slice, PanelCream, addShadow: false);

            var h = pill.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(10, 10, 4, 4);
            h.spacing = 7f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;

            var dot = MenuThemeFactory.CreateUIObject("Dot", pill);
            var dotLe = dot.gameObject.AddComponent<LayoutElement>();
            dotLe.preferredWidth = 14f;
            dotLe.preferredHeight = 14f;
            var dImg = dot.gameObject.AddComponent<Image>();
            dImg.color = GetDifficultyColor(diff);
            dImg.raycastTarget = false;

            var lbl = CreateLabel("LegendTxt", pill, $"{floorRange}  {GetDifficultyLabel(diff)}",
                13.5f, TextAlignmentOptions.MidlineLeft, InkDark, bold: true, autoSizeMin: 10f);
            var lLe = lbl.gameObject.AddComponent<LayoutElement>();
            lLe.flexibleWidth = 1f;
            lLe.preferredHeight = 24f;
        }

        private static void AttachIconToButton(ShopButtonWidget btn, Sprite icon, float iconSize)
        {
            if (btn == null || icon == null) return;
            var iRt = MenuThemeFactory.CreateUIObject("BtnIcon", btn.RectTransform);
            iRt.anchorMin = iRt.anchorMax = new Vector2(0f, 0.5f);
            iRt.pivot = new Vector2(0f, 0.5f);
            iRt.anchoredPosition = new Vector2(18f, 1f);
            iRt.sizeDelta = new Vector2(iconSize, iconSize);
            var img = iRt.gameObject.AddComponent<Image>();
            img.sprite = icon;
            img.preserveAspect = true;
            img.raycastTarget = false;

            // Keep centered label optically symmetric and guaranteed never to overlap the left icon
            if (btn.Label != null)
            {
                float safePad = iconSize + 18f;
                btn.Label.margin = new Vector4(safePad, 0f, safePad * 0.55f, 0f);
                btn.Label.enableAutoSizing = true;
                btn.Label.fontSizeMin = 12f;
                btn.Label.fontSizeMax = btn.Label.fontSize;
            }
        }

        private static void AddIcon(Transform parent, Sprite sprite, float size)
        {
            if (sprite == null) return;
            var rt = MenuThemeFactory.CreateUIObject("Icon", parent);
            rt.sizeDelta = new Vector2(size, size);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = size;
            le.preferredHeight = size;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }

        private static TextMeshProUGUI CreateLabel(
            string name,
            Transform parent,
            string text,
            float fontSize,
            TextAlignmentOptions align,
            Color color,
            bool bold,
            float autoSizeMin = 0f)
        {
            var tmp = MenuThemeFactory.CreateText(name, parent, text, fontSize, align, color);
            tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            if (autoSizeMin > 0f)
            {
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = autoSizeMin;
                tmp.fontSizeMax = fontSize;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.overflowMode = TextOverflowModes.Ellipsis;
            }
            return tmp;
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

            if (addShadow && go.GetComponent<Shadow>() == null)
            {
                var sh = go.AddComponent<Shadow>();
                sh.effectColor = new Color(0.08f, 0.04f, 0.02f, 0.42f);
                sh.effectDistance = new Vector2(4f, -4f);
            }
            return img;
        }

        private void ClearContent()
        {
            if (contentHost == null) return;
            ClearChildrenImmediateSafe(contentHost);
        }

        private static void ClearChildrenImmediateSafe(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i);
                child.gameObject.SetActive(false);
                child.SetParent(null, false);
                if (Application.isPlaying) Destroy(child.gameObject);
                else DestroyImmediate(child.gameObject);
            }
        }

        private void RefreshSpriteCatalogs()
        {
            if (shopSprites == null) shopSprites = StardewShopSprites.Load();
            if (menuSprites == null) menuSprites = StardewMenuSprites.Load();
        }

        // =====================================================================
        // DATA QUERIES (100% Null-Safe)
        // =====================================================================

        private DungeonContent GetContent()
        {
            if (player != null && player.content != null) return player.content;
            if (DungeonManager.Instance != null && DungeonManager.Instance.content != null) return DungeonManager.Instance.content;
            return Resources.Load<DungeonContent>("DungeonContent");
        }

        private static int CountUnlockedElevatorStops(DungeonSaveData data)
        {
            if (data == null) return 1;
            int count = 0;
            foreach (int f in ElevatorFloors)
                if (data.CanElevate(f)) count++;
            return Mathf.Max(1, count);
        }

        private static int GetHighestUnlockedElevator(DungeonSaveData data)
        {
            if (data == null) return 1;
            int best = 1;
            foreach (int f in ElevatorFloors)
                if (data.CanElevate(f) && f > best) best = f;
            return best;
        }

        private static int CountClaimedChests(DungeonSaveData data)
        {
            if (data == null || data.chests == null) return 0;
            int count = 0;
            foreach (var c in data.chests)
                if (c != null && c.claimed) count++;
            return count;
        }

        private void FindPlayerReadyGear(out ItemData bestSword, out ItemData bestPickaxe, out int carrotCount)
        {
            bestSword = null;
            bestPickaxe = null;
            carrotCount = 0;

            var inv = player != null ? player.Inventory : null;
            var content = GetContent();
            if (inv == null) return;

            int bestSwordDmg = -1;
            int bestPickTier = -1;
            var items = inv.GetItems();
            if (items == null) return;

            for (int i = 0; i < items.Count; i++)
            {
                var stack = items[i];
                if (stack == null || stack.item == null || stack.quantity <= 0) continue;
                var item = stack.item;

                if (item is WeaponData weapon)
                {
                    if (weapon.EffectiveDamage > bestSwordDmg)
                    {
                        bestSwordDmg = weapon.EffectiveDamage;
                        bestSword = weapon;
                    }
                }
                else if (item.toolType == ToolType.Pickaxe || (item.equipment != null && item.equipment.kind == EquipmentKind.Pickaxe))
                {
                    int tier = item.equipment != null ? (int)item.equipment.tier : 0;
                    if (tier > bestPickTier)
                    {
                        bestPickTier = tier;
                        bestPickaxe = item;
                    }
                }

                if (content != null && content.ration != null && item == content.ration)
                {
                    carrotCount += stack.quantity;
                }
            }
        }

        private static EquipmentMiningBand GetMiningBand(DungeonContent content, int floor)
        {
            var db = content?.equipment ?? Resources.Load<ToolUpgradeDatabase>("ToolUpgradeDatabase");
            return db != null ? db.MiningAt(Mathf.Clamp(floor, 1, 100)) : null;
        }

        private static Sprite GetSignatureEnemySprite(DungeonContent content, int floor)
        {
            if (content == null || content.enemies == null || content.enemies.Length == 0) return null;
            EnemyDefinition best = null;
            foreach (var e in content.enemies)
            {
                if (e == null || e.frames == null || e.frames.Length == 0) continue;
                if (e.firstFloor <= floor && (best == null || e.firstFloor >= best.firstFloor))
                    best = e;
            }
            if (best == null) best = content.enemies[0];
            return best != null && best.frames != null && best.frames.Length > 0 ? best.frames[0] : null;
        }

        public static DungeonDifficulty EvaluateDifficulty(DungeonContent content, int floor)
        {
            int clamped = Mathf.Clamp(floor, 1, 100);
            if (content != null && content.difficulty != null)
            {
                try { return content.difficulty.Evaluate(clamped).difficulty; }
                catch { /* fall through */ }
            }
            if (clamped <= 20) return DungeonDifficulty.EASY;
            if (clamped <= 50) return DungeonDifficulty.HARD;
            if (clamped <= 80) return DungeonDifficulty.VERY_HARD;
            return DungeonDifficulty.NIGHTMARE;
        }

        public static string GetDifficultyLabel(DungeonDifficulty diff) => diff switch
        {
            DungeonDifficulty.EASY => LocalizationManager.Get("dungeon.diff_easy"),
            DungeonDifficulty.HARD => LocalizationManager.Get("dungeon.diff_hard"),
            DungeonDifficulty.VERY_HARD => LocalizationManager.Get("dungeon.diff_very_hard"),
            DungeonDifficulty.NIGHTMARE => LocalizationManager.Get("dungeon.diff_nightmare"),
            _ => LocalizationManager.Get("dungeon.diff_easy")
        };

        public static Color GetDifficultyColor(DungeonDifficulty diff) => diff switch
        {
            DungeonDifficulty.EASY => TierEasyColor,
            DungeonDifficulty.HARD => TierHardColor,
            DungeonDifficulty.VERY_HARD => TierVeryHardColor,
            DungeonDifficulty.NIGHTMARE => TierNightmareColor,
            _ => TierEasyColor
        };

        private static string GetTierName(EquipmentTier tier) => tier switch
        {
            EquipmentTier.Wood => LocalizationManager.Get("dungeon.tier_wood"),
            EquipmentTier.Copper => LocalizationManager.Get("dungeon.tier_copper"),
            EquipmentTier.Silver => LocalizationManager.Get("dungeon.tier_silver"),
            EquipmentTier.Gold => LocalizationManager.Get("dungeon.tier_gold"),
            EquipmentTier.Diamond => LocalizationManager.Get("dungeon.tier_diamond"),
            EquipmentTier.Crimson => LocalizationManager.Get("dungeon.tier_crimson"),
            _ => LocalizationManager.Get("dungeon.tier_wood")
        };
    }
}
