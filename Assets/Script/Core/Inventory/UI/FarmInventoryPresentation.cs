// ============================================================================
// [CHỨC NĂNG]: FarmInventoryPresentation — Hệ thống Túi đồ & Hotbar
// [MODULE]:    Assets/Script/Core/Inventory/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Túi đồ & Hotbar trong dự án FarmGame.
// ============================================================================
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Inventory presentation and safe-area layout; gameplay items stay in Inventory.</summary>
public sealed class FarmInventoryPresentation : MonoBehaviour
{
    public Inventory inventory;
    public InventoryUI inventoryUI;
    public HotbarUI hotbar;
    public InventorySlotUI[] slots;
    public InventorySlotUI[] quickSlots;
    public RectTransform safeArea;
    public TMP_Text usedSlots, selectedName, itemName, itemKind, itemDescription, itemQuantity, itemPrice;
    public Image detailIcon;
    private static FarmInventoryPresentation instance;
    private int focusedIndex = -1;
    private Rect previousSafeArea;
    private Vector2Int previousScreen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => instance = null;

    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
        ApplySafeArea();
    }

    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    private void Start()
    {
        inventory.OnInventoryChanged += Refresh;
        hotbar.OnSelectedItemChanged += SelectedChanged;
        inventoryUI.SelectionChanged += SelectBagSlot;
        foreach (var slot in slots) { slot.Focused += Focus; slot.Clicked += Click; }
        foreach (var slot in quickSlots) { slot.Focused += Focus; slot.Clicked += Click; }
        Refresh();
        SelectedChanged(hotbar.GetSelectedItem());
        SelectBagSlot(inventoryUI.SelectedSlotIndex);
    }

    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    private void Update()
    {
        if (Screen.safeArea != previousSafeArea || previousScreen.x != Screen.width || previousScreen.y != Screen.height)
            ApplySafeArea();
    }

    private void ApplySafeArea()
    {
        if (safeArea == null || Screen.width <= 0 || Screen.height <= 0) return;
        previousSafeArea = Screen.safeArea;
        previousScreen = new Vector2Int(Screen.width, Screen.height);
        safeArea.anchorMin = previousSafeArea.min / new Vector2(Screen.width, Screen.height);
        safeArea.anchorMax = previousSafeArea.max / new Vector2(Screen.width, Screen.height);
        safeArea.offsetMin = safeArea.offsetMax = Vector2.zero;
    }

    private void Focus(InventorySlotUI slot)
    {
        focusedIndex = slot.SlotIndex;
        ShowItem(slot.Stack);
    }

    private void Click(InventorySlotUI slot)
    {
        Focus(slot);
        inventoryUI.SelectSlot(slot.SlotIndex);
        if (slot.SlotIndex < 7) hotbar.SelectSlot(slot.SlotIndex);
    }

    private void SelectBagSlot(int index)
    {
        focusedIndex = index;
        foreach (var slot in slots) slot.SetFocused(slot.SlotIndex == index);
        var items = inventory.GetItems();
        ShowItem(index < items.Count ? items[index] : null);
    }

    private void Refresh()
    {
        var items = inventory.GetItems();
        int occupied = 0;
        foreach (var item in items) if (item != null && item.item != null && item.quantity > 0) occupied++;
        usedSlots.text = occupied + " / " + inventory.GetSlotCount() + " ô";
        ShowItem(focusedIndex >= 0 && focusedIndex < items.Count ? items[focusedIndex] : null);
    }

    private void SelectedChanged(ItemData item)
    {
        selectedName.text = (hotbar.GetSelectedIndex() + 1) + "  ·  " + (item == null ? "Ô trống" : item.itemName);
    }

    private void ShowItem(ItemStack stack)
    {
        var item = stack == null ? null : stack.item;
        detailIcon.enabled = item != null && item.icon != null;
        detailIcon.sprite = item == null ? null : item.icon;
        detailIcon.preserveAspect = true;
        itemName.color=item?.equipment!=null?item.equipment.rarity:new Color(.29f,.22f,.18f);
        itemName.text = item == null ? "Hành trang của bạn" : item.itemName;
        itemKind.text = item == null ? "SẴN SÀNG CHO MỘT NGÀY MỚI" : Category(item.itemCategory);
        itemDescription.text = item == null ? "Rê chuột lên vật phẩm để xem thông tin." :
            string.IsNullOrWhiteSpace(item.description) ? "Mang theo bên mình cho công việc ở nông trại." : item.description;
        if(item?.equipment!=null){itemKind.text=item.equipment.tier+" · "+item.equipment.kind;itemDescription.text=item.equipment.Stats+"\n"+item.description;}
        itemQuantity.text = item == null ? inventory.GetSlotCount() + " ô chứa đồ" : "Số lượng   " + stack.quantity;
        itemPrice.text = item == null ? "7 ô đầu dùng với phím 1–7" : item.SellPrice > 0 ? "Giá bán   " + item.SellPrice + " xu / món" : "Vật phẩm sử dụng";
    }

    private static string Category(ItemCategory category)
    {
        switch (category)
        {
            case ItemCategory.Seed: return "HẠT GIỐNG";
            case ItemCategory.Tool: return "CÔNG CỤ";
            default: return "NÔNG SẢN & VẬT PHẨM";
        }
    }

    // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
    private void OnDestroy()
    {
        if (instance != this) return;
        instance = null;
        if (inventory != null) inventory.OnInventoryChanged -= Refresh;
        if (hotbar != null) hotbar.OnSelectedItemChanged -= SelectedChanged;
        if (inventoryUI != null) inventoryUI.SelectionChanged -= SelectBagSlot;
        if (slots != null) foreach (var slot in slots) if (slot != null) { slot.Focused -= Focus; slot.Clicked -= Click; }
        if (quickSlots != null) foreach (var slot in quickSlots) if (slot != null) { slot.Focused -= Focus; slot.Clicked -= Click; }
    }
}
