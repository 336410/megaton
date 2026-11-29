using System;
using UnityEngine;

namespace Megaton
{
    /// <summary>플레이어 능력치와 성장. 순수 C# 클래스라 테스트 가능.</summary>
    [Serializable]
    public class PlayerStats
    {
        // 생존
        public float maxHp = 100f, hp = 100f;
        public float maxMana = 100f, mana = 100f;
        public float manaRegen = 14f;
        public float hpRegen = 0f;
        public float lifesteal = 0f;          // 가한 피해 대비 회복 비율
        public float damageTaken = 1f;        // 받는 피해 배율

        // 공통 공격
        public float critChance = 0.05f;
        public float critMult = 2f;
        public float xpGain = 1f;
        public float ultCharge = 1f;          // 궁극기 충전 배율
        public float ult;                     // 0~100

        // 기술별
        public float punchDmg = 40f, punchRange = 4.5f, punchCone = 40f;
        public float fireDmg = 30f, fireRadius = 2.2f, fireCost = 14f, fireSplit = 0f;
        public float thunderDmg = 9f, thunderInterval = 0.16f, thunderCost = 4f; public int thunderChain = 0;
        public float defenseDrain = 10f, defenseBlock = 0.85f; public bool defenseReflect;
        public float blastDmg = 260f, blastRadius = 14f;

        // 진행
        public int level = 1;
        public float xp;
        public int kills;
        public int pendingLevelUps;

        public float XpToNext => 40f + 30f * (level - 1) + 4f * (level - 1) * (level - 1);
        public bool Dead => hp <= 0f;
        public bool UltReady => ult >= 100f;

        public event Action OnLevelUp;

        public void AddXp(float amount)
        {
            xp += amount * xpGain;
            while (xp >= XpToNext)
            {
                xp -= XpToNext;
                level++;
                pendingLevelUps++;
                OnLevelUp?.Invoke();
            }
        }

        public bool SpendMana(float cost)
        {
            if (mana < cost) return false;
            mana -= cost;
            return true;
        }

        /// <param name="channeling">디펜스나 썬더를 유지하는 중이면 마나가 재생되지 않는다.</param>
        public void Tick(float dt, bool channeling)
        {
            if (Dead) return;
            if (!channeling) mana = Mathf.Min(maxMana, mana + manaRegen * dt);
            if (hpRegen > 0f) hp = Mathf.Min(maxHp, hp + hpRegen * dt);
        }

        /// <summary>플레이어가 받은 피해. 실제로 깎인 값을 반환.</summary>
        public float TakeDamage(float dmg)
        {
            if (Dead) return 0f;
            float d = dmg * damageTaken;
            hp = Mathf.Max(0f, hp - d);
            return d;
        }

        /// <summary>플레이어가 가한 피해에 대한 후처리 (흡혈, 궁극기 충전).</summary>
        public void OnDealtDamage(float dmg, bool fromUlt)
        {
            if (lifesteal > 0f) hp = Mathf.Min(maxHp, hp + dmg * lifesteal);
            if (!fromUlt) ult = Mathf.Min(100f, ult + dmg * 0.09f * ultCharge);
        }

        public float RollDamage(float baseDmg, out bool crit)
        {
            crit = UnityEngine.Random.value < critChance;
            return crit ? baseDmg * critMult : baseDmg;
        }
    }
}
