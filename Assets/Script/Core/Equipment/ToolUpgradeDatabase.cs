// ============================================================================
// [CHỨC NĂNG]: ToolUpgradeDatabase — Hệ thống Công cụ & Tài nguyên
// [MODULE]:    Assets/Script/Core/Equipment/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Công cụ & Tài nguyên trong dự án FarmGame.
// ============================================================================
using System;
using UnityEngine;

[Serializable]
public sealed class MineralDropEntry
{
    public ItemData item;
    [Min(1)] public int minAmount = 1;
    [Min(1)] public int maxAmount = 1;
    [Range(0f, 1f)] public float chance = 1f;
}

[Serializable]
public sealed class EquipmentMiningBand
{
    public string mineralId;
    public string displayName;
    public int firstFloor = 1, lastFloor = 20, health = 12, dropAmount = 1;
    [Min(1)] public int hardness = 1;
    public EquipmentTier minimumPickaxe;
    public ItemData ore;
    public Color tint = Color.white;
    public Sprite nodeSprite;
    public Sprite damagedSprite;
    public MineralDropEntry[] bonusDrops;
}

[CreateAssetMenu(menuName = "FarmGame/Equipment/Catalog")]
public sealed class ToolUpgradeDatabase : ScriptableObject
{
    public EquipmentMiningBand[] miningBands;
    public ToolDefinition[] tools;
    public ItemData wood, fibre, soil, sand;
    public ItemData coal, quartz, gem;
    public ItemData fishingRod;
    public ItemData[] ores;
    public Sprite[] stoneNodeSprites;
    public Sprite[] quartzNodeSprites;
    public TradeOffer[] recipes;

    public ToolDefinition Find(EquipmentKind kind, EquipmentTier tier) =>
        tools == null ? null : Array.Find(tools, t => t != null && t.kind == kind && t.tier == tier);

    public EquipmentMiningBand MiningAt(int floor) =>
        miningBands == null ? null : Array.Find(miningBands, b => b != null && floor >= b.firstFloor && floor <= b.lastFloor);

    public ItemData OreAt(int floor) => MiningAt(floor)?.ore ?? (ores != null && ores.Length > 0 ? ores[0] : null);
}
