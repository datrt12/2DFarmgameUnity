// ============================================================================
// [CHỨC NĂNG]: Động cơ Giao dịch Mua/Bán Nguyên tử
// [MODULE]:    Assets/Script/Core/NPCShop/
// [MÔ TẢ]:     Kiểm tra mùa hạt giống, số dư tiền và sức chứa túi đồ với cơ chế rollback an toàn.
// ============================================================================
using System;
using System.Collections.Generic;
using FarmDungeon;
using FarmGame.Audio;
using UnityEngine;

namespace FarmGame.NPCShop
{
    public enum ShopTransactionResult
    {
        Success = 0,
        Busy = 1,
        InvalidInput = 2,
        ShopClosed = 3,
        OutOfSeason = 4,
        InsufficientFunds = 5,
        InventoryFull = 6,
        ItemNotSellable = 7,
        ItemCategoryRejected = 8,
        InsufficientQuantity = 9,
        Overflow = 10,
        CommitFailed = 11
    }

    public readonly struct ShopValidationOutcome
    {
        public readonly bool Valid;
        public readonly ShopTransactionResult Result;
        public readonly int UnitPrice;
        public readonly int TotalPrice;
        public readonly string Message;

        public ShopValidationOutcome(bool valid, ShopTransactionResult result, int unitPrice, int totalPrice, string message)
        {
            Valid = valid;
            Result = result;
            UnitPrice = unitPrice;
            TotalPrice = totalPrice;
            Message = message ?? "";
        }
    }

    /// <summary>
    /// Atomic, reentrancy-safe transaction engine for NPC Buy & Sell operations.
    /// Uses Inventory's snapshot/commit pipeline and PlayerCurrency's atomic balance pipeline
    /// so money and items can never become negative, duplicated, or partially applied.
    /// </summary>
    public static class ShopTransactionService
    {
        private static bool committing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => committing = false;

        // =====================================================================
        // SEASON & PRICE RESOLUTION
        // =====================================================================

        public static CropData FindCropForSeed(ItemData seedItem, CropData[] cropCatalogOverride = null)
        {
            if (seedItem == null) return null;
            var catalog = cropCatalogOverride ?? DungeonPlayer.Instance?.content?.cropCatalog;
            if (catalog == null) return null;
            for (int i = 0; i < catalog.Length; i++)
            {
                if (catalog[i] != null && catalog[i].seedItem == seedItem)
                    return catalog[i];
            }
            return null;
        }

        public static bool IsEntryAvailableInSeason(ShopCatalogEntry entry, SeasonType currentSeason, CropData[] cropCatalogOverride = null)
        {
            if (entry == null || entry.item == null) return false;
            if (!entry.seasonRestricted) return true;

            if (entry.allowedSeasons != null && entry.allowedSeasons.Length > 0)
            {
                for (int i = 0; i < entry.allowedSeasons.Length; i++)
                    if (entry.allowedSeasons[i] == currentSeason) return true;
                return false;
            }

            var crop = FindCropForSeed(entry.item, cropCatalogOverride);
            if (crop != null)
                return crop.CanGrowInSeason(currentSeason);

            return true;
        }

        public static string GetEntrySeasonLabel(ShopCatalogEntry entry, CropData[] cropCatalogOverride = null)
        {
            if (entry == null || entry.item == null || !entry.seasonRestricted) return "";
            if (entry.allowedSeasons != null && entry.allowedSeasons.Length > 0)
            {
                var names = new List<string>(entry.allowedSeasons.Length);
                foreach (var s in entry.allowedSeasons)
                    names.Add(ShortSeasonName(s));
                return string.Join(", ", names);
            }
            var crop = FindCropForSeed(entry.item, cropCatalogOverride);
            return crop != null ? crop.GetAllowedSeasonsLabel() : "";
        }

        public static string ShortSeasonName(SeasonType season) => season switch
        {
            SeasonType.Spring => "Xuân",
            SeasonType.Summer => "Hè",
            SeasonType.Autumn => "Thu",
            SeasonType.Winter => "Đông",
            _ => ""
        };

        public static int GetBuyUnitPrice(ShopCatalogEntry entry)
        {
            if (entry == null || entry.item == null) return 0;
            if (entry.buyPriceOverride > 0) return entry.buyPriceOverride;
            if (entry.item.BuyPrice > 0) return entry.item.BuyPrice;
            if (entry.item.SellPrice > 0) return Mathf.Max(1, entry.item.SellPrice * 2);
            return 0;
        }

        public static int GetSellUnitPrice(ShopCatalogData catalog, ItemData item)
        {
            if (item == null || item.IsProtectedFromSale) return 0;
            int basePrice = item.SellPrice > 0
                ? item.SellPrice
                : (catalog != null ? catalog.GetFallbackSellPrice(item.ResolveShopGroup()) : 0);
            if (basePrice <= 0) return 0;

            if (item.IsFishOrSeafood() && FarmGame.Skills.SkillManager.Instance != null)
            {
                float mult = FarmGame.Skills.SkillManager.Instance.GetFishingValueMultiplier();
                if (mult > 1f)
                    return Mathf.Max(basePrice, Mathf.RoundToInt(basePrice * mult));
            }
            return basePrice;
        }

        public static bool CanShopBuyFromPlayer(ShopCatalogData catalog, ItemData item, out ShopTransactionResult failResult, out string reason)
        {
            if (catalog == null || item == null)
            {
                failResult = ShopTransactionResult.InvalidInput;
                reason = "Vật phẩm không hợp lệ.";
                return false;
            }

            if (item.IsProtectedFromSale)
            {
                failResult = ShopTransactionResult.ItemNotSellable;
                reason = item.IsQuestItem
                    ? "Không thể bán vật phẩm nhiệm vụ!"
                    : item.IsUnique
                        ? "Không thể bán vật phẩm đặc biệt!"
                        : (item.itemCategory == ItemCategory.Tool || item is WeaponData || item.equipment != null)
                            ? "Không thể bán công cụ hoặc vũ khí đang sử dụng!"
                            : "Vật phẩm này không thể bán.";
                return false;
            }

            if (catalog.shopType == NPCShopType.BlacksmithMinerals)
            {
                if (!item.IsMineralOrMiningResource())
                {
                    failResult = ShopTransactionResult.ItemCategoryRejected;
                    reason = "Thợ rèn chỉ thu mua quặng, khoáng sản và thỏi kim loại.";
                    return false;
                }
            }
            else
            {
                // General Merchant accepts all non-protected tradeable goods: Crops, Minerals, Ores, Bars, Debris/Resources, Flowers, Food, Seeds, Saplings, Other
                var g = item.ResolveShopGroup();
                if (g == ShopItemGroup.Tool)
                {
                    failResult = ShopTransactionResult.ItemNotSellable;
                    reason = "Không thể bán công cụ tại cửa hàng.";
                    return false;
                }
            }

            int price = GetSellUnitPrice(catalog, item);
            if (price <= 0)
            {
                failResult = ShopTransactionResult.ItemNotSellable;
                reason = "Vật phẩm này không có giá thu mua.";
                return false;
            }

            failResult = ShopTransactionResult.Success;
            reason = "";
            return true;
        }

        public static bool MatchesMerchantFilter(ShopCatalogEntry entry, MerchantCategoryFilter filter)
        {
            if (entry == null || entry.item == null || !entry.active) return false;
            if (filter == MerchantCategoryFilter.All) return true;
            var g = entry.EffectiveGroup;
            return filter switch
            {
                MerchantCategoryFilter.Seeds => g == ShopItemGroup.Seed,
                MerchantCategoryFilter.Saplings => g == ShopItemGroup.Sapling,
                MerchantCategoryFilter.Crops => g == ShopItemGroup.Crop || g == ShopItemGroup.Flower,
                MerchantCategoryFilter.Resources => g == ShopItemGroup.Resource || g == ShopItemGroup.Ore || g == ShopItemGroup.Mineral || g == ShopItemGroup.MetalBar,
                MerchantCategoryFilter.Other => g == ShopItemGroup.Other || g == ShopItemGroup.Food,
                _ => true
            };
        }

        // =====================================================================
        // BUY TRANSACTION (PLAYER BUYS FROM NPC)
        // =====================================================================

        public static ShopValidationOutcome ValidateBuy(
            Inventory inventory,
            PlayerCurrency wallet,
            ShopCatalogData catalog,
            ShopCatalogEntry entry,
            int quantity,
            SeasonType? seasonOverride = null,
            int? hourOverride = null,
            CropData[] cropCatalogOverride = null)
        {
            if (committing)
                return new ShopValidationOutcome(false, ShopTransactionResult.Busy, 0, 0, "Đang xử lý giao dịch...");

            if (inventory == null || wallet == null || catalog == null || entry == null || entry.item == null || !entry.active || quantity <= 0)
                return new ShopValidationOutcome(false, ShopTransactionResult.InvalidInput, 0, 0, "Dữ liệu mua hàng không hợp lệ.");

            if (catalog.shopType == NPCShopType.BlacksmithMinerals && !entry.item.IsMineralOrMiningResource())
                return new ShopValidationOutcome(false, ShopTransactionResult.ItemCategoryRejected, 0, 0, "Thợ rèn chỉ bán khoáng sản và kim loại.");

            int hour = hourOverride ?? (FarmGameTime.Instance != null ? FarmGameTime.Instance.HourOfDay : 10);
            if (!catalog.IsOpenAtHour(hour))
                return new ShopValidationOutcome(false, ShopTransactionResult.ShopClosed, 0, 0,
                    string.IsNullOrWhiteSpace(catalog.closedHoursLine) ? $"Cửa hàng mở cửa từ {catalog.openHour:00}:00 đến {catalog.closeHour:00}:00." : catalog.closedHoursLine);

            SeasonType season = seasonOverride ?? (FarmGameTime.Instance != null ? FarmGameTime.Instance.Season : SeasonType.Spring);
            if (!IsEntryAvailableInSeason(entry, season, cropCatalogOverride))
            {
                string allowed = GetEntrySeasonLabel(entry, cropCatalogOverride);
                string msg = string.IsNullOrEmpty(allowed)
                    ? "Hạt giống này không phù hợp với mùa hiện tại."
                    : $"Chỉ bán vào mùa: {allowed}.";
                return new ShopValidationOutcome(false, ShopTransactionResult.OutOfSeason, GetBuyUnitPrice(entry), 0, msg);
            }

            int unitPrice = GetBuyUnitPrice(entry);
            if (unitPrice <= 0)
                return new ShopValidationOutcome(false, ShopTransactionResult.InvalidInput, 0, 0, "Vật phẩm chưa có giá bán hợp lệ.");

            long totalLong = (long)unitPrice * quantity;
            if (totalLong <= 0 || totalLong > int.MaxValue)
                return new ShopValidationOutcome(false, ShopTransactionResult.Overflow, unitPrice, 0, "Tổng tiền vượt quá giới hạn.");

            int totalCost = (int)totalLong;
            if (!wallet.HasEnoughMoney(totalCost))
                return new ShopValidationOutcome(false, ShopTransactionResult.InsufficientFunds, unitPrice, totalCost, $"Không đủ vàng! Cần {totalCost:N0}G.");

            if (!inventory.CanAddItem(entry.item, quantity))
                return new ShopValidationOutcome(false, ShopTransactionResult.InventoryFull, unitPrice, totalCost, "Túi đồ không đủ chỗ trống!");

            return new ShopValidationOutcome(true, ShopTransactionResult.Success, unitPrice, totalCost, "Sẵn sàng mua.");
        }

        public static ShopValidationOutcome ExecuteBuy(
            Inventory inventory,
            PlayerCurrency wallet,
            ShopCatalogData catalog,
            ShopCatalogEntry entry,
            int quantity,
            SeasonType? seasonOverride = null,
            int? hourOverride = null,
            CropData[] cropCatalogOverride = null)
        {
            var check = ValidateBuy(inventory, wallet, catalog, entry, quantity, seasonOverride, hourOverride, cropCatalogOverride);
            if (!check.Valid) return check;

            var beforeSlots = inventory.CaptureTradeSnapshot();
            int beforeMoney = wallet.Money;

            // Simulate adding items onto detached snapshot first
            var planned = inventory.CaptureTradeSnapshot();
            int maxStack = Mathf.Max(1, entry.item.maxStack);
            int remaining = quantity;
            for (int i = 0; i < planned.Count && remaining > 0; i++)
            {
                if (planned[i] != null && planned[i].item == entry.item && planned[i].quantity < maxStack)
                {
                    int add = Mathf.Min(remaining, maxStack - planned[i].quantity);
                    planned[i].quantity += add;
                    remaining -= add;
                }
            }
            for (int i = 0; i < planned.Count && remaining > 0; i++)
            {
                if (planned[i] == null || planned[i].item == null || planned[i].quantity <= 0)
                {
                    int add = Mathf.Min(remaining, maxStack);
                    planned[i] = new ItemStack(entry.item, add);
                    remaining -= add;
                }
            }
            if (remaining > 0)
                return new ShopValidationOutcome(false, ShopTransactionResult.InventoryFull, check.UnitPrice, check.TotalPrice, "Túi đồ không đủ chỗ trống!");

            int nextMoney = beforeMoney - check.TotalPrice;
            if (nextMoney < 0)
                return new ShopValidationOutcome(false, ShopTransactionResult.InsufficientFunds, check.UnitPrice, check.TotalPrice, "Không đủ vàng!");

            committing = true;
            try
            {
                try
                {
                    inventory.ApplyTradeSnapshot(planned);
                    wallet.ApplyTradeBalance(nextMoney);
                }
                catch (Exception ex)
                {
                    inventory.ApplyTradeSnapshot(beforeSlots);
                    wallet.ApplyTradeBalance(beforeMoney);
                    Debug.LogException(ex);
                    return new ShopValidationOutcome(false, ShopTransactionResult.CommitFailed, check.UnitPrice, check.TotalPrice, "Giao dịch mua thất bại.");
                }

                inventory.PublishTradeChange();
                wallet.PublishTradeChange();
                GameplaySFXManager.PlayCoinBuy();
                DungeonPlayer.Instance?.MarkDirty();
                return new ShopValidationOutcome(true, ShopTransactionResult.Success, check.UnitPrice, check.TotalPrice,
                    $"Đã mua {entry.item.itemName} ×{quantity} (-{check.TotalPrice:N0}G).");
            }
            finally
            {
                committing = false;
            }
        }

        public static int ComputeMaxBuyQuantity(
            Inventory inventory,
            PlayerCurrency wallet,
            ShopCatalogData catalog,
            ShopCatalogEntry entry,
            int maxCap = 99)
        {
            if (inventory == null || wallet == null || catalog == null || entry == null || entry.item == null) return 0;
            int unitPrice = GetBuyUnitPrice(entry);
            if (unitPrice <= 0) return 0;

            int byMoney = wallet.Money / unitPrice;
            if (byMoney <= 0) return 0;

            long capacity = 0;
            int maxStack = Mathf.Max(1, entry.item.maxStack);
            var items = inventory.GetItems();
            for (int i = 0; i < items.Count; i++)
            {
                var s = items[i];
                if (s == null || s.item == null || s.quantity <= 0) capacity += maxStack;
                else if (s.item == entry.item) capacity += Mathf.Max(0, maxStack - s.quantity);
            }
            return (int)Math.Min(Math.Min(byMoney, maxCap), capacity);
        }

        // =====================================================================
        // SELL TRANSACTION (PLAYER SELLS TO NPC FROM INVENTORY SLOT)
        // =====================================================================

        public static ShopValidationOutcome ValidateSellSlot(
            Inventory inventory,
            PlayerCurrency wallet,
            ShopCatalogData catalog,
            int slotIndex,
            int quantity,
            int? hourOverride = null)
        {
            if (committing)
                return new ShopValidationOutcome(false, ShopTransactionResult.Busy, 0, 0, "Đang xử lý giao dịch...");

            if (inventory == null || wallet == null || catalog == null || quantity <= 0)
                return new ShopValidationOutcome(false, ShopTransactionResult.InvalidInput, 0, 0, "Số lượng hoặc dữ liệu bán không hợp lệ.");

            int hour = hourOverride ?? (FarmGameTime.Instance != null ? FarmGameTime.Instance.HourOfDay : 10);
            if (!catalog.IsOpenAtHour(hour))
                return new ShopValidationOutcome(false, ShopTransactionResult.ShopClosed, 0, 0,
                    string.IsNullOrWhiteSpace(catalog.closedHoursLine) ? "Cửa hàng hiện đã đóng cửa." : catalog.closedHoursLine);

            var items = inventory.GetItems();
            if (slotIndex < 0 || slotIndex >= items.Count)
                return new ShopValidationOutcome(false, ShopTransactionResult.InvalidInput, 0, 0, "Ô túi đồ không hợp lệ.");

            var stack = items[slotIndex];
            if (stack == null || stack.item == null || stack.quantity <= 0)
                return new ShopValidationOutcome(false, ShopTransactionResult.InvalidInput, 0, 0, "Ô túi đồ đang trống.");

            if (quantity > stack.quantity)
                return new ShopValidationOutcome(false, ShopTransactionResult.InsufficientQuantity, 0, 0, "Số lượng bán vượt quá số lượng đang có.");

            if (!CanShopBuyFromPlayer(catalog, stack.item, out var failCode, out var failReason))
                return new ShopValidationOutcome(false, failCode, 0, 0, failReason);

            int unitPrice = GetSellUnitPrice(catalog, stack.item);
            long totalLong = (long)unitPrice * quantity;
            if (totalLong <= 0 || totalLong > int.MaxValue || (long)wallet.Money + totalLong > int.MaxValue)
                return new ShopValidationOutcome(false, ShopTransactionResult.Overflow, unitPrice, 0, "Số vàng sau khi bán vượt quá giới hạn.");

            return new ShopValidationOutcome(true, ShopTransactionResult.Success, unitPrice, (int)totalLong, "Sẵn sàng bán.");
        }

        public static ShopValidationOutcome ExecuteSellSlot(
            Inventory inventory,
            PlayerCurrency wallet,
            ShopCatalogData catalog,
            int slotIndex,
            int quantity,
            int? hourOverride = null)
        {
            var check = ValidateSellSlot(inventory, wallet, catalog, slotIndex, quantity, hourOverride);
            if (!check.Valid) return check;

            var beforeSlots = inventory.CaptureTradeSnapshot();
            int beforeMoney = wallet.Money;

            var planned = inventory.CaptureTradeSnapshot();
            var target = planned[slotIndex];
            if (target == null || target.item == null || target.quantity < quantity)
                return new ShopValidationOutcome(false, ShopTransactionResult.InsufficientQuantity, check.UnitPrice, check.TotalPrice, "Số lượng không đủ.");

            string soldName = target.item.itemName;
            target.quantity -= quantity;
            if (target.quantity <= 0)
                planned[slotIndex] = null;

            int nextMoney = beforeMoney + check.TotalPrice;

            committing = true;
            try
            {
                try
                {
                    inventory.ApplyTradeSnapshot(planned);
                    wallet.ApplyTradeBalance(nextMoney);
                }
                catch (Exception ex)
                {
                    inventory.ApplyTradeSnapshot(beforeSlots);
                    wallet.ApplyTradeBalance(beforeMoney);
                    Debug.LogException(ex);
                    return new ShopValidationOutcome(false, ShopTransactionResult.CommitFailed, check.UnitPrice, check.TotalPrice, "Giao dịch bán thất bại.");
                }

                inventory.PublishTradeChange();
                wallet.PublishTradeChange();
                GameplaySFXManager.PlayCoinSell();
                FarmGame.Skills.SkillManager.Instance?.RecordFarmEarnings(check.TotalPrice);
                DungeonPlayer.Instance?.MarkDirty();

                return new ShopValidationOutcome(true, ShopTransactionResult.Success, check.UnitPrice, check.TotalPrice,
                    $"Đã bán {soldName} ×{quantity} (+{check.TotalPrice:N0}G).");
            }
            finally
            {
                committing = false;
            }
        }
    }
}
