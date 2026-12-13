// ============================================================================
// [CHỨC NĂNG]: Quản lý Nâng cấp Công cụ Thợ rèn (2 Ngày)
// [MODULE]:    Assets/Script/Core/NPCShop/
// [MÔ TẢ]:     Nhận đơn rèn nâng cấp, tính ngày hoàn thành theo lịch game và trả công cụ bậc mới.
// ============================================================================
using System;
using System.Collections.Generic;
using FarmDungeon;
using FarmGame.Audio;
using UnityEngine;

namespace FarmGame.NPCShop
{
    /// <summary>
    /// Persistent runtime manager for Stardew Valley-style Blacksmith Tool Upgrades.
    /// - Tracks active upgrade job (1 active job at a time).
    /// - Completion strictly uses FarmGameTime calendar day progression (2 in-game days).
    /// - Atomic submission & safe retrieval (never loses tools if Inventory is full).
    /// - Fully integrated with DungeonSaveData for Save/Load persistence.
    /// </summary>
    [DefaultExecutionOrder(-900)]
    public sealed class ToolUpgradeManager : MonoBehaviour
    {
        public static ToolUpgradeManager Instance { get; private set; }

        [SerializeField] private ToolUpgradeConfig config;

        public ToolUpgradeConfig Config
        {
            get
            {
                if (config == null) config = ToolUpgradeConfig.Load();
                return config;
            }
            set => config = value;
        }

        public ToolUpgradeJob ActiveJob { get; private set; }
        public ToolUpgradeTier TrashCanTier { get; private set; } = ToolUpgradeTier.Basic;
        public int TotalUpgradesCompleted { get; private set; }

        public bool HasActiveJob => ActiveJob != null && ActiveJob.IsActive;
        public bool HasCompletedJobReady => ActiveJob != null && ActiveJob.IsReadyToRetrieve;
        public float TrashCanRefundFraction => ToolUpgradeConfig.GetTrashCanRefundFraction(TrashCanTier);

        public event Action OnUpgradeStateChanged;

        private bool committing;
        private FarmGameTime boundClock;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap() => EnsureInstance();

        public static ToolUpgradeManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("ToolUpgradeManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<ToolUpgradeManager>();
            return Instance;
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
            if (config == null) config = ToolUpgradeConfig.Load();
        }

        // [Kích hoạt] Đăng ký lắng nghe sự kiện hệ thống
        private void OnEnable()
        {
            BindClock();
        }

        // [Cập nhật khung hình] Xử lý đầu vào, trạng thái và logic thời gian thực
        private void Update()
        {
            if (boundClock == null && FarmGameTime.Instance != null)
                BindClock();
        }

        // [Vô hiệu hóa] Hủy đăng ký sự kiện để tránh rò rỉ bộ nhớ
        private void OnDisable()
        {
            if (boundClock != null)
            {
                boundClock.DayChanged -= HandleDayChanged;
                boundClock = null;
            }
        }

        // [Hủy đối tượng] Dọn dẹp tài nguyên và ngắt kết nối sự kiện
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void BindClock()
        {
            var clock = FarmGameTime.Instance;
            if (clock == null || boundClock == clock) return;
            if (boundClock != null) boundClock.DayChanged -= HandleDayChanged;
            boundClock = clock;
            boundClock.DayChanged += HandleDayChanged;
            EvaluateCompletion(notifyPlayer: false);
        }

        // =====================================================================
        // CALENDAR DAY MATH (NO REAL-TIME TIMERS!)
        // =====================================================================

        public static int DateToDaySerial(GameDate date)
        {
            if (!date.IsValid) return 0;
            return (int)(new DateTime(date.year, date.month, date.day).Ticks / TimeSpan.TicksPerDay);
        }

        public static GameDate AddGameDays(GameDate date, int days)
        {
            if (!date.IsValid) date = new GameDate(2026, 3, 1);
            var dt = new DateTime(date.year, date.month, date.day).AddDays(days);
            return new GameDate(dt.Year, dt.Month, dt.Day);
        }

        public int GetCurrentDaySerial()
        {
            var clock = FarmGameTime.Instance;
            return clock != null ? DateToDaySerial(clock.Date) : DateToDaySerial(new GameDate(2026, 3, 1));
        }

        public GameDate GetCurrentGameDate()
        {
            var clock = FarmGameTime.Instance;
            return clock != null ? clock.Date : new GameDate(2026, 3, 1);
        }

        private void HandleDayChanged()
        {
            EvaluateCompletion(notifyPlayer: true);
        }

        /// <summary>
        /// Checks active job against the current in-game calendar date (or an explicit day serial in tests).
        /// </summary>
        public bool EvaluateCompletion(bool notifyPlayer = true, int? currentDaySerialOverride = null)
        {
            if (ActiveJob == null || ActiveJob.status != ToolUpgradeStatus.InProgress)
                return false;

            int todaySerial = currentDaySerialOverride ?? GetCurrentDaySerial();
            if (todaySerial >= ActiveJob.completionDaySerial)
            {
                ActiveJob.status = ToolUpgradeStatus.Completed;
                OnUpgradeStateChanged?.Invoke();
                DungeonPlayer.Instance?.MarkDirty();
                if (notifyPlayer)
                {
                    DungeonPlayer.Instance?.HUD?.Toast($"⚒ {ActiveJob.toolDisplayName} đã nâng cấp xong! Quay lại gặp Cô gái bán than! để nhận.");
                }
                return true;
            }
            return false;
        }

        // =====================================================================
        // UPGRADE DISCOVERY & VALIDATION
        // =====================================================================

        public List<ToolUpgradeOption> GetAvailableUpgrades(Inventory inventory, PlayerCurrency wallet)
        {
            var list = new List<ToolUpgradeOption>();
            var cfg = Config;
            if (cfg == null || inventory == null || wallet == null) return list;

            var items = inventory.GetItems();
            var seenToolTypes = new HashSet<UpgradeableToolType>();

            // 1. Scan player inventory for upgradeable tools (Hoe, WateringCan, Pickaxe, Axe, Shovel, Scythe)
            for (int i = 0; i < items.Count; i++)
            {
                var stack = items[i];
                if (stack == null || stack.item == null || stack.quantity <= 0) continue;
                if (!cfg.TryIdentifyTool(stack.item, out var line, out var currentTier)) continue;
                if (currentTier >= ToolUpgradeTier.Iridium) continue; // Already max tier
                if (!seenToolTypes.Add(line.toolType)) continue; // Avoid duplicate rows if player holds two of same type

                var option = BuildOption(cfg, line, currentTier, i, stack.item, inventory, wallet);
                if (option != null) list.Add(option);
            }

            // 2. Trash Can (always available until Iridium, unless currently being upgraded)
            var trashLine = cfg.GetLine(UpgradeableToolType.TrashCan);
            if (trashLine != null && TrashCanTier < ToolUpgradeTier.Iridium)
            {
                bool trashBeingUpgraded = HasActiveJob && ActiveJob.toolType == UpgradeableToolType.TrashCan;
                if (!trashBeingUpgraded)
                {
                    var trashOpt = BuildOption(cfg, trashLine, TrashCanTier, -1, null, inventory, wallet);
                    if (trashOpt != null) list.Add(trashOpt);
                }
            }

            return list;
        }

        private ToolUpgradeOption BuildOption(
            ToolUpgradeConfig cfg,
            ToolUpgradeLine line,
            ToolUpgradeTier currentTier,
            int slotIndex,
            ItemData sourceItem,
            Inventory inventory,
            PlayerCurrency wallet)
        {
            if (currentTier >= ToolUpgradeTier.Iridium) return null;
            var nextTier = currentTier + 1;
            var step = cfg.GetStep(currentTier);
            if (step == null || step.toTier != nextTier) return null;

            bool isTrash = line.toolType == UpgradeableToolType.TrashCan;
            ItemData targetItem = isTrash ? null : line.GetItemForTier(nextTier);
            if (!isTrash && targetItem == null) return null;

            int goldCost = isTrash ? step.trashCanGoldCost : step.goldCost;
            int ownedMat = CountMaterial(inventory, step.requiredMaterial);
            bool enoughMoney = wallet.HasEnoughMoney(goldCost);
            bool enoughMat = step.requiredMaterial == null || ownedMat >= step.materialCount;

            string block = "";
            if (HasActiveJob)
                block = HasCompletedJobReady
                    ? "Hãy nhận công cụ đã nâng cấp xong trước!"
                    : $"Đang nâng cấp {ActiveJob.toolDisplayName} (còn {ActiveJob.RemainingDays(GetCurrentDaySerial())} ngày).";
            else if (!enoughMoney && !enoughMat)
                block = $"Thiếu vàng ({goldCost:N0}G) và nguyên liệu ({step.requiredMaterial?.itemName} ×{step.materialCount}).";
            else if (!enoughMoney)
                block = $"Không đủ vàng! Cần {goldCost:N0}G.";
            else if (!enoughMat)
                block = $"Thiếu nguyên liệu! Cần {step.requiredMaterial?.itemName} ×{step.materialCount} (đang có {ownedMat}).";

            return new ToolUpgradeOption
            {
                ToolType = line.toolType,
                InventorySlotIndex = slotIndex,
                SourceItem = sourceItem,
                TargetItem = targetItem,
                DisplayIcon = line.GetIconForTier(nextTier),
                SourceDisplayName = ToolUpgradeConfig.GetToolDisplayName(line.toolType, currentTier),
                TargetDisplayName = ToolUpgradeConfig.GetToolDisplayName(line.toolType, nextTier),
                FromTier = currentTier,
                ToTier = nextTier,
                RequiredMaterial = step.requiredMaterial,
                RequiredMaterialCount = step.materialCount,
                OwnedMaterialCount = ownedMat,
                GoldCost = goldCost,
                DurationDays = Mathf.Max(1, step.durationDays),
                GameplayBenefitSummary = ToolUpgradeConfig.GetGameplayBenefitSummary(line.toolType, nextTier),
                HasEnoughMoney = enoughMoney,
                HasEnoughMaterial = enoughMat,
                CanSubmitNow = !HasActiveJob && enoughMoney && enoughMat,
                BlockReason = block
            };
        }

        public static int CountMaterial(Inventory inventory, ItemData material)
        {
            if (inventory == null || material == null) return 0;
            int total = 0;
            var items = inventory.GetItems();
            for (int i = 0; i < items.Count; i++)
            {
                var s = items[i];
                if (s != null && s.item != null && (s.item == material || s.item.itemID == material.itemID))
                    total += s.quantity;
            }
            return total;
        }

        // =====================================================================
        // SUBMIT TOOL FOR UPGRADE (ATOMIC TRANSACTION)
        // =====================================================================

        public bool CanSubmitUpgrade(
            Inventory inventory,
            PlayerCurrency wallet,
            UpgradeableToolType toolType,
            int inventorySlotIndex,
            out string error)
        {
            error = "";
            if (committing) { error = "Đang xử lý giao dịch nâng cấp."; return false; }
            var cfg = Config;
            if (cfg == null || inventory == null || wallet == null) { error = "Hệ thống nâng cấp chưa sẵn sàng."; return false; }
            if (HasActiveJob)
            {
                error = HasCompletedJobReady
                    ? "Bạn có công cụ đã nâng cấp xong! Hãy nhận lại trước khi gửi món mới."
                    : $"Thợ rèn đang nâng cấp {ActiveJob.toolDisplayName}. Chỉ có thể nâng cấp 1 công cụ mỗi lần.";
                return false;
            }

            var line = cfg.GetLine(toolType);
            if (line == null) { error = "Công cụ này không thuộc danh sách hỗ trợ nâng cấp."; return false; }

            ToolUpgradeTier currentTier;
            if (toolType == UpgradeableToolType.TrashCan)
            {
                currentTier = TrashCanTier;
            }
            else
            {
                var items = inventory.GetItems();
                if (inventorySlotIndex < 0 || inventorySlotIndex >= items.Count || items[inventorySlotIndex] == null || items[inventorySlotIndex].item == null)
                {
                    error = "Không tìm thấy công cụ trong túi đồ.";
                    return false;
                }
                if (!line.TryResolveTier(items[inventorySlotIndex].item, out currentTier))
                {
                    error = "Công cụ không hợp lệ hoặc không thuộc loại được chọn.";
                    return false;
                }
            }

            if (currentTier >= ToolUpgradeTier.Iridium)
            {
                error = "Công cụ đã đạt cấp tối đa (Iridium).";
                return false;
            }

            var step = cfg.GetStep(currentTier);
            if (step == null || step.toTier != currentTier + 1)
            {
                error = "Không có cấu hình nâng cấp cho bậc tiếp theo.";
                return false;
            }

            if (toolType != UpgradeableToolType.TrashCan && line.GetItemForTier(step.toTier) == null)
            {
                error = "Thiếu dữ liệu công cụ bậc tiếp theo.";
                return false;
            }

            int goldCost = toolType == UpgradeableToolType.TrashCan ? step.trashCanGoldCost : step.goldCost;
            if (!wallet.HasEnoughMoney(goldCost))
            {
                error = $"Không đủ vàng! Cần {goldCost:N0}G.";
                return false;
            }

            if (step.requiredMaterial != null && CountMaterial(inventory, step.requiredMaterial) < step.materialCount)
            {
                error = $"Không đủ {step.requiredMaterial.itemName}! Cần {step.materialCount}.";
                return false;
            }

            return true;
        }

        public bool TrySubmitUpgrade(
            Inventory inventory,
            PlayerCurrency wallet,
            UpgradeableToolType toolType,
            int inventorySlotIndex,
            out string message,
            GameDate? dateOverride = null)
        {
            if (!CanSubmitUpgrade(inventory, wallet, toolType, inventorySlotIndex, out message))
                return false;

            var cfg = Config;
            var line = cfg.GetLine(toolType);
            bool isTrash = toolType == UpgradeableToolType.TrashCan;

            ItemData sourceItem = null;
            ToolUpgradeTier currentTier;
            if (isTrash)
            {
                currentTier = TrashCanTier;
            }
            else
            {
                sourceItem = inventory.GetItems()[inventorySlotIndex].item;
                line.TryResolveTier(sourceItem, out currentTier);
            }

            var step = cfg.GetStep(currentTier);
            var targetTier = step.toTier;
            ItemData targetItem = isTrash ? null : line.GetItemForTier(targetTier);
            int goldCost = isTrash ? step.trashCanGoldCost : step.goldCost;
            int durationDays = Mathf.Max(1, step.durationDays);

            // Snapshot for full atomic rollback
            var beforeSlots = inventory.CaptureTradeSnapshot();
            int beforeMoney = wallet.Money;

            var planned = inventory.CaptureTradeSnapshot();

            // 1. Remove the tool itself (for non-TrashCan tools)
            if (!isTrash)
            {
                if (planned[inventorySlotIndex] == null || planned[inventorySlotIndex].item != sourceItem || planned[inventorySlotIndex].quantity < 1)
                {
                    message = "Công cụ trong ô túi đồ đã thay đổi.";
                    return false;
                }
                planned[inventorySlotIndex].quantity -= 1;
                if (planned[inventorySlotIndex].quantity <= 0)
                    planned[inventorySlotIndex] = null;
            }

            // 2. Consume required metal bars
            if (step.requiredMaterial != null && step.materialCount > 0)
            {
                int remaining = step.materialCount;
                for (int i = 0; i < planned.Count && remaining > 0; i++)
                {
                    var s = planned[i];
                    if (s != null && s.item != null && (s.item == step.requiredMaterial || s.item.itemID == step.requiredMaterial.itemID))
                    {
                        int take = Mathf.Min(remaining, s.quantity);
                        s.quantity -= take;
                        remaining -= take;
                        if (s.quantity <= 0) planned[i] = null;
                    }
                }
                if (remaining > 0)
                {
                    message = $"Không đủ {step.requiredMaterial.itemName}.";
                    return false;
                }
            }

            int nextMoney = beforeMoney - goldCost;
            if (nextMoney < 0)
            {
                message = "Không đủ vàng.";
                return false;
            }

            GameDate today = dateOverride ?? GetCurrentGameDate();
            int todaySerial = DateToDaySerial(today);
            GameDate doneDate = AddGameDays(today, durationDays);
            int doneSerial = DateToDaySerial(doneDate);

            // Preserve WateringCan water level if upgrading watering can
            int preservedWater = -1;
            if (toolType == UpgradeableToolType.WateringCan && DungeonPlayer.Instance != null)
            {
                var can = DungeonPlayer.Instance.GetComponent<WateringCanController>();
                if (can != null) preservedWater = can.CurrentWater;
            }

            var job = new ToolUpgradeJob
            {
                jobId = Guid.NewGuid().ToString("N"),
                toolType = toolType,
                sourceItemId = sourceItem != null ? sourceItem.itemID : "trash_can",
                targetItemId = targetItem != null ? targetItem.itemID : $"trash_can_{targetTier}",
                toolDisplayName = ToolUpgradeConfig.GetToolDisplayName(toolType, targetTier),
                fromTier = currentTier,
                toTier = targetTier,
                submittedDate = today,
                completionDate = doneDate,
                submittedDaySerial = todaySerial,
                completionDaySerial = doneSerial,
                status = ToolUpgradeStatus.InProgress,
                preservedSlotIndex = isTrash ? -1 : inventorySlotIndex,
                savedWaterLevel = preservedWater,
                savedDurability = 100,
                customToolUid = $"{toolType}_{Guid.NewGuid():N}"
            };

            committing = true;
            try
            {
                try
                {
                    inventory.ApplyTradeSnapshot(planned);
                    wallet.ApplyTradeBalance(nextMoney);
                    ActiveJob = job;
                }
                catch (Exception ex)
                {
                    inventory.ApplyTradeSnapshot(beforeSlots);
                    wallet.ApplyTradeBalance(beforeMoney);
                    ActiveJob = null;
                    Debug.LogException(ex);
                    message = "Không thể hoàn tất giao dịch nâng cấp.";
                    return false;
                }

                inventory.PublishTradeChange();
                wallet.PublishTradeChange();
                OnUpgradeStateChanged?.Invoke();
                GameplaySFXManager.PlayBlacksmithAnvil();

                // Save immediately so quitting right after submission never loses the tool or duplicates costs
                if (DungeonPlayer.Instance != null && DungeonPlayer.Instance.Ready)
                    DungeonPlayer.Instance.SaveNow();

                message = $"Đã gửi nâng cấp {job.toolDisplayName}! Hoàn thành sau {durationDays} ngày ({doneDate}).";
                return true;
            }
            finally
            {
                committing = false;
            }
        }

        // =====================================================================
        // RETRIEVE COMPLETED TOOL
        // =====================================================================

        public bool CanRetrieveTool(Inventory inventory, out string error)
        {
            error = "";
            if (committing) { error = "Đang xử lý..."; return false; }
            if (ActiveJob == null || !ActiveJob.IsActive)
            {
                error = "Hiện không có công cụ nào đang chờ nhận.";
                return false;
            }

            // Re-evaluate in case day just changed
            EvaluateCompletion(notifyPlayer: false);

            if (ActiveJob.status != ToolUpgradeStatus.Completed)
            {
                int rem = ActiveJob.RemainingDays(GetCurrentDaySerial());
                error = $"Công cụ {ActiveJob.toolDisplayName} vẫn đang được rèn (còn {rem} ngày).";
                return false;
            }

            if (ActiveJob.toolType == UpgradeableToolType.TrashCan)
                return true;

            if (inventory == null)
            {
                error = "Không tìm thấy túi đồ.";
                return false;
            }

            var targetItem = ResolveTargetItem(ActiveJob);
            if (targetItem == null)
            {
                error = $"Không tìm thấy dữ liệu công cụ ({ActiveJob.targetItemId}).";
                return false;
            }

            if (!inventory.CanAddItem(targetItem, 1))
            {
                error = $"Túi đồ đã đầy! Thợ rèn vẫn giữ {ActiveJob.toolDisplayName} an toàn — hãy dọn 1 ô trống rồi quay lại nhận.";
                return false;
            }

            return true;
        }

        public bool TryRetrieveTool(Inventory inventory, out string message)
        {
            if (!CanRetrieveTool(inventory, out message))
                return false;

            var job = ActiveJob;
            committing = true;
            try
            {
                if (job.toolType == UpgradeableToolType.TrashCan)
                {
                    TrashCanTier = job.toTier;
                    job.status = ToolUpgradeStatus.Retrieved;
                    ActiveJob = null;
                    TotalUpgradesCompleted++;
                    OnUpgradeStateChanged?.Invoke();
                    GameplaySFXManager.PlayBlacksmithAnvil();
                    if (DungeonPlayer.Instance != null && DungeonPlayer.Instance.Ready)
                        DungeonPlayer.Instance.SaveNow();
                    message = $"Đã nâng cấp {job.toolDisplayName}! Hoàn lại {Mathf.RoundToInt(TrashCanRefundFraction * 100f)}% vàng khi bỏ đồ.";
                    return true;
                }

                var targetItem = ResolveTargetItem(job);
                var beforeSlots = inventory.CaptureTradeSnapshot();
                var planned = inventory.CaptureTradeSnapshot();

                // Prefer original slot if it is currently empty, otherwise first empty slot
                int destSlot = -1;
                if (job.preservedSlotIndex >= 0 && job.preservedSlotIndex < planned.Count &&
                    (planned[job.preservedSlotIndex] == null || planned[job.preservedSlotIndex].item == null))
                {
                    destSlot = job.preservedSlotIndex;
                }
                else
                {
                    for (int i = 0; i < planned.Count; i++)
                    {
                        if (planned[i] == null || planned[i].item == null || planned[i].quantity <= 0)
                        {
                            destSlot = i;
                            break;
                        }
                    }
                }

                if (destSlot < 0)
                {
                    message = $"Túi đồ đã đầy! Thợ rèn vẫn giữ {job.toolDisplayName} an toàn.";
                    return false;
                }

                planned[destSlot] = new ItemStack(targetItem, 1);

                try
                {
                    inventory.ApplyTradeSnapshot(planned);
                    job.status = ToolUpgradeStatus.Retrieved;
                    ActiveJob = null;
                    TotalUpgradesCompleted++;
                }
                catch (Exception ex)
                {
                    inventory.ApplyTradeSnapshot(beforeSlots);
                    job.status = ToolUpgradeStatus.Completed;
                    ActiveJob = job;
                    Debug.LogException(ex);
                    message = "Không thể nhận lại công cụ.";
                    return false;
                }

                // Sync WateringCan capacity & fill to new tier capacity!
                if (job.toolType == UpgradeableToolType.WateringCan && DungeonPlayer.Instance != null)
                {
                    var can = DungeonPlayer.Instance.GetComponent<WateringCanController>();
                    if (can != null)
                    {
                        int newCap = ToolUpgradeConfig.GetWateringCanCapacity(job.toTier);
                        int nextWater = job.savedWaterLevel >= 0 ? Mathf.Max(job.savedWaterLevel, newCap) : newCap;
                        can.Restore(newCap, nextWater);
                    }
                }

                inventory.PublishTradeChange();
                OnUpgradeStateChanged?.Invoke();
                GameplaySFXManager.PlayBlacksmithAnvil();
                if (DungeonPlayer.Instance != null && DungeonPlayer.Instance.Ready)
                    DungeonPlayer.Instance.SaveNow();

                message = $"Đã nhận {job.toolDisplayName}! Hãy thử sức mạnh mới ngay nhé.";
                return true;
            }
            finally
            {
                committing = false;
            }
        }

        public ItemData ResolveTargetItem(ToolUpgradeJob job)
        {
            if (job == null) return null;
            var cfg = Config;
            var line = cfg?.GetLine(job.toolType);
            var item = line?.GetItemForTier(job.toTier);
            if (item != null) return item;
            if (!string.IsNullOrEmpty(job.targetItemId))
                return DungeonPlayer.Instance?.content?.FindItem(job.targetItemId);
            return null;
        }

        public Sprite ResolveJobIcon(ToolUpgradeJob job)
        {
            if (job == null) return null;
            var line = Config?.GetLine(job.toolType);
            if (line != null)
            {
                var icon = line.GetIconForTier(job.toTier);
                if (icon != null) return icon;
            }
            return ResolveTargetItem(job)?.icon;
        }

        // =====================================================================
        // SAVE / LOAD INTEGRATION
        // =====================================================================

        public ToolUpgradeSaveData ExportSaveData()
        {
            return new ToolUpgradeSaveData
            {
                trashCanTier = (int)TrashCanTier,
                hasActiveJob = ActiveJob != null && ActiveJob.IsActive,
                activeJob = ActiveJob != null && ActiveJob.IsActive ? ActiveJob.Clone() : null,
                totalUpgradesCompleted = TotalUpgradesCompleted
            };
        }

        public void ImportSaveData(ToolUpgradeSaveData data)
        {
            if (data == null)
            {
                ResetState();
                return;
            }

            TrashCanTier = (ToolUpgradeTier)Mathf.Clamp(data.trashCanTier, 0, (int)ToolUpgradeTier.Iridium);
            TotalUpgradesCompleted = Mathf.Max(0, data.totalUpgradesCompleted);
            ActiveJob = data.hasActiveJob && data.activeJob != null && data.activeJob.IsActive
                ? data.activeJob.Clone()
                : null;

            // Immediately evaluate completion against restored in-game date
            EvaluateCompletion(notifyPlayer: false);
            OnUpgradeStateChanged?.Invoke();
        }

        public void ResetState()
        {
            TrashCanTier = ToolUpgradeTier.Basic;
            ActiveJob = null;
            TotalUpgradesCompleted = 0;
            OnUpgradeStateChanged?.Invoke();
        }

        public bool ForceCompleteActiveJobForTesting()
        {
            if (ActiveJob == null || ActiveJob.status != ToolUpgradeStatus.InProgress)
                return false;
            ActiveJob.completionDaySerial = GetCurrentDaySerial();
            return EvaluateCompletion(notifyPlayer: true);
        }

        public ToolUpgradeTier UpgradeTrashCanOneTierForTesting()
        {
            int next = Mathf.Min((int)ToolUpgradeTier.Iridium, (int)TrashCanTier + 1);
            TrashCanTier = (ToolUpgradeTier)next;
            OnUpgradeStateChanged?.Invoke();
            DungeonPlayer.Instance?.MarkDirty();
            return TrashCanTier;
        }

        public static ToolUpgradeTier GetWateringCanTierFromItem(ItemData item)
        {
            if (item == null || item.toolType != ToolType.WateringCan) return ToolUpgradeTier.Basic;
            string id = string.IsNullOrEmpty(item.itemID) ? "" : item.itemID.ToLowerInvariant();
            if (id.Contains("iridium")) return ToolUpgradeTier.Iridium;
            if (id.Contains("gold")) return ToolUpgradeTier.Gold;
            if (id.Contains("steel") || id.Contains("iron") || id.Contains("silver")) return ToolUpgradeTier.Steel;
            if (id.Contains("copper")) return ToolUpgradeTier.Copper;
            return ToolUpgradeTier.Basic;
        }

        public static ToolUpgradeTier GetToolTierFromItem(ItemData item)
        {
            if (item == null) return ToolUpgradeTier.Basic;
            if (item.toolType == ToolType.WateringCan) return GetWateringCanTierFromItem(item);
            if (item.equipment != null)
            {
                return item.equipment.tier switch
                {
                    EquipmentTier.Wood => ToolUpgradeTier.Basic,
                    EquipmentTier.Copper => ToolUpgradeTier.Copper,
                    EquipmentTier.Silver => ToolUpgradeTier.Steel,
                    EquipmentTier.Gold => ToolUpgradeTier.Gold,
                    EquipmentTier.Diamond => ToolUpgradeTier.Iridium,
                    EquipmentTier.Crimson => ToolUpgradeTier.Iridium,
                    _ => ToolUpgradeTier.Basic
                };
            }
            return ToolUpgradeTier.Basic;
        }
    }
}
