using UnityEngine;

namespace Megaton
{
    /// <summary>
    /// 골렘 보스: 구체 연사, 지면 충격파(디펜스로 막아야 함), 졸개 소환.
    /// 체력 50% 이하에서 2페이즈(공격 빨라짐).
    /// </summary>
    public class BossController : EnemyBase
    {
        public bool finalBoss;
        public Transform core;
        int attackIndex;
        int summons;
        bool phase2;
        float slamWaveR = -1f;
        Transform slamRing;
        bool slamHitDone;

        protected override void Awake()
        {
            base.Awake();
            isBoss = true;
            cooldown = 2.5f;
        }

        protected override void Think(float dt)
        {
            FacePlayer(dt * 0.6f);
            float d = DistToPlayer;
            if (!phase2 && health.current < health.max * 0.5f)
            {
                phase2 = true;
                Sfx.Play("roar", Center, 1f, 0f);
                Fx.Ring(transform.position + Vector3.up * 0.1f, Vector3.up, accent, 10f, 0.8f);
                GM.hud.Banner(Loc.Korean ? "거신이 분노했다!" : "The Colossus is enraged!", accent);
            }
            float spd = phase2 ? 1.35f : 1f;

            UpdateSlamWave(dt);

            switch (state)
            {
                case St.Move:
                    if (d > 11f) MoveTowardsPlayer(speed, dt);
                    if (cooldown <= 0f)
                    {
                        int pattern = attackIndex++ % (finalBoss ? 4 : 3);
                        if (pattern == 3 && summons < 3) { Go(St.Recover); summons++; }
                        else if (pattern == 1) Go(St.Attack);   // 충격파
                        else Go(St.Windup);                    // 구체 연사
                    }
                    break;

                case St.Windup: // 구체 연사
                    if (core) core.localScale = Vector3.one * (0.6f + 0.3f * Mathf.Sin(stateTime * 20f));
                    if (stateTime > 1.1f / spd)
                    {
                        int n = phase2 ? 7 : 5;
                        var from = Center + transform.forward * 1.2f;
                        for (int i = 0; i < n; i++)
                        {
                            float ang = (i - (n - 1) * 0.5f) * 9f;
                            var dir = Quaternion.AngleAxis(ang, Vector3.up) * (GM.PlayerChest - from).normalized;
                            var p = Projectile.Spawn(from, dir * (phase2 ? 8.5f : 7f), false, damage * 0.6f, 0.25f, accent, 0.45f);
                            p.homing = 0.15f;
                        }
                        Sfx.Play("enemy_shot", from, 1f, 0f);
                        if (core) core.localScale = Vector3.one * 0.6f;
                        cooldown = Random.Range(2.2f, 3f) / spd;
                        Go(St.Move);
                    }
                    break;

                case St.Attack: // 지면 충격파
                    if (arms != null) foreach (var a in arms) if (a) a.localRotation = Quaternion.Euler(-150f * Mathf.Clamp01(stateTime / 1.2f), 0, 0);
                    if (stateTime < 0.05f)
                    {
                        GM.hud.Banner(Loc.Korean ? "충격파! 메가톤 디펜스로 막으세요!" : "Shockwave! Block with Megaton Defense!", new Color(0.4f, 0.9f, 1f));
                    }
                    if (stateTime > 1.5f / spd)
                    {
                        Sfx.Play("slam", transform.position, 1f, 0f);
                        Fx.Burst(transform.position + transform.forward * 1.5f, accent, 60, 6f, 0.25f, 0.8f);
                        StartSlamWave();
                        cooldown = Random.Range(3f, 4f) / spd;
                        Go(St.Move);
                    }
                    break;

                case St.Recover: // 졸개 소환
                    if (stateTime < 0.05f) Sfx.Play("roar", Center, 1f, 0f);
                    if (stateTime > 1.2f)
                    {
                        GM.waves.SummonAround(transform.position, phase2 ? 4 : 3);
                        cooldown = 3f / spd;
                        Go(St.Move);
                    }
                    break;
            }
        }

        void StartSlamWave()
        {
            slamWaveR = 1.5f;
            slamHitDone = false;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(go.GetComponent<Collider>());
            go.name = "SlamWave";
            go.transform.position = transform.position + Vector3.up * 0.05f;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Mats.Additive(accent * 0.8f, false);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            slamRing = go.transform;
        }

        void UpdateSlamWave(float dt)
        {
            if (slamWaveR < 0f || !slamRing) return;
            slamWaveR += 9f * dt;
            slamRing.localScale = new Vector3(slamWaveR * 2f, 0.04f + 0.25f * Mathf.Sin(Time.time * 30f) * 0.1f, slamWaveR * 2f);
            if (Random.value < 0.6f)
            {
                var a = Random.value * Mathf.PI * 2f;
                Fx.Spray(transform.position + new Vector3(Mathf.Cos(a), 0.1f, Mathf.Sin(a)) * slamWaveR, Vector3.up, accent, 2, 3f, 0.4f, 0.2f, 0.5f);
            }
            float distToPlayer = DistToPlayer;
            if (!slamHitDone && slamWaveR >= distToPlayer)
            {
                slamHitDone = true;
                if (GM.ParryActive)
                {
                    // 충격파 패링: 보스 기절 + 반격 피해
                    GM.Parry(GM.recognizer.DefenseCenter);
                    GM.hud.Banner(Loc.Korean ? "패링! 거신이 휘청인다!" : "PARRY! The Colossus staggers!", new Color(0.75f, 0.95f, 1f));
                    Stun(2.5f, Vector3.zero);
                    GM.DealDamage(this, health.max * 0.06f, core ? core.position : Center);
                }
                else if (GM.ShieldUp)
                {
                    GM.OnShieldBlocked(damage);
                    Sfx.Play2D("shield_hit", 1f);
                    GM.hud.Banner(Loc.Korean ? "방어 성공! (타이밍을 맞추면 패링)" : "Blocked! (Time it right to parry)", new Color(0.4f, 0.9f, 1f));
                }
                else GM.DamagePlayer(damage * 1.4f, transform.position, true);
            }
            if (slamWaveR > 26f) { Destroy(slamRing.gameObject); slamWaveR = -1f; }
        }

        public override void Stun(float seconds, Vector3 knock)
        {
            base.Stun(seconds, knock);
            if (arms != null) foreach (var a in arms) if (a) a.localRotation = Quaternion.identity;
            if (core) core.localScale = Vector3.one * 0.6f;
            cooldown = Mathf.Max(cooldown, seconds + 1f);
        }

        public override void Hit(float dmg, Vector3 point, bool crit, Vector3 knock)
        {
            // 기절 중에는 약점이 드러나 피해 1.5배
            if (Stunned) dmg *= 1.5f;
            // 빛나는 코어 근처를 맞히면 약점 피해 1.5배
            if (core && Vector3.Distance(point, core.position) < 1.0f) dmg *= 1.5f;
            base.Hit(dmg, point, crit, knock);
        }

        protected override void Die()
        {
            if (slamRing) Destroy(slamRing.gameObject);
            Sfx.Play("roar", Center, 1f, 0f);
            for (int i = 0; i < 5; i++)
                Fx.Flash(Center + Random.insideUnitSphere * 2f, accent, 4f, 0.5f + i * 0.1f, i == 0);
            base.Die();
        }

        void OnDestroy() { if (slamRing) Destroy(slamRing.gameObject); }
    }
}
