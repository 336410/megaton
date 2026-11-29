using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Megaton
{
    /// <summary>
    /// 웨이브 구성과 소환. 1~10 웨이브(5: 중간 보스, 10: 최종 보스), 이후 무한 모드.
    /// </summary>
    public class WaveDirector : MonoBehaviour
    {
        public int wave;
        public bool endless;
        public bool WaveActive { get; private set; }
        public BossController CurrentBoss { get; private set; }
        int toSpawn;
        Coroutine spawning;

        public const int FinalWave = 10;

        public struct WavePlan
        {
            public int grunts, archers, chargers, wisps;
            public bool miniBoss, finalBoss;
            public float hpScale, dmgScale, interval;
            public int Total => grunts + archers + chargers + wisps + (miniBoss ? 1 : 0) + (finalBoss ? 1 : 0);
        }

        /// <summary>웨이브 구성표 (테스트 가능하도록 정적 함수).</summary>
        public static WavePlan Plan(int w, bool endless)
        {
            var p = new WavePlan { hpScale = 1f, dmgScale = 1f, interval = 1.6f };
            switch (w)
            {
                case 1: p.grunts = 5; break;
                case 2: p.grunts = 6; p.archers = 2; break;
                case 3: p.grunts = 6; p.archers = 3; p.wisps = 2; break;
                case 4: p.grunts = 6; p.archers = 3; p.chargers = 2; p.wisps = 2; break;
                case 5: p.miniBoss = true; p.grunts = 3; p.interval = 2.5f; break;
                case 6: p.grunts = 8; p.archers = 4; p.chargers = 2; p.wisps = 3; p.hpScale = 1.15f; break;
                case 7: p.grunts = 8; p.archers = 4; p.chargers = 3; p.wisps = 4; p.hpScale = 1.25f; break;
                case 8: p.grunts = 10; p.archers = 5; p.chargers = 4; p.wisps = 4; p.hpScale = 1.35f; p.interval = 1.3f; break;
                case 9: p.grunts = 10; p.archers = 6; p.chargers = 5; p.wisps = 6; p.hpScale = 1.45f; p.interval = 1.2f; break;
                case 10: p.finalBoss = true; p.archers = 2; p.interval = 3f; break;
                default:
                {
                    int k = w - FinalWave;
                    p.grunts = 10 + k * 2; p.archers = 5 + k; p.chargers = 4 + k; p.wisps = 5 + k;
                    p.hpScale = 1.5f + 0.18f * k; p.dmgScale = 1f + 0.08f * k; p.interval = Mathf.Max(0.6f, 1.1f - 0.05f * k);
                    p.miniBoss = k % 5 == 0;
                    break;
                }
            }
            if (w <= 2) p.dmgScale = 0.8f;
            return p;
        }

        public void ResetAll()
        {
            if (spawning != null) StopCoroutine(spawning);
            spawning = null;
            wave = 0;
            endless = false;
            WaveActive = false;
            CurrentBoss = null;
            foreach (var e in new List<EnemyBase>(EnemyBase.Active)) if (e) Destroy(e.gameObject);
            EnemyBase.Active.Clear();
            foreach (var p in FindObjectsByType<Projectile>(FindObjectsSortMode.None)) Destroy(p.gameObject);
        }

        public void StartNextWave()
        {
            wave++;
            var plan = Plan(wave, endless);
            WaveActive = true;
            toSpawn = plan.Total;
            spawning = StartCoroutine(SpawnRoutine(plan));
        }

        public bool WaveCleared => WaveActive && toSpawn <= 0 && EnemyBase.Active.Count == 0;

        public void MarkWaveDone() { WaveActive = false; CurrentBoss = null; }

        IEnumerator SpawnRoutine(WavePlan plan)
        {
            var list = new List<EnemyKind>();
            for (int i = 0; i < plan.grunts; i++) list.Add(EnemyKind.Grunt);
            for (int i = 0; i < plan.archers; i++) list.Add(EnemyKind.Archer);
            for (int i = 0; i < plan.chargers; i++) list.Add(EnemyKind.Charger);
            for (int i = 0; i < plan.wisps; i++) list.Add(EnemyKind.Wisp);
            // 섞되 첫 몇 마리는 근접병으로 시작
            for (int i = list.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (list[i], list[j]) = (list[j], list[i]); }

            yield return new WaitForSeconds(1.2f);

            if (plan.miniBoss || plan.finalBoss)
            {
                GameManager.Instance.hud.Banner(Loc.Get("boss_wave"), new Color(1f, 0.35f, 0.3f));
                Sfx.Play2D("roar", 0.9f);
                yield return new WaitForSeconds(1.5f);
                var fwd = GameManager.Instance.head.forward; fwd.y = 0; fwd.Normalize();
                var pos = fwd * 15f;
                yield return Portal(pos, 2.5f, EnemyFactory.AccentOf(EnemyKind.Golem, plan.finalBoss));
                var b = (BossController)EnemyFactory.Create(EnemyKind.Golem, pos, plan.hpScale, plan.dmgScale, plan.finalBoss);
                CurrentBoss = b;
                toSpawn--;
                GameManager.Instance.hud.SetBoss(b, Loc.Get(plan.finalBoss ? "boss_name" : "miniboss_name"));
                yield return new WaitForSeconds(2f);
            }

            int maxAlive = 6 + Mathf.Min(wave, 10);
            for (int i = 0; i < list.Count; i++)
            {
                while (EnemyBase.Active.Count >= maxAlive) yield return new WaitForSeconds(0.3f);
                var pos = SpawnPoint(list[i]);
                yield return Portal(pos, list[i] == EnemyKind.Wisp ? 0.7f : 1.2f, EnemyFactory.AccentOf(list[i]));
                EnemyFactory.Create(list[i], pos, plan.hpScale, plan.dmgScale);
                toSpawn--;
                yield return new WaitForSeconds(plan.interval * Random.Range(0.7f, 1.3f));
            }
            spawning = null;
        }

        /// <summary>초반에는 시야 앞쪽, 후반으로 갈수록 360도에서 등장.</summary>
        Vector3 SpawnPoint(EnemyKind k)
        {
            var head = GameManager.Instance.head;
            var fwd = head.forward; fwd.y = 0;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            float spread = wave <= 2 ? 50f : wave <= 4 ? 90f : wave <= 7 ? 140f : 180f;
            float ang = Random.Range(-spread, spread);
            float r = k == EnemyKind.Archer ? Random.Range(13f, 16f) : Random.Range(12f, 17f);
            var p = Quaternion.AngleAxis(ang, Vector3.up) * fwd * r;
            p.y = 0;
            return p;
        }

        IEnumerator Portal(Vector3 pos, float size, Color c)
        {
            Fx.Ring(pos + Vector3.up * 1.1f, (GameManager.Instance.head.position - pos).normalized, c, size, 0.9f);
            Fx.Flash(pos + Vector3.up * 1.1f, c, size * 0.8f, 0.9f);
            Sfx.Play("portal", pos, 0.6f);
            yield return new WaitForSeconds(0.6f);
            Fx.Burst(pos + Vector3.up * 0.8f, c, 20, 2.5f, 0.12f, 0.5f);
        }

        /// <summary>보스의 졸개 소환.</summary>
        public void SummonAround(Vector3 center, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var off = Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.up) * Vector3.forward * Random.Range(2.5f, 4f);
                var p = center + off; p.y = 0;
                if (p.magnitude < 6f) p = p.normalized * 6f;
                var k = i % 3 == 2 ? EnemyKind.Wisp : EnemyKind.Grunt;
                Fx.Flash(p + Vector3.up, EnemyFactory.AccentOf(k), 2f, 0.4f);
                EnemyFactory.Create(k, p, 1f + 0.1f * wave, 1f);
            }
        }
    }
}
