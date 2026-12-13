using UnityEngine;

namespace FarmDungeon
{
    [CreateAssetMenu(menuName="FarmGame/Dungeon/Weapon")]
    public sealed class WeaponData : ItemData
    {
        [Min(1)] public int damage=5;
        [Range(0,1)] public float criticalChance=.1f;
        [Min(1)] public float criticalMultiplier=2;
        [Min(.25f)] public float attackDuration=.48f;
        [Min(.5f)] public float range=1.35f;
        [Min(0)] public float knockback=3.5f;
        public string DamageType => "Physical";
        public int RollDamage(float roll, out bool critical)
        { critical=roll<criticalChance; return Mathf.RoundToInt(damage*(critical?criticalMultiplier:1)); }
    }
}
