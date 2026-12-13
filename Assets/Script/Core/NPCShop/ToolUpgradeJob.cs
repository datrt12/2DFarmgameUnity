// ============================================================================
// [CHỨC NĂNG]: ToolUpgradeJob — Cửa hàng NPC & Thợ rèn Nâng cấp
// [MODULE]:    Assets/Script/Core/NPCShop/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Cửa hàng NPC & Thợ rèn Nâng cấp trong dự án FarmGame.
// ============================================================================
using System;
using UnityEngine;

namespace FarmGame.NPCShop
{
    public enum ToolUpgradeTier
    {
        Basic = 0,
        Copper = 1,
        Steel = 2,
        Gold = 3,
        Iridium = 4
    }

    public enum UpgradeableToolType
    {
        None = 0,
        Hoe = 1,
        WateringCan = 2,
        Pickaxe = 3,
        Axe = 4,
        Shovel = 5,
        Scythe = 6,
        TrashCan = 7
    }

    public enum ToolUpgradeStatus
    {
        None = 0,
        InProgress = 1,
        Completed = 2,
        Retrieved = 3
    }

    [Serializable]
    public sealed class ToolUpgradeJob
    {
        public string jobId;
        public UpgradeableToolType toolType;
        public string sourceItemId;
        public string targetItemId;
        public string toolDisplayName;
        public ToolUpgradeTier fromTier;
        public ToolUpgradeTier toTier;

        public GameDate submittedDate;
        public GameDate completionDate;
        public int submittedDaySerial;
        public int completionDaySerial;

        public ToolUpgradeStatus status = ToolUpgradeStatus.None;

        // Preserved tool attributes across upgrade
        public int preservedSlotIndex = -1;
        public int savedWaterLevel = -1;
        public int savedDurability = -1;
        public string customToolUid;

        public bool IsActive => status == ToolUpgradeStatus.InProgress || status == ToolUpgradeStatus.Completed;
        public bool IsReadyToRetrieve => status == ToolUpgradeStatus.Completed;

        public int RemainingDays(int currentDaySerial) =>
            Mathf.Max(0, completionDaySerial - currentDaySerial);

        public ToolUpgradeJob Clone()
        {
            return new ToolUpgradeJob
            {
                jobId = jobId,
                toolType = toolType,
                sourceItemId = sourceItemId,
                targetItemId = targetItemId,
                toolDisplayName = toolDisplayName,
                fromTier = fromTier,
                toTier = toTier,
                submittedDate = submittedDate,
                completionDate = completionDate,
                submittedDaySerial = submittedDaySerial,
                completionDaySerial = completionDaySerial,
                status = status,
                preservedSlotIndex = preservedSlotIndex,
                savedWaterLevel = savedWaterLevel,
                savedDurability = savedDurability,
                customToolUid = customToolUid
            };
        }
    }

    [Serializable]
    public sealed class ToolUpgradeSaveData
    {
        public int trashCanTier = 0;
        public bool hasActiveJob = false;
        public ToolUpgradeJob activeJob;
        public int totalUpgradesCompleted = 0;
    }

    public sealed class ToolUpgradeOption
    {
        public UpgradeableToolType ToolType;
        public int InventorySlotIndex; // -1 for Trash Can
        public ItemData SourceItem;
        public ItemData TargetItem;
        public Sprite DisplayIcon;
        public string SourceDisplayName;
        public string TargetDisplayName;
        public ToolUpgradeTier FromTier;
        public ToolUpgradeTier ToTier;
        public ItemData RequiredMaterial;
        public int RequiredMaterialCount;
        public int OwnedMaterialCount;
        public int GoldCost;
        public int DurationDays;
        public string GameplayBenefitSummary;
        public bool HasEnoughMoney;
        public bool HasEnoughMaterial;
        public bool CanSubmitNow;
        public string BlockReason;
    }
}
