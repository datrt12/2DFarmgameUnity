// ============================================================================
// [CHỨC NĂNG]: Rương Chứa Đồ Bền vững Trong Nhà
// [MODULE]:    Assets/Script/Core/Farmhouse/
// [MÔ TẢ]:     Quản lý kho lưu trữ vật phẩm riêng của rương và cho phép chuyển đồ qua lại với túi.
// ============================================================================
using System;
using System.Collections.Generic;
using FarmDungeon;
using FarmGame.MenuSystem;
using UnityEngine;

namespace FarmGame.Farmhouse
{
    /// <summary>
    /// Persistent Storage Chest integrated with the existing Inventory & DungeonSaveData system.
    /// Supports 20 item stacks (max 99 each) and survives scene transitions & Save/Load.
    /// </summary>
    public sealed class ChestInteractable : FarmhouseInteractableBase
    {
        public const int DefaultCapacity = 20;

        public string chestId = "farmhouse_chest_1";
        [SerializeField, Min(10)] private int slotCount = DefaultCapacity;

        private readonly List<ItemStack> items = new();
        public event Action OnChestChanged;

        public int SlotCount => Mathf.Max(DefaultCapacity, slotCount);
        public IReadOnlyList<ItemStack> Items
        {
            get
            {
                EnsureInitialized();
                return items;
            }
        }

        private void Reset()
        {
            interactRadius = 1.9f;
            promptLocalizationKey = "house.chest_prompt";
            requiresInside = true;
            requiresOutside = false;
        }

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake() => EnsureInitialized();

        private void EnsureInitialized()
        {
            int cap = SlotCount;
            while (items.Count < cap) items.Add(null);
        }

        public override void Interact(DungeonPlayer player)
        {
            if (player == null || player.Inventory == null) return;
            EnsureInitialized();
            FarmhouseInteractionUI.EnsureInstance().OpenChestUI(this, player.Inventory);
        }

        public bool CanAddItem(ItemData item, int amount)
        {
            EnsureInitialized();
            if (item == null || amount <= 0) return false;
            int maxStack = Mathf.Max(1, item.maxStack);
            long cap = 0;
            for (int i = 0; i < items.Count; i++)
            {
                var s = items[i];
                if (s == null || s.item == null || s.quantity <= 0) cap += maxStack;
                else if (s.item == item) cap += Mathf.Max(0, maxStack - s.quantity);
                if (cap >= amount) return true;
            }
            return false;
        }

        public bool AddItem(ItemData item, int amount)
        {
            if (!CanAddItem(item, amount)) return false;
            int maxStack = Mathf.Max(1, item.maxStack);
            int remaining = amount;

            for (int i = 0; i < items.Count && remaining > 0; i++)
            {
                var s = items[i];
                if (s != null && s.item == item && s.quantity < maxStack)
                {
                    int add = Mathf.Min(maxStack - s.quantity, remaining);
                    s.quantity += add;
                    remaining -= add;
                }
            }
            for (int i = 0; i < items.Count && remaining > 0; i++)
            {
                var s = items[i];
                if (s == null || s.item == null || s.quantity <= 0)
                {
                    int add = Mathf.Min(maxStack, remaining);
                    items[i] = new ItemStack(item, add);
                    remaining -= add;
                }
            }

            NotifyChanged();
            return true;
        }

        public bool RemoveFromSlot(int slotIndex, int amount)
        {
            EnsureInitialized();
            if (slotIndex < 0 || slotIndex >= items.Count || amount <= 0) return false;
            var s = items[slotIndex];
            if (s == null || s.item == null || s.quantity < amount) return false;
            s.quantity -= amount;
            if (s.quantity <= 0) items[slotIndex] = null;
            NotifyChanged();
            return true;
        }

        public bool TransferFromPlayerSlot(Inventory playerInv, int playerSlotIndex, bool singleItem)
        {
            if (playerInv == null) return false;
            var pItems = playerInv.GetItems();
            if (playerSlotIndex < 0 || playerSlotIndex >= pItems.Count) return false;
            var stack = pItems[playerSlotIndex];
            if (stack == null || stack.item == null || stack.quantity <= 0) return false;

            int qty = singleItem ? 1 : stack.quantity;
            if (!CanAddItem(stack.item, qty))
            {
                UIAudioController.PlayError();
                DungeonPlayer.Instance?.HUD?.Toast(LocalizationManager.Get("house.chest_full"));
                return false;
            }
            if (!playerInv.RemoveItemFromSlot(playerSlotIndex, qty)) return false;
            AddItem(stack.item, qty);
            UIAudioController.PlayClick();
            return true;
        }

        public bool TransferToPlayerInventory(Inventory playerInv, int chestSlotIndex, bool singleItem)
        {
            EnsureInitialized();
            if (playerInv == null || chestSlotIndex < 0 || chestSlotIndex >= items.Count) return false;
            var stack = items[chestSlotIndex];
            if (stack == null || stack.item == null || stack.quantity <= 0) return false;

            int qty = singleItem ? 1 : stack.quantity;
            if (!playerInv.CanAddItem(stack.item, qty))
            {
                UIAudioController.PlayError();
                DungeonPlayer.Instance?.HUD?.Toast(LocalizationManager.Get("house.bag_full"));
                return false;
            }
            var item = stack.item;
            if (!RemoveFromSlot(chestSlotIndex, qty)) return false;
            playerInv.AddItem(item, qty);
            UIAudioController.PlayClick();
            return true;
        }

        public FarmhouseChestSaveEntry ExportSave()
        {
            EnsureInitialized();
            var entry = new FarmhouseChestSaveEntry { chestId = chestId };
            for (int i = 0; i < items.Count; i++)
            {
                var s = items[i];
                if (s != null && s.item != null && s.quantity > 0)
                {
                    entry.slots.Add(new SavedSlot { slot = i, id = s.item.itemID, quantity = s.quantity });
                }
            }
            return entry;
        }

        public void ImportSave(FarmhouseChestSaveEntry entry, DungeonContent content)
        {
            EnsureInitialized();
            for (int i = 0; i < items.Count; i++) items[i] = null;
            if (entry?.slots != null && content != null)
            {
                foreach (var s in entry.slots)
                {
                    if (s == null || s.slot < 0 || s.slot >= items.Count || s.quantity <= 0) continue;
                    var item = content.FindItem(s.id);
                    if (item != null)
                        items[s.slot] = new ItemStack(item, Mathf.Min(s.quantity, Mathf.Max(1, item.maxStack)));
                }
            }
            OnChestChanged?.Invoke();
        }

        private void NotifyChanged()
        {
            OnChestChanged?.Invoke();
            DungeonPlayer.Instance?.MarkDirty();
        }
    }
}
