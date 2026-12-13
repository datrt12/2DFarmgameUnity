// ============================================================================
// [CHỨC NĂNG]: SkillEnums — Hệ thống 5 Kỹ năng & Thống kê
// [MODULE]:    Assets/Script/Core/Skills/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống 5 Kỹ năng & Thống kê trong dự án FarmGame.
// ============================================================================
using System;

namespace FarmGame.Skills
{
    public enum SkillType
    {
        Farming = 0,
        Mining = 1,
        Fishing = 2,
        Combat = 3
    }

    public enum SkillActionSource
    {
        FarmTill = 0,
        FarmWater = 1,
        FarmPlant = 2,
        FarmHarvest = 3,

        MineRock = 10,
        MineOre = 11,
        MineRareOre = 12,

        CombatKillNormal = 20,
        CombatKillElite = 21,
        CombatKillBoss = 22,

        FishCatchNormal = 30,
        FishCatchRare = 31
    }

    public enum SpecializationId
    {
        None = 0,

        // Farming Lv5
        GreenThumb = 101,        // +10% crop growth speed
        BountifulHarvest = 102,  // +10% bonus harvest chance

        // Farming Lv10
        MasterCultivator = 111,  // +15% crop growth speed
        GoldenHarvest = 112,     // +15% bonus harvest chance

        // Mining Lv5
        Excavator = 201,         // +10% mining speed
        Prospector = 202,        // +10% bonus mineral chance

        // Mining Lv10
        MasterMiner = 211,       // +15% mining speed
        Geologist = 212,         // +15% bonus mineral chance

        // Combat Lv5
        Warrior = 301,           // +10% combat damage
        Hunter = 302,            // +10% monster drop bonus chance

        // Combat Lv10
        Berserker = 311,         // +15% combat damage
        TreasureHunter = 312,    // +15% monster drop bonus chance

        // Fishing Lv5 (architecture ready for future Fishing System)
        Fisher = 401,            // +10% rare fish chance
        Angler = 402,            // +10% fishing speed

        // Fishing Lv10 (architecture ready for future Fishing System)
        MasterAngler = 411,      // +15% rare fish chance
        SeaLegend = 412          // +15% fish sell value
    }

    public enum SpecializationEffectType
    {
        CropGrowthSpeed = 0,
        BonusHarvestChance = 1,
        MiningSpeed = 2,
        BonusMineralChance = 3,
        CombatDamage = 4,
        BonusMonsterDropChance = 5,
        FishingRareChance = 6,
        FishingSpeed = 7,
        FishingValue = 8
    }

    [Serializable]
    public struct SkillProgressSnapshot
    {
        public SkillType skill;
        public int level;
        public int currentExp;
        public int requiredExp;
        public int totalExp;
        public SpecializationId level5Spec;
        public SpecializationId level10Spec;
        public bool pendingLevel5Choice;
        public bool pendingLevel10Choice;

        public bool IsMaxLevel => level >= SkillSystemConfig.MaxLevel;
        public float ProgressNormalized => IsMaxLevel || requiredExp <= 0
            ? 1f
            : UnityEngine.Mathf.Clamp01((float)currentExp / requiredExp);
    }
}
