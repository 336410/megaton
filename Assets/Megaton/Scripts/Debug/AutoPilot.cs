using UnityEngine;

namespace Megaton
{
    /// <summary>
    /// 자동 플레이 (데스크톱 모드 전용). 전체 게임 흐름을 사람 없이 검증하는 데 쓴다.
    /// 가장 위험한 적을 바라보고 거리에 맞는 기술을 쓴다.
    /// </summary>
    public class AutoPilot : MonoBehaviour
    {
        public float timeScale = 1f;
        float fireT, decideT;
        EnemyBase target;
        public int punches, fires, blasts;
        public float thunderTime, defenseTime;

        GameManager GM => GameManager.Instance;

        void OnEnable() { if (GM) GM.autoPilotActive = true; }
        void OnDisable() { if (GM) GM.autoPilotActive = false; }

        void Update()
        {
            if (!GM) return;
            GM.autoPilotActive = true;
            GM.autoTimeScale = timeScale;
            if (GM.State == GameState.Playing && Time.timeScale > 0.5f) Time.timeScale = timeScale;
            var r = GM.recognizer;
            if (GM.State != GameState.Playing) { r.simThunder = r.simDefense = false; return; }

            float dt = Time.deltaTime;
            decideT -= dt;
            if (decideT <= 0f || !target || target.Dead)
            {
                decideT = 0.25f;
                target = null;
                float best = float.MaxValue;
                foreach (var e in EnemyBase.Active)
                {
                    if (e.Dead) continue;
                    float d = Vector3.Distance(e.transform.position, GM.head.position);
                    float score = d - (e.isBoss ? 4f : 0f);
                    if (score < best) { best = score; target = e; }
                }
            }

            // 위협 투사체나 보스 충격파가 오면 막기
            bool threat = false;
            foreach (var p in FindObjectsByType<Projectile>(FindObjectsSortMode.None))
                if (!p.fromPlayer && Vector3.Distance(p.transform.position, GM.head.position) < 4f) { threat = true; GM.rig.LookAt(p.transform.position, dt, 20f); break; }
            if (GM.waves.CurrentBoss && GM.waves.CurrentBoss.isActiveAndEnabled && BossSlamming()) threat = true;
            r.simDefense = threat && GM.stats.mana > 5f;
            if (r.simDefense) { defenseTime += dt; r.simThunder = false; return; }

            if (!target) { r.simThunder = false; return; }
            GM.rig.LookAt(target.Center, dt, 12f);
            var aim = new Ray(GM.head.position, (target.Center - GM.head.position).normalized);

            if (GM.stats.UltReady && EnemyBase.Active.Count >= 4 || GM.stats.UltReady && target.isBoss)
            {
                r.SimBlast(); blasts++;
                return;
            }

            fireT -= dt;
            float dist = Vector3.Distance(target.transform.position, GM.head.position);
            if (dist < 3.5f && fireT <= 0f) { r.SimPunch(aim); punches++; fireT = 0.35f; r.simThunder = false; }
            else if (GM.stats.mana > 40f && fireT <= 0f) { r.SimFire(aim); fires++; fireT = 0.6f; r.simThunder = false; }
            else { r.simThunder = GM.stats.mana > 3f; if (r.simThunder) thunderTime += dt; }
        }

        static bool BossSlamming() => GameObject.Find("SlamWave") != null;
    }
}
