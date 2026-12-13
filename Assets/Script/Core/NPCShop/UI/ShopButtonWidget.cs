// ============================================================================
// [CHỨC NĂNG]: ShopButtonWidget — Cửa hàng NPC & Thợ rèn Nâng cấp
// [MODULE]:    Assets/Script/Core/NPCShop/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Cửa hàng NPC & Thợ rèn Nâng cấp trong dự án FarmGame.
// ============================================================================
using System;
using FarmGame.MenuSystem;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FarmGame.NPCShop
{
    public enum ShopButtonKind
    {
        Primary = 0,     // Soft farm green (Mua, Bán, Xác nhận, Nhận công cụ)
        Secondary = 1,   // Soft terracotta red (Hủy)
        Quantity = 2,    // Earthy tan -> honey hover (−, +, +5, Max, 1/2, Tất cả)
        Tab = 3,         // Top mode tabs (flush bottom with main window)
        CategoryTab = 4, // Compact category filter tabs inside Merchant Buy
        Close = 5        // Clean terracotta pixel [×]
    }

    /// <summary>
    /// Unified Cozy Pixel Art button component used across both Sigma and Cô gái bán than! shops.
    /// Guarantees consistent padding, pixel-crisp 9-slice rendering, legible Vietnamese text,
    /// subtle press offset, audio feedback, and clear Normal / Hover / Pressed / Disabled states.
    /// </summary>
    public sealed class ShopButtonWidget : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        public Button Button { get; private set; }
        public Image Background { get; private set; }
        public TextMeshProUGUI Label { get; private set; }
        public RectTransform RectTransform => (RectTransform)transform;

        public bool IsInteractable => Button != null && Button.interactable;
        public bool IsSelected => isSelected;

        private ShopButtonKind kind;
        private StardewShopSprites sprites;
        private RectTransform labelRt;
        private Vector2 labelBaseOffsetMin;
        private Vector2 labelBaseOffsetMax;
        private GameObject badgeObject;

        private bool isHovered;
        private bool isPressed;
        private bool isSelected;

        // Cozy Rustic Farm text & fallback colors
        private static readonly Color InkDark = new(0.24f, 0.13f, 0.06f, 1f);
        private static readonly Color InkMuted = new(0.44f, 0.32f, 0.23f, 1f);
        private static readonly Color InkDisabled = new(0.42f, 0.37f, 0.32f, 0.95f);
        private static readonly Color LightCreamText = new(0.99f, 0.97f, 0.91f, 1f);
        private static readonly Color LightDisabledText = new(0.42f, 0.37f, 0.32f, 0.92f);

        private static readonly Color FallbackPrimaryNormal = new(0.37f, 0.62f, 0.29f, 1f);
        private static readonly Color FallbackPrimaryHover = new(0.45f, 0.71f, 0.36f, 1f);
        private static readonly Color FallbackPrimaryPressed = new(0.30f, 0.52f, 0.23f, 1f);

        private static readonly Color FallbackSecondaryNormal = new(0.78f, 0.42f, 0.35f, 1f);
        private static readonly Color FallbackSecondaryHover = new(0.85f, 0.49f, 0.42f, 1f);
        private static readonly Color FallbackSecondaryPressed = new(0.66f, 0.33f, 0.26f, 1f);

        private static readonly Color FallbackQtyNormal = new(0.87f, 0.76f, 0.56f, 1f);
        private static readonly Color FallbackQtyHover = new(0.95f, 0.80f, 0.45f, 1f);
        private static readonly Color FallbackQtyPressed = new(0.78f, 0.65f, 0.43f, 1f);

        private static readonly Color FallbackTabActive = new(0.96f, 0.89f, 0.76f, 1f);
        private static readonly Color FallbackTabInactive = new(0.84f, 0.71f, 0.51f, 1f);
        private static readonly Color FallbackTabHover = new(0.93f, 0.80f, 0.55f, 1f);

        private static readonly Color FallbackDisabled = new(0.78f, 0.75f, 0.66f, 1f);

        public static ShopButtonWidget Create(
            Transform parent,
            string objectName,
            string text,
            ShopButtonKind kind,
            Vector2 size,
            StardewShopSprites sprites,
            Action onClick,
            float fontSize = 19f,
            bool bold = true)
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button), typeof(ShopButtonWidget));
            go.transform.SetParent(parent, false);

            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;

            var widget = go.GetComponent<ShopButtonWidget>();
            widget.kind = kind;
            widget.sprites = sprites;
            widget.Background = go.GetComponent<Image>();
            widget.Button = go.GetComponent<Button>();

            widget.Button.targetGraphic = widget.Background;
            widget.Button.transition = Selectable.Transition.None;
            widget.Button.onClick.AddListener(() =>
            {
                if (!widget.IsInteractable) return;
                onClick?.Invoke();
            });

            if (kind != ShopButtonKind.Close)
            {
                float padX = kind switch
                {
                    ShopButtonKind.Quantity => 4f,
                    ShopButtonKind.CategoryTab => 8f,
                    _ => 12f
                };
                float padY = kind == ShopButtonKind.Tab ? 4f : 3f;

                widget.Label = MenuThemeFactory.CreateText("Label", rt, text ?? "", fontSize, TextAlignmentOptions.Center, InkDark);
                widget.Label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
                widget.Label.textWrappingMode = TextWrappingModes.NoWrap;
                widget.Label.overflowMode = TextOverflowModes.Ellipsis;
                widget.Label.enableAutoSizing = true;
                widget.Label.fontSizeMin = Mathf.Max(12f, fontSize - 5f);
                widget.Label.fontSizeMax = fontSize;

                widget.labelRt = widget.Label.rectTransform;
                widget.labelRt.anchorMin = Vector2.zero;
                widget.labelRt.anchorMax = Vector2.one;
                widget.labelBaseOffsetMin = new Vector2(padX, padY + 1f);
                widget.labelBaseOffsetMax = new Vector2(-padX, -padY);
                widget.labelRt.offsetMin = widget.labelBaseOffsetMin;
                widget.labelRt.offsetMax = widget.labelBaseOffsetMax;
            }
            else if (sprites == null || sprites.btnCloseNormal == null)
            {
                widget.Label = MenuThemeFactory.CreateText("Label", rt, "×", 24f, TextAlignmentOptions.Center, LightCreamText);
                widget.Label.fontStyle = FontStyles.Bold;
                widget.labelRt = widget.Label.rectTransform;
                MenuThemeFactory.StretchFull(widget.labelRt, 0f, 0f);
                widget.labelBaseOffsetMin = Vector2.zero;
                widget.labelBaseOffsetMax = Vector2.zero;
            }

            widget.RefreshVisual();
            return widget;
        }

        public void SetLabel(string text)
        {
            if (Label != null)
                Label.text = text ?? "";
        }

        public void SetInteractable(bool interactable)
        {
            if (Button == null) return;
            Button.interactable = interactable;
            if (!interactable)
            {
                isPressed = false;
                isHovered = false;
            }
            RefreshVisual();
        }

        public void SetSelected(bool selected)
        {
            if (isSelected == selected) return;
            isSelected = selected;
            RefreshVisual();
        }

        public void AttachStarBadge(Sprite starSprite)
        {
            if (badgeObject != null) return;
            var bRt = MenuThemeFactory.CreateUIObject("ReadyStar", RectTransform);
            bRt.anchorMin = bRt.anchorMax = new Vector2(1f, 1f);
            bRt.pivot = new Vector2(0.5f, 0.5f);
            bRt.anchoredPosition = new Vector2(-8f, -6f);
            bRt.sizeDelta = new Vector2(20f, 20f);
            var bImg = bRt.gameObject.AddComponent<Image>();
            bImg.sprite = starSprite;
            bImg.preserveAspect = true;
            bImg.color = starSprite != null ? Color.white : new Color(0.98f, 0.82f, 0.20f, 1f);
            bImg.raycastTarget = false;
            badgeObject = bRt.gameObject;
        }

        public void RefreshVisual()
        {
            if (Background == null) return;

            bool interactable = IsInteractable;
            Sprite chosenSprite = ResolveSprite(interactable, out Color fallbackColor);

            Background.sprite = chosenSprite;
            if (chosenSprite != null)
            {
                bool sliced = chosenSprite.border.sqrMagnitude > 0.01f;
                Background.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
                Background.pixelsPerUnitMultiplier = 1f;
                Background.color = Color.white;
            }
            else
            {
                Background.type = Image.Type.Simple;
                Background.color = fallbackColor;
            }

            if (Label != null)
            {
                Label.color = ResolveLabelColor(interactable);
                float pressDrop = (interactable && isPressed && kind != ShopButtonKind.Tab) ? -2f : 0f;
                labelRt.offsetMin = labelBaseOffsetMin + new Vector2(0f, pressDrop);
                labelRt.offsetMax = labelBaseOffsetMax + new Vector2(0f, pressDrop);
            }
        }

        private Sprite ResolveSprite(bool interactable, out Color fallback)
        {
            if (!interactable)
            {
                fallback = FallbackDisabled;
                return kind switch
                {
                    ShopButtonKind.Primary => sprites?.btnPrimaryDisabled,
                    ShopButtonKind.Secondary => sprites?.btnSecondaryDisabled,
                    ShopButtonKind.Quantity => sprites?.btnQtyDisabled,
                    _ => sprites?.btnQtyDisabled
                };
            }

            switch (kind)
            {
                case ShopButtonKind.Primary:
                    if (isPressed) { fallback = FallbackPrimaryPressed; return sprites?.btnPrimaryPressed ?? sprites?.btnPrimaryNormal; }
                    if (isHovered) { fallback = FallbackPrimaryHover; return sprites?.btnPrimaryHover ?? sprites?.btnPrimaryNormal; }
                    fallback = FallbackPrimaryNormal;
                    return sprites?.btnPrimaryNormal;

                case ShopButtonKind.Secondary:
                    if (isPressed) { fallback = FallbackSecondaryPressed; return sprites?.btnSecondaryPressed ?? sprites?.btnSecondaryNormal; }
                    if (isHovered) { fallback = FallbackSecondaryHover; return sprites?.btnSecondaryHover ?? sprites?.btnSecondaryNormal; }
                    fallback = FallbackSecondaryNormal;
                    return sprites?.btnSecondaryNormal;

                case ShopButtonKind.Quantity:
                    if (isPressed) { fallback = FallbackQtyPressed; return sprites?.btnQtyPressed ?? sprites?.btnQtyNormal; }
                    if (isHovered) { fallback = FallbackQtyHover; return sprites?.btnQtyHover ?? sprites?.btnQtyNormal; }
                    fallback = FallbackQtyNormal;
                    return sprites?.btnQtyNormal;

                case ShopButtonKind.Tab:
                    if (isSelected) { fallback = FallbackTabActive; return sprites?.btnTabActive; }
                    if (isHovered) { fallback = FallbackTabHover; return sprites?.btnTabHover ?? sprites?.btnTabInactive; }
                    fallback = FallbackTabInactive;
                    return sprites?.btnTabInactive;

                case ShopButtonKind.CategoryTab:
                    if (isSelected) { fallback = FallbackQtyHover; return sprites?.btnCatActive; }
                    if (isHovered) { fallback = FallbackTabHover; return sprites?.btnCatHover ?? sprites?.btnCatInactive; }
                    fallback = FallbackTabInactive;
                    return sprites?.btnCatInactive;

                case ShopButtonKind.Close:
                    if (isPressed) { fallback = FallbackSecondaryPressed; return sprites?.btnClosePressed ?? sprites?.btnCloseNormal; }
                    if (isHovered) { fallback = FallbackSecondaryHover; return sprites?.btnCloseHover ?? sprites?.btnCloseNormal; }
                    fallback = FallbackSecondaryNormal;
                    return sprites?.btnCloseNormal ?? sprites?.closeButton;

                default:
                    fallback = FallbackQtyNormal;
                    return sprites?.btnQtyNormal;
            }
        }

        private Color ResolveLabelColor(bool interactable)
        {
            if (kind == ShopButtonKind.Primary || kind == ShopButtonKind.Secondary || kind == ShopButtonKind.Close)
                return interactable ? LightCreamText : LightDisabledText;

            if (!interactable)
                return InkDisabled;

            if (kind == ShopButtonKind.Tab || kind == ShopButtonKind.CategoryTab)
                return isSelected ? InkDark : InkMuted;

            return InkDark;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!IsInteractable) return;
            isHovered = true;
            UIAudioController.PlayHover();
            RefreshVisual();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            isHovered = false;
            isPressed = false;
            RefreshVisual();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!IsInteractable || eventData.button != PointerEventData.InputButton.Left) return;
            isPressed = true;
            RefreshVisual();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!isPressed) return;
            isPressed = false;
            RefreshVisual();
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            isHovered = false;
            isPressed = false;
            RefreshVisual();
        }
    }
}
