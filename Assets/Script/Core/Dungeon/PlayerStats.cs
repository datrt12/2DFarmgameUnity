// ============================================================================
// [CHỨC NĂNG]: PlayerStats — Hệ thống Hầm ngục 100 Tầng & Chiến đấu
// [MODULE]:    Assets/Script/Core/Dungeon/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Hầm ngục 100 Tầng & Chiến đấu trong dự án FarmGame.
// ============================================================================
using System;
using UnityEngine;

namespace FarmDungeon
{
    public sealed class PlayerStats : MonoBehaviour
    {
        [Min(1)] public int maxHealth=100,maxEnergy=270;
        [Min(0)] public float invulnerabilitySeconds=.8f;
        public int Health {get;private set;}=100;
        public int Energy {get;private set;}=270;
        public bool Dead=>Health<=0;
        public bool Invulnerable=>Time.time<invulnerableUntil;
        public event Action<int,int> OnHealthChanged,OnEnergyChanged;
        public event Action OnPlayerDeath;
        float invulnerableUntil;
        // [Khởi tạo] Liên kết component và thiết lập trạng thái ban đầu trước khi chạy
        void Awake(){Health=maxHealth;Energy=maxEnergy;}
        public bool TakeDamage(int amount)
        {
            if(amount<=0||Dead||Invulnerable||SceneTransition.IsTransitioning||FarmGame.Farmhouse.DayAdvanceController.IsAdvancing||(DungeonManager.Instance!=null&&DungeonManager.Instance.Transitioning))return false;
            Health=Mathf.Max(0,Health-amount);invulnerableUntil=Time.time+invulnerabilitySeconds;
            OnHealthChanged?.Invoke(Health,maxHealth);
            if(Dead)OnPlayerDeath?.Invoke();
            return true;
        }
        public void Heal(int amount){if(amount<=0||Dead)return;Health=Mathf.Min(maxHealth,Health+amount);OnHealthChanged?.Invoke(Health,maxHealth);}
        public bool ConsumeEnergy(int amount){if(amount<0||Dead||Energy<amount)return false;Energy-=amount;OnEnergyChanged?.Invoke(Energy,maxEnergy);return true;}
        public void RestoreEnergy(int amount){if(amount<=0)return;Energy=Mathf.Min(maxEnergy,Energy+amount);OnEnergyChanged?.Invoke(Energy,maxEnergy);}
        public void Restore(int hp,int energy,int maximumHP,int maximumEnergy)
        {
            maxHealth=Mathf.Max(1,maximumHP);maxEnergy=Mathf.Max(1,maximumEnergy);
            Health=Mathf.Clamp(hp,0,maxHealth);Energy=Mathf.Clamp(energy,0,maxEnergy);
            OnHealthChanged?.Invoke(Health,maxHealth);OnEnergyChanged?.Invoke(Energy,maxEnergy);
        }
        public void Recover(float fraction=.5f)
        {Restore(Mathf.Max(1,Mathf.RoundToInt(maxHealth*fraction)),Mathf.Max(Energy,maxEnergy/3),maxHealth,maxEnergy);invulnerableUntil=Time.time+2;}
        public void RecoverExactFraction(float healthFraction, float energyFraction)
        {
            int roundedHp = (int)Math.Round(maxHealth * (double)healthFraction, MidpointRounding.AwayFromZero);
            int roundedEnergy = (int)Math.Round(maxEnergy * (double)energyFraction, MidpointRounding.AwayFromZero);
            int newHp = Mathf.Clamp(Mathf.Max(1, roundedHp), 1, maxHealth);
            int newEnergy = Mathf.Clamp(Mathf.Max(1, roundedEnergy), 1, maxEnergy);
            Restore(newHp, newEnergy, maxHealth, maxEnergy);
            invulnerableUntil = Time.time + 2f;
        }
    }
}
