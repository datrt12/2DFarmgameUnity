// ============================================================================
// [CHỨC NĂNG]: SkillSaveData — Hệ thống 5 Kỹ năng & Thống kê
// [MODULE]:    Assets/Script/Core/Skills/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống 5 Kỹ năng & Thống kê trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;

namespace FarmGame.Skills
{
    [Serializable]
    public sealed class SkillProgressSaveEntry
    {
        public int skillType;
        public int level;
        public int currentExp;
        public int totalExp;
        public int level5Spec;
        public int level10Spec;
        public bool pendingLevel5Choice;
        public bool pendingLevel10Choice;
    }

    [Serializable]
    public sealed class PlayerStatisticsSaveData
    {
        public long totalFarmEarnings;
        public int cropsHarvested;
        public int rocksMined;
        public int oresMined;
        public int monstersDefeated;
        public int fishCaught;

        public PlayerStatisticsSaveData Clone()
        {
            return new PlayerStatisticsSaveData
            {
                totalFarmEarnings = totalFarmEarnings,
                cropsHarvested = cropsHarvested,
                rocksMined = rocksMined,
                oresMined = oresMined,
                monstersDefeated = monstersDefeated,
                fishCaught = fishCaught
            };
        }
    }

    [Serializable]
    public sealed class SkillSystemSaveData
    {
        public List<SkillProgressSaveEntry> entries = new();
        public PlayerStatisticsSaveData statistics = new();
    }
}
