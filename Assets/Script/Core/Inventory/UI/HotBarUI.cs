// ============================================================================
// [CHỨC NĂNG]: Thanh chọn nhanh Hotbar (Phím 1–9 / Chuột)
// [MODULE]:    Assets/Script/Core/Inventory/
// [MÔ TẢ]:     Quản lý ô đang chọn trên thanh công cụ nhanh và phát sự kiện vật phẩm đang cầm.
// ============================================================================
using UnityEngine;
using UnityEngine.InputSystem;

public class HotbarUI : MonoBehaviour
{
    public System.Action<ItemData> OnSelectedItemChanged;

    [Header("References")]
    [SerializeField] private Inventory inventory;
    [SerializeField] private GameObject hotbarPanel;

    [Header("Hotbar Slots")]
    [SerializeField] private InventorySlotUI[] hotbarSlots;

    [Header("Highlight")]
    [SerializeField] private GameObject[] highlightOverlays;

    private int selectedIndex = 0;
    public RectTransform SelectedSlotRect => hotbarSlots!=null&&selectedIndex>=0&&selectedIndex<hotbarSlots.Length&&hotbarSlots[selectedIndex]!=null ? hotbarSlots[selectedIndex].GetComponent<RectTransform>() : null;

    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    private void Awake()
    {
        // Hotbar luôn phải được bật
        if (hotbarPanel != null)
        {
            hotbarPanel.SetActive(true);
        }
    }

    // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
    private void OnEnable()
    {
        if (inventory != null)
        {
            inventory.OnInventoryChanged += RefreshHotbarUI;
        }
    }

    // [Khởi chạy] Đăng ký sự kiện và đồng bộ dữ liệu sau khi các đối tượng đã sẵn sàng
    private void Start()
    {
        if (inventory == null)
        {
            Debug.LogWarning("HotbarUI: Chưa gán Inventory!");
            return;
        }

        if (hotbarSlots == null || hotbarSlots.Length != 7)
        {
            Debug.LogWarning(
                $"HotbarUI: Cần đúng 7 slot. Hiện tại có " +
                $"{(hotbarSlots == null ? 0 : hotbarSlots.Length)}."
            );
        }

        RefreshHotbarUI();
        foreach (var slot in hotbarSlots) if (slot != null) slot.Bind(inventory);

        // Chọn slot đầu tiên
        SelectSlot(selectedIndex);
    }

    // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
    private void Update()
    {
        if (FarmDungeon.DungeonPlayer.MovementBlocked || (CalendarUI.IsOpen || TradingUI.AnyOpen || InventorySlotUI.IsDragging) || Keyboard.current == null)
            return;

        CheckNumberKeys();
    }

    private void CheckNumberKeys()
    {
        if (Keyboard.current.digit1Key.wasPressedThisFrame)
            SelectSlot(0);

        else if (Keyboard.current.digit2Key.wasPressedThisFrame)
            SelectSlot(1);

        else if (Keyboard.current.digit3Key.wasPressedThisFrame)
            SelectSlot(2);

        else if (Keyboard.current.digit4Key.wasPressedThisFrame)
            SelectSlot(3);

        else if (Keyboard.current.digit5Key.wasPressedThisFrame)
            SelectSlot(4);

        else if (Keyboard.current.digit6Key.wasPressedThisFrame)
            SelectSlot(5);
        else if (Keyboard.current.digit7Key.wasPressedThisFrame)
            SelectSlot(6);
    }

    public void SelectSlot(int index)
    {
        if (hotbarSlots == null)
            return;

        if (index < 0 || index >= hotbarSlots.Length)
            return;

        selectedIndex = index;
        FindFirstObjectByType<InventoryUI>()?.SelectSlot(index);

        UpdateHighlights();

        // Báo cho Player biết Item đang được chọn
        OnSelectedItemChanged?.Invoke(GetSelectedItem());
    }

    private void UpdateHighlights()
    {
        if (highlightOverlays == null)
            return;

        for (int i = 0; i < highlightOverlays.Length; i++)
        {
            if (highlightOverlays[i] != null)
            {
                highlightOverlays[i].SetActive(i == selectedIndex);
            }
        }
    }

    public void RefreshHotbarUI()
    {
        if (inventory == null || hotbarSlots == null)
            return;

        var items = inventory.GetItems();

        for (int i = 0; i < hotbarSlots.Length; i++)
        {
            if (hotbarSlots[i] == null)
                continue;

            if (i < items.Count)
            {
                hotbarSlots[i].SetItem(items[i]);
            }
            else
            {
                hotbarSlots[i].SetItem(null);
            }
        }

        // Giữ slot đang chọn hợp lệ
        if (selectedIndex >= hotbarSlots.Length)
        {
            selectedIndex = hotbarSlots.Length - 1;
        }

        UpdateHighlights();

        OnSelectedItemChanged?.Invoke(GetSelectedItem());
    }

    public int GetSelectedIndex()
    {
        return selectedIndex;
    }

    public ItemData GetSelectedItem()
    {
        if (inventory == null)
            return null;

        var items = inventory.GetItems();

        if (selectedIndex < 0 || selectedIndex >= items.Count)
            return null;

        if (items[selectedIndex] == null)
            return null;

        return items[selectedIndex].item;
    }

    // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
    private void OnDisable()
    {
        if (inventory != null)
        {
            inventory.OnInventoryChanged -= RefreshHotbarUI;
        }
    }
}
