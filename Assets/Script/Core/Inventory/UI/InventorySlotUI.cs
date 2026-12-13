// ============================================================================
// [CHỨC NĂNG]: InventorySlotUI — Hệ thống Túi đồ & Hotbar
// [MODULE]:    Assets/Script/Core/Inventory/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Túi đồ & Hotbar trong dự án FarmGame.
// ============================================================================
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class InventorySlotUI : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler, ISelectHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
{
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text amountText;
    [SerializeField] private GameObject quantityBadge;
    [SerializeField] private GameObject focusFrame;
    [SerializeField] private float iconSize = 44f;
    public int SlotIndex;
    public bool IsHotbar;
    public ItemStack Stack { get; private set; }
    public event System.Action<InventorySlotUI> Focused;
    public event System.Action<InventorySlotUI> Clicked;
    private Inventory inventory;
    private static InventorySlotUI dragSource;
    private static GameObject dragGhost;
    private static ItemStack dragStack;
    private static int dragQuantity, dragPointer;
    public static bool IsDragging => dragSource != null;
    public void Bind(Inventory owner) => inventory = owner;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDrag() { dragSource = null; dragGhost = null; dragStack = null; }

    public void SetItem(ItemStack itemStack)
    {
        Stack = itemStack;
        if (itemStack == null || itemStack.item == null)
        {
            icon.enabled = false;
            icon.sprite = null;
            amountText.text = "";
            if (quantityBadge != null) quantityBadge.SetActive(false);
            return;
        }

        icon.enabled = itemStack.item.icon != null;
        icon.sprite = itemStack.item.icon;
        icon.preserveAspect = true;
        icon.type = Image.Type.Simple;
        if (icon.sprite != null)
        {
            var source = icon.sprite.rect.size;
            float maxDim = Mathf.Max(1f, Mathf.Max(source.x, source.y));
            float baseBudget = Mathf.Max(iconSize, 46f);
            float budget = itemStack.item.itemCategory == ItemCategory.Seed ? baseBudget * 0.84f : baseBudget;
            float scale = budget / maxDim;
            icon.rectTransform.sizeDelta = source * scale;
        }
        if (quantityBadge != null) quantityBadge.SetActive(itemStack.quantity > 1);

        if (itemStack.quantity > 1)
            amountText.text = itemStack.quantity.ToString();
        else
            amountText.text = "";
    }

    public void OnPointerEnter(PointerEventData eventData) => Focused?.Invoke(this);
    public void SetFocused(bool focused)
    {
        if (!IsHotbar && focusFrame != null) focusFrame.SetActive(focused);
    }
    public void OnSelect(BaseEventData eventData) => Focused?.Invoke(this);
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && !IsDragging && !eventData.dragging) Clicked?.Invoke(this);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || IsDragging || CalendarUI.IsOpen || TradingUI.AnyOpen) return;
        if (inventory == null) inventory = GetComponentInParent<FarmInventoryPresentation>()?.inventory;
        if (inventory == null || SlotIndex < 0 || SlotIndex >= inventory.GetItems().Count) return;
        var stack = inventory.GetItems()[SlotIndex];
        if (stack == null || stack.item == null || stack.quantity <= 0) return;
        var canvas = GetComponentInParent<Canvas>()?.rootCanvas;
        if (canvas == null) return;
        Clicked?.Invoke(this);
        dragSource = this; dragStack = stack; dragQuantity = stack.quantity; dragPointer = eventData.pointerId;
        inventory.OnInventoryChanged += CancelDrag;
        dragGhost = new GameObject("Inventory drag", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        dragGhost.transform.SetParent(canvas.transform, false);
        var image = dragGhost.GetComponent<Image>();
        image.sprite = stack.item.icon; image.preserveAspect = true; image.raycastTarget = false;
        image.rectTransform.sizeDelta = icon != null ? icon.rectTransform.sizeDelta : new Vector2(44, 44);
        image.color = new Color(1, 1, 1, .9f);
        if (icon != null) icon.color = new Color(1, 1, 1, .35f);
        OnDrag(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (dragSource != this || dragGhost == null || eventData.pointerId != dragPointer) return;
        var canvas = dragGhost.transform.parent.GetComponent<Canvas>();
        if (RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)canvas.transform,
            eventData.position, canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out var point))
            dragGhost.transform.position = point;
    }

    public void OnDrop(PointerEventData eventData)
    {
        var source = dragSource;
        if (source == null || eventData.pointerId != dragPointer || CalendarUI.IsOpen || TradingUI.AnyOpen) return;
        if (inventory == null) inventory = GetComponentInParent<FarmInventoryPresentation>()?.inventory;
        if (inventory == null || source.inventory != inventory) return;
        var stacks = inventory.GetItems();
        if (source.SlotIndex < 0 || source.SlotIndex >= stacks.Count || stacks[source.SlotIndex] != dragStack || dragStack.quantity != dragQuantity)
        { CancelDrag(); return; }
        int from = source.SlotIndex;
        CancelDrag();
        if (inventory.MoveSlot(from, SlotIndex)) Clicked?.Invoke(this);
    }

    public void OnEndDrag(PointerEventData eventData)
    { if (dragSource == this && eventData.pointerId == dragPointer) CancelDrag(); }

    public static void CancelDrag()
    {
        if (dragSource != null)
        {
            if (dragSource.inventory != null) dragSource.inventory.OnInventoryChanged -= CancelDrag;
            if (dragSource.icon != null) dragSource.icon.color = Color.white;
        }
        if (dragGhost != null) { dragGhost.SetActive(false); Destroy(dragGhost); }
        dragSource = null; dragGhost = null; dragStack = null;
    }
    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    private void OnDisable() { if (dragSource == this) CancelDrag(); }
}
