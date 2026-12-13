// ============================================================================
// [CHỨC NĂNG]: ShopInventorySlotWidget — Cửa hàng NPC & Thợ rèn Nâng cấp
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
    /// <summary>
    /// Cozy Pixel Art inventory slot inside Sigma & Cô gái bán than! shop interfaces.
    /// Light parchment tile, centered pixel icon, clear bottom-right stack count,
    /// subtle honey hover highlight, and clean selection frame.
    /// </summary>
    public sealed class ShopInventorySlotWidget : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public int SlotIndex { get; private set; }
        public ItemStack Stack { get; private set; }
        public bool IsSellableVisual { get; private set; } = true;

        public event Action<ShopInventorySlotWidget> Clicked;
        public event Action<ShopInventorySlotWidget> Hovered;
        public event Action<ShopInventorySlotWidget> Unhovered;

        private Image bgImage;
        private Image highlightImage;
        private Image iconImage;
        private TextMeshProUGUI countText;
        private GameObject lockBadge;

        private Sprite normalSprite;
        private Sprite selectedSprite;
        private bool isSelected;
        private bool isHovered;

        private static readonly Color FallbackSlotFill = new(0.96f, 0.91f, 0.78f, 1f);
        private static readonly Color HoverTint = new(1.00f, 0.96f, 0.84f, 1f);
        private static readonly Color SelectedTint = new(1.00f, 0.93f, 0.74f, 1f);

        public static ShopInventorySlotWidget Create(Transform parent, int index, float size, Sprite slotNormal, Sprite slotSelected)
        {
            var go = new GameObject($"ShopInvSlot_{index}", typeof(RectTransform), typeof(ShopInventorySlotWidget));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(size, size);

            var widget = go.GetComponent<ShopInventorySlotWidget>();
            widget.SlotIndex = index;
            widget.normalSprite = slotNormal;
            widget.selectedSprite = slotSelected;
            widget.Build(size);
            return widget;
        }

        private void Build(float size)
        {
            var rt = (RectTransform)transform;

            bgImage = gameObject.AddComponent<Image>();
            bgImage.sprite = normalSprite;
            bgImage.type = normalSprite != null && normalSprite.border.sqrMagnitude > 0.01f ? Image.Type.Sliced : Image.Type.Simple;
            bgImage.pixelsPerUnitMultiplier = 1f;
            bgImage.color = normalSprite != null ? Color.white : FallbackSlotFill;
            bgImage.raycastTarget = true;

            var hlRt = MenuThemeFactory.CreateUIObject("SelectedHighlight", rt);
            MenuThemeFactory.StretchFull(hlRt, -1f, -1f);
            highlightImage = hlRt.gameObject.AddComponent<Image>();
            highlightImage.sprite = selectedSprite;
            highlightImage.type = selectedSprite != null && selectedSprite.border.sqrMagnitude > 0.01f ? Image.Type.Sliced : Image.Type.Simple;
            highlightImage.pixelsPerUnitMultiplier = 1f;
            highlightImage.color = selectedSprite != null ? Color.white : new Color(0.92f, 0.62f, 0.16f, 0.85f);
            highlightImage.raycastTarget = false;
            highlightImage.enabled = false;

            var iconRt = MenuThemeFactory.CreateUIObject("Icon", rt);
            iconRt.anchorMin = iconRt.anchorMax = iconRt.pivot = new Vector2(0.5f, 0.5f);
            float iconPx = Mathf.Round(size * 0.70f);
            iconRt.sizeDelta = new Vector2(iconPx, iconPx);
            iconImage = iconRt.gameObject.AddComponent<Image>();
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            iconImage.enabled = false;

            countText = MenuThemeFactory.CreateText("Qty", rt, "", Mathf.Round(size * 0.25f),
                TextAlignmentOptions.BottomRight, Color.white);
            countText.fontStyle = FontStyles.Bold;
            countText.outlineWidth = 0.26f;
            countText.outlineColor = new Color(0.18f, 0.10f, 0.05f, 1f);
            var crt = countText.rectTransform;
            crt.anchorMin = Vector2.zero;
            crt.anchorMax = Vector2.one;
            crt.offsetMin = new Vector2(4f, 2f);
            crt.offsetMax = new Vector2(-5f, -3f);

            var lockRt = MenuThemeFactory.CreateUIObject("UnsellableMark", rt);
            lockRt.anchorMin = lockRt.anchorMax = lockRt.pivot = new Vector2(1f, 1f);
            lockRt.anchoredPosition = new Vector2(-3f, -2f);
            lockRt.sizeDelta = new Vector2(16f, 16f);
            var lockTxt = lockRt.gameObject.AddComponent<TextMeshProUGUI>();
            lockTxt.font = MenuThemeFactory.GetFont();
            lockTxt.fontSize = 13f;
            lockTxt.alignment = TextAlignmentOptions.Center;
            lockTxt.color = new Color(0.68f, 0.22f, 0.18f, 0.90f);
            lockTxt.text = "×";
            lockTxt.fontStyle = FontStyles.Bold;
            lockTxt.raycastTarget = false;
            lockBadge = lockRt.gameObject;
            lockBadge.SetActive(false);
        }

        public void Bind(ItemStack stack, bool sellableHighlight, bool dimUnsellable)
        {
            Stack = stack;
            IsSellableVisual = sellableHighlight;

            bool hasItem = stack != null && stack.item != null && stack.quantity > 0;
            iconImage.enabled = hasItem && stack.item.icon != null;
            iconImage.sprite = hasItem ? stack.item.icon : null;

            bool dimmed = hasItem && dimUnsellable && !sellableHighlight;
            iconImage.color = dimmed ? new Color(0.68f, 0.64f, 0.58f, 0.42f) : Color.white;

            countText.text = hasItem && stack.quantity > 1 ? stack.quantity.ToString() : "";
            countText.color = dimmed ? new Color(0.86f, 0.82f, 0.76f, 0.50f) : Color.white;

            if (lockBadge != null) lockBadge.SetActive(dimmed);
            UpdateBackgroundVisual();
        }

        public void SetSelected(bool selected)
        {
            isSelected = selected;
            if (highlightImage != null) highlightImage.enabled = selected;
            UpdateBackgroundVisual();
        }

        private void UpdateBackgroundVisual()
        {
            if (bgImage == null) return;
            if (isSelected)
                bgImage.color = SelectedTint;
            else if (isHovered && Stack != null && Stack.item != null)
                bgImage.color = HoverTint;
            else
                bgImage.color = normalSprite != null ? Color.white : FallbackSlotFill;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            UIAudioController.PlayClick();
            Clicked?.Invoke(this);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            isHovered = true;
            if (Stack != null && Stack.item != null)
                UIAudioController.PlayHover();
            UpdateBackgroundVisual();
            Hovered?.Invoke(this);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            isHovered = false;
            UpdateBackgroundVisual();
            Unhovered?.Invoke(this);
        }
    }
}
