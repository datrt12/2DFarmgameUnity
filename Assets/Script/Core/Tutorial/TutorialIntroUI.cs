// ============================================================================
// [CHỨC NĂNG]: Giao diện Hướng dẫn Tân thủ (Cozy Harvest / Stardew Style)
// [MODULE]:    Assets/Script/Core/Tutorial/
// [MÔ TẢ]:     Bố cục thoáng đẹp, căn lề chuẩn khung gỗ 9-slice, thanh tiến độ riêng biệt,
//              không chèn ép chữ và tự thu gọn khi mở Bản đồ / Túi đồ.
// ============================================================================
using System;
using System.Collections.Generic;
using FarmGame.MenuSystem;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmGame.Tutorial
{
    public sealed class TutorialIntroUI : MonoBehaviour
    {
        private const float CardWidth = 780f;
        private const float CardHeightWithPickup = 228f;
        private const float CardHeightNoPickup = 186f;

        public bool IsCompletionModalOpen => completionModal != null && completionModal.activeSelf;
        public bool IsSkipDialogOpen => skipDialog != null && skipDialog.IsOpen;

        private Canvas canvas;
        private RectTransform cardShadow;
        private RectTransform cardRoot;
        private RectTransform collapsedPill;
        private TextMeshProUGUI collapsedPillText;

        private TextMeshProUGUI stepBadgeText;
        private TextMeshProUGUI titleText;
        private TextMeshProUGUI bodyText;
        private TextMeshProUGUI checklistText;
        private TextMeshProUGUI pickupPromptText;
        private GameObject pickupBanner;
        private Image pickupIconImage;
        private readonly Image[] progressSegments = new Image[TutorialConstants.TotalSteps];

        private GameObject completionModal;
        private TextMeshProUGUI completionSummaryText;
        private ConfirmationDialog skipDialog;

        private Action onSkipRequested;
        private Action onContinueFarmRequested;
        private Action onReplayRequested;

        public void Initialize(Action skipCallback, Action continueFarmCallback, Action replayCallback)
        {
            onSkipRequested = skipCallback;
            onContinueFarmRequested = continueFarmCallback;
            onReplayRequested = replayCallback;
            BuildUI();
        }

        private void BuildUI()
        {
            canvas = MenuThemeFactory.CreateOverlayCanvas("TutorialIntroCanvas", 90, transform);
            var root = canvas.transform;
            var cfg = GameFlowConfig.Load();

            // 1. Soft Drop Shadow behind wooden card
            var shadowImg = MenuThemeFactory.CreatePanel("TutorialCardShadow", root, cfg != null ? cfg.panel : null,
                new Color(0.08f, 0.03f, 0.01f, 0.42f), 0.30f);
            cardShadow = shadowImg.rectTransform;
            cardShadow.anchorMin = new Vector2(0.5f, 1f);
            cardShadow.anchorMax = new Vector2(0.5f, 1f);
            cardShadow.pivot = new Vector2(0.5f, 1f);
            cardShadow.anchoredPosition = new Vector2(4f, -20f);
            cardShadow.sizeDelta = new Vector2(CardWidth, CardHeightNoPickup);
            shadowImg.raycastTarget = false;

            // 2. Main Top-Center Cozy Wooden Guide Card (generous outer margin around 9-slice border)
            var cardImg = MenuThemeFactory.CreatePanel("TutorialGuideCard", root, cfg != null ? cfg.panel : null, Color.white, 0.25f);
            cardRoot = cardImg.rectTransform;
            cardRoot.anchorMin = new Vector2(0.5f, 1f);
            cardRoot.anchorMax = new Vector2(0.5f, 1f);
            cardRoot.pivot = new Vector2(0.5f, 1f);
            cardRoot.anchoredPosition = new Vector2(0f, -14f);
            cardRoot.sizeDelta = new Vector2(CardWidth, CardHeightNoPickup);
            cardImg.raycastTarget = true;

            var cardLayout = cardImg.gameObject.AddComponent<VerticalLayoutGroup>();
            cardLayout.padding = new RectOffset(28, 28, 18, 18);
            cardLayout.spacing = 8f;
            cardLayout.childAlignment = TextAnchor.UpperCenter;
            cardLayout.childControlWidth = true;
            cardLayout.childControlHeight = true;
            cardLayout.childForceExpandWidth = true;
            cardLayout.childForceExpandHeight = false;

            // --- ROW 1: Header (Step Pill + Fixed Star Icon + Title + Skip Button) ---
            var headerRow = MenuThemeFactory.CreateUIObject("HeaderRow", cardRoot);
            var headerLe = headerRow.gameObject.AddComponent<LayoutElement>();
            headerLe.minHeight = 36f;
            headerLe.preferredHeight = 36f;
            var hh = headerRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hh.spacing = 10f;
            hh.childAlignment = TextAnchor.MiddleLeft;
            hh.childControlWidth = true;
            hh.childControlHeight = true;
            hh.childForceExpandWidth = false;
            hh.childForceExpandHeight = false;

            // Dark warm walnut Step Pill
            var badgeImg = MenuThemeFactory.CreatePanel("StepBadge", headerRow, cfg != null ? cfg.inset : null,
                new Color(0.40f, 0.23f, 0.11f, 1f), 0.45f);
            var badgeLe = badgeImg.gameObject.AddComponent<LayoutElement>();
            badgeLe.minWidth = 116f;
            badgeLe.preferredWidth = 116f;
            badgeLe.minHeight = 34f;
            badgeLe.preferredHeight = 34f;

            stepBadgeText = MenuThemeFactory.CreateText("StepBadgeText", badgeImg.rectTransform, "BƯỚC 1 / 8", 16f,
                TextAlignmentOptions.Center, new Color(1.00f, 0.94f, 0.78f, 1f));
            stepBadgeText.fontStyle = FontStyles.Bold;
            stepBadgeText.textWrappingMode = TextWrappingModes.NoWrap;
            MenuThemeFactory.StretchFull(stepBadgeText.rectTransform, 8f, 2f);

            // Fixed-size Star Icon (never stretches vertically or horizontally)
            if (cfg != null && cfg.logoStarIcon != null)
            {
                var starWrap = MenuThemeFactory.CreateUIObject("StarIconWrap", headerRow);
                var starLe = starWrap.gameObject.AddComponent<LayoutElement>();
                starLe.minWidth = 26f;
                starLe.preferredWidth = 26f;
                starLe.minHeight = 26f;
                starLe.preferredHeight = 26f;

                var starRt = MenuThemeFactory.CreateUIObject("StarIcon", starWrap);
                MenuThemeFactory.StretchFull(starRt);
                var starImg = starRt.gameObject.AddComponent<Image>();
                starImg.sprite = cfg.logoStarIcon;
                starImg.preserveAspect = true;
                starImg.raycastTarget = false;
            }

            // Bold Step Title
            titleText = MenuThemeFactory.CreateText("StepTitle", headerRow, "Hướng dẫn Di chuyển", 22f,
                TextAlignmentOptions.MidlineLeft, new Color(0.24f, 0.13f, 0.06f, 1f));
            titleText.fontStyle = FontStyles.Bold;
            titleText.textWrappingMode = TextWrappingModes.NoWrap;
            titleText.enableAutoSizing = true;
            titleText.fontSizeMin = 17f;
            titleText.fontSizeMax = 22f;
            var titleLe = titleText.gameObject.AddComponent<LayoutElement>();
            titleLe.flexibleWidth = 1f;
            titleLe.minHeight = 34f;
            titleLe.preferredHeight = 34f;

            var skipBtn = MenuThemeFactory.CreateButton("SkipBtn", headerRow, null, "Bỏ qua", HandleSkipClicked,
                CozyButtonStyle.Wood, 16f, new Vector2(96f, 34f));
            var skipLe = skipBtn.gameObject.AddComponent<LayoutElement>();
            skipLe.minWidth = 96f;
            skipLe.preferredWidth = 96f;
            skipLe.minHeight = 34f;
            skipLe.preferredHeight = 34f;

            // --- ROW 2: Dedicated 8-Segment Horizontal Progress Bar ---
            var progressRow = MenuThemeFactory.CreateUIObject("ProgressRow", cardRoot);
            var progLe = progressRow.gameObject.AddComponent<LayoutElement>();
            progLe.minHeight = 10f;
            progLe.preferredHeight = 10f;
            var prh = progressRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            prh.spacing = 6f;
            prh.padding = new RectOffset(2, 2, 1, 1);
            prh.childAlignment = TextAnchor.MiddleCenter;
            prh.childControlWidth = true;
            prh.childControlHeight = true;
            prh.childForceExpandWidth = true;
            prh.childForceExpandHeight = true;

            for (int i = 0; i < TutorialConstants.TotalSteps; i++)
            {
                var segRt = MenuThemeFactory.CreateUIObject($"Seg_{i + 1}", progressRow);
                var segImg = segRt.gameObject.AddComponent<Image>();
                segImg.color = new Color(0.76f, 0.66f, 0.52f, 0.72f);
                segImg.raycastTarget = false;
                progressSegments[i] = segImg;
            }

            // --- ROW 3: Spacious Cream Parchment Body Card ---
            var bodyInset = MenuThemeFactory.CreatePanel("BodyInset", cardRoot, cfg != null ? cfg.inset : null,
                new Color(0.99f, 0.96f, 0.89f, 1f), 0.40f);
            var bodyLe = bodyInset.gameObject.AddComponent<LayoutElement>();
            bodyLe.minHeight = 88f;
            bodyLe.preferredHeight = 88f;

            var bv = bodyInset.gameObject.AddComponent<VerticalLayoutGroup>();
            bv.padding = new RectOffset(18, 18, 10, 10);
            bv.spacing = 6f;
            bv.childControlWidth = true;
            bv.childControlHeight = true;
            bv.childForceExpandWidth = true;
            bv.childForceExpandHeight = false;

            bodyText = MenuThemeFactory.CreateText("BodyText", bodyInset.rectTransform, "", 18f,
                TextAlignmentOptions.TopLeft, new Color(0.24f, 0.14f, 0.08f, 1f));
            bodyText.richText = true;
            bodyText.lineSpacing = 3f;
            bodyText.enableAutoSizing = true;
            bodyText.fontSizeMin = 15f;
            bodyText.fontSizeMax = 18.5f;
            var bTextLe = bodyText.gameObject.AddComponent<LayoutElement>();
            bTextLe.minHeight = 40f;
            bTextLe.preferredHeight = 40f;

            // Subtle hairline divider inside card
            var innerSep = MenuThemeFactory.CreateUIObject("InnerDivider", bodyInset.rectTransform);
            var sepLe = innerSep.gameObject.AddComponent<LayoutElement>();
            sepLe.minHeight = 2f;
            sepLe.preferredHeight = 2f;
            var sepImg = innerSep.gameObject.AddComponent<Image>();
            sepImg.color = new Color(0.68f, 0.53f, 0.36f, 0.42f);
            sepImg.raycastTarget = false;

            checklistText = MenuThemeFactory.CreateText("ChecklistText", bodyInset.rectTransform, "", 16.5f,
                TextAlignmentOptions.MidlineLeft, new Color(0.32f, 0.21f, 0.12f, 1f));
            checklistText.richText = true;
            checklistText.textWrappingMode = TextWrappingModes.NoWrap;
            checklistText.enableAutoSizing = true;
            checklistText.fontSizeMin = 14f;
            checklistText.fontSizeMax = 17f;
            var chkLe = checklistText.gameObject.AddComponent<LayoutElement>();
            chkLe.minHeight = 22f;
            chkLe.preferredHeight = 22f;

            // --- ROW 4: Sunlit Golden Pickup Banner ---
            var pickupImg = MenuThemeFactory.CreatePanel("PickupBanner", cardRoot, cfg != null ? cfg.inset : null,
                new Color(1.00f, 0.90f, 0.56f, 1f), 0.45f);
            pickupBanner = pickupImg.gameObject;
            var pBannerLe = pickupBanner.AddComponent<LayoutElement>();
            pBannerLe.minHeight = 34f;
            pBannerLe.preferredHeight = 34f;
            var ph = pickupBanner.AddComponent<HorizontalLayoutGroup>();
            ph.padding = new RectOffset(16, 16, 4, 4);
            ph.spacing = 8f;
            ph.childAlignment = TextAnchor.MiddleCenter;
            ph.childControlWidth = true;
            ph.childControlHeight = true;
            ph.childForceExpandWidth = false;
            ph.childForceExpandHeight = false;

            if (cfg != null && cfg.logoSmallStarIcon != null)
            {
                var pIconRt = MenuThemeFactory.CreateUIObject("PickupIcon", pickupImg.rectTransform);
                var pIconLe = pIconRt.gameObject.AddComponent<LayoutElement>();
                pIconLe.minWidth = 20f;
                pIconLe.preferredWidth = 20f;
                pIconLe.minHeight = 20f;
                pIconLe.preferredHeight = 20f;
                pickupIconImage = pIconRt.gameObject.AddComponent<Image>();
                pickupIconImage.sprite = cfg.logoSmallStarIcon;
                pickupIconImage.preserveAspect = true;
                pickupIconImage.raycastTarget = false;
            }

            pickupPromptText = MenuThemeFactory.CreateText("PickupPromptText", pickupImg.rectTransform, "", 17f,
                TextAlignmentOptions.MidlineLeft, new Color(0.34f, 0.16f, 0.02f, 1f));
            pickupPromptText.fontStyle = FontStyles.Bold;
            pickupPromptText.textWrappingMode = TextWrappingModes.NoWrap;
            pickupPromptText.enableAutoSizing = true;
            pickupPromptText.fontSizeMin = 13.5f;
            pickupPromptText.fontSizeMax = 17f;
            var pTxtLe = pickupPromptText.gameObject.AddComponent<LayoutElement>();
            pTxtLe.flexibleWidth = 1f;
            pTxtLe.minHeight = 24f;
            pTxtLe.preferredHeight = 24f;
            pickupBanner.SetActive(false);

            // 3. Slim Collapsed Pill (shown automatically while Inventory / Map modal is open)
            var pillImg = MenuThemeFactory.CreatePanel("CollapsedPill", root, cfg != null ? cfg.inset : null,
                new Color(0.98f, 0.92f, 0.78f, 0.97f), 0.35f);
            collapsedPill = pillImg.rectTransform;
            collapsedPill.anchorMin = new Vector2(0.5f, 1f);
            collapsedPill.anchorMax = new Vector2(0.5f, 1f);
            collapsedPill.pivot = new Vector2(0.5f, 1f);
            collapsedPill.anchoredPosition = new Vector2(0f, -12f);
            collapsedPill.sizeDelta = new Vector2(580f, 42f);
            pillImg.raycastTarget = false;
            collapsedPillText = MenuThemeFactory.CreateText("CollapsedText", collapsedPill, "", 18f,
                TextAlignmentOptions.Center, MenuThemeFactory.InkDark);
            collapsedPillText.fontStyle = FontStyles.Bold;
            MenuThemeFactory.StretchFull(collapsedPillText.rectTransform, 18f, 6f);
            collapsedPill.gameObject.SetActive(false);

            // 4. Completion Celebration Modal & Skip Confirmation Dialog
            BuildCompletionModal(root, cfg);
            skipDialog = ConfirmationDialog.Create(root);
        }

        private void BuildCompletionModal(Transform root, GameFlowConfig cfg)
        {
            var backdrop = MenuThemeFactory.CreateDimBackdrop("CompletionBackdrop", root, new Color(0.05f, 0.04f, 0.07f, 0.72f));
            completionModal = backdrop.gameObject;

            var panel = MenuThemeFactory.CreatePanel("CompletionPanel", backdrop.transform);
            var prt = panel.rectTransform;
            prt.anchorMin = new Vector2(0.5f, 0.5f);
            prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(720f, 450f);
            panel.gameObject.AddComponent<CanvasGroup>();
            panel.gameObject.AddComponent<CozyPanelAnimator>();

            var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(42, 42, 32, 30);
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var title = MenuThemeFactory.CreateText("CompleteTitle", prt, "HOÀN THÀNH HƯỚNG DẪN!", 33f,
                TextAlignmentOptions.Center, new Color(0.16f, 0.42f, 0.14f, 1f));
            title.fontStyle = FontStyles.Bold;
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;

            MenuThemeFactory.CreateSeparator(prt, 4f);

            var inset = MenuThemeFactory.CreatePanel("SummaryBox", prt, cfg != null ? cfg.inset : null,
                new Color(0.99f, 0.96f, 0.89f, 1f), 0.40f);
            var insetLe = inset.gameObject.AddComponent<LayoutElement>();
            insetLe.preferredHeight = 200f;
            insetLe.flexibleHeight = 1f;

            completionSummaryText = MenuThemeFactory.CreateText("SummaryText", inset.rectTransform,
                "Tuyệt vời! Bạn đã nắm vững toàn bộ kỹ năng sinh tồn & làm nông.\n" +
                "Cổng Dịch Chuyển ở cuối khu huấn luyện đã được kích hoạt!\n\n" +
                "Hãy sẵn sàng bước qua cánh cổng để bắt đầu Nông trại của riêng bạn!",
                20.5f, TextAlignmentOptions.Center, MenuThemeFactory.InkDark);
            completionSummaryText.lineSpacing = 4f;
            MenuThemeFactory.StretchFull(completionSummaryText.rectTransform, 24f, 16f);

            var btnRow = MenuThemeFactory.CreateUIObject("BtnRow", prt);
            btnRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 58f;
            var bh = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            bh.spacing = 20f;
            bh.childAlignment = TextAnchor.MiddleCenter;
            bh.childControlWidth = false;
            bh.childControlHeight = true;

            MenuThemeFactory.CreateButton("ReplayBtn", btnRow, null, "Bước qua Cổng sau", () =>
            {
                completionModal.SetActive(false);
                onReplayRequested?.Invoke();
            }, CozyButtonStyle.Wood, 21f, new Vector2(230f, 54f));

            MenuThemeFactory.CreateButton("StartFarmBtn", btnRow, null, "Bắt đầu Nông trại!", () =>
            {
                completionModal.SetActive(false);
                onContinueFarmRequested?.Invoke();
            }, CozyButtonStyle.Accent, 23f, new Vector2(280f, 56f));

            completionModal.SetActive(false);
        }

        private void Update()
        {
            if (canvas == null) return;
            bool hideForLoad = UIStateManager.IsLoadingScene || UIStateManager.IsMainMenuScene;
            if (canvas.enabled == hideForLoad)
                canvas.enabled = !hideForLoad;

            if (hideForLoad) return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !UIStateManager.WasEscapeConsumedThisFrame)
            {
                if (IsSkipDialogOpen)
                {
                    skipDialog.CancelByEscape();
                    UIStateManager.ConsumeEscapeThisFrame();
                    return;
                }
                if (IsCompletionModalOpen)
                {
                    completionModal.SetActive(false);
                    onReplayRequested?.Invoke();
                    UIStateManager.ConsumeEscapeThisFrame();
                    return;
                }
            }

            bool modalActive = GameMenuController.IsMenuOpen || PlayerHUDController.ModalOpen || IsCompletionModalOpen;
            if (cardRoot != null) cardRoot.gameObject.SetActive(!modalActive);
            if (cardShadow != null) cardShadow.gameObject.SetActive(!modalActive);
            if (collapsedPill != null) collapsedPill.gameObject.SetActive(modalActive && !IsCompletionModalOpen);

            if (pickupIconImage != null && pickupBanner != null && pickupBanner.activeSelf)
            {
                float s = 0.92f + Mathf.Sin(Time.unscaledTime * 5f) * 0.14f;
                pickupIconImage.rectTransform.localScale = new Vector3(s, s, 1f);
            }
        }

        public void SetStepView(int stepIndex, string title, string instruction, IReadOnlyList<(string label, bool done)> subtasks, string pickupHint)
        {
            if (stepBadgeText != null)
                stepBadgeText.text = $"BƯỚC {stepIndex + 1} / {TutorialConstants.TotalSteps}";
            if (titleText != null)
                titleText.text = title;
            if (bodyText != null)
                bodyText.text = instruction;

            if (checklistText != null)
            {
                var parts = new List<string>();
                if (subtasks != null)
                {
                    for (int i = 0; i < subtasks.Count; i++)
                    {
                        var item = subtasks[i];
                        string mark = item.done ? "<color=#1F6B18><b>[OK]</b></color>" : "<color=#8B5A2B><b>[ ]</b></color>";
                        string textCol = item.done ? "<color=#1F6B18><b>" + item.label + "</b></color>" : item.label;
                        parts.Add($"{mark} {textCol}");
                    }
                }
                checklistText.text = string.Join("     ", parts);
            }

            bool hasPickup = !string.IsNullOrEmpty(pickupHint);
            if (pickupBanner != null) pickupBanner.SetActive(hasPickup);
            if (pickupPromptText != null && hasPickup) pickupPromptText.text = pickupHint;

            float targetHeight = hasPickup ? CardHeightWithPickup : CardHeightNoPickup;
            if (cardRoot != null) cardRoot.sizeDelta = new Vector2(CardWidth, targetHeight);
            if (cardShadow != null) cardShadow.sizeDelta = new Vector2(CardWidth, targetHeight);

            if (collapsedPillText != null)
                collapsedPillText.text = $"Hướng dẫn {stepIndex + 1}/{TutorialConstants.TotalSteps}: {title}";

            for (int i = 0; i < progressSegments.Length; i++)
            {
                if (progressSegments[i] == null) continue;
                if (i < stepIndex)
                    progressSegments[i].color = new Color(0.28f, 0.68f, 0.22f, 1f);
                else if (i == stepIndex)
                    progressSegments[i].color = new Color(0.96f, 0.74f, 0.18f, 1f);
                else
                    progressSegments[i].color = new Color(0.76f, 0.66f, 0.52f, 0.62f);
            }
        }

        public void ShowCompletionModal(string playerName, string farmName)
        {
            if (completionModal == null) return;
            if (completionSummaryText != null && !string.IsNullOrWhiteSpace(playerName))
            {
                completionSummaryText.text =
                    $"Chúc mừng <b>{playerName}</b> đã hoàn thành toàn bộ khóa huấn luyện!\n" +
                    "Cánh Cổng Dịch Chuyển đến nông trại <b>" + farmName + "</b> đã bừng sáng.\n\n" +
                    "Bạn có thể vào nông trại ngay hoặc tự do bước qua cổng ở cuối đường!";
            }
            completionModal.SetActive(true);
            UIAudioController.PlayConfirm();
        }

        private void HandleSkipClicked()
        {
            if (skipDialog == null)
            {
                onSkipRequested?.Invoke();
                return;
            }
            skipDialog.Show(
                "Bỏ qua Hướng dẫn?",
                "Bạn có chắc muốn bỏ qua màn hướng dẫn mở đầu và đến thẳng Nông trại ngay không?",
                "Vào Nông trại",
                "Tiếp tục học",
                () => onSkipRequested?.Invoke(),
                dangerConfirm: false);
        }
    }
}
