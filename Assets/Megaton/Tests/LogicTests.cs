using NUnit.Framework;
using UnityEngine;

namespace Megaton.Tests
{
    /// <summary>손 모양 판정, 성장, 웨이브 구성표 단위 테스트.</summary>
    public class LogicTests
    {
        // 손목(0,0,0)에서 +Z 방향으로 손가락이 뻗은 합성 손을 만든다.
        static Vector3[] Hand(bool index, bool middle, bool ring, bool little)
        {
            var j = new Vector3[J.Count];
            j[J.Wrist] = Vector3.zero;
            j[J.Palm] = new Vector3(0, 0, 0.05f);
            void Finger(float x, int meta, int prox, int inter, int distal, int tip, bool ext)
            {
                j[meta] = new Vector3(x, 0, 0.03f);
                j[prox] = new Vector3(x, 0, 0.095f);
                if (ext)
                {
                    j[inter] = new Vector3(x, 0, 0.135f);
                    j[distal] = new Vector3(x, 0, 0.16f);
                    j[tip] = new Vector3(x, 0, 0.18f);
                }
                else
                {
                    // 주먹: 손가락이 손바닥 쪽(-Y)으로 말려 들어옴
                    j[inter] = new Vector3(x, -0.035f, 0.11f);
                    j[distal] = new Vector3(x, -0.045f, 0.085f);
                    j[tip] = new Vector3(x, -0.035f, 0.065f);
                }
            }
            Finger(-0.025f, J.IndexMeta, J.IndexProx, J.IndexInter, J.IndexDistal, J.IndexTip, index);
            Finger(0f, J.MiddleMeta, J.MiddleProx, J.MiddleInter, J.MiddleDistal, J.MiddleTip, middle);
            Finger(0.02f, J.RingMeta, J.RingProx, J.RingInter, J.RingDistal, J.RingTip, ring);
            Finger(0.038f, J.LittleMeta, J.LittleProx, J.LittleInter, J.LittleDistal, J.LittleTip, little);
            j[J.ThumbMeta] = new Vector3(-0.03f, -0.01f, 0.02f);
            j[J.ThumbProx] = new Vector3(-0.045f, -0.01f, 0.045f);
            j[J.ThumbDistal] = new Vector3(-0.055f, -0.01f, 0.07f);
            j[J.ThumbTip] = new Vector3(-0.06f, -0.01f, 0.09f);
            return j;
        }

        [Test]
        public void Fist_IsRecognized()
        {
            var j = Hand(false, false, false, false);
            Assert.AreEqual(PoseKind.Fist, HandPose.Classify(j));
        }

        [Test]
        public void OpenPalm_IsRecognized()
        {
            var j = Hand(true, true, true, true);
            Assert.AreEqual(PoseKind.Open, HandPose.Classify(j));
        }

        [Test]
        public void FingerGun_IsRecognized()
        {
            var j = Hand(true, false, false, false);
            Assert.AreEqual(PoseKind.FingerGun, HandPose.Classify(j));
        }

        [Test]
        public void PeaceSign_IsNotASpell()
        {
            var j = Hand(true, true, false, false);
            var k = HandPose.Classify(j);
            Assert.AreNotEqual(PoseKind.FingerGun, k);
            Assert.AreNotEqual(PoseKind.Fist, k);
        }

        [Test]
        public void Sensitivity_Range_KeepsPosesStable()
        {
            foreach (var s in new[] { 0.6f, 1f, 1.4f })
            {
                Assert.AreEqual(PoseKind.Fist, HandPose.Classify(Hand(false, false, false, false), s), "fist @" + s);
                Assert.AreEqual(PoseKind.Open, HandPose.Classify(Hand(true, true, true, true), s), "open @" + s);
                Assert.AreEqual(PoseKind.FingerGun, HandPose.Classify(Hand(true, false, false, false), s), "gun @" + s);
            }
        }

        [Test]
        public void Radar_ForwardIsUp_AndRotatesWithHead()
        {
            // 정면(+Z) 10m 적 → 레이더 위쪽 절반 지점
            var p = Radar.ToRadar(new Vector3(0, 0, 10), 0f, 20f, out bool outside);
            Assert.IsFalse(outside);
            Assert.AreEqual(0f, p.x, 1e-4f); Assert.AreEqual(0.5f, p.y, 1e-4f);
            // 오른쪽(+X) 적 → 레이더 오른쪽
            p = Radar.ToRadar(new Vector3(10, 0, 0), 0f, 20f, out _);
            Assert.AreEqual(0.5f, p.x, 1e-4f); Assert.AreEqual(0f, p.y, 1e-4f);
            // 머리를 오른쪽(90°)으로 돌리면 오른쪽 적이 위쪽에 보여야 함
            p = Radar.ToRadar(new Vector3(10, 0, 0), 90f, 20f, out _);
            Assert.AreEqual(0f, p.x, 1e-4f); Assert.AreEqual(0.5f, p.y, 1e-4f);
            // 뒤쪽 적 → 아래쪽, 범위 밖이면 테두리에 고정
            p = Radar.ToRadar(new Vector3(0, 0, -50), 0f, 20f, out outside);
            Assert.IsTrue(outside);
            Assert.AreEqual(-1f, p.y, 1e-4f);
        }

        [Test]
        public void LevelUp_AccumulatesPending()
        {
            var s = new PlayerStats();
            float need = s.XpToNext;
            s.AddXp(need + 1f);
            Assert.AreEqual(2, s.level);
            Assert.AreEqual(1, s.pendingLevelUps);
            s.AddXp(10000f);
            Assert.Greater(s.level, 5);
        }

        [Test]
        public void Mana_SpendAndRegen()
        {
            var s = new PlayerStats { mana = 10f };
            Assert.IsFalse(s.SpendMana(14f));
            Assert.IsTrue(s.SpendMana(10f));
            s.Tick(1f, false);
            Assert.AreEqual(s.manaRegen, s.mana, 0.01f);
            s.Tick(1f, true); // 디펜스 중에는 재생 없음
            Assert.AreEqual(s.manaRegen, s.mana, 0.01f);
        }

        [Test]
        public void Damage_AndArmor()
        {
            var s = new PlayerStats();
            s.damageTaken = 0.5f;
            s.TakeDamage(40f);
            Assert.AreEqual(80f, s.hp, 0.01f);
            s.TakeDamage(1000f);
            Assert.IsTrue(s.Dead);
            Assert.AreEqual(0f, s.hp);
        }

        [Test]
        public void Upgrades_RespectMaxStacks()
        {
            var u = new UpgradeSystem();
            var s = new PlayerStats();
            var rng = new System.Random(1);
            for (int i = 0; i < 300; i++)
            {
                var c = u.RollChoices(3, rng);
                if (c.Count == 0) break;
                Assert.AreEqual(c.Count, new System.Collections.Generic.HashSet<Upgrade>(c).Count, "중복 선택지");
                u.Apply(c[0], s);
            }
            foreach (var up in u.all) Assert.LessOrEqual(u.Stacks(up.id), up.maxStacks, up.id);
        }

        [Test]
        public void WavePlans_HaveBossesAndGrow()
        {
            Assert.IsTrue(WaveDirector.Plan(5, false).miniBoss);
            Assert.IsTrue(WaveDirector.Plan(10, false).finalBoss);
            for (int w = 1; w <= 20; w++) Assert.Greater(WaveDirector.Plan(w, w > 10).Total, 0, "wave " + w);
            Assert.Greater(WaveDirector.Plan(15, true).hpScale, WaveDirector.Plan(9, false).hpScale);
        }

        [Test]
        public void Localization_AllKeysHaveBothLanguages()
        {
            foreach (var key in new[] { "title", "punch", "fire", "thunder", "defense", "blast", "punch_how", "fire_how", "thunder_how", "defense_how", "blast_how" })
            {
                Loc.Korean = true; var ko = Loc.Get(key);
                Loc.Korean = false; var en = Loc.Get(key);
                Assert.AreNotEqual(key, ko); Assert.AreNotEqual(key, en); Assert.AreNotEqual(ko, en);
            }
            Loc.Korean = true;
            Assert.AreEqual("메가톤 파이어", Loc.Get("fire"));
            Assert.AreEqual("메가톤 썬더", Loc.Get("thunder"));
            Assert.AreEqual("메가톤 디펜스", Loc.Get("defense"));
        }
    }
}
