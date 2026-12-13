// ============================================================================
// [CHỨC NĂNG]: Quản lý 5 Kỹ năng, EXP & Chuyên môn
// [MODULE]:    Assets/Script/Core/Skills/
// [MÔ TẢ]:     Cộng EXP chống lặp ngày, lên cấp 1–10, mở khóa chọn nghề cấp 5/10 và lưu thống kê.
// ============================================================================
using System;
using System.Collections.Generic;
using FarmDungeon;
using UnityEngine;

namespace FarmGame.Skills
{
    /// <summary>
    /// Centralized, event-driven Skill Progression, Passive Bonus, Specialization, and Statistics service.
    /// Persists inside the existing atomic DungeonSaveData snapshot (no parallel save file).
    /// Enforces the strict 50% maximum bonus drop probability cap and non-recursive bonus rolls.
    /// </summary>
    [DefaultExecutionOrder(-900)]
    public sealed class SkillManager : MonoBehaviour
    {
        public static SkillManager Instance { get; private set; }

        private sealed class SkillRuntimeState
        {
            public SkillType Skill;
            public int Level;
            public int CurrentExp;
            public int TotalExp;
            public SpecializationId Level5Spec;
            public SpecializationId Level10Spec;
            public bool PendingLevel5;
            public bool PendingLevel10;
        }

        public readonly struct PendingSpecializationRequest
        {
            public readonly SkillType Skill;
            public readonly int MilestoneLevel;

            public PendingSpecializationRequest(SkillType skill, int milestoneLevel)
            {
                Skill = skill;
                MilestoneLevel = milestoneLevel;
            }
        }

        public static event Action<SkillType, int, SkillProgressSnapshot> OnExpGained;
        public static event Action<SkillType, int> OnLevelUp;
        public static event Action<SkillType, int> OnSpecializationUnlocked;
        public static event Action<SkillType, int, SpecializationId> OnSpecializationChosen;
        public static event Action OnSkillsChanged;

        private SkillSystemConfig config;
        private readonly Dictionary<SkillType, SkillRuntimeState> states = new();
        private readonly Queue<PendingSpecializationRequest> pendingSpecQueue = new();
        private readonly HashSet<string> dailyActionKeys = new(StringComparer.Ordinal);
        private int lastTrackedDayStamp = -1;

        public PlayerStatisticsSaveData Statistics { get; private set; } = new();
        public SkillSystemConfig Config => config ??= SkillSystemConfig.Load();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            OnExpGained = null;
            OnLevelUp = null;
            OnSpecializationUnlocked = null;
            OnSpecializationChosen = null;
            OnSkillsChanged = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            EnsureInstance();
        }

        public static SkillManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("SkillManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<SkillManager>();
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
            config = SkillSystemConfig.Load();
            ResetAllToZero(notify: false);
        }

        public void ResetAllToZero(bool notify = true)
        {
            states.Clear();
            pendingSpecQueue.Clear();
            dailyActionKeys.Clear();
            lastTrackedDayStamp = -1;
            Statistics = new PlayerStatisticsSaveData();

            foreach (SkillType skill in Enum.GetValues(typeof(SkillType)))
            {
                states[skill] = new SkillRuntimeState { Skill = skill };
            }

            if (notify) OnSkillsChanged?.Invoke();
        }

        // =========================================================================
        // EXP & PROGRESSION
        // =========================================================================

        public bool GrantActionExp(SkillActionSource source, float multiplier = 1f, string dailyDedupeKey = null)
        {
            if (DungeonPlayer.Instance == null || !DungeonPlayer.Instance.Ready) return false;

            if (!string.IsNullOrEmpty(dailyDedupeKey))
            {
                int dayStamp = GetCurrentDayStamp();
                if (dayStamp != lastTrackedDayStamp)
                {
                    lastTrackedDayStamp = dayStamp;
                    dailyActionKeys.Clear();
                }
                if (!dailyActionKeys.Add(dailyDedupeKey))
                    return false;
            }

            if (!Config.TryGetActionExp(source, out SkillType skill, out int baseExp))
                return false;

            int finalExp = Mathf.RoundToInt(baseExp * Mathf.Max(0f, multiplier));
            if (finalExp <= 0) return false;

            return AddExp(skill, finalExp);
        }

        public bool AddExp(SkillType skill, int amount)
        {
            if (amount <= 0) return false;
            if (!states.TryGetValue(skill, out var state)) return false;

            // Keep legacy total XP synchronized so no existing systems break.
            PlayerExperience.Add(amount);

            if (state.Level >= SkillSystemConfig.MaxLevel)
            {
                state.TotalExp = (int)Math.Min(100000000L, (long)state.TotalExp + amount);
                OnSkillsChanged?.Invoke();
                DungeonPlayer.Instance?.MarkDirty();
                return true;
            }

            state.TotalExp = (int)Math.Min(100000000L, (long)state.TotalExp + amount);
            state.CurrentExp += amount;

            var leveledTo = new List<int>();
            while (state.Level < SkillSystemConfig.MaxLevel)
            {
                int req = Config.GetExpRequiredForNextLevel(state.Level);
                if (state.CurrentExp < req) break;

                state.CurrentExp -= req;
                state.Level++;
                leveledTo.Add(state.Level);

                if (state.Level == 5 && state.Level5Spec == SpecializationId.None)
                {
                    state.PendingLevel5 = true;
                    EnqueuePendingSpecialization(skill, 5);
                }
                else if (state.Level == 10 && state.Level10Spec == SpecializationId.None)
                {
                    state.PendingLevel10 = true;
                    EnqueuePendingSpecialization(skill, 10);
                }
            }

            if (state.Level >= SkillSystemConfig.MaxLevel)
            {
                state.CurrentExp = 0;
            }

            var snap = GetSnapshot(skill);
            DungeonPlayer.Instance?.MarkDirty();

            OnExpGained?.Invoke(skill, amount, snap);
            foreach (int lv in leveledTo)
            {
                OnLevelUp?.Invoke(skill, lv);
                if ((lv == 5 && state.PendingLevel5) || (lv == 10 && state.PendingLevel10))
                {
                    OnSpecializationUnlocked?.Invoke(skill, lv);
                }
            }
            OnSkillsChanged?.Invoke();
            return true;
        }

        private void EnqueuePendingSpecialization(SkillType skill, int milestoneLevel)
        {
            foreach (var existing in pendingSpecQueue)
            {
                if (existing.Skill == skill && existing.MilestoneLevel == milestoneLevel)
                    return;
            }
            pendingSpecQueue.Enqueue(new PendingSpecializationRequest(skill, milestoneLevel));
        }

        public bool TryPeekPendingSpecialization(out PendingSpecializationRequest request)
        {
            while (pendingSpecQueue.Count > 0)
            {
                var next = pendingSpecQueue.Peek();
                if (IsSpecializationPending(next.Skill, next.MilestoneLevel))
                {
                    request = next;
                    return true;
                }
                pendingSpecQueue.Dequeue();
            }

            // Fallback scan in case a loaded save has pending choices
            foreach (var kv in states)
            {
                if (kv.Value.PendingLevel5 && kv.Value.Level5Spec == SpecializationId.None)
                {
                    request = new PendingSpecializationRequest(kv.Key, 5);
                    pendingSpecQueue.Enqueue(request);
                    return true;
                }
                if (kv.Value.PendingLevel10 && kv.Value.Level10Spec == SpecializationId.None)
                {
                    request = new PendingSpecializationRequest(kv.Key, 10);
                    pendingSpecQueue.Enqueue(request);
                    return true;
                }
            }

            request = default;
            return false;
        }

        public bool IsSpecializationPending(SkillType skill, int milestoneLevel)
        {
            if (!states.TryGetValue(skill, out var state)) return false;
            return milestoneLevel == 5
                ? state.Level >= 5 && state.Level5Spec == SpecializationId.None && state.PendingLevel5
                : milestoneLevel == 10 && state.Level >= 10 && state.Level10Spec == SpecializationId.None && state.PendingLevel10;
        }

        public bool ChooseSpecialization(SkillType skill, int milestoneLevel, SpecializationId chosenId)
        {
            if (chosenId == SpecializationId.None) return false;
            if (!states.TryGetValue(skill, out var state)) return false;

            var (optA, optB) = Config.GetSpecializationPair(skill, milestoneLevel);
            bool validChoice = (optA != null && optA.id == chosenId) || (optB != null && optB.id == chosenId);
            if (!validChoice) return false;

            if (milestoneLevel == 5)
            {
                if (state.Level < 5 || state.Level5Spec != SpecializationId.None) return false;
                state.Level5Spec = chosenId;
                state.PendingLevel5 = false;
            }
            else if (milestoneLevel == 10)
            {
                if (state.Level < 10 || state.Level10Spec != SpecializationId.None) return false;
                state.Level10Spec = chosenId;
                state.PendingLevel10 = false;
            }
            else
            {
                return false;
            }

            // Dequeue matching entry if at head
            if (pendingSpecQueue.Count > 0)
            {
                var head = pendingSpecQueue.Peek();
                if (head.Skill == skill && head.MilestoneLevel == milestoneLevel)
                    pendingSpecQueue.Dequeue();
            }

            DungeonPlayer.Instance?.MarkDirty();
            DungeonPlayer.Instance?.SaveNow();

            OnSpecializationChosen?.Invoke(skill, milestoneLevel, chosenId);
            OnSkillsChanged?.Invoke();
            return true;
        }

        // =========================================================================
        // SNAPSHOTS & QUERIES
        // =========================================================================

        public SkillProgressSnapshot GetSnapshot(SkillType skill)
        {
            if (!states.TryGetValue(skill, out var s))
                return new SkillProgressSnapshot { skill = skill };

            return new SkillProgressSnapshot
            {
                skill = skill,
                level = s.Level,
                currentExp = s.CurrentExp,
                requiredExp = Config.GetExpRequiredForNextLevel(s.Level),
                totalExp = s.TotalExp,
                level5Spec = s.Level5Spec,
                level10Spec = s.Level10Spec,
                pendingLevel5Choice = s.PendingLevel5 && s.Level5Spec == SpecializationId.None,
                pendingLevel10Choice = s.PendingLevel10 && s.Level10Spec == SpecializationId.None
            };
        }

        public int GetLevel(SkillType skill) => states.TryGetValue(skill, out var s) ? s.Level : 0;

        public int GetTotalSkillLevels()
        {
            int total = 0;
            foreach (var s in states.Values) total += s.Level;
            return total;
        }

        public bool HasSpecialization(SpecializationId id)
        {
            if (id == SpecializationId.None) return false;
            foreach (var s in states.Values)
            {
                if (s.Level5Spec == id || s.Level10Spec == id) return true;
            }
            return false;
        }

        private float SumSpecializationEffect(SkillType skill, SpecializationEffectType effectType)
        {
            if (!states.TryGetValue(skill, out var s)) return 0f;
            float sum = 0f;
            var d5 = Config.GetSpecialization(s.Level5Spec);
            if (d5 != null && d5.effectType == effectType) sum += d5.bonusValue;
            var d10 = Config.GetSpecialization(s.Level10Spec);
            if (d10 != null && d10.effectType == effectType) sum += d10.bonusValue;
            return sum;
        }

        // =========================================================================
        // UNIFIED PASSIVE BONUS & PROBABILITY ENGINE (HARD-CAPPED AT 50%)
        // =========================================================================

        public float GetBonusDropChance(SkillType skill)
        {
            if (!states.TryGetValue(skill, out var s)) return 0f;
            float baseChance = Config.GetBasePassiveDropChance(skill, s.Level);
            float specBonus = skill switch
            {
                SkillType.Farming => SumSpecializationEffect(skill, SpecializationEffectType.BonusHarvestChance),
                SkillType.Mining => SumSpecializationEffect(skill, SpecializationEffectType.BonusMineralChance),
                SkillType.Combat => SumSpecializationEffect(skill, SpecializationEffectType.BonusMonsterDropChance),
                SkillType.Fishing => SumSpecializationEffect(skill, SpecializationEffectType.FishingRareChance),
                _ => 0f
            };
            // Strict global cap: total bonus probability NEVER exceeds 50% (0.50f)
            return Mathf.Clamp(baseChance + specBonus, 0f, SkillSystemConfig.MaxBonusDropChance);
        }

        /// <summary>
        /// Non-recursive single-roll bonus yield calculation.
        /// Guarantees total bonus activation probability <= 50% and never causes bonus chains or duplicate EXP.
        /// Returns extra item count to add on top of baseAmount, and sets totalMultiplier (1, 2, or 3).
        /// </summary>
        public int RollBonusYield(SkillType skill, int baseAmount, out int totalMultiplier, float? deterministicRoll = null)
        {
            totalMultiplier = 1;
            if (baseAmount <= 0) return 0;

            float chance = GetBonusDropChance(skill);
            if (chance <= 0f) return 0;

            float roll = deterministicRoll ?? UnityEngine.Random.value;
            if (roll >= chance) return 0;

            int lv = GetLevel(skill);
            // At high levels (Lv8+), a balanced portion of successful bonus rolls become x3
            // without ever increasing the overall trigger probability above the 50% cap.
            if (lv >= Config.tripleUnlockLevel && Config.highLevelTripleShare > 0f)
            {
                float tripleThreshold = chance * Config.highLevelTripleShare;
                if (roll < tripleThreshold)
                {
                    totalMultiplier = 3;
                    return baseAmount * 2;
                }
            }

            totalMultiplier = 2;
            return baseAmount;
        }

        public float GetCropGrowthSpeedMultiplier()
        {
            return 1f + SumSpecializationEffect(SkillType.Farming, SpecializationEffectType.CropGrowthSpeed);
        }

        public float GetMiningSpeedMultiplier()
        {
            return 1f + SumSpecializationEffect(SkillType.Mining, SpecializationEffectType.MiningSpeed);
        }

        public float GetCombatDamageMultiplier()
        {
            return 1f + SumSpecializationEffect(SkillType.Combat, SpecializationEffectType.CombatDamage);
        }

        // Fishing architecture hooks (ready for future Fishing system)
        public float GetFishingRareChanceBonus() => GetBonusDropChance(SkillType.Fishing);
        public float GetFishingSpeedMultiplier() => 1f + SumSpecializationEffect(SkillType.Fishing, SpecializationEffectType.FishingSpeed);
        public float GetFishingValueMultiplier() => 1f + SumSpecializationEffect(SkillType.Fishing, SpecializationEffectType.FishingValue);

        // =========================================================================
        // GAMEPLAY STATISTICS
        // =========================================================================

        public void RecordFarmEarnings(long amount)
        {
            if (amount <= 0) return;
            Statistics.totalFarmEarnings = Math.Min(long.MaxValue - 1000000L, Statistics.totalFarmEarnings + amount);
            DungeonPlayer.Instance?.MarkDirty();
            OnSkillsChanged?.Invoke();
        }

        public void RecordCropHarvested(int count = 1)
        {
            if (count <= 0) return;
            Statistics.cropsHarvested += count;
        }

        public void RecordRockMined(bool isOre)
        {
            Statistics.rocksMined++;
            if (isOre) Statistics.oresMined++;
        }

        public void RecordMonsterDefeated()
        {
            Statistics.monstersDefeated++;
        }

        public void RecordFishCaught()
        {
            Statistics.fishCaught++;
        }

        // =========================================================================
        // SAVE / LOAD SERIALIZATION
        // =========================================================================

        public SkillSystemSaveData ExportSaveData()
        {
            var data = new SkillSystemSaveData
            {
                statistics = Statistics != null ? Statistics.Clone() : new PlayerStatisticsSaveData()
            };

            foreach (SkillType skill in Enum.GetValues(typeof(SkillType)))
            {
                if (!states.TryGetValue(skill, out var s)) continue;
                data.entries.Add(new SkillProgressSaveEntry
                {
                    skillType = (int)skill,
                    level = Mathf.Clamp(s.Level, 0, SkillSystemConfig.MaxLevel),
                    currentExp = Mathf.Max(0, s.CurrentExp),
                    totalExp = Mathf.Max(0, s.TotalExp),
                    level5Spec = (int)s.Level5Spec,
                    level10Spec = (int)s.Level10Spec,
                    pendingLevel5Choice = s.PendingLevel5 && s.Level5Spec == SpecializationId.None,
                    pendingLevel10Choice = s.PendingLevel10 && s.Level10Spec == SpecializationId.None
                });
            }

            return data;
        }

        public void ImportSaveData(SkillSystemSaveData data)
        {
            ResetAllToZero(notify: false);

            if (data != null)
            {
                Statistics = data.statistics != null ? data.statistics.Clone() : new PlayerStatisticsSaveData();

                if (data.entries != null)
                {
                    foreach (var e in data.entries)
                    {
                        if (e == null || !Enum.IsDefined(typeof(SkillType), e.skillType)) continue;
                        var skill = (SkillType)e.skillType;
                        if (!states.TryGetValue(skill, out var s)) continue;

                        s.Level = Mathf.Clamp(e.level, 0, SkillSystemConfig.MaxLevel);
                        int maxForLevel = s.Level >= SkillSystemConfig.MaxLevel ? 0 : Math.Max(0, Config.GetExpRequiredForNextLevel(s.Level) - 1);
                        s.CurrentExp = Mathf.Clamp(e.currentExp, 0, maxForLevel);
                        s.TotalExp = Mathf.Max(0, e.totalExp);

                        s.Level5Spec = ValidateLoadedSpec(skill, 5, (SpecializationId)e.level5Spec, s.Level);
                        s.Level10Spec = ValidateLoadedSpec(skill, 10, (SpecializationId)e.level10Spec, s.Level);

                        s.PendingLevel5 = s.Level >= 5 && s.Level5Spec == SpecializationId.None && e.pendingLevel5Choice;
                        s.PendingLevel10 = s.Level >= 10 && s.Level10Spec == SpecializationId.None && e.pendingLevel10Choice;

                        if (s.PendingLevel5) EnqueuePendingSpecialization(skill, 5);
                        if (s.PendingLevel10) EnqueuePendingSpecialization(skill, 10);
                    }
                }
            }

            OnSkillsChanged?.Invoke();
        }

        private SpecializationId ValidateLoadedSpec(SkillType skill, int milestoneLevel, SpecializationId id, int currentLevel)
        {
            if (currentLevel < milestoneLevel || id == SpecializationId.None) return SpecializationId.None;
            var (a, b) = Config.GetSpecializationPair(skill, milestoneLevel);
            if ((a != null && a.id == id) || (b != null && b.id == id))
                return id;
            return SpecializationId.None;
        }

        private static int GetCurrentDayStamp()
        {
            var clock = FarmGameTime.Instance;
            if (clock == null) return 0;
            var d = clock.Date;
            return d.year * 10000 + d.month * 100 + d.day;
        }
    }
}
