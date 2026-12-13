// ============================================================================
// [CHỨC NĂNG]: Thanh Máu (HP) & Năng lượng (Energy)
// [MODULE]:    Assets/Script/Core/HUD/
// [MÔ TẢ]:     Nội suy mượt chiều cao thanh chỉ số dọc, đổi màu cảnh báo và hiển thị số khi rê chuột.
// ============================================================================
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FarmGame.HUD.Stardew
{
    public enum VitalBarKind
    {
        Energy = 0,
        Health = 1
    }

    /// <summary>
    /// Event-driven vertical Stardew Valley Energy (E) or Health (+/H) bar.
    /// Fills from bottom to top, smoothly tweens on stat changes, shifts color smoothly
    /// from bright emerald green -> yellow -> orange -> red, pulses gently at critical HP,
    /// and displays a crisp pixel numeric readout (e.g. 187/270) on hover or recent change.
    /// </summary>
    public sealed class VitalBarUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private VitalBarKind kind = VitalBarKind.Energy;
        [SerializeField] private Image frameImage;
        [SerializeField] private Image fillImage;
        [SerializeField] private TMP_Text valueReadout;

        public void SetReadoutOffsetX(float offsetX)
        {
            if (valueReadout == null) return;
            var pos = valueReadout.rectTransform.anchoredPosition;
            pos.x = offsetX;
            valueReadout.rectTransform.anchoredPosition = pos;
        }

        private int currentVal = 100;
        private int maxVal = 100;
        private float currentFill = 1f;
        private float targetFill = 1f;
        private bool pointerHovered;
        private float readoutVisibleUntil;
        private bool criticalPulse;
        private Coroutine animRoutine;

        public float FillAmount => fillImage != null ? fillImage.fillAmount : currentFill;
        public string ReadoutText => $"{currentVal}/{maxVal}";

        public void ConfigureReferences(VitalBarKind barKind, Image frame, Image fill, TMP_Text readout)
        {
            kind = barKind;
            frameImage = frame;
            fillImage = fill;
            valueReadout = readout;
        }

        public void SetFrameSprite(Sprite sprite)
        {
            if (frameImage != null && sprite != null) frameImage.sprite = sprite;
        }

        public void SetValue(int current, int maximum, bool immediate = false)
        {
            bool changed = current != currentVal || maximum != maxVal;
            currentVal = Mathf.Max(0, current);
            maxVal = Mathf.Max(1, maximum);
            targetFill = Mathf.Clamp01((float)currentVal / maxVal);
            criticalPulse = kind == VitalBarKind.Health && currentVal > 0 && targetFill <= 0.25f;

            if (valueReadout != null)
            {
                valueReadout.text = $"{currentVal}/{maxVal}";
            }

            if (changed && !immediate)
            {
                readoutVisibleUntil = Time.unscaledTime + 2.4f;
                RefreshReadoutVisibility();
            }

            if (immediate || !isActiveAndEnabled)
            {
                currentFill = targetFill;
                ApplyVisual(currentFill);
                return;
            }

            if (animRoutine != null) StopCoroutine(animRoutine);
            animRoutine = StartCoroutine(AnimateFillRoutine());
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            ApplyVisual(targetFill);
            RefreshReadoutVisibility();
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            pointerHovered = false;
            if (animRoutine != null)
            {
                StopCoroutine(animRoutine);
                animRoutine = null;
            }
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (criticalPulse && fillImage != null)
            {
                float pulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 7.5f);
                fillImage.color = new Color(0.95f * pulse, 0.14f * pulse, 0.12f * pulse, 1f);
            }

            if (valueReadout != null && valueReadout.gameObject.activeSelf && !pointerHovered && Time.unscaledTime >= readoutVisibleUntil)
            {
                valueReadout.gameObject.SetActive(false);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            pointerHovered = true;
            RefreshReadoutVisibility();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            pointerHovered = false;
            RefreshReadoutVisibility();
        }

        private void RefreshReadoutVisibility()
        {
            if (valueReadout == null) return;
            bool show = pointerHovered || Time.unscaledTime < readoutVisibleUntil;
            if (valueReadout.gameObject.activeSelf != show)
                valueReadout.gameObject.SetActive(show);
        }

        private IEnumerator AnimateFillRoutine()
        {
            float start = currentFill;
            const float duration = 0.20f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                currentFill = Mathf.Lerp(start, targetFill, 1f - (1f - t) * (1f - t));
                ApplyVisual(currentFill);
                yield return null;
            }
            currentFill = targetFill;
            ApplyVisual(currentFill);
            animRoutine = null;
        }

        private void ApplyVisual(float ratio)
        {
            if (fillImage == null) return;
            fillImage.fillAmount = Mathf.Clamp01(ratio);
            if (!criticalPulse)
            {
                fillImage.color = EvaluateStardewBarColor(ratio);
            }
        }

        /// <summary>
        /// Authentic Stardew Valley vital bar color ramp:
        /// 100% Bright Emerald Green -> 55% Yellow-Green -> 28% Warm Orange -> 10% Red.
        /// </summary>
        public static Color EvaluateStardewBarColor(float ratio)
        {
            ratio = Mathf.Clamp01(ratio);
            Color green = new(0.14f, 0.90f, 0.16f, 1f);   // Iconic Stardew green
            Color yellow = new(0.92f, 0.86f, 0.12f, 1f);
            Color orange = new(0.95f, 0.50f, 0.10f, 1f);
            Color red = new(0.90f, 0.14f, 0.12f, 1f);

            if (ratio >= 0.55f)
                return Color.Lerp(yellow, green, (ratio - 0.55f) / 0.45f);
            if (ratio >= 0.25f)
                return Color.Lerp(orange, yellow, (ratio - 0.25f) / 0.30f);
            return Color.Lerp(red, orange, ratio / 0.25f);
        }
    }
}
