// ============================================================================
// [CHỨC NĂNG]: InventoryUI — Hệ thống Túi đồ & Hotbar
// [MODULE]:    Assets/Script/Core/Inventory/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Túi đồ & Hotbar trong dự án FarmGame.
// ============================================================================
using UnityEngine;
using UnityEngine.InputSystem;

public class InventoryUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Inventory inventory;
    [SerializeField] private GameObject inventoryPanel;

    [Header("Slots")]
    [SerializeField] private InventorySlotUI[] slots;
    public int SelectedSlotIndex { get; private set; }
    public event System.Action<int> SelectionChanged;
    public Inventory Owner => inventory;
    public void SelectSlot(int index)
    {
        if (inventory == null || index < 0 || index >= inventory.GetItems().Count) return;
        SelectedSlotIndex = index;
        SelectionChanged?.Invoke(index);
    }

    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    private void Start()
    {
        if (inventory == null)
        {
            Debug.LogWarning("InventoryUI: Chưa gán Inventory!");
            return;
        }

        inventory.OnInventoryChanged += RefreshUI;
        foreach (var slot in slots) if (slot != null) slot.Bind(inventory);

        RefreshUI();

        // Ẩn Inventory khi bắt đầu game
        inventoryPanel.SetActive(false);
    }

    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    private void Update()
    {
        // When unified GameMenuController is active, it owns TAB/ESC input and Inventory tab presentation.
        if (FarmGame.MenuSystem.GameMenuController.Instance != null)
            return;

        if (Keyboard.current != null &&
            Keyboard.current.tabKey.wasPressedThisFrame)
        {
            ToggleInventory();
        }
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && IsOpen)
            SetOpen(false);
    }

    public bool IsOpen => FarmGame.MenuSystem.GameMenuController.Instance != null
        ? FarmGame.MenuSystem.GameMenuController.Instance.IsOpen
        : (inventoryPanel != null && inventoryPanel.activeSelf);

    public void ToggleInventory() => SetOpen(!IsOpen);

    public void SetOpen(bool open)
    {
        var unified = FarmGame.MenuSystem.GameMenuController.Instance;
        if (unified != null)
        {
            if (inventoryPanel != null && inventoryPanel.activeSelf) inventoryPanel.SetActive(false);
            if (open)
            {
                if (PlayerHUDController.ModalOpen || FarmDungeon.DungeonPlayer.ControlBlocked || CalendarUI.IsOpen || TradingUI.AnyOpen || FarmGame.NPCShop.NPCShopState.AnyOpen) return;
                unified.Open(FarmGame.MenuSystem.GameMenuTab.Inventory);
            }
            else
            {
                if (unified.IsOpen) unified.Close(quiet: true);
            }
            return;
        }

        if (inventoryPanel == null || (open && (PlayerHUDController.ModalOpen || FarmDungeon.DungeonPlayer.ControlBlocked || CalendarUI.IsOpen || TradingUI.AnyOpen || FarmGame.NPCShop.NPCShopState.AnyOpen))) return;
        if (open) {inventory?.GetComponent<ToolActionController>()?.Cancel();RefreshUI();}
        if (!open) InventorySlotUI.CancelDrag();
        inventoryPanel.SetActive(open);
    }

    // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
    private void OnDestroy()
    {
        if (inventory != null)
        {
            inventory.OnInventoryChanged -= RefreshUI;
        }
    }

    public void RefreshUI()
    {
        if (inventory == null)
            return;

        var items = inventory.GetItems();

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] == null) continue;
            if (i < items.Count)
            {
                slots[i].SetItem(items[i]);
            }
            else
            {
                slots[i].SetItem(null);
            }
        }
    }
}
