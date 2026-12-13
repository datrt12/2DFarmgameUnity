// ============================================================================
// [CHỨC NĂNG]: SkillSystemConfig — Hệ thống 5 Kỹ năng & Thống kê
// [MODULE]:    Assets/Script/Core/Skills/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống 5 Kỹ năng & Thống kê trong dự án FarmGame.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmGame.Skills
{
    [Serializable]
    public sealed class SkillActionExpEntry
    {
        public SkillActionSource source;
        public SkillType skill;
        [Min(0)] public int expAmount;
    }

    [Serializable]
    public sealed class SpecializationDefinition
    {
        public SpecializationId id;
        public SkillType skill;
        [Range(5, 10)] public int milestoneLevel = 5;
        public string nameKey;
        public string fallbackName;
        public string descKey;
        public string fallbackDesc;
        public SpecializationEffectType effectType;
        [Range(0f, 0.5f)] public float bonusValue = 0.10f;
        public Sprite icon;
    }

    [Serializable]
    public sealed class SkillDefinitionConfig
    {
        public SkillType skill;
        public string nameKey;
        public string fallbackName;
        public string descKey;
        public string fallbackDesc;
        public bool isImplemented = true;
        public Sprite icon;
        public Sprite badgeIcon;

        [Tooltip("Base passive bonus drop probability for levels 0..10 (length 11). Clamped to MaxBonusDropChance (0.50).")]
        public float[] passiveDropChances = new float[11]
        {
            0.00f, // Lv 0
            0.00f, // Lv 1 (Unlock)
            0.05f, // Lv 2 (+5%)
            0.10f, // Lv 3 (+10%)
            0.15f, // Lv 4 (+15%)
            0.15f, // Lv 5 (Specialization Unlock)
            0.20f, // Lv 6 (+20%)
            0.25f, // Lv 7 (+25%)
            0.30f, // Lv 8 (+30%)
            0.35f, // Lv 9 (+35%)
            0.50f  // Lv 10 (Max +50%)
        };

        public SpecializationDefinition level5OptionA;
        public SpecializationDefinition level5OptionB;
        public SpecializationDefinition level10OptionA;
        public SpecializationDefinition level10OptionB;
    }

    /// <summary>
    /// Centralized ScriptableObject configuration for all Skill EXP thresholds, action EXP rewards,
    /// passive bonus probabilities, and Level 5 / Level 10 Specialization definitions.
    /// Loaded from Resources/Skills/SkillSystemConfig (with full code fallback defaults if asset missing).
    /// </summary>
    [CreateAssetMenu(fileName = "SkillSystemConfig", menuName = "FarmGame/Skills/Skill System Config")]
    public sealed class SkillSystemConfig : ScriptableObject
    {
        public const int MaxLevel = 10;
        public const float MaxBonusDropChance = 0.50f;

        private static SkillSystemConfig cached;

        [Header("Level EXP Thresholds (EXP required to advance from Level i -> i+1, indices 0..9)")]
        public int[] expPerLevel = new int[MaxLevel]
        {
            40,   // 0 -> 1
            100,  // 1 -> 2
            180,  // 2 -> 3
            280,  // 3 -> 4
            420,  // 4 -> 5 (Lv5 Specialization)
            600,  // 5 -> 6
            820,  // 6 -> 7
            1100, // 7 -> 8
            1450, // 8 -> 9
            1900  // 9 -> 10 (Lv10 Specialization)
        };

        [Header("High-Level x3 Upgrade Fraction (portion of triggered bonus rolls at Lv8+ that become x3; total trigger rate NEVER exceeds 50%)")]
        [Range(0f, 0.35f)] public float highLevelTripleShare = 0.20f;
        [Range(6, 10)] public int tripleUnlockLevel = 8;

        [Header("Configurable Action EXP Values")]
        public List<SkillActionExpEntry> actionExpTable = new();

        [Header("Skill Definitions")]
        public List<SkillDefinitionConfig> skills = new();

        [Header("Audio")]
        public AudioClip expGainClip;
        public AudioClip levelUpClip;
        public AudioClip specializationChosenClip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() => cached = null;

        public static SkillSystemConfig Load()
        {
            if (cached != null) return cached;
            cached = Resources.Load<SkillSystemConfig>("Skills/SkillSystemConfig");
            if (cached == null)
            {
                cached = CreateRuntimeDefaults();
            }
            else
            {
                cached.EnsurePopulated();
            }
            return cached;
        }

        public static SkillSystemConfig CreateRuntimeDefaults()
        {
            var cfg = CreateInstance<SkillSystemConfig>();
            cfg.hideFlags = HideFlags.HideAndDontSave;
            cfg.PopulateDefaults();
            return cfg;
        }

        public void EnsurePopulated()
        {
            if (expPerLevel == null || expPerLevel.Length != MaxLevel)
            {
                expPerLevel = new[] { 40, 100, 180, 280, 420, 600, 820, 1100, 1450, 1900 };
            }
            if (actionExpTable == null || actionExpTable.Count == 0 || skills == null || skills.Count < 4)
            {
                PopulateDefaults();
            }
        }

        public void PopulateDefaults()
        {
            expPerLevel = new[] { 40, 100, 180, 280, 420, 600, 820, 1100, 1450, 1900 };
            highLevelTripleShare = 0.20f;
            tripleUnlockLevel = 8;

            actionExpTable = new List<SkillActionExpEntry>
            {
                new() { source = SkillActionSource.FarmTill, skill = SkillType.Farming, expAmount = 4 },
                new() { source = SkillActionSource.FarmWater, skill = SkillType.Farming, expAmount = 3 },
                new() { source = SkillActionSource.FarmPlant, skill = SkillType.Farming, expAmount = 6 },
                new() { source = SkillActionSource.FarmHarvest, skill = SkillType.Farming, expAmount = 18 },

                new() { source = SkillActionSource.MineRock, skill = SkillType.Mining, expAmount = 8 },
                new() { source = SkillActionSource.MineOre, skill = SkillType.Mining, expAmount = 18 },
                new() { source = SkillActionSource.MineRareOre, skill = SkillType.Mining, expAmount = 32 },

                new() { source = SkillActionSource.CombatKillNormal, skill = SkillType.Combat, expAmount = 16 },
                new() { source = SkillActionSource.CombatKillElite, skill = SkillType.Combat, expAmount = 38 },
                new() { source = SkillActionSource.CombatKillBoss, skill = SkillType.Combat, expAmount = 90 },

                new() { source = SkillActionSource.FishCatchNormal, skill = SkillType.Fishing, expAmount = 15 },
                new() { source = SkillActionSource.FishCatchRare, skill = SkillType.Fishing, expAmount = 35 }
            };

            skills = new List<SkillDefinitionConfig>
            {
                new()
                {
                    skill = SkillType.Farming,
                    nameKey = "skill.farming",
                    fallbackName = "Farming",
                    descKey = "skill.farming_desc",
                    fallbackDesc = "Earn EXP by tilling soil, watering crops, planting seeds, and harvesting mature produce.",
                    isImplemented = true,
                    passiveDropChances = new[] { 0f, 0f, 0.05f, 0.10f, 0.15f, 0.15f, 0.20f, 0.25f, 0.30f, 0.35f, 0.50f },
                    level5OptionA = new SpecializationDefinition
                    {
                        id = SpecializationId.GreenThumb,
                        skill = SkillType.Farming,
                        milestoneLevel = 5,
                        nameKey = "spec.green_thumb",
                        fallbackName = "Green Thumb",
                        descKey = "spec.green_thumb_desc",
                        fallbackDesc = "Crops grow 10% faster.",
                        effectType = SpecializationEffectType.CropGrowthSpeed,
                        bonusValue = 0.10f
                    },
                    level5OptionB = new SpecializationDefinition
                    {
                        id = SpecializationId.BountifulHarvest,
                        skill = SkillType.Farming,
                        milestoneLevel = 5,
                        nameKey = "spec.bountiful_harvest",
                        fallbackName = "Bountiful Harvest",
                        descKey = "spec.bountiful_harvest_desc",
                        fallbackDesc = "+10% bonus harvest chance (up to 50% cap).",
                        effectType = SpecializationEffectType.BonusHarvestChance,
                        bonusValue = 0.10f
                    },
                    level10OptionA = new SpecializationDefinition
                    {
                        id = SpecializationId.MasterCultivator,
                        skill = SkillType.Farming,
                        milestoneLevel = 10,
                        nameKey = "spec.master_cultivator",
                        fallbackName = "Master Cultivator",
                        descKey = "spec.master_cultivator_desc",
                        fallbackDesc = "Crops grow an additional 15% faster.",
                        effectType = SpecializationEffectType.CropGrowthSpeed,
                        bonusValue = 0.15f
                    },
                    level10OptionB = new SpecializationDefinition
                    {
                        id = SpecializationId.GoldenHarvest,
                        skill = SkillType.Farming,
                        milestoneLevel = 10,
                        nameKey = "spec.golden_harvest",
                        fallbackName = "Golden Harvest",
                        descKey = "spec.golden_harvest_desc",
                        fallbackDesc = "+15% bonus harvest chance (up to 50% cap).",
                        effectType = SpecializationEffectType.BonusHarvestChance,
                        bonusValue = 0.15f
                    }
                },
                new()
                {
                    skill = SkillType.Mining,
                    nameKey = "skill.mining",
                    fallbackName = "Mining",
                    descKey = "skill.mining_desc",
                    fallbackDesc = "Earn EXP by breaking rocks and extracting ores & rare minerals in the mines.",
                    isImplemented = true,
                    passiveDropChances = new[] { 0f, 0f, 0.05f, 0.10f, 0.15f, 0.15f, 0.20f, 0.25f, 0.30f, 0.35f, 0.50f },
                    level5OptionA = new SpecializationDefinition
                    {
                        id = SpecializationId.Excavator,
                        skill = SkillType.Mining,
                        milestoneLevel = 5,
                        nameKey = "spec.excavator",
                        fallbackName = "Excavator",
                        descKey = "spec.excavator_desc",
                        fallbackDesc = "+10% mining speed with pickaxes.",
                        effectType = SpecializationEffectType.MiningSpeed,
                        bonusValue = 0.10f
                    },
                    level5OptionB = new SpecializationDefinition
                    {
                        id = SpecializationId.Prospector,
                        skill = SkillType.Mining,
                        milestoneLevel = 5,
                        nameKey = "spec.prospector",
                        fallbackName = "Prospector",
                        descKey = "spec.prospector_desc",
                        fallbackDesc = "+10% bonus mineral drop chance (up to 50% cap).",
                        effectType = SpecializationEffectType.BonusMineralChance,
                        bonusValue = 0.10f
                    },
                    level10OptionA = new SpecializationDefinition
                    {
                        id = SpecializationId.MasterMiner,
                        skill = SkillType.Mining,
                        milestoneLevel = 10,
                        nameKey = "spec.master_miner",
                        fallbackName = "Master Miner",
                        descKey = "spec.master_miner_desc",
                        fallbackDesc = "+15% additional mining speed.",
                        effectType = SpecializationEffectType.MiningSpeed,
                        bonusValue = 0.15f
                    },
                    level10OptionB = new SpecializationDefinition
                    {
                        id = SpecializationId.Geologist,
                        skill = SkillType.Mining,
                        milestoneLevel = 10,
                        nameKey = "spec.geologist",
                        fallbackName = "Geologist",
                        descKey = "spec.geologist_desc",
                        fallbackDesc = "+15% bonus mineral drop chance (up to 50% cap).",
                        effectType = SpecializationEffectType.BonusMineralChance,
                        bonusValue = 0.15f
                    }
                },
                new()
                {
                    skill = SkillType.Fishing,
                    nameKey = "skill.fishing",
                    fallbackName = "Fishing",
                    descKey = "skill.fishing_desc",
                    fallbackDesc = "Fishing gameplay is in preparation. Skill progression and specializations are ready to integrate.",
                    isImplemented = false,
                    passiveDropChances = new[] { 0f, 0f, 0.05f, 0.10f, 0.15f, 0.15f, 0.20f, 0.25f, 0.30f, 0.35f, 0.50f },
                    level5OptionA = new SpecializationDefinition
                    {
                        id = SpecializationId.Fisher,
                        skill = SkillType.Fishing,
                        milestoneLevel = 5,
                        nameKey = "spec.fisher",
                        fallbackName = "Fisher",
                        descKey = "spec.fisher_desc",
                        fallbackDesc = "+10% rare fish catch chance.",
                        effectType = SpecializationEffectType.FishingRareChance,
                        bonusValue = 0.10f
                    },
                    level5OptionB = new SpecializationDefinition
                    {
                        id = SpecializationId.Angler,
                        skill = SkillType.Fishing,
                        milestoneLevel = 5,
                        nameKey = "spec.angler",
                        fallbackName = "Angler",
                        descKey = "spec.angler_desc",
                        fallbackDesc = "+10% fishing speed.",
                        effectType = SpecializationEffectType.FishingSpeed,
                        bonusValue = 0.10f
                    },
                    level10OptionA = new SpecializationDefinition
                    {
                        id = SpecializationId.MasterAngler,
                        skill = SkillType.Fishing,
                        milestoneLevel = 10,
                        nameKey = "spec.master_angler",
                        fallbackName = "Master Angler",
                        descKey = "spec.master_angler_desc",
                        fallbackDesc = "+15% rare fish catch chance.",
                        effectType = SpecializationEffectType.FishingRareChance,
                        bonusValue = 0.15f
                    },
                    level10OptionB = new SpecializationDefinition
                    {
                        id = SpecializationId.SeaLegend,
                        skill = SkillType.Fishing,
                        milestoneLevel = 10,
                        nameKey = "spec.sea_legend",
                        fallbackName = "Sea Legend",
                        descKey = "spec.sea_legend_desc",
                        fallbackDesc = "+15% fish sell value.",
                        effectType = SpecializationEffectType.FishingValue,
                        bonusValue = 0.15f
                    }
                },
                new()
                {
                    skill = SkillType.Combat,
                    nameKey = "skill.combat",
                    fallbackName = "Combat",
                    descKey = "skill.combat_desc",
                    fallbackDesc = "Earn EXP by defeating monsters and elite enemies across the mine floors.",
                    isImplemented = true,
                    passiveDropChances = new[] { 0f, 0f, 0.05f, 0.10f, 0.15f, 0.15f, 0.20f, 0.25f, 0.30f, 0.35f, 0.50f },
                    level5OptionA = new SpecializationDefinition
                    {
                        id = SpecializationId.Warrior,
                        skill = SkillType.Combat,
                        milestoneLevel = 5,
                        nameKey = "spec.warrior",
                        fallbackName = "Warrior",
                        descKey = "spec.warrior_desc",
                        fallbackDesc = "+10% combat damage dealt.",
                        effectType = SpecializationEffectType.CombatDamage,
                        bonusValue = 0.10f
                    },
                    level5OptionB = new SpecializationDefinition
                    {
                        id = SpecializationId.Hunter,
                        skill = SkillType.Combat,
                        milestoneLevel = 5,
                        nameKey = "spec.hunter",
                        fallbackName = "Hunter",
                        descKey = "spec.hunter_desc",
                        fallbackDesc = "+10% monster loot drop chance (up to 50% cap).",
                        effectType = SpecializationEffectType.BonusMonsterDropChance,
                        bonusValue = 0.10f
                    },
                    level10OptionA = new SpecializationDefinition
                    {
                        id = SpecializationId.Berserker,
                        skill = SkillType.Combat,
                        milestoneLevel = 10,
                        nameKey = "spec.berserker",
                        fallbackName = "Berserker",
                        descKey = "spec.berserker_desc",
                        fallbackDesc = "+15% additional combat damage dealt.",
                        effectType = SpecializationEffectType.CombatDamage,
                        bonusValue = 0.15f
                    },
                    level10OptionB = new SpecializationDefinition
                    {
                        id = SpecializationId.TreasureHunter,
                        skill = SkillType.Combat,
                        milestoneLevel = 10,
                        nameKey = "spec.treasure_hunter",
                        fallbackName = "Treasure Hunter",
                        descKey = "spec.treasure_hunter_desc",
                        fallbackDesc = "+15% monster loot drop chance (up to 50% cap).",
                        effectType = SpecializationEffectType.BonusMonsterDropChance,
                        bonusValue = 0.15f
                    }
                }
            };
        }

        public int GetExpRequiredForNextLevel(int currentLevel)
        {
            if (currentLevel < 0 || currentLevel >= MaxLevel) return 0;
            if (expPerLevel == null || currentLevel >= expPerLevel.Length) return 100 * (currentLevel + 1);
            return Mathf.Max(1, expPerLevel[currentLevel]);
        }

        public bool TryGetActionExp(SkillActionSource source, out SkillType skill, out int exp)
        {
            if (actionExpTable != null)
            {
                for (int i = 0; i < actionExpTable.Count; i++)
                {
                    if (actionExpTable[i].source == source)
                    {
                        skill = actionExpTable[i].skill;
                        exp = Mathf.Max(0, actionExpTable[i].expAmount);
                        return true;
                    }
                }
            }
            skill = SkillType.Farming;
            exp = 0;
            return false;
        }

        public SkillDefinitionConfig GetSkillDefinition(SkillType skill)
        {
            if (skills != null)
            {
                for (int i = 0; i < skills.Count; i++)
                {
                    if (skills[i] != null && skills[i].skill == skill)
                        return skills[i];
                }
            }
            return null;
        }

        public float GetBasePassiveDropChance(SkillType skill, int level)
        {
            var def = GetSkillDefinition(skill);
            int clamped = Mathf.Clamp(level, 0, MaxLevel);
            if (def?.passiveDropChances != null && clamped < def.passiveDropChances.Length)
                return Mathf.Clamp(def.passiveDropChances[clamped], 0f, MaxBonusDropChance);
            return 0f;
        }

        public SpecializationDefinition GetSpecialization(SpecializationId id)
        {
            if (id == SpecializationId.None || skills == null) return null;
            for (int i = 0; i < skills.Count; i++)
            {
                var s = skills[i];
                if (s == null) continue;
                if (s.level5OptionA != null && s.level5OptionA.id == id) return s.level5OptionA;
                if (s.level5OptionB != null && s.level5OptionB.id == id) return s.level5OptionB;
                if (s.level10OptionA != null && s.level10OptionA.id == id) return s.level10OptionA;
                if (s.level10OptionB != null && s.level10OptionB.id == id) return s.level10OptionB;
            }
            return null;
        }

        public (SpecializationDefinition a, SpecializationDefinition b) GetSpecializationPair(SkillType skill, int milestoneLevel)
        {
            var def = GetSkillDefinition(skill);
            if (def == null) return (null, null);
            return milestoneLevel >= 10
                ? (def.level10OptionA, def.level10OptionB)
                : (def.level5OptionA, def.level5OptionB);
        }
    }
}
