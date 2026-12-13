// ============================================================================
// [CHỨC NĂNG]: LoadingScreenController — Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ trong dự án FarmGame.
// ============================================================================
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmGame.MenuSystem
{
    /// <summary>
    /// Fullscreen unscaled-time fade & loading overlay + global Save Toast banner
    /// ("GAME SAVED" / "ĐÃ LƯU TRÒ CHƠI").
    /// </summary>
    public sealed class LoadingScreenController : MonoBehaviour
    {
        private Canvas canvas;
        private CanvasGroup fadeGroup;
        private TextMeshProUGUI statusText;
        private RectTransform spinnerIcon;
        private Image progressFill;

        // Global Save Toast banner
        private CanvasGroup toastGroup;
        private TextMeshProUGUI toastText;
        private Image toastBg;
        private Coroutine toastRoutine;

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake()
        {
            BuildUI();
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            SaveGameManager.OnSaveFeedback += ShowSaveToast;
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            SaveGameManager.OnSaveFeedback -= ShowSaveToast;
        }

        private void BuildUI()
        {
            canvas = MenuThemeFactory.CreateOverlayCanvas("LoadingAndToastCanvas", 31000, transform);

            // Fade & Loading root
            var fadeRt = MenuThemeFactory.StretchFull(MenuThemeFactory.CreateUIObject("FadeOverlay", canvas.transform));
            var fadeImg = fadeRt.gameObject.AddComponent<Image>();
            fadeImg.color = new Color(0.06f, 0.05f, 0.09f, 1f);
            fadeGroup = fadeRt.gameObject.AddComponent<CanvasGroup>();
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;
            fadeGroup.interactable = false;

            // Bottom-right farm spinner + progress bar
            var card = MenuThemeFactory.CreatePanel("LoadingCard", fadeRt);
            var crt = card.rectTransform;
            crt.anchorMin = new Vector2(1f, 0f);
            crt.anchorMax = new Vector2(1f, 0f);
            crt.pivot = new Vector2(1f, 0f);
            crt.anchoredPosition = new Vector2(-48f, 44f);
            crt.sizeDelta = new Vector2(460f, 110f);

            var cfg = GameFlowConfig.Load();
            var iconRt = MenuThemeFactory.CreateUIObject("Spinner", crt);
            iconRt.anchorMin = new Vector2(0f, 0.5f);
            iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.anchoredPosition = new Vector2(54f, 0f);
            iconRt.sizeDelta = new Vector2(54f, 54f);
            var iconImg = iconRt.gameObject.AddComponent<Image>();
            iconImg.sprite = cfg != null ? (cfg.wheatIcon != null ? cfg.wheatIcon : cfg.leafIcon) : null;
            iconImg.preserveAspect = true;
            if (iconImg.sprite == null) iconImg.color = MenuThemeFactory.InkGold;
            spinnerIcon = iconRt;

            statusText = MenuThemeFactory.CreateText("Status", crt, LocalizationManager.Get("common.loading"), 26f, TextAlignmentOptions.MidlineLeft, MenuThemeFactory.InkDark);
            statusText.fontStyle = FontStyles.Bold;
            var srt = statusText.rectTransform;
            srt.anchorMin = new Vector2(0f, 0.45f);
            srt.anchorMax = new Vector2(1f, 0.90f);
            srt.offsetMin = new Vector2(98f, 0f);
            srt.offsetMax = new Vector2(-24f, 0f);

            var barBg = MenuThemeFactory.CreateInset("ProgressBg", crt, new Color(0.84f, 0.76f, 0.64f, 1f));
            var brt = barBg.rectTransform;
            brt.anchorMin = new Vector2(0f, 0.16f);
            brt.anchorMax = new Vector2(1f, 0.38f);
            brt.offsetMin = new Vector2(98f, 0f);
            brt.offsetMax = new Vector2(-24f, 0f);
            progressFill = MenuThemeFactory.CreatePanel("ProgressFill", brt, cfg != null ? cfg.barFill : null, new Color(0.38f, 0.72f, 0.30f, 1f), 0.35f);
            MenuThemeFactory.StretchFull(progressFill.rectTransform, 3f, 3f);
            progressFill.type = Image.Type.Filled;
            progressFill.fillMethod = Image.FillMethod.Horizontal;
            progressFill.fillAmount = 0f;

            // Global Save Toast (top-center wooden badge)
            toastBg = MenuThemeFactory.CreatePanel("SaveToast", canvas.transform);
            var trt = toastBg.rectTransform;
            trt.anchorMin = new Vector2(0.5f, 1f);
            trt.anchorMax = new Vector2(0.5f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -26f);
            trt.sizeDelta = new Vector2(360f, 64f);
            toastGroup = toastBg.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f;
            toastGroup.blocksRaycasts = false;
            toastGroup.interactable = false;

            toastText = MenuThemeFactory.CreateText("ToastLabel", trt, "", 26f, TextAlignmentOptions.Center, MenuThemeFactory.InkDark);
            toastText.fontStyle = FontStyles.Bold;
            MenuThemeFactory.StretchFull(toastText.rectTransform, 16f, 6f);
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (fadeGroup != null && fadeGroup.alpha > 0.01f && spinnerIcon != null)
            {
                spinnerIcon.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(Time.unscaledTime * 5f) * 16f);
            }
        }

        public bool IsOverlayVisible => fadeGroup != null && fadeGroup.alpha > 0.01f;

        public void ForceHide()
        {
            if (fadeGroup == null) return;
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;
        }

        public void SetProgress(float value)
        {
            if (progressFill != null) progressFill.fillAmount = Mathf.Clamp01(value);
        }

        public IEnumerator FadeIn(string message, float duration = 0.25f)
        {
            if (statusText != null) statusText.text = message;
            SetProgress(0.08f);
            fadeGroup.blocksRaycasts = true;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                fadeGroup.alpha = Mathf.Clamp01(t / duration);
                yield return null;
            }
            fadeGroup.alpha = 1f;
        }

        public IEnumerator FadeOut(float duration = 0.30f)
        {
            SetProgress(1f);
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                fadeGroup.alpha = 1f - Mathf.Clamp01(t / duration);
                yield return null;
            }
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;
        }

        public void ShowSaveToast(bool success, string message)
        {
            if (toastGroup == null) return;
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastRoutine(success, message));
        }

        private IEnumerator ToastRoutine(bool success, string message)
        {
            toastText.text = message;
            toastText.color = success ? new Color(0.18f, 0.42f, 0.16f, 1f) : new Color(0.68f, 0.15f, 0.14f, 1f);
            toastBg.rectTransform.anchoredPosition = new Vector2(0f, -10f);

            float t = 0f;
            while (t < 0.22f)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / 0.22f);
                toastGroup.alpha = p;
                toastBg.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Lerp(-6f, -26f, p));
                yield return null;
            }
            toastGroup.alpha = 1f;

            float hold = 0f;
            while (hold < 2.2f)
            {
                hold += Time.unscaledDeltaTime;
                yield return null;
            }

            t = 0f;
            while (t < 0.35f)
            {
                t += Time.unscaledDeltaTime;
                toastGroup.alpha = 1f - Mathf.Clamp01(t / 0.35f);
                yield return null;
            }
            toastGroup.alpha = 0f;
            toastRoutine = null;
        }
    }
}
