// ============================================================================
// [CHỨC NĂNG]: Quản lý Lò Nung & Bếp Nấu Ăn
// [MODULE]:    Assets/Script/Core/Crafting/
// [MÔ TẢ]:     Xử lý công thức nấu ăn tức thì (16 món) và tiến trình nung quặng theo thời gian thực.
// ============================================================================
using System;
using System.Collections.Generic;
using FarmDungeon;
using FarmGame.Audio;
using UnityEngine;

namespace FarmGame.Crafting
{
    /// <summary>
    /// Persistent runtime manager for all Smelting Furnaces and Cooking Ovens.
    /// Tracks timed smelting jobs across scene transitions, sleep/day advancement, and Save/Load,
    /// and executes atomic Inventory transactions for both smelting and instant cooking.
    /// </summary>
    [DefaultExecutionOrder(-210)]
    public sealed class CraftingStationManager : MonoBehaviour
    {
        public static CraftingStationManager Instance { get; private set; }
        public static event Action OnJobsChanged;

        private readonly Dictionary<string, FurnaceJobRecord> jobs = new(StringComparer.Ordinal);
        private CraftingStationDatabase database;
        private bool committing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            OnJobsChanged = null;
        }

        public static CraftingStationManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("CraftingStationManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<CraftingStationManager>();
            return Instance;
        }

        public CraftingStationDatabase Database
        {
            get
            {
                if (database == null) database = CraftingStationDatabase.LoadDefault();
                return database;
            }
        }

        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            database = CraftingStationDatabase.LoadDefault();
        }

        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public double CurrentGameMinute =>
            FarmGameTime.Instance != null ? FarmGameTime.Instance.AbsoluteGameMinutes : 0.0;

        public int ActiveJobCount => jobs.Count;

        public int CompleteAllActiveJobsNow()
        {
            if (jobs.Count == 0) return 0;
            double now = CurrentGameMinute;
            int updated = 0;
            foreach (var kv in jobs)
            {
                var job = kv.Value;
                if (job != null && !job.IsCompleted(now))
                {
                    job.startGameMinute = now - Math.Max(1.0, job.durationGameMinutes);
                    updated++;
                }
            }
            if (updated > 0)
            {
                OnJobsChanged?.Invoke();
                DungeonPlayer.Instance?.MarkDirty();
            }
            return updated;
        }

        public FurnaceJobRecord GetJob(string stationId)
        {
            if (string.IsNullOrWhiteSpace(stationId)) return null;
            return jobs.TryGetValue(stationId, out var job) ? job : null;
        }

        public bool HasActiveJob(string stationId) => GetJob(stationId) != null;

        public bool IsJobCompleted(string stationId)
        {
            var job = GetJob(stationId);
            return job != null && job.IsCompleted(CurrentGameMinute);
        }

        public ItemData ResolveItem(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return null;
            var content = DungeonPlayer.Instance != null ? DungeonPlayer.Instance.content : Resources.Load<DungeonContent>("DungeonContent");
            var found = content != null ? content.FindItem(itemId) : null;
            if (found != null) return found;

            var db = Database;
            if (db != null)
            {
                foreach (var r in db.smeltingRecipes)
                    if (r != null && r.outputItem != null && r.outputItem.itemID == itemId) return r.outputItem;
                foreach (var r in db.cookingRecipes)
                    if (r != null && r.outputItem != null && r.outputItem.itemID == itemId) return r.outputItem;
            }
            return null;
        }

        // =====================================================================
        // INVENTORY HELPERS (DETACHED SNAPSHOT SIMULATION — ZERO DUPES / LOSS)
        // =====================================================================

        public static int CountOwned(Inventory inventory, ItemData item)
        {
            if (inventory == null || item == null) return 0;
            int total = 0;
            var items = inventory.GetItems();
            for (int i = 0; i < items.Count; i++)
            {
                var stack = items[i];
                if (stack != null && stack.item == item && stack.quantity > 0)
                    total += stack.quantity;
            }
            return total;
        }

        public static int ComputeBatchDurationMinutes(CraftingRecipeEntry recipe, int batchCount)
        {
            if (recipe == null || recipe.processGameMinutes <= 0 || batchCount <= 0) return 0;
            if (batchCount == 1) return recipe.processGameMinutes;
            // First item takes full time, each additional item in the batch adds 40% time (minimum 5 game minutes)
            int extraPerUnit = Mathf.Max(5, Mathf.RoundToInt(recipe.processGameMinutes * 0.4f));
            return recipe.processGameMinutes + (batchCount - 1) * extraPerUnit;
        }

        public static int ComputeMaxCraftCount(Inventory inventory, CraftingRecipeEntry recipe, int cap = 99)
        {
            if (inventory == null || recipe == null || !recipe.IsValid) return 0;
            int maxByIngredients = cap;
            for (int i = 0; i < recipe.ingredients.Count; i++)
            {
                var ing = recipe.ingredients[i];
                if (ing == null || ing.item == null || ing.amount <= 0) return 0;
                int owned = CountOwned(inventory, ing.item);
                maxByIngredients = Mathf.Min(maxByIngredients, owned / ing.amount);
                if (maxByIngredients <= 0) return 0;
            }

            if (recipe.stationKind == CraftingStationKind.SmeltingFurnace)
                return maxByIngredients;

            // For instant cooking, verify the output fits into the snapshot after deducting ingredients
            int best = 0;
            for (int count = maxByIngredients; count >= 1; count--)
            {
                var planned = inventory.CaptureTradeSnapshot();
                if (TryConsumeIngredientsOnSnapshot(planned, recipe, count) &&
                    TryAddItemToSnapshot(planned, recipe.outputItem, recipe.outputAmount * count))
                {
                    best = count;
                    break;
                }
            }
            return best;
        }

        private static bool TryConsumeIngredientsOnSnapshot(List<ItemStack> snapshot, CraftingRecipeEntry recipe, int batchCount)
        {
            if (snapshot == null || recipe == null || batchCount <= 0) return false;
            for (int i = 0; i < recipe.ingredients.Count; i++)
            {
                var ing = recipe.ingredients[i];
                if (ing == null || ing.item == null || ing.amount <= 0) return false;
                long needLong = (long)ing.amount * batchCount;
                if (needLong <= 0 || needLong > int.MaxValue) return false;
                int remaining = (int)needLong;

                for (int s = 0; s < snapshot.Count && remaining > 0; s++)
                {
                    var st = snapshot[s];
                    if (st != null && st.item == ing.item && st.quantity > 0)
                    {
                        int take = Mathf.Min(remaining, st.quantity);
                        st.quantity -= take;
                        remaining -= take;
                        if (st.quantity <= 0) snapshot[s] = null;
                    }
                }
                if (remaining > 0) return false;
            }
            return true;
        }

        private static bool TryAddItemToSnapshot(List<ItemStack> snapshot, ItemData item, int quantity)
        {
            if (snapshot == null || item == null || quantity <= 0) return false;
            int maxStack = Mathf.Max(1, item.maxStack);
            int remaining = quantity;

            for (int i = 0; i < snapshot.Count && remaining > 0; i++)
            {
                var st = snapshot[i];
                if (st != null && st.item == item && st.quantity < maxStack)
                {
                    int add = Mathf.Min(remaining, maxStack - st.quantity);
                    st.quantity += add;
                    remaining -= add;
                }
            }
            for (int i = 0; i < snapshot.Count && remaining > 0; i++)
            {
                var st = snapshot[i];
                if (st == null || st.item == null || st.quantity <= 0)
                {
                    int add = Mathf.Min(remaining, maxStack);
                    snapshot[i] = new ItemStack(item, add);
                    remaining -= add;
                }
            }
            return remaining == 0;
        }

        // =====================================================================
        // SMELTING FURNACE OPERATIONS (Craftables._9)
        // =====================================================================

        public bool CanStartSmelting(string stationId, Inventory inventory, CraftingRecipeEntry recipe, int batchCount, out string reason)
        {
            if (committing)
            {
                reason = "Đang xử lý...";
                return false;
            }
            if (string.IsNullOrWhiteSpace(stationId) || inventory == null || recipe == null || !recipe.IsValid ||
                recipe.stationKind != CraftingStationKind.SmeltingFurnace || batchCount <= 0)
            {
                reason = "Công thức nung không hợp lệ.";
                return false;
            }
            if (HasActiveJob(stationId))
            {
                reason = "Lò nung đang hoạt động! Hãy thu hoạch hoặc hủy mẻ hiện tại trước.";
                return false;
            }

            for (int i = 0; i < recipe.ingredients.Count; i++)
            {
                var ing = recipe.ingredients[i];
                int need = ing.amount * batchCount;
                int owned = CountOwned(inventory, ing.item);
                if (owned < need)
                {
                    reason = $"Thiếu {ing.item.itemName} (cần {need}, đang có {owned}).";
                    return false;
                }
            }

            reason = "";
            return true;
        }

        public bool StartSmelting(string stationId, Inventory inventory, CraftingRecipeEntry recipe, int batchCount, out string message)
        {
            if (!CanStartSmelting(stationId, inventory, recipe, batchCount, out message))
                return false;

            var before = inventory.CaptureTradeSnapshot();
            var planned = inventory.CaptureTradeSnapshot();
            if (!TryConsumeIngredientsOnSnapshot(planned, recipe, batchCount))
            {
                message = "Không đủ nguyên liệu để bắt đầu nung.";
                return false;
            }

            int duration = Mathf.Max(1, ComputeBatchDurationMinutes(recipe, batchCount));
            var job = new FurnaceJobRecord
            {
                stationId = stationId,
                recipeId = recipe.recipeId,
                outputItemId = recipe.outputItem.itemID,
                outputAmount = recipe.outputAmount * batchCount,
                batchCount = batchCount,
                startGameMinute = CurrentGameMinute,
                durationGameMinutes = duration,
                consumedIngredients = new List<RefundIngredientRecord>()
            };
            for (int i = 0; i < recipe.ingredients.Count; i++)
            {
                var ing = recipe.ingredients[i];
                job.consumedIngredients.Add(new RefundIngredientRecord
                {
                    itemId = ing.item.itemID,
                    amount = ing.amount * batchCount
                });
            }

            committing = true;
            try
            {
                try
                {
                    inventory.ApplyTradeSnapshot(planned);
                    jobs[stationId] = job;
                }
                catch (Exception ex)
                {
                    inventory.ApplyTradeSnapshot(before);
                    jobs.Remove(stationId);
                    Debug.LogException(ex);
                    message = "Không thể bắt đầu nung quặng.";
                    return false;
                }

                inventory.PublishTradeChange();
                OnJobsChanged?.Invoke();
                DungeonPlayer.Instance?.MarkDirty();
                GameplaySFXManager.PlayCraft();
                message = $"Đang nung {recipe.outputItem.itemName} ×{job.outputAmount} ({duration} phút trong game).";
                return true;
            }
            finally
            {
                committing = false;
            }
        }

        public bool CollectSmeltingResult(string stationId, Inventory inventory, out string message)
        {
            if (committing)
            {
                message = "Đang xử lý...";
                return false;
            }
            if (string.IsNullOrWhiteSpace(stationId) || inventory == null)
            {
                message = "Dữ liệu lò nung không hợp lệ.";
                return false;
            }
            if (!jobs.TryGetValue(stationId, out var job) || job == null)
            {
                message = "Lò nung hiện đang trống.";
                return false;
            }
            if (!job.IsCompleted(CurrentGameMinute))
            {
                int rem = Mathf.CeilToInt((float)job.GetRemainingMinutes(CurrentGameMinute));
                message = $"Đang nung, còn khoảng {rem} phút trong game nữa!";
                return false;
            }

            var outputItem = ResolveItem(job.outputItemId);
            if (outputItem == null)
            {
                message = "Không tìm thấy vật phẩm thành phẩm.";
                return false;
            }

            var before = inventory.CaptureTradeSnapshot();
            var planned = inventory.CaptureTradeSnapshot();
            if (!TryAddItemToSnapshot(planned, outputItem, job.outputAmount))
            {
                message = "Túi đồ đã đầy! Hãy dọn trống một ô rồi thu hoạch.";
                return false;
            }

            committing = true;
            try
            {
                try
                {
                    inventory.ApplyTradeSnapshot(planned);
                    jobs.Remove(stationId);
                }
                catch (Exception ex)
                {
                    inventory.ApplyTradeSnapshot(before);
                    jobs[stationId] = job;
                    Debug.LogException(ex);
                    message = "Thu hoạch thất bại.";
                    return false;
                }

                inventory.PublishTradeChange();
                OnJobsChanged?.Invoke();
                DungeonPlayer.Instance?.MarkDirty();
                GameplaySFXManager.PlayCraft();
                message = $"Đã thu hoạch {outputItem.itemName} ×{job.outputAmount}!";
                return true;
            }
            finally
            {
                committing = false;
            }
        }

        public bool CancelSmelting(string stationId, Inventory inventory, out string message)
        {
            if (committing)
            {
                message = "Đang xử lý...";
                return false;
            }
            if (string.IsNullOrWhiteSpace(stationId) || inventory == null || !jobs.TryGetValue(stationId, out var job) || job == null)
            {
                message = "Không có mẻ nung nào để hủy.";
                return false;
            }

            var before = inventory.CaptureTradeSnapshot();
            var planned = inventory.CaptureTradeSnapshot();
            if (job.consumedIngredients != null)
            {
                for (int i = 0; i < job.consumedIngredients.Count; i++)
                {
                    var rec = job.consumedIngredients[i];
                    var item = ResolveItem(rec.itemId);
                    if (item != null && rec.amount > 0 && !TryAddItemToSnapshot(planned, item, rec.amount))
                    {
                        message = "Túi đồ không đủ chỗ trống để hoàn trả nguyên liệu!";
                        return false;
                    }
                }
            }

            committing = true;
            try
            {
                try
                {
                    inventory.ApplyTradeSnapshot(planned);
                    jobs.Remove(stationId);
                }
                catch (Exception ex)
                {
                    inventory.ApplyTradeSnapshot(before);
                    jobs[stationId] = job;
                    Debug.LogException(ex);
                    message = "Không thể hủy mẻ nung.";
                    return false;
                }

                inventory.PublishTradeChange();
                OnJobsChanged?.Invoke();
                DungeonPlayer.Instance?.MarkDirty();
                message = "Đã hủy mẻ nung và hoàn trả toàn bộ nguyên liệu.";
                return true;
            }
            finally
            {
                committing = false;
            }
        }

        // =====================================================================
        // COOKING OVEN OPERATIONS (Craftables._17)
        // =====================================================================

        public bool CanCook(Inventory inventory, CraftingRecipeEntry recipe, int batchCount, out string reason)
        {
            if (committing)
            {
                reason = "Đang xử lý...";
                return false;
            }
            if (inventory == null || recipe == null || !recipe.IsValid ||
                recipe.stationKind != CraftingStationKind.CookingOven || batchCount <= 0)
            {
                reason = "Công thức nấu ăn không hợp lệ.";
                return false;
            }

            for (int i = 0; i < recipe.ingredients.Count; i++)
            {
                var ing = recipe.ingredients[i];
                int need = ing.amount * batchCount;
                int owned = CountOwned(inventory, ing.item);
                if (owned < need)
                {
                    reason = $"Thiếu {ing.item.itemName} (cần {need}, đang có {owned}).";
                    return false;
                }
            }

            var sim = inventory.CaptureTradeSnapshot();
            if (!TryConsumeIngredientsOnSnapshot(sim, recipe, batchCount))
            {
                reason = "Không đủ nguyên liệu.";
                return false;
            }
            if (!TryAddItemToSnapshot(sim, recipe.outputItem, recipe.outputAmount * batchCount))
            {
                reason = "Túi đồ không đủ chỗ trống cho món ăn!";
                return false;
            }

            reason = "";
            return true;
        }

        public bool CookInstant(Inventory inventory, CraftingRecipeEntry recipe, int batchCount, out string message)
        {
            if (!CanCook(inventory, recipe, batchCount, out message))
                return false;

            var before = inventory.CaptureTradeSnapshot();
            var planned = inventory.CaptureTradeSnapshot();
            int totalOut = recipe.outputAmount * batchCount;
            if (!TryConsumeIngredientsOnSnapshot(planned, recipe, batchCount) ||
                !TryAddItemToSnapshot(planned, recipe.outputItem, totalOut))
            {
                message = "Không thể nấu món ăn này.";
                return false;
            }

            committing = true;
            try
            {
                try
                {
                    inventory.ApplyTradeSnapshot(planned);
                }
                catch (Exception ex)
                {
                    inventory.ApplyTradeSnapshot(before);
                    Debug.LogException(ex);
                    message = "Nấu ăn thất bại.";
                    return false;
                }

                inventory.PublishTradeChange();
                OnJobsChanged?.Invoke();
                DungeonPlayer.Instance?.MarkDirty();
                GameplaySFXManager.PlayCook();
                message = $"Đã nấu {recipe.outputItem.itemName} ×{totalOut}!";
                return true;
            }
            finally
            {
                committing = false;
            }
        }

        // =====================================================================
        // SAVE / LOAD
        // =====================================================================

        public void ResetState()
        {
            jobs.Clear();
            OnJobsChanged?.Invoke();
        }

        public CraftingStationsSaveData ExportSaveData()
        {
            var data = new CraftingStationsSaveData();
            foreach (var kv in jobs)
            {
                if (kv.Value != null && !string.IsNullOrWhiteSpace(kv.Value.stationId))
                    data.activeJobs.Add(kv.Value.Clone());
            }
            return data;
        }

        public void ImportSaveData(CraftingStationsSaveData data)
        {
            jobs.Clear();
            if (data != null && data.activeJobs != null)
            {
                for (int i = 0; i < data.activeJobs.Count; i++)
                {
                    var rec = data.activeJobs[i];
                    if (rec == null || string.IsNullOrWhiteSpace(rec.stationId) || string.IsNullOrWhiteSpace(rec.outputItemId) || rec.outputAmount <= 0)
                        continue;
                    jobs[rec.stationId] = rec.Clone();
                }
            }
            OnJobsChanged?.Invoke();
        }
    }
}
