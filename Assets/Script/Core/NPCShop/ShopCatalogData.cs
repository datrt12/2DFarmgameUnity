// ============================================================================
// [CHỨC NĂNG]: ShopCatalogData — Cửa hàng NPC & Thợ rèn Nâng cấp
// [MODULE]:    Assets/Script/Core/NPCShop/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Cửa hàng NPC & Thợ rèn Nâng cấp trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmGame.NPCShop
{
    public enum NPCShopType
    {
        GeneralMerchant = 0,
        BlacksmithMinerals = 1
    }

    public enum MerchantCategoryFilter
    {
        All = 0,
        Seeds = 1,
        Saplings = 2,
        Crops = 3,
        Resources = 4,
        Other = 5
    }

    [Serializable]
    public sealed class ShopCatalogEntry
    {
        public ItemData item;
        public ShopItemGroup categoryOverride = ShopItemGroup.Auto;
        [Tooltip("If > 0, overrides item.BuyPrice for this shop.")]
        [Min(0)] public int buyPriceOverride = 0;
        [Tooltip("When true, item can only be bought in matching seasons (derived from CropData or allowedSeasons).")]
        public bool seasonRestricted = false;
        public SeasonType[] allowedSeasons;
        public bool active = true;

        public ShopItemGroup EffectiveGroup =>
            categoryOverride != ShopItemGroup.Auto
                ? categoryOverride
                : (item != null ? item.ResolveShopGroup() : ShopItemGroup.Other);
    }

    [Serializable]
    public sealed class FallbackSellPriceRule
    {
        public ShopItemGroup group;
        [Min(0)] public int defaultSellPrice = 10;
    }

    /// <summary>
    /// Data-driven shop catalog & operating-hours configuration.
    /// No prices or stock are hardcoded in UI scripts.
    /// </summary>
    [CreateAssetMenu(fileName = "ShopCatalog", menuName = "FarmGame/NPC Shop/Shop Catalog")]
    public sealed class ShopCatalogData : ScriptableObject
    {
        [Header("Shop Identity")]
        public string shopId = "general_merchant";
        public string shopTitle = "Cửa Hàng Nông Nghiệp Sigma";
        public string npcDisplayName = "Sigma";
        public NPCShopType shopType = NPCShopType.GeneralMerchant;
        public Sprite npcPortrait;

        [Header("Operating Hours (Configurable)")]
        public bool enforceOperatingHours = false;
        [Range(0, 23)] public int openHour = 6;
        [Range(0, 24)] public int closeHour = 22;

        [Header("Dialogue Lines")]
        [TextArea(2, 4)] public string greetingLine = "Chào mừng đến cửa hàng nông nghiệp! Bạn cần hạt giống hay muốn bán nông sản nào?";
        [TextArea(2, 4)] public string buySuccessLine = "Cảm ơn bạn đã mua hàng! Chúc mùa vụ bội thu nhé.";
        [TextArea(2, 4)] public string sellSuccessLine = "Hàng tươi ngon đấy! Tôi đã thanh toán đủ vàng cho bạn rồi.";
        [TextArea(2, 4)] public string insufficientFundsLine = "Bạn chưa đủ vàng để mua món này rồi.";
        [TextArea(2, 4)] public string inventoryFullLine = "Túi đồ của bạn đã đầy! Hãy dọn bớt ô trống trước khi mua.";
        [TextArea(2, 4)] public string outOfSeasonLine = "Hạt giống này không phù hợp với mùa hiện tại nên tôi chưa bán được.";
        [TextArea(2, 4)] public string closedHoursLine = "Cửa hàng hiện đã đóng cửa. Hãy quay lại trong giờ mở cửa nhé!";
        [TextArea(2, 4)] public string cannotSellLine = "Tôi không thể thu mua vật phẩm này được.";

        [Header("Pricing & Protection")]
        [Min(1)] public int highValueConfirmThreshold = 200;
        [Tooltip("Deterministic fallback sell prices if an ItemData has SellPrice == 0.")]
        public List<FallbackSellPriceRule> fallbackSellPrices = new List<FallbackSellPriceRule>
        {
            new FallbackSellPriceRule { group = ShopItemGroup.Crop, defaultSellPrice = 35 },
            new FallbackSellPriceRule { group = ShopItemGroup.Flower, defaultSellPrice = 40 },
            new FallbackSellPriceRule { group = ShopItemGroup.Food, defaultSellPrice = 30 },
            new FallbackSellPriceRule { group = ShopItemGroup.Seed, defaultSellPrice = 10 },
            new FallbackSellPriceRule { group = ShopItemGroup.Sapling, defaultSellPrice = 250 },
            new FallbackSellPriceRule { group = ShopItemGroup.Resource, defaultSellPrice = 5 },
            new FallbackSellPriceRule { group = ShopItemGroup.Ore, defaultSellPrice = 20 },
            new FallbackSellPriceRule { group = ShopItemGroup.Mineral, defaultSellPrice = 25 },
            new FallbackSellPriceRule { group = ShopItemGroup.MetalBar, defaultSellPrice = 60 },
            new FallbackSellPriceRule { group = ShopItemGroup.Other, defaultSellPrice = 15 }
        };

        [Header("Products For Sale")]
        public List<ShopCatalogEntry> products = new List<ShopCatalogEntry>();

        public bool IsOpenAtHour(int hour)
        {
            if (!enforceOperatingHours) return true;
            if (openHour <= closeHour) return hour >= openHour && hour < closeHour;
            return hour >= openHour || hour < closeHour;
        }

        public int GetFallbackSellPrice(ShopItemGroup group)
        {
            if (fallbackSellPrices != null)
            {
                for (int i = 0; i < fallbackSellPrices.Count; i++)
                {
                    if (fallbackSellPrices[i] != null && fallbackSellPrices[i].group == group)
                        return Mathf.Max(0, fallbackSellPrices[i].defaultSellPrice);
                }
            }
            return 0;
        }

        public static ShopCatalogData LoadGeneralMerchant() =>
            Resources.Load<ShopCatalogData>("NPCShop/GeneralMerchantCatalog");

        public static ShopCatalogData LoadBlacksmithMinerals() =>
            Resources.Load<ShopCatalogData>("NPCShop/BlacksmithMineralCatalog");
    }
}
