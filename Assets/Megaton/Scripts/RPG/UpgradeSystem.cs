using System;
using System.Collections.Generic;
using UnityEngine;

namespace Megaton
{
    public class Upgrade
    {
        public string id;
        public string ko, en;           // 이름
        public string koDesc, enDesc;   // 설명
        public Color color;
        public int maxStacks = 5;
        public Action<PlayerStats> apply;

        public string Name => Loc.Korean ? ko : en;
        public string Desc => Loc.Korean ? koDesc : enDesc;
    }

    /// <summary>레벨업 시 3개 중 1개를 고르는 로그라이트 강화.</summary>
    public class UpgradeSystem
    {
        static readonly Color Punch = new Color(1f, 0.4f, 0.3f), Fire = new Color(1f, 0.55f, 0.1f), Thunder = new Color(1f, 0.95f, 0.35f),
            Defense = new Color(0.3f, 0.8f, 1f), Body = new Color(0.4f, 1f, 0.5f), Ult = new Color(0.85f, 0.45f, 1f);

        public readonly List<Upgrade> all = new List<Upgrade>
        {
            new Upgrade{ id="punch_dmg", ko="강철 주먹", en="Iron Fist", koDesc="메가톤 펀치 피해 +35%", enDesc="Megaton Punch damage +35%", color=Punch, apply=s=>s.punchDmg*=1.35f },
            new Upgrade{ id="punch_range", ko="충격파 확장", en="Wide Shockwave", koDesc="메가톤 펀치 사거리 +25%, 범위 +10°", enDesc="Punch range +25%, cone +10°", color=Punch, maxStacks=3, apply=s=>{ s.punchRange*=1.25f; s.punchCone+=10f; } },
            new Upgrade{ id="fire_dmg", ko="업화", en="Hellfire", koDesc="메가톤 파이어 피해 +30%", enDesc="Megaton Fire damage +30%", color=Fire, apply=s=>s.fireDmg*=1.3f },
            new Upgrade{ id="fire_radius", ko="대폭염", en="Inferno", koDesc="메가톤 파이어 폭발 범위 +30%", enDesc="Fire explosion radius +30%", color=Fire, maxStacks=3, apply=s=>s.fireRadius*=1.3f },
            new Upgrade{ id="fire_split", ko="분열 화염", en="Split Flame", koDesc="메가톤 파이어가 작은 화염 2발을 추가로 발사", enDesc="Fire launches 2 extra small fireballs", color=Fire, maxStacks=2, apply=s=>s.fireSplit+=1f },
            new Upgrade{ id="fire_cost", ko="불씨 절약", en="Ember Economy", koDesc="메가톤 파이어 마나 소모 -25%", enDesc="Fire mana cost -25%", color=Fire, maxStacks=2, apply=s=>s.fireCost*=0.75f },
            new Upgrade{ id="thunder_dmg", ko="고전압", en="High Voltage", koDesc="메가톤 썬더 피해 +30%", enDesc="Megaton Thunder damage +30%", color=Thunder, apply=s=>s.thunderDmg*=1.3f },
            new Upgrade{ id="thunder_rate", ko="속사 번개", en="Rapid Bolts", koDesc="메가톤 썬더 연사 속도 +25%", enDesc="Thunder fire rate +25%", color=Thunder, maxStacks=3, apply=s=>s.thunderInterval/=1.25f },
            new Upgrade{ id="thunder_chain", ko="연쇄 번개", en="Chain Lightning", koDesc="메가톤 썬더가 주변 적 1명에게 튕김", enDesc="Thunder chains to 1 more enemy", color=Thunder, maxStacks=3, apply=s=>s.thunderChain++ },
            new Upgrade{ id="def_reflect", ko="반사 방벽", en="Mirror Wall", koDesc="메가톤 디펜스가 적 투사체를 되돌려 보냄", enDesc="Defense reflects enemy projectiles", color=Defense, maxStacks=1, apply=s=>s.defenseReflect=true },
            new Upgrade{ id="def_cost", ko="단단한 의지", en="Steady Will", koDesc="메가톤 디펜스 마나 소모 -35%", enDesc="Defense mana drain -35%", color=Defense, maxStacks=2, apply=s=>s.defenseDrain*=0.65f },
            new Upgrade{ id="max_hp", ko="거인의 심장", en="Giant's Heart", koDesc="최대 체력 +30, 체력 모두 회복", enDesc="Max HP +30 and full heal", color=Body, apply=s=>{ s.maxHp+=30f; s.hp=s.maxHp; } },
            new Upgrade{ id="regen", ko="재생", en="Regeneration", koDesc="초당 체력 +1.5 회복", enDesc="Regenerate 1.5 HP/s", color=Body, maxStacks=3, apply=s=>s.hpRegen+=1.5f },
            new Upgrade{ id="lifesteal", ko="흡혈", en="Lifesteal", koDesc="가한 피해의 3%만큼 체력 회복", enDesc="Heal 3% of damage dealt", color=Body, maxStacks=3, apply=s=>s.lifesteal+=0.03f },
            new Upgrade{ id="mana", ko="마나 샘", en="Mana Spring", koDesc="최대 마나 +25, 마나 재생 +25%", enDesc="Max mana +25, mana regen +25%", color=Defense, apply=s=>{ s.maxMana+=25f; s.manaRegen*=1.25f; } },
            new Upgrade{ id="crit", ko="급소 공격", en="Critical Eye", koDesc="치명타 확률 +8%", enDesc="Critical chance +8%", color=Ult, maxStacks=4, apply=s=>s.critChance+=0.08f },
            new Upgrade{ id="ult", ko="메가톤 충전", en="Megaton Charge", koDesc="궁극기 충전 속도 +35%, 폭발 피해 +25%", enDesc="Ultimate charge +35%, Blast damage +25%", color=Ult, maxStacks=3, apply=s=>{ s.ultCharge*=1.35f; s.blastDmg*=1.25f; } },
            new Upgrade{ id="armor", ko="바위 피부", en="Stone Skin", koDesc="받는 피해 -12%", enDesc="Damage taken -12%", color=Body, maxStacks=3, apply=s=>s.damageTaken*=0.88f },
            new Upgrade{ id="xp", ko="배움의 손", en="Quick Learner", koDesc="경험치 획득 +25%", enDesc="XP gain +25%", color=Ult, maxStacks=2, apply=s=>s.xpGain*=1.25f },
        };

        readonly Dictionary<string, int> stacks = new Dictionary<string, int>();

        public int Stacks(string id) => stacks.TryGetValue(id, out var n) ? n : 0;

        public List<Upgrade> RollChoices(int count, System.Random rng)
        {
            var pool = all.FindAll(u => Stacks(u.id) < u.maxStacks);
            var result = new List<Upgrade>();
            while (result.Count < count && pool.Count > 0)
            {
                int i = rng.Next(pool.Count);
                result.Add(pool[i]);
                pool.RemoveAt(i);
            }
            return result;
        }

        public void Apply(Upgrade u, PlayerStats s)
        {
            u.apply(s);
            stacks[u.id] = Stacks(u.id) + 1;
        }

        public void Reset() => stacks.Clear();
    }
}
