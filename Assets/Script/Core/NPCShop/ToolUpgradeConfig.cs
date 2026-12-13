// ============================================================================
// [CHỨC NĂNG]: ToolUpgradeConfig — Cửa hàng NPC & Thợ rèn Nâng cấp
// [MODULE]:    Assets/Script/Core/NPCShop/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Cửa hàng NPC & Thợ rèn Nâng cấp trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmGame.NPCShop
{
    [Serializable]
    public sealed class ToolUpgradeStepConfig
    {
        public ToolUpgradeTier fromTier;
        public ToolUpgradeTier toTier;
        public ItemData requiredMaterial;
        [Min(1)] public int materialCount = 5;
        [Min(0)] public int goldCost = 2000;
        [Min(0)] public int trashCanGoldCost = 1000;
        [Min(1)] public int durationDays = 2;
    }

    [Serializable]
    public sealed class ToolUpgradeLine
    {
        public UpgradeableToolType toolType;
        public string baseVietnameseName;
        [Tooltip("5 items indexed by ToolUpgradeTier: 0=Basic, 1=Copper, 2=Steel, 3=Gold, 4=Iridium")]
        public ItemData[] tierItems = new ItemData[5];
        [Tooltip("Optional legacy ItemData IDs treated as Basic (tier 0), e.g., 'hue' for legacy Hoe.")]
        public string[] legacyBasicIds;
        [Tooltip("Optional custom sprites per tier (used especially for Trash Can which is not an inventory ItemData).")]
        public Sprite[] tierIcons = new Sprite[5];

        public ItemData GetItemForTier(ToolUpgradeTier tier)
        {
            int idx = (int)tier;
            if (tierItems == null || idx < 0 || idx >= tierItems.Length) return null;
            return tierItems[idx];
        }

        public Sprite GetIconForTier(ToolUpgradeTier tier)
        {
            int idx = (int)tier;
            if (tierIcons != null && idx >= 0 && idx < tierIcons.Length && tierIcons[idx] != null)
                return tierIcons[idx];
            var item = GetItemForTier(tier);
            return item != null ? item.icon : null;
        }

        public bool TryResolveTier(ItemData item, out ToolUpgradeTier tier)
        {
            tier = ToolUpgradeTier.Basic;
            if (item == null) return false;

            if (tierItems != null)
            {
                for (int i = 0; i < tierItems.Length && i <= (int)ToolUpgradeTier.Iridium; i++)
                {
                    if (tierItems[i] == item || (tierItems[i] != null && !string.IsNullOrEmpty(item.itemID) && tierItems[i].itemID == item.itemID))
                    {
                        tier = (ToolUpgradeTier)i;
                        return true;
                    }
                }
            }

            if (legacyBasicIds != null && !string.IsNullOrEmpty(item.itemID))
            {
                for (int i = 0; i < legacyBasicIds.Length; i++)
                {
                    if (string.Equals(legacyBasicIds[i], item.itemID, StringComparison.OrdinalIgnoreCase))
                    {
                        tier = ToolUpgradeTier.Basic;
                        return true;
                    }
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Configurable data table for Blacksmith tool upgrades (Stardew Valley progression).
    /// Zero hardcoded pricing in UI scripts.
    /// </summary>
    [CreateAssetMenu(fileName = "ToolUpgradeConfig", menuName = "FarmGame/NPC Shop/Tool Upgrade Config")]
    public sealed class ToolUpgradeConfig : ScriptableObject
    {
        public const int DefaultUpgradeDays = 2;

        [Header("Blacksmith Identity")]
        public string blacksmithName = "Cô gái bán than!";
        public string shopTitle = "Lò Rèn — Cô gái bán than!";
        public Sprite npcPortrait;

        [Header("Dialogue Lines")]
        [TextArea(2, 4)] public string greetingLine = "Tôi có thể rèn nâng cấp công cụ mạnh hơn cho bạn! Bạn sẽ cần gửi công cụ lại đây 2 ngày nhé.";
        [TextArea(2, 4)] public string submittedLine = "Đã nhận công cụ! Tôi sẽ bắt tay rèn ngay. Quay lại sau 2 ngày để nhận nhé!";
        [TextArea(2, 4)] public string inProgressLine = "Tôi đang miệt mài rèn công cụ cho bạn. Còn {0} ngày nữa là xong!";
        [TextArea(2, 4)] public string readyToRetrieveLine = "Công cụ {0} đã rèn xong rồi! Rất sắc bén — hãy nhận lại ngay nhé!";
        [TextArea(2, 4)] public string retrievedLine = "Cầm chắc tay nhé! Công cụ mới sẽ giúp việc nông trại và đào mỏ nhanh hơn nhiều.";
        [TextArea(2, 4)] public string inventoryFullRetrieveLine = "Túi đồ của bạn đang đầy! Tôi vẫn giữ {0} an toàn ở đây, hãy dọn 1 ô rồi quay lại nhận.";

        [Header("Upgrade Steps (Basic -> Copper -> Steel -> Gold -> Iridium)")]
        public List<ToolUpgradeStepConfig> steps = new List<ToolUpgradeStepConfig>();

        [Header("Supported Tool Lines")]
        public List<ToolUpgradeLine> toolLines = new List<ToolUpgradeLine>();

        public ToolUpgradeStepConfig GetStep(ToolUpgradeTier fromTier)
        {
            if (steps == null) return null;
            for (int i = 0; i < steps.Count; i++)
            {
                if (steps[i] != null && steps[i].fromTier == fromTier && steps[i].toTier == fromTier + 1)
                    return steps[i];
            }
            return null;
        }

        public ToolUpgradeLine GetLine(UpgradeableToolType type)
        {
            if (toolLines == null) return null;
            for (int i = 0; i < toolLines.Count; i++)
            {
                if (toolLines[i] != null && toolLines[i].toolType == type)
                    return toolLines[i];
            }
            return null;
        }

        public bool TryIdentifyTool(ItemData item, out ToolUpgradeLine line, out ToolUpgradeTier currentTier)
        {
            line = null;
            currentTier = ToolUpgradeTier.Basic;
            if (item == null || toolLines == null) return false;

            for (int i = 0; i < toolLines.Count; i++)
            {
                var candidate = toolLines[i];
                if (candidate == null || candidate.toolType == UpgradeableToolType.TrashCan) continue;
                if (candidate.TryResolveTier(item, out currentTier))
                {
                    line = candidate;
                    return true;
                }
            }
            return false;
        }

        public static string GetTierVietnameseName(ToolUpgradeTier tier) => tier switch
        {
            ToolUpgradeTier.Basic => "Cơ bản",
            ToolUpgradeTier.Copper => "Đồng",
            ToolUpgradeTier.Steel => "Thép",
            ToolUpgradeTier.Gold => "Vàng",
            ToolUpgradeTier.Iridium => "Iridium",
            _ => tier.ToString()
        };

        public static string GetToolDisplayName(UpgradeableToolType toolType, ToolUpgradeTier tier)
        {
            string baseName = toolType switch
            {
                UpgradeableToolType.Hoe => "Cuốc",
                UpgradeableToolType.WateringCan => "Bình tưới",
                UpgradeableToolType.Pickaxe => "Cúp",
                UpgradeableToolType.Axe => "Rìu",
                UpgradeableToolType.Shovel => "Xẻng",
                UpgradeableToolType.Scythe => "Liềm",
                UpgradeableToolType.TrashCan => "Thùng rác",
                _ => "Công cụ"
            };
            return tier == ToolUpgradeTier.Basic ? $"{baseName} Cơ bản" : $"{baseName} {GetTierVietnameseName(tier)}";
        }

        public static string GetGameplayBenefitSummary(UpgradeableToolType toolType, ToolUpgradeTier targetTier)
        {
            return toolType switch
            {
                UpgradeableToolType.Hoe => targetTier switch
                {
                    ToolUpgradeTier.Copper => "Giữ chuột trái để cuốc 3 ô thẳng hàng.",
                    ToolUpgradeTier.Steel => "Giữ chuột trái để cuốc 5 ô thẳng hàng.",
                    ToolUpgradeTier.Gold => "Giữ chuột trái để cuốc vùng 3×3 (9 ô).",
                    ToolUpgradeTier.Iridium => "Giữ chuột trái để cuốc vùng 6×3 (18 ô).",
                    _ => "Cuốc đất canh tác."
                },
                UpgradeableToolType.WateringCan => targetTier switch
                {
                    ToolUpgradeTier.Copper => "Chứa 40 nước • Giữ chuột để tưới 3 ô thẳng hàng.",
                    ToolUpgradeTier.Steel => "Chứa 55 nước • Giữ chuột để tưới 5 ô thẳng hàng.",
                    ToolUpgradeTier.Gold => "Chứa 70 nước • Giữ chuột để tưới vùng 3×3 (9 ô).",
                    ToolUpgradeTier.Iridium => "Chứa 100 nước • Giữ chuột để tưới vùng 6×3 (18 ô).",
                    _ => "Tưới nước cho đất trồng."
                },
                UpgradeableToolType.Pickaxe => targetTier switch
                {
                    ToolUpgradeTier.Copper => "Tăng lực đào đá (4) • Phá quặng Đồng & tầng sâu nhanh hơn.",
                    ToolUpgradeTier.Steel => "Tăng lực đào đá (7) • Phá đá cứng & quặng Bạc dễ dàng.",
                    ToolUpgradeTier.Gold => "Tăng lực đào đá (11) • Phá quặng Vàng cực nhanh.",
                    ToolUpgradeTier.Iridium => "Tăng lực đào đá (16) • Phá mọi loại đá & quặng quý.",
                    _ => "Khai thác đá và khoáng sản."
                },
                UpgradeableToolType.Axe => targetTier switch
                {
                    ToolUpgradeTier.Copper => "Tăng lực chặt gỗ (4) • Chặt cây và gốc gỗ nhanh hơn.",
                    ToolUpgradeTier.Steel => "Tăng lực chặt gỗ (7) • Phá gốc cây cứng dễ dàng.",
                    ToolUpgradeTier.Gold => "Tăng lực chặt gỗ (11) • Chặt hạ gỗ siêu nhanh.",
                    ToolUpgradeTier.Iridium => "Tăng lực chặt gỗ (16) • Sức mạnh chặt gỗ tối đa.",
                    _ => "Chặt cây và thu thập gỗ."
                },
                UpgradeableToolType.TrashCan => targetTier switch
                {
                    ToolUpgradeTier.Copper => "Hoàn lại 15% giá trị vàng khi bỏ vật phẩm vào thùng rác.",
                    ToolUpgradeTier.Steel => "Hoàn lại 30% giá trị vàng khi bỏ vật phẩm vào thùng rác.",
                    ToolUpgradeTier.Gold => "Hoàn lại 45% giá trị vàng khi bỏ vật phẩm vào thùng rác.",
                    ToolUpgradeTier.Iridium => "Hoàn lại 60% giá trị vàng khi bỏ vật phẩm vào thùng rác.",
                    _ => "Vứt bỏ vật phẩm không cần thiết."
                },
                UpgradeableToolType.Shovel => $"Tăng lực đào đất/cát lên cấp {GetTierVietnameseName(targetTier)}.",
                UpgradeableToolType.Scythe => $"Tăng phạm vi và sức cắt cỏ/thu hoạch lên cấp {GetTierVietnameseName(targetTier)}.",
                _ => $"Nâng cấp lên bậc {GetTierVietnameseName(targetTier)}."
            };
        }

        public static float GetTrashCanRefundFraction(ToolUpgradeTier tier) => tier switch
        {
            ToolUpgradeTier.Copper => 0.15f,
            ToolUpgradeTier.Steel => 0.30f,
            ToolUpgradeTier.Gold => 0.45f,
            ToolUpgradeTier.Iridium => 0.60f,
            _ => 0f
        };

        public static int GetWateringCanCapacity(ToolUpgradeTier tier) => tier switch
        {
            ToolUpgradeTier.Basic => 20,
            ToolUpgradeTier.Copper => 40,
            ToolUpgradeTier.Steel => 55,
            ToolUpgradeTier.Gold => 70,
            ToolUpgradeTier.Iridium => 100,
            _ => 20
        };

        public static ToolUpgradeConfig Load() =>
            Resources.Load<ToolUpgradeConfig>("NPCShop/ToolUpgradeConfig");
    }
}
