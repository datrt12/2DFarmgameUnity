// ============================================================================
// [CHỨC NĂNG]: Quản lý Túi đồ 20 Ô & Stack
// [MODULE]:    Assets/Script/Core/Inventory/
// [MÔ TẢ]:     Thêm, gộp stack, kéo-thả hoán đổi (MoveSlot), tách ô và trừ vật phẩm an toàn.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;

public class Inventory : MonoBehaviour
{
    public System.Action OnInventoryChanged;

    [Header("Inventory Settings")]
    [SerializeField, Min(20)] private int slotCount = 20;

    [Header("Inventory Slots")]
    [SerializeField] private List<ItemStack> items = new List<ItemStack>();

    // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
    private void Awake()
    {
        InitializeInventory();
    }

    private void InitializeInventory()
    {
        slotCount = Mathf.Max(20, Mathf.Max(slotCount, items.Count));
        // Bổ sung slot trống nếu chưa đủ dung lượng tối thiểu
        while (items.Count < slotCount)
        {
            items.Add(null);
        }

    }

    public bool MoveSlot(int from, int to)
    {
        if (from < 0 || to < 0 || from >= items.Count || to >= items.Count || from == to) return false;
        var source = items[from];
        if (source == null || source.item == null || source.quantity <= 0) return false;
        var destination = items[to];
        if (destination == null || destination.item == null || destination.quantity <= 0)
        { items[to] = source; items[from] = null; }
        else if (destination.item == source.item)
        {
            int amount = Mathf.Min(source.quantity, Mathf.Max(0, Mathf.Max(1, source.item.maxStack) - destination.quantity));
            if (amount <= 0) return false;
            destination.quantity += amount;
            source.quantity -= amount;
            if (source.quantity == 0) items[from] = null;
        }
        else { items[from] = destination; items[to] = source; }
        OnInventoryChanged?.Invoke();  // Phát sự kiện làm mới giao diện Hotbar & Túi đồ
        return true;
    }

    // =========================================================
    // ADD ITEM
    // =========================================================

    public bool AddItem(ItemData item, int amount)
    {
        // Reject the whole operation if it would only partly fit (important for harvesting).
        if (!CanAddItem(item, amount)) return false;  // Từ chối toàn bộ nếu túi không đủ chỗ (ngăn mất đồ khi thu hoạch)
        if (item == null)
        {
            Debug.LogWarning(
                "Inventory: ItemData đang bị NULL!"
            );

            return false;
        }

        if (amount <= 0)
        {
            Debug.LogWarning(
                "Inventory: Số lượng vật phẩm phải lớn hơn 0!"
            );

            return false;
        }

        int maxStack = Mathf.Max(1, item.maxStack);
        int remaining = amount;

        // =====================================================
        // 1. Ưu tiên gộp vào các stack cùng loại đã có sẵn
        // =====================================================

        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] == null ||
                items[i].item == null)
            {
                continue;
            }

            if (items[i].item != item)
            {
                continue;
            }

            if (items[i].quantity >= maxStack)
            {
                continue;
            }

            int space =
                maxStack - items[i].quantity;

            int amountToAdd =
                Mathf.Min(space, remaining);

            items[i].quantity += amountToAdd;
            remaining -= amountToAdd;
if (remaining <= 0)
            {
OnInventoryChanged?.Invoke();  // Phát sự kiện làm mới giao diện Hotbar & Túi đồ

                return true;
            }
        }

        // =====================================================
        // 2. Tạo stack mới tại các slot trống còn lại
        // =====================================================

        while (remaining > 0)
        {
            int emptySlot = FindEmptySlot();

            if (emptySlot == -1)
            {
return false;
            }

            int amountToAdd =
                Mathf.Min(maxStack, remaining);

            items[emptySlot] =
                new ItemStack(item, amountToAdd);

            remaining -= amountToAdd;
}
OnInventoryChanged?.Invoke();  // Phát sự kiện làm mới giao diện Hotbar & Túi đồ

        return true;
    }

    // =========================================================
    // REMOVE ITEM
    // =========================================================

    public bool CanAddItem(ItemData item, int amount)
    {
        if (item == null || amount <= 0) return false;
        long capacity = 0;
        int maxStack = Mathf.Max(1, item.maxStack);
        foreach (var stack in items)
        {
            if (stack == null || stack.item == null) capacity += maxStack;
            else if (stack.item == item) capacity += Mathf.Max(0, maxStack - stack.quantity);
            if (capacity >= amount) return true;
        }
        return false;
    }

    public bool RemoveItem(ItemData item, int amount)
    {
        if (item == null || amount <= 0)
        {
            return false;
        }

        long available=0;
        foreach(var stack in items) if(stack!=null && stack.item==item) available+=stack.quantity;
        if(available<amount)return false;
        int remaining = amount;

        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] == null)
            {
                continue;
            }

            if (items[i].item != item)
            {
                continue;
            }

            int removeAmount =
                Mathf.Min(
                    items[i].quantity,
                    remaining
                );

            items[i].quantity -= removeAmount;
            remaining -= removeAmount;

            if (items[i].quantity <= 0)
            {
                items[i] = null;
            }

            if (remaining <= 0)
            {
                // Thông báo cập nhật giao diện túi đồ
                OnInventoryChanged?.Invoke();  // Phát sự kiện làm mới giao diện Hotbar & Túi đồ

                return true;
            }
        }

        return false;
    }

    // =========================================================
    // DROP ITEM
    // =========================================================

    public bool DropItem(
        int slotIndex,
        int amount,
        Vector3 dropPosition)
    {
        if (slotIndex < 0 ||
            slotIndex >= items.Count)
        {
            return false;
        }

        if (items[slotIndex] == null)
        {
            return false;
        }

        ItemData item =
            items[slotIndex].item;

        if (item == null)
        {
            return false;
        }

        if(amount<=0 || items[slotIndex].quantity<=0)return false;
        int amountToDrop =
            Mathf.Min(
                amount,
                items[slotIndex].quantity
            );

        // Create a correctly typed world stack before removing inventory contents.
        var pickup = Collectable.SpawnDrop(item, amountToDrop, transform.position, dropPosition);
        if (pickup == null) return false;
        items[slotIndex].quantity -= amountToDrop;

        if (items[slotIndex].quantity <= 0)
        {
            items[slotIndex] = null;
        }
        // Thông báo cập nhật giao diện túi đồ
        OnInventoryChanged?.Invoke();  // Phát sự kiện làm mới giao diện Hotbar & Túi đồ

        return true;
    }

    // =========================================================
    // REMOVE ITEM FROM SLOT
    // =========================================================

    public bool RemoveItemFromSlot(
        int slotIndex,
        int amount)
    {
        if (slotIndex < 0 ||
            slotIndex >= items.Count)
        {
            return false;
        }

        if (amount <= 0)
        {
            return false;
        }

        ItemStack stack =
            items[slotIndex];

        if (stack == null ||
            stack.item == null ||
            stack.quantity <= 0)
        {
            return false;
        }

        if (stack.quantity < amount)
        {
            return false;
        }

        stack.quantity -= amount;

        if (stack.quantity <= 0)
        {
            items[slotIndex] = null;
        }

        OnInventoryChanged?.Invoke();  // Phát sự kiện làm mới giao diện Hotbar & Túi đồ

        return true;
    }

    // =========================================================
    // FIND EMPTY SLOT
    // =========================================================

    private int FindEmptySlot()
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] == null ||
                items[i].item == null ||
                items[i].quantity <= 0)
            {
                return i;
            }
        }

        return -1;
    }

    // =========================================================
    // GET ITEMS
    // =========================================================

    public List<ItemStack> GetItems()
    {
        return items;
    }

    // =========================================================
    // GET SLOT COUNT
    // =========================================================

    public int GetSlotCount()
    {
        return slotCount;
    }

    public bool SplitHalfToEmpty(int from)
    {
        if (from < 0 || from >= items.Count) return false;
        var source = items[from];
        if (source == null || source.item == null || source.quantity <= 1) return false;
        int empty = FindEmptySlot();
        if (empty == -1) return false;
        int splitAmount = source.quantity / 2;
        if (splitAmount <= 0) return false;
        source.quantity -= splitAmount;
        items[empty] = new ItemStack(source.item, splitAmount);
        OnInventoryChanged?.Invoke();  // Phát sự kiện làm mới giao diện Hotbar & Túi đồ
        return true;
    }

    public bool SplitSlotTo(int from, int to, int requestedAmount = -1)
    {
        if (from < 0 || to < 0 || from >= items.Count || to >= items.Count || from == to) return false;
        var source = items[from];
        if (source == null || source.item == null || source.quantity <= 1) return false;
        int amount = requestedAmount > 0 ? Mathf.Min(requestedAmount, source.quantity - 1) : source.quantity / 2;
        if (amount <= 0) return false;
        int maxStack = Mathf.Max(1, source.item.maxStack);
        var dest = items[to];
        if (dest == null || dest.item == null || dest.quantity <= 0)
        {
            source.quantity -= amount;
            items[to] = new ItemStack(source.item, amount);
        }
        else if (dest.item == source.item)
        {
            int space = Mathf.Max(0, maxStack - dest.quantity);
            int transfer = Mathf.Min(amount, space);
            if (transfer <= 0) return false;
            source.quantity -= transfer;
            dest.quantity += transfer;
        }
        else
        {
            return false;
        }
        if (source.quantity <= 0) items[from] = null;
        OnInventoryChanged?.Invoke();  // Phát sự kiện làm mới giao diện Hotbar & Túi đồ
        return true;
    }

    public bool DiscardSlot(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= items.Count) return false;
        var stack = items[slotIndex];
        if (stack == null || stack.item == null || stack.quantity <= 0) return false;
        items[slotIndex] = null;
        OnInventoryChanged?.Invoke();  // Phát sự kiện làm mới giao diện Hotbar & Túi đồ
        return true;
    }

    internal List<ItemStack> CaptureTradeSnapshot() => items.ConvertAll(s => s == null || (s.item == null && s.quantity == 0) ? null : new ItemStack(s.item, s.quantity));
    internal void ApplyTradeSnapshot(List<ItemStack> snapshot) { items = snapshot; }
    internal void PublishTradeChange()
    {
        if(OnInventoryChanged==null)return;
        foreach(System.Action callback in OnInventoryChanged.GetInvocationList())
            try { callback(); } catch(System.Exception ex) { Debug.LogException(ex); }
    }
}

