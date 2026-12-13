// ============================================================================
// [CHỨC NĂNG]: MenuThemeFactory — Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ
// [MODULE]:    Assets/Script/Core/MenuSystem/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ trong dự án FarmGame.
// ============================================================================
using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FarmGame.MenuSystem
{
    public enum CozyButtonStyle
    {
        Wood,
        Accent,
        Danger,
        Tab,
        Close,
        Arrow
    }

    /// <summary>
    /// Unscaled subtle hover/press feedback + Cozy Harvest SFX & cursor feedback on buttons.
    /// </summary>
    public sealed class CozyButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        private Button button;
        private RectTransform rect;
        private Vector3 baseScale = Vector3.one;
        private bool hovered;
        private bool pressed;

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake()
        {
            button = GetComponent<Button>();
            rect = GetComponent<RectTransform>();
            baseScale = rect != null ? rect.localScale : Vector3.one;
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            hovered = false;
            pressed = false;
            if (rect != null) rect.localScale = baseScale;
            ResetCursor();
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (rect == null) return;
            float target = pressed ? 0.97f : (hovered && (button == null || button.interactable) ? 1.025f : 1f);
            Vector3 desired = baseScale * target;
            rect.localScale = Vector3.Lerp(rect.localScale, desired, Mathf.Clamp01(Time.unscaledDeltaTime * 18f));
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (button != null && !button.interactable) return;
            hovered = true;
            UIAudioController.PlayHover();
            SetCursor(GameFlowConfig.Load()?.cursorHover, new Vector2(3, 0));
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            pressed = false;
            ResetCursor();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (button != null && !button.interactable) return;
            pressed = true;
            UIAudioController.PlayClick();
            SetCursor(GameFlowConfig.Load()?.cursorPressed, new Vector2(3, 0));
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            pressed = false;
            if (hovered) SetCursor(GameFlowConfig.Load()?.cursorHover, new Vector2(3, 0));
            else ResetCursor();
        }

        public static void SetCursor(Texture2D tex, Vector2 hotspot)
        {
            if (tex != null && tex.isReadable)
                Cursor.SetCursor(tex, hotspot, CursorMode.Auto);
        }

        public static void ResetCursor()
        {
            var normal = GameFlowConfig.Load()?.cursorNormal;
            if (normal != null && normal.isReadable)
                Cursor.SetCursor(normal, Vector2.zero, CursorMode.Auto);
            else
                Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        }
    }

    /// <summary>
    /// Smooth unscaled fade & subtle scale-in animation for panels.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class CozyPanelAnimator : MonoBehaviour
    {
        private CanvasGroup group;
        private RectTransform rect;
        private float progress;

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake()
        {
            group = GetComponent<CanvasGroup>();
            rect = GetComponent<RectTransform>();
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            if (group == null) group = GetComponent<CanvasGroup>();
            if (rect == null) rect = GetComponent<RectTransform>();
            progress = 0f;
            if (group != null) group.alpha = 0f;
            if (rect != null) rect.localScale = Vector3.one * 0.96f;
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (progress >= 1f) return;
            progress = Mathf.Min(1f, progress + Time.unscaledDeltaTime * 7.5f);
            float ease = 1f - Mathf.Pow(1f - progress, 3f);
            if (group != null) group.alpha = ease;
            if (rect != null) rect.localScale = Vector3.Lerp(Vector3.one * 0.96f, Vector3.one, ease);
        }
    }

    /// <summary>
    /// Reusable Cozy Harvest UI widget builder ensuring consistent pixel-art 9-slice styling,
    /// warm walnut ink typography, crisp Vietnamese TMP font, and zero default white Unity controls.
    /// </summary>
    public static class MenuThemeFactory
    {
        public static readonly Color InkDark = new(0.24f, 0.16f, 0.12f, 1f);       // #3D2A1E
        public static readonly Color InkMuted = new(0.42f, 0.31f, 0.23f, 1f);      // #6B4F3B
        public static readonly Color InkLight = new(1.00f, 0.96f, 0.87f, 1f);      // #FFF5DE
        public static readonly Color InkGold = new(1.00f, 0.86f, 0.44f, 1f);       // #FFDB70
        public static readonly Color WoodWarm = new(0.95f, 0.84f, 0.65f, 1f);
        public static readonly Color ParchmentBg = new(0.97f, 0.86f, 0.63f, 1f);   // #F7DB9F
        public static readonly Color ParchmentRow = new(0.98f, 0.82f, 0.54f, 1f);  // #FAD18A
        public static readonly Color ParchmentHover = new(1.00f, 0.89f, 0.64f, 1f);
        public static readonly Color WoodBorderDark = new(0.45f, 0.24f, 0.10f, 1f);
        public static readonly Color DimScrim = new(0.05f, 0.04f, 0.08f, 0.72f);

        public const float PixelSliceMultiplier = 0.25f; // Scales 5px Cozy Harvest borders to crisp 20px on 1080p

        public static TMP_FontAsset GetFont()
        {
            var vi = Resources.Load<TMP_FontAsset>("GameFontVI");
            if (vi != null) return vi;
            return GameText.Font != null ? GameText.Font : TMP_Settings.defaultFontAsset;
        }

        public static RectTransform CreateUIObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        public static RectTransform StretchFull(RectTransform rt, float padX = 0f, float padY = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
            return rt;
        }

        public static Canvas CreateOverlayCanvas(string name, int sortingOrder, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            if (parent != null) go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static Image CreatePanel(string name, Transform parent, Sprite sprite = null, Color? tint = null, float sliceMult = PixelSliceMultiplier)
        {
            var cfg = GameFlowConfig.Load();
            var rt = CreateUIObject(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite != null ? sprite : (cfg != null ? cfg.panel : null);
            img.type = img.sprite != null && img.sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = sliceMult;
            img.color = tint ?? Color.white;
            return img;
        }

        public static Image CreateInset(string name, Transform parent, Color? tint = null)
        {
            var cfg = GameFlowConfig.Load();
            return CreatePanel(name, parent, cfg != null ? cfg.inset : null, tint ?? Color.white, 0.25f);
        }

        public static Image CreateDimBackdrop(string name, Transform parent, Color? color = null)
        {
            var rt = StretchFull(CreateUIObject(name, parent));
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color ?? DimScrim;
            img.raycastTarget = true;
            return img;
        }

        public static TextMeshProUGUI CreateText(string name, Transform parent, string text, float size,
            TextAlignmentOptions align = TextAlignmentOptions.Left, Color? color = null, string locKey = null)
        {
            var rt = CreateUIObject(name, parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.font = GetFont();
            tmp.fontSize = size;
            tmp.alignment = align;
            tmp.color = color ?? InkDark;
            tmp.text = text ?? "";
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            if (!string.IsNullOrEmpty(locKey))
            {
                var loc = rt.gameObject.AddComponent<LocalizedText>();
                loc.SetKey(locKey);
            }
            return tmp;
        }

        public static Button CreateButton(string name, Transform parent, string locKey, string fallbackText,
            Action onClick, CozyButtonStyle style = CozyButtonStyle.Wood, float fontSize = 28f, Vector2? size = null)
        {
            var cfg = GameFlowConfig.Load();
            var rt = CreateUIObject(name, parent);
            if (size.HasValue) rt.sizeDelta = size.Value;

            var img = rt.gameObject.AddComponent<Image>();
            Sprite normal = null, hover = null, pressed = null, disabled = null;
            Color textCol = InkDark;

            if (cfg != null)
            {
                switch (style)
                {
                    case CozyButtonStyle.Accent:
                        normal = cfg.accentButtonNormal != null ? cfg.accentButtonNormal : cfg.buttonNormal;
                        hover = cfg.accentButtonHover != null ? cfg.accentButtonHover : cfg.buttonHover;
                        pressed = cfg.accentButtonPressed != null ? cfg.accentButtonPressed : cfg.buttonPressed;
                        disabled = cfg.buttonDisabled;
                        textCol = new Color(0.12f, 0.25f, 0.10f, 1f);
                        break;
                    case CozyButtonStyle.Danger:
                        normal = cfg.dangerButtonNormal != null ? cfg.dangerButtonNormal : cfg.buttonNormal;
                        hover = cfg.dangerButtonHover != null ? cfg.dangerButtonHover : cfg.buttonHover;
                        pressed = cfg.dangerButtonPressed != null ? cfg.dangerButtonPressed : cfg.buttonPressed;
                        disabled = cfg.buttonDisabled;
                        textCol = new Color(0.32f, 0.08f, 0.07f, 1f);
                        break;
                    case CozyButtonStyle.Tab:
                        normal = cfg.tabUnselected;
                        hover = cfg.tabHover;
                        pressed = cfg.tabSelected;
                        disabled = cfg.tabDisabled;
                        break;
                    case CozyButtonStyle.Close:
                        normal = cfg.closeNormal;
                        hover = cfg.closeHover;
                        pressed = cfg.closePressed;
                        disabled = cfg.closeNormal;
                        break;
                    default:
                        normal = cfg.buttonNormal;
                        hover = cfg.buttonHover;
                        pressed = cfg.buttonPressed;
                        disabled = cfg.buttonDisabled;
                        break;
                }
            }

            img.sprite = normal;
            img.type = normal != null && normal.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = style == CozyButtonStyle.Close ? 1f : 0.25f;
            if (normal == null)
            {
                img.color = style == CozyButtonStyle.Danger ? new Color(0.75f, 0.25f, 0.22f)
                    : style == CozyButtonStyle.Accent ? new Color(0.32f, 0.62f, 0.34f)
                    : new Color(0.88f, 0.72f, 0.45f);
            }

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            if (normal != null && hover != null)
            {
                btn.transition = Selectable.Transition.SpriteSwap;
                btn.spriteState = new SpriteState
                {
                    highlightedSprite = hover,
                    pressedSprite = pressed != null ? pressed : hover,
                    selectedSprite = hover,
                    disabledSprite = disabled != null ? disabled : normal
                };
            }
            else
            {
                btn.transition = Selectable.Transition.ColorTint;
            }

            rt.gameObject.AddComponent<CozyButtonFeedback>();

            if (!string.IsNullOrEmpty(locKey) || !string.IsNullOrEmpty(fallbackText))
            {
                var label = CreateText("Label", rt, fallbackText, fontSize, TextAlignmentOptions.Center, textCol, locKey);
                StretchFull(label.rectTransform, 12f, 4f);
                label.fontStyle = FontStyles.Bold;
            }

            if (onClick != null) btn.onClick.AddListener(() => onClick());
            return btn;
        }

        public static Slider CreateCozySlider(string name, Transform parent, float min, float max, float initial, Action<float> onChanged)
        {
            var cfg = GameFlowConfig.Load();
            var rt = CreateUIObject(name, parent);
            rt.sizeDelta = new Vector2(360f, 34f);

            var bg = CreateInset("Background", rt, new Color(0.86f, 0.78f, 0.66f, 1f));
            var bgRt = bg.rectTransform;
            bgRt.anchorMin = new Vector2(0f, 0.22f);
            bgRt.anchorMax = new Vector2(1f, 0.78f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            var fillArea = CreateUIObject("Fill Area", rt);
            fillArea.anchorMin = new Vector2(0f, 0.25f);
            fillArea.anchorMax = new Vector2(1f, 0.75f);
            fillArea.offsetMin = new Vector2(8f, 0f);
            fillArea.offsetMax = new Vector2(-8f, 0f);

            var fill = CreatePanel("Fill", fillArea, cfg != null ? cfg.barFill : null, new Color(0.45f, 0.75f, 0.32f, 1f), 0.35f);
            StretchFull(fill.rectTransform);

            var handleArea = CreateUIObject("Handle Slide Area", rt);
            handleArea.anchorMin = Vector2.zero;
            handleArea.anchorMax = Vector2.one;
            handleArea.offsetMin = new Vector2(14f, 0f);
            handleArea.offsetMax = new Vector2(-14f, 0f);

            var handleRt = CreateUIObject("Handle", handleArea);
            handleRt.sizeDelta = new Vector2(28f, 36f);
            var handleImg = handleRt.gameObject.AddComponent<Image>();
            handleImg.sprite = cfg != null ? cfg.sliderGrabberNormal : null;
            handleImg.preserveAspect = true;
            if (handleImg.sprite == null) handleImg.color = new Color(0.92f, 0.72f, 0.26f, 1f);

            var slider = rt.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handleRt;
            slider.targetGraphic = handleImg;
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = initial;
            if (cfg != null && cfg.sliderGrabberHover != null)
            {
                slider.transition = Selectable.Transition.SpriteSwap;
                slider.spriteState = new SpriteState
                {
                    highlightedSprite = cfg.sliderGrabberHover,
                    pressedSprite = cfg.sliderGrabberHover,
                    selectedSprite = cfg.sliderGrabberHover
                };
            }
            if (onChanged != null) slider.onValueChanged.AddListener(v => onChanged(v));
            return slider;
        }

        public static Toggle CreateCozyToggle(string name, Transform parent, bool initial, Action<bool> onChanged, bool useCheckbox = false)
        {
            var cfg = GameFlowConfig.Load();
            var rt = CreateUIObject(name, parent);
            rt.sizeDelta = useCheckbox ? new Vector2(40f, 40f) : new Vector2(76f, 38f);

            var offImg = rt.gameObject.AddComponent<Image>();
            offImg.sprite = cfg != null ? (useCheckbox ? cfg.checkboxOff : cfg.toggleOff) : null;
            offImg.preserveAspect = true;
            if (offImg.sprite == null) offImg.color = new Color(0.55f, 0.45f, 0.36f, 1f);

            var onRt = StretchFull(CreateUIObject("Checkmark", rt));
            var onImg = onRt.gameObject.AddComponent<Image>();
            onImg.sprite = cfg != null ? (useCheckbox ? cfg.checkboxOn : cfg.toggleOn) : null;
            onImg.preserveAspect = true;
            if (onImg.sprite == null) onImg.color = new Color(0.35f, 0.72f, 0.32f, 1f);

            var toggle = rt.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = offImg;
            toggle.graphic = onImg;
            toggle.isOn = initial;
            toggle.onValueChanged.AddListener(val =>
            {
                UIAudioController.PlayClick();
                onChanged?.Invoke(val);
            });
            return toggle;
        }

        public static TMP_InputField CreateCozyInputField(string name, Transform parent, string placeholderKey, int charLimit, float fontSize = 26f)
        {
            var bg = CreateInset(name, parent, new Color(0.98f, 0.94f, 0.85f, 1f));
            var rt = bg.rectTransform;
            rt.sizeDelta = new Vector2(380f, 48f);

            var textArea = StretchFull(CreateUIObject("Text Area", rt), 14f, 6f);
            textArea.gameObject.AddComponent<RectMask2D>();

            var ph = CreateText("Placeholder", textArea, "", fontSize, TextAlignmentOptions.MidlineLeft, new Color(0.45f, 0.35f, 0.28f, 0.65f), placeholderKey);
            StretchFull(ph.rectTransform);
            ph.textWrappingMode = TextWrappingModes.NoWrap;

            var txt = CreateText("Text", textArea, "", fontSize, TextAlignmentOptions.MidlineLeft, InkDark);
            StretchFull(txt.rectTransform);
            txt.textWrappingMode = TextWrappingModes.NoWrap;

            var input = rt.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = textArea;
            input.textComponent = txt;
            input.placeholder = ph;
            input.characterLimit = charLimit;
            input.fontAsset = GetFont();
            input.pointSize = fontSize;
            input.caretColor = InkDark;
            input.selectionColor = new Color(0.82f, 0.65f, 0.32f, 0.45f);
            return input;
        }

        public static Image CreateSeparator(Transform parent, float height = 4f)
        {
            var cfg = GameFlowConfig.Load();
            var rt = CreateUIObject("Separator", parent);
            rt.sizeDelta = new Vector2(0f, height);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = cfg != null ? cfg.separatorH : null;
            img.color = img.sprite != null ? Color.white : new Color(0.45f, 0.31f, 0.19f, 0.55f);
            img.raycastTarget = false;
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            le.flexibleHeight = 0f;
            le.flexibleWidth = 1f;
            return img;
        }
    }
}
