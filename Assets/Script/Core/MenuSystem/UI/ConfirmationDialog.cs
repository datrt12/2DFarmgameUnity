// ============================================================================
// [CHỨC NĂNG]: ConfirmationDialog — Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ trong dự án FarmGame.
// ============================================================================
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmGame.MenuSystem
{
    /// <summary>
    /// Shared Cozy Harvest modal dialog supporting Confirm/Cancel, multi-option prompts,
    /// and unscaled-time countdowns (used for 15-second Display Mode/Resolution revert).
    /// </summary>
    public sealed class ConfirmationDialog : MonoBehaviour
    {
        public bool IsOpen => root != null && root.activeSelf;

        private GameObject root;
        private TextMeshProUGUI titleText;
        private TextMeshProUGUI bodyText;
        private Button confirmBtn;
        private Button cancelBtn;
        private TextMeshProUGUI confirmLabel;
        private TextMeshProUGUI cancelLabel;
        private Image countdownBarFill;
        private GameObject countdownBarContainer;

        private Action onConfirm;
        private Action onCancel;
        private Func<int, string> countdownFormatter;
        private float countdownDuration;
        private float countdownRemaining;
        private bool countdownActive;

        public static ConfirmationDialog Create(Transform parent)
        {
            var go = new GameObject("ConfirmationDialog", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            MenuThemeFactory.StretchFull(go.GetComponent<RectTransform>());
            var dialog = go.AddComponent<ConfirmationDialog>();
            dialog.BuildUI();
            dialog.HideQuiet();
            return dialog;
        }

        private void BuildUI()
        {
            root = MenuThemeFactory.CreateDimBackdrop("DialogRoot", transform, new Color(0.03f, 0.02f, 0.06f, 0.78f)).gameObject;

            var panel = MenuThemeFactory.CreatePanel("DialogPanel", root.transform);
            var prt = panel.rectTransform;
            prt.anchorMin = new Vector2(0.5f, 0.5f);
            prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(720f, 360f);
            panel.gameObject.AddComponent<CanvasGroup>();
            panel.gameObject.AddComponent<CozyPanelAnimator>();

            var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(42, 42, 30, 30);
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            titleText = MenuThemeFactory.CreateText("Title", prt, "", 34f, TextAlignmentOptions.Center, MenuThemeFactory.InkDark);
            titleText.fontStyle = FontStyles.Bold;
            titleText.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;

            MenuThemeFactory.CreateSeparator(prt, 4f);

            bodyText = MenuThemeFactory.CreateText("Body", prt, "", 25f, TextAlignmentOptions.Center, MenuThemeFactory.InkDark);
            var bodyLe = bodyText.gameObject.AddComponent<LayoutElement>();
            bodyLe.preferredHeight = 120f;
            bodyLe.flexibleHeight = 1f;

            // Optional countdown progress bar (for Display 15s revert)
            var barBg = MenuThemeFactory.CreateInset("CountdownBar", prt, new Color(0.84f, 0.76f, 0.64f, 1f));
            countdownBarContainer = barBg.gameObject;
            barBg.gameObject.AddComponent<LayoutElement>().preferredHeight = 20f;
            var cfg = GameFlowConfig.Load();
            countdownBarFill = MenuThemeFactory.CreatePanel("Fill", barBg.rectTransform, cfg != null ? cfg.barFill : null, new Color(0.88f, 0.58f, 0.22f, 1f), 0.4f);
            MenuThemeFactory.StretchFull(countdownBarFill.rectTransform, 4f, 4f);
            countdownBarFill.type = Image.Type.Filled;
            countdownBarFill.fillMethod = Image.FillMethod.Horizontal;
            countdownBarContainer.SetActive(false);

            var btnRow = MenuThemeFactory.CreateUIObject("Buttons", prt);
            btnRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 62f;
            var h = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 28f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = false;
            h.childControlHeight = true;

            confirmBtn = MenuThemeFactory.CreateButton("ConfirmBtn", btnRow, null, "Confirm", HandleConfirm, CozyButtonStyle.Accent, 26f, new Vector2(230f, 58f));
            confirmLabel = confirmBtn.GetComponentInChildren<TextMeshProUGUI>();

            cancelBtn = MenuThemeFactory.CreateButton("CancelBtn", btnRow, null, "Cancel", HandleCancel, CozyButtonStyle.Wood, 26f, new Vector2(230f, 58f));
            cancelLabel = cancelBtn.GetComponentInChildren<TextMeshProUGUI>();
        }

        public void Show(string title, string message, string confirmText, string cancelText, Action confirmCallback, Action cancelCallback = null, bool dangerConfirm = false)
        {
            countdownActive = false;
            if (countdownBarContainer != null) countdownBarContainer.SetActive(false);
            onConfirm = confirmCallback;
            onCancel = cancelCallback;

            titleText.text = title;
            bodyText.text = message;
            confirmLabel.text = confirmText;

            bool hasCancel = !string.IsNullOrEmpty(cancelText);
            cancelBtn.gameObject.SetActive(hasCancel);
            if (hasCancel) cancelLabel.text = cancelText;

            root.transform.SetAsLastSibling();
            root.SetActive(true);
            UIAudioController.PlayOpen();
        }

        public void ShowCountdown(string title, Func<int, string> messageFormatter, float seconds,
            string keepText, string revertText, Action onKeep, Action onRevert)
        {
            countdownFormatter = messageFormatter;
            countdownDuration = Mathf.Max(1f, seconds);
            countdownRemaining = countdownDuration;
            countdownActive = true;
            onConfirm = onKeep;
            onCancel = onRevert;

            titleText.text = title;
            bodyText.text = messageFormatter(Mathf.CeilToInt(countdownRemaining));
            confirmLabel.text = keepText;
            cancelBtn.gameObject.SetActive(true);
            cancelLabel.text = revertText;
            countdownBarContainer.SetActive(true);
            countdownBarFill.fillAmount = 1f;

            root.transform.SetAsLastSibling();
            root.SetActive(true);
            UIAudioController.PlayOpen();
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (!IsOpen || !countdownActive) return;
            countdownRemaining -= Time.unscaledDeltaTime;
            if (countdownBarFill != null)
                countdownBarFill.fillAmount = Mathf.Clamp01(countdownRemaining / countdownDuration);

            int secs = Mathf.Max(0, Mathf.CeilToInt(countdownRemaining));
            if (countdownFormatter != null) bodyText.text = countdownFormatter(secs);

            if (countdownRemaining <= 0f)
            {
                HandleCancel();
            }
        }

        public void CancelByEscape()
        {
            if (!IsOpen) return;
            HandleCancel();
        }

        private void HandleConfirm()
        {
            var cb = onConfirm;
            HideQuiet();
            UIAudioController.PlayConfirm();
            cb?.Invoke();
        }

        private void HandleCancel()
        {
            var cb = onCancel;
            HideQuiet();
            UIAudioController.PlayCancel();
            cb?.Invoke();
        }

        public void HideQuiet()
        {
            countdownActive = false;
            onConfirm = null;
            onCancel = null;
            if (root != null) root.SetActive(false);
        }
    }
}
