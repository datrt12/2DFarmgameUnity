// ============================================================================
// [CHỨC NĂNG]: StardewInventorySlotUI — Hệ thống Menu, Lưu/Tải, Cài đặt & Đa ngôn ngữ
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
    /// <summary>
    /// Stardew-styled inventory slot widget directly bound to the existing Inventory component.
    /// Supports Left-Click select, Right-Click half-stack split, Left-Drag move/swap/merge,
    /// Right-Drag half-stack split onto target slot, Trash Can discard, and Hover Tooltip.
    /// </summary>
    public sealed class StardewInventorySlotUI : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        public int SlotIndex { get; private set; }
        public ItemStack Stack { get; private set; }

        public event Action<StardewInventorySlotUI> OnHovered;
        public event Action<StardewInventorySlotUI> OnUnhovered;
        public event Action<StardewInventorySlotUI> OnSelected;

        private Inventory inventory;
        private Image bgImage;
        private Image iconImage;
        private Image selectedFrame;
        private TextMeshProUGUI keyLabel;
        private TextMeshProUGUI amountLabel;
        private float iconBudget = 48f;

        private static StardewInventorySlotUI dragSource;
        private static bool dragIsRightSplit;
        private static GameObject dragGhost;
        private static int dragPointerId;
        private static Material quantityOutlineMat;

        public static bool IsDragging => dragSource != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            dragSource = null;
            dragGhost = null;
            dragIsRightSplit = false;
            if (quantityOutlineMat != null)
            {
                Destroy(quantityOutlineMat);
                quantityOutlineMat = null;
            }
        }

        public static void ApplyCrispQuantityStyle(TextMeshProUGUI tmp)
        {
            if (tmp == null) return;
            tmp.color = Color.white;
            tmp.fontStyle = FontStyles.Bold;
            if (tmp.fontSharedMaterial != null)
            {
                if (quantityOutlineMat == null || quantityOutlineMat.shader != tmp.fontSharedMaterial.shader)
                {
                    quantityOutlineMat = new Material(tmp.fontSharedMaterial) { name = "StardewQuantityWhiteBlackOutline" };
                    quantityOutlineMat.EnableKeyword("OUTLINE_ON");
                    quantityOutlineMat.EnableKeyword("UNDERLAY_ON");
                    quantityOutlineMat.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
                    quantityOutlineMat.SetColor(ShaderUtilities.ID_OutlineColor, Color.black);
                    quantityOutlineMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.36f);
                    quantityOutlineMat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.14f);
                    quantityOutlineMat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.92f));
                    quantityOutlineMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.7f);
                    quantityOutlineMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.7f);
                    quantityOutlineMat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.35f);
                    quantityOutlineMat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.05f);
                }
                tmp.fontSharedMaterial = quantityOutlineMat;
            }
            var sh = tmp.GetComponent<Shadow>() ?? tmp.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.95f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
        }

        public static StardewInventorySlotUI Create(Transform parent, int index, float size, StardewMenuSprites sprites)
        {
            var go = new GameObject($"StardewSlot_{index + 1}", typeof(RectTransform), typeof(Image), typeof(StardewInventorySlotUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(size, size);

            var bg = go.GetComponent<Image>();
            bg.sprite = sprites != null ? sprites.itemSlotNormal : null;
            bg.color = bg.sprite != null ? Color.white : new Color(0.95f, 0.80f, 0.56f, 1f);
            bg.type = Image.Type.Simple;
            bg.raycastTarget = true;

            // Hotbar key number in top-left for slots 0..6
            TextMeshProUGUI keyTxt = null;
            if (index < 7)
            {
                keyTxt = MenuThemeFactory.CreateText("KeyNum", rt, (index + 1).ToString(), 17f,
                    TextAlignmentOptions.TopLeft, new Color(0.50f, 0.30f, 0.12f, 0.95f));
                keyTxt.fontStyle = FontStyles.Bold;
                keyTxt.rectTransform.anchorMin = new Vector2(0f, 1f);
                keyTxt.rectTransform.anchorMax = new Vector2(0f, 1f);
                keyTxt.rectTransform.pivot = new Vector2(0f, 1f);
                keyTxt.rectTransform.anchoredPosition = new Vector2(6f, -4f);
                keyTxt.rectTransform.sizeDelta = new Vector2(24f, 22f);
            }

            // Item icon centered
            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(rt, false);
            var irt = iconGo.GetComponent<RectTransform>();
            irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0.5f, 0.5f);
            irt.anchoredPosition = Vector2.zero;
            irt.sizeDelta = new Vector2(size * 0.72f, size * 0.72f);
            var iconImg = iconGo.GetComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            iconImg.enabled = false;

            // Bottom-right quantity number (pure WHITE with bold BLACK outline for max readability)
            var qtyTxt = MenuThemeFactory.CreateText("Amount", rt, "", 24f, TextAlignmentOptions.BottomRight, Color.white);
            qtyTxt.textWrappingMode = TextWrappingModes.NoWrap;
            ApplyCrispQuantityStyle(qtyTxt);
            var qrt = qtyTxt.rectTransform;
            qrt.anchorMin = new Vector2(0f, 0f);
            qrt.anchorMax = new Vector2(1f, 0f);
            qrt.pivot = new Vector2(1f, 0f);
            qrt.offsetMin = new Vector2(4f, 3f);
            qrt.offsetMax = new Vector2(-6f, 32f);

            // Red Stardew selected frame overlay
            var selGo = new GameObject("SelectedFrame", typeof(RectTransform), typeof(Image));
            selGo.transform.SetParent(rt, false);
            var srt = selGo.GetComponent<RectTransform>();
            MenuThemeFactory.StretchFull(srt, -2f, -2f);
            var selImg = selGo.GetComponent<Image>();
            selImg.sprite = sprites != null ? sprites.itemSlotSelected : null;
            selImg.color = selImg.sprite != null ? Color.white : new Color(0.88f, 0.18f, 0.14f, 0.9f);
            selImg.raycastTarget = false;
            selImg.enabled = false;

            var slot = go.GetComponent<StardewInventorySlotUI>();
            slot.SlotIndex = index;
            slot.bgImage = bg;
            slot.iconImage = iconImg;
            slot.selectedFrame = selImg;
            slot.keyLabel = keyTxt;
            slot.amountLabel = qtyTxt;
            slot.iconBudget = size * 0.78f;
            return slot;
        }

        public void Bind(Inventory owner) => inventory = owner;

        public void SetItem(ItemStack stack)
        {
            Stack = stack;
            if (stack == null || stack.item == null || stack.quantity <= 0)
            {
                iconImage.enabled = false;
                iconImage.sprite = null;
                amountLabel.text = string.Empty;
                return;
            }

            iconImage.enabled = stack.item.icon != null;
            iconImage.sprite = stack.item.icon;
            iconImage.color = Color.white;
            if (iconImage.sprite != null)
            {
                var src = iconImage.sprite.rect.size;
                float budget = stack.item.itemCategory == ItemCategory.Seed ? iconBudget * 0.85f : iconBudget;
                float maxDim = Mathf.Max(1f, Mathf.Max(src.x, src.y));
                float scale = budget / maxDim;
                iconImage.rectTransform.sizeDelta = src * scale;
            }
            amountLabel.text = stack.quantity > 1 ? stack.quantity.ToString() : string.Empty;
        }

        public void SetSelected(bool selected)
        {
            if (selectedFrame != null) selectedFrame.enabled = selected;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (bgImage != null) bgImage.color = new Color(1.06f, 1.03f, 0.95f, 1f);
            OnHovered?.Invoke(this);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (bgImage != null) bgImage.color = Color.white;
            OnUnhovered?.Invoke(this);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (IsDragging || eventData.dragging) return;
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                UIAudioController.PlayClick();
                OnSelected?.Invoke(this);
            }
            else if (eventData.button == PointerEventData.InputButton.Right)
            {
                if (inventory != null && Stack != null && Stack.item != null && Stack.quantity > 1)
                {
                    if (inventory.SplitHalfToEmpty(SlotIndex))
                    {
                        UIAudioController.PlayClick();
                        OnSelected?.Invoke(this);
                    }
                }
            }
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (IsDragging || inventory == null) return;
            if (eventData.button != PointerEventData.InputButton.Left && eventData.button != PointerEventData.InputButton.Right) return;
            if (Stack == null || Stack.item == null || Stack.quantity <= 0) return;

            bool isRight = eventData.button == PointerEventData.InputButton.Right;
            if (isRight && Stack.quantity <= 1) isRight = false;

            var canvas = GetComponentInParent<Canvas>()?.rootCanvas;
            if (canvas == null) return;

            dragSource = this;
            dragIsRightSplit = isRight;
            dragPointerId = eventData.pointerId;
            OnSelected?.Invoke(this);

            dragGhost = new GameObject("StardewDragGhost", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            dragGhost.transform.SetParent(canvas.transform, false);
            dragGhost.transform.SetAsLastSibling();
            var ghostImg = dragGhost.GetComponent<Image>();
            ghostImg.sprite = Stack.item.icon;
            ghostImg.preserveAspect = true;
            ghostImg.raycastTarget = false;
            ghostImg.rectTransform.sizeDelta = iconImage != null ? iconImage.rectTransform.sizeDelta : new Vector2(48f, 48f);
            ghostImg.color = new Color(1f, 1f, 1f, 0.92f);

            int showCount = isRight ? Stack.quantity / 2 : Stack.quantity;
            if (showCount > 1)
            {
                var gQty = MenuThemeFactory.CreateText("Qty", ghostImg.rectTransform, showCount.ToString(), 24f, TextAlignmentOptions.BottomRight, Color.white);
                ApplyCrispQuantityStyle(gQty);
                MenuThemeFactory.StretchFull(gQty.rectTransform, 0f, -4f);
            }

            if (iconImage != null) iconImage.color = new Color(1f, 1f, 1f, 0.35f);
            UIAudioController.PlayClick();
            OnDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (dragSource != this || dragGhost == null || eventData.pointerId != dragPointerId) return;
            var canvas = dragGhost.transform.parent.GetComponent<Canvas>();
            if (canvas != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(
                (RectTransform)canvas.transform, eventData.position,
                canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out var pt))
            {
                dragGhost.transform.position = pt;
            }
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (dragSource == null || eventData.pointerId != dragPointerId) return;
            if (inventory == null || dragSource.inventory != inventory) { CancelDrag(); return; }

            int from = dragSource.SlotIndex;
            bool split = dragIsRightSplit;
            CancelDrag();

            bool changed = split
                ? inventory.SplitSlotTo(from, SlotIndex)
                : inventory.MoveSlot(from, SlotIndex);

            if (changed)
            {
                UIAudioController.PlayClick();
                OnSelected?.Invoke(this);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (dragSource == this && eventData.pointerId == dragPointerId)
                CancelDrag();
        }

        public static bool TryConsumeDraggedSlot(out int slotIndex, out ItemStack stack, out Inventory owner)
        {
            if (dragSource == null || dragSource.inventory == null || dragSource.Stack == null || dragSource.Stack.item == null)
            {
                slotIndex = -1;
                stack = null;
                owner = null;
                return false;
            }
            slotIndex = dragSource.SlotIndex;
            stack = dragSource.Stack;
            owner = dragSource.inventory;
            CancelDrag();
            return true;
        }

        public static void CancelDrag()
        {
            if (dragSource != null && dragSource.iconImage != null)
                dragSource.iconImage.color = Color.white;
            if (dragGhost != null)
            {
                dragGhost.SetActive(false);
                Destroy(dragGhost);
            }
            dragSource = null;
            dragGhost = null;
            dragIsRightSplit = false;
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            if (bgImage != null) bgImage.color = Color.white;
            if (dragSource == this) CancelDrag();
        }
    }

    /// <summary>
    /// Stardew-styled Trash Can drop target displayed beside the Inventory window.
    /// Allows discarding non-essential items by dragging them onto the trash can.
    /// </summary>
    public sealed class StardewTrashCanDropTarget : MonoBehaviour, IDropHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public event Action<int, ItemStack, Inventory> OnItemDropped;
        public event Action<bool> OnHoverChanged;

        private RectTransform rt;

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake() => rt = GetComponent<RectTransform>();

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (rt != null) rt.localScale = Vector3.one * 1.10f;
            OnHoverChanged?.Invoke(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (rt != null) rt.localScale = Vector3.one;
            OnHoverChanged?.Invoke(false);
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (rt != null) rt.localScale = Vector3.one;
            if (StardewInventorySlotUI.TryConsumeDraggedSlot(out int idx, out ItemStack stack, out Inventory owner))
            {
                OnItemDropped?.Invoke(idx, stack, owner);
            }
        }
    }
}
