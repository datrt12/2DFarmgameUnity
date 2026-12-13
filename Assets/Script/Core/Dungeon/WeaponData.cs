// ============================================================================
// [CHỨC NĂNG]: WeaponData — Hệ thống Hầm ngục 100 Tầng & Chiến đấu
// [MODULE]:    Assets/Script/Core/Dungeon/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Hầm ngục 100 Tầng & Chiến đấu trong dự án FarmGame.
// ============================================================================
using UnityEngine;

namespace FarmDungeon
{
    [CreateAssetMenu(menuName="FarmGame/Dungeon/Weapon")]
    public sealed class WeaponData : ItemData
    {
        [Min(1)] public int damage=5;
        [Range(0,1)] public float criticalChance=.1f;
        [Min(1)] public float criticalMultiplier=2;
        [Min(.15f)] public float attackDuration=.48f;
        [Min(.5f)] public float range=1.35f;
        [Min(0)] public float knockback=3.5f;
        public int EffectiveDamage=>equipment!=null?equipment.power:damage;
        public float EffectiveDuration=>equipment!=null?equipment.duration:attackDuration;
        public float EffectiveRange=>equipment!=null?equipment.reach:range;
        public string DamageType => "Physical";
        public int RollDamage(float roll, out bool critical)
        { critical=roll<criticalChance; return Mathf.RoundToInt(EffectiveDamage*(critical?criticalMultiplier:1)); }
    }
}
