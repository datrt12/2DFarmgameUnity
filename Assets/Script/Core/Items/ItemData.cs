// ============================================================================
// [CHỨC NĂNG]: Dữ liệu Vật phẩm (ScriptableObject)
// [MODULE]:    Assets/Script/Core/Items/
// [MÔ TẢ]:     Định nghĩa thông số tĩnh của vật phẩm: ID, tên, icon, giá mua/bán, loại công cụ và maxStack.
// ============================================================================
using UnityEngine;

public enum ShopItemGroup
{
    Auto = 0,
    Seed = 1,
    Sapling = 2,
    Crop = 3,
    Resource = 4,
    Mineral = 5,
    Ore = 6,
    MetalBar = 7,
    Flower = 8,
    Food = 9,
    Tool = 10,
    Other = 11
}

public enum FertilizerType
{
    None = 0,
    BasicFertilizer = 1,
    SpeedGro = 2
}

[CreateAssetMenu(fileName = "NewItem", menuName = "FarmGame/Item")]
public class ItemData : ScriptableObject
{
    public ToolDefinition equipment;
    public string itemID;
    public string itemName;

    public Sprite icon;

    [TextArea]
    public string description;

    public int maxStack = 99;

    [Header("Drop")]
    public GameObject collectablePrefab;

    public ItemCategory itemCategory;
    public ToolType toolType;

    [Header("Trading")]
    [SerializeField] private int buyPrice = 0;
    [SerializeField] private int sellPrice = 0;
    [SerializeField] private bool cannotSell = false;
    [SerializeField] private bool isQuestItem = false;
    [SerializeField] private bool isUnique = false;
    [SerializeField] private ShopItemGroup shopGroup = ShopItemGroup.Auto;

    [Header("Consumable / Food")]
    [SerializeField] private bool isEdible = false;
    [SerializeField] private int restoreHealth = 0;
    [SerializeField] private int restoreEnergy = 0;

    public int BuyPrice => buyPrice;
    public int SellPrice => sellPrice;
    public bool CannotSell => cannotSell;
    public bool IsQuestItem => isQuestItem;
    public bool IsUnique => isUnique;
    public ShopItemGroup ConfiguredShopGroup => shopGroup;
    public bool IsEdible => isEdible;
    public int RestoreHealth => restoreHealth;
    public int RestoreEnergy => restoreEnergy;

    public string GetEdibleSummary()
    {
        if (!isEdible) return "";
        if (restoreHealth > 0 && restoreEnergy > 0)
            return $"+{restoreHealth} Máu  •  +{restoreEnergy} Thể lực  (Nhấn [R] để ăn)";
        if (restoreHealth > 0)
            return $"+{restoreHealth} Máu  (Nhấn [R] để ăn)";
        if (restoreEnergy > 0)
            return $"+{restoreEnergy} Thể lực  (Nhấn [R] để ăn)";
        return "Có thể ăn (Nhấn [R])";
    }

    /// <summary>
    /// True if this item must never be sold to NPCs (tools, weapons, quest items, unique items, or explicitly flagged).
    /// </summary>
    public bool IsProtectedFromSale =>
        cannotSell || isQuestItem || isUnique ||
        itemCategory == ItemCategory.Tool ||
        toolType != ToolType.None ||
        equipment != null ||
        this is FarmDungeon.WeaponData;

    /// <summary>
    /// Resolves the logical shop/trading group for both explicitly configured and legacy ItemData assets.
    /// </summary>
    public ShopItemGroup ResolveShopGroup()
    {
        if (shopGroup != ShopItemGroup.Auto)
            return shopGroup;

        if (itemCategory == ItemCategory.Tool || toolType != ToolType.None || equipment != null || this is FarmDungeon.WeaponData)
            return ShopItemGroup.Tool;

        string id = string.IsNullOrEmpty(itemID) ? "" : itemID.ToLowerInvariant();
        if (itemCategory == ItemCategory.Seed || id.EndsWith("seed"))
            return ShopItemGroup.Seed;
        if (id.Contains("sapling") || id.Contains("forest_seed") || id.Contains("acorn") || id.Contains("pine_cone"))
            return ShopItemGroup.Sapling;
        if (id.StartsWith("bar_") || id.EndsWith("_bar"))
            return ShopItemGroup.MetalBar;
        if (id.Contains("_ore") || id.EndsWith("ore"))
            return ShopItemGroup.Ore;
        if (id.Contains("quartz") || id.Contains("gem") || id.Contains("coal") || id.Contains("stone") || id.Contains("mineral") || id.Contains("crystal") || id.Contains("amethyst") || id.Contains("ruby") || id.Contains("emerald") || id.Contains("diamond"))
            return ShopItemGroup.Mineral;
        if (id.Contains("sunflower") || id.Contains("flower") || id.Contains("crocus") || id.Contains("tulip"))
            return ShopItemGroup.Flower;
        if (id.StartsWith("food_") || id.StartsWith("fish_") || id.StartsWith("seafood_") || id.StartsWith("animal_egg") || id.StartsWith("animal_milk") || id.StartsWith("animal_goat") || id.StartsWith("animal_duck_egg") || id.StartsWith("animal_truffle") || id.Contains("ration") || id.Contains("food") || id.Contains("bread") || id.Contains("soup"))
            return ShopItemGroup.Food;
        if (id.StartsWith("animal_hay") || id.StartsWith("animal_wool") || id.StartsWith("animal_duck_feather") || id.StartsWith("animal_rabbit_foot") || id.Contains("wood") || id.Contains("sap") || id.Contains("fibre") || id.Contains("fiber") || id.Contains("soil") || id.Contains("sand") || id.Contains("clay") || id.Contains("debris"))
            return ShopItemGroup.Resource;
        if (id.Contains("fertilizer") || id.Contains("speed_gro") || id.Contains("bait"))
            return ShopItemGroup.Other;

        // Remaining Resource items (e.g. parsnip, carrot, potato, pumpkin, wheat, etc.) are Crops
        return ShopItemGroup.Crop;
    }

    public bool IsFertilizer() => GetFertilizerType() != FertilizerType.None;

    public FertilizerType GetFertilizerType()
    {
        if (string.IsNullOrEmpty(itemID)) return FertilizerType.None;
        string id = itemID.ToLowerInvariant();
        if (id.Contains("speed_gro")) return FertilizerType.SpeedGro;
        if (id.Contains("fertilizer")) return FertilizerType.BasicFertilizer;
        return FertilizerType.None;
    }

    public bool IsFishOrSeafood()
    {
        if (IsProtectedFromSale || string.IsNullOrEmpty(itemID)) return false;
        return itemID.StartsWith("fish_", System.StringComparison.OrdinalIgnoreCase) ||
               itemID.StartsWith("seafood_", System.StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// True only for ores, minerals, metal bars, and mining stone/coal/gem materials traded by the Blacksmith.
    /// </summary>
    public bool IsMineralOrMiningResource()
    {
        if (IsProtectedFromSale) return false;
        var g = ResolveShopGroup();
        return g == ShopItemGroup.Ore || g == ShopItemGroup.Mineral || g == ShopItemGroup.MetalBar;
    }
}
