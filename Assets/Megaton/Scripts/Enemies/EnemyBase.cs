using System.Collections.Generic;
using UnityEngine;

namespace Megaton
{
    public enum EnemyKind { Grunt, Archer, Charger, Wisp, Golem }

    /// <summary>
    /// 일반 적 4종의 공통 로직. 보스는 BossController 가 상속한다.
    /// 물리 콜라이더 없이 거리 판정만 쓴다.
    /// </summary>
    public class EnemyBase : MonoBehaviour
    {
        public static readonly List<EnemyBase> Active = new List<EnemyBase>();

        public EnemyKind kind;
        public Health health;
        public float radius = 0.45f;
        public float centerHeight = 1f;
        public float speed = 1.6f;
        public float damage = 10f;
        public float xp = 10f;
        public bool isBoss;
        public bool passive;                 // 튜토리얼 허수아비
        public Transform body;               // 애니메이션 대상
        public Transform[] arms;
        public Renderer[] eyes;
        public Color accent = Color.red;

        protected enum St { Spawning, Move, Windup, Attack, Recover }
        protected St state = St.Spawning;
        protected float stateTime;
        protected float cooldown;
        protected Vector3 knockVel;
        protected Vector3 chargeDir;
        float spawnT;
        float hitPunch;
        float strafeSign;
        float bobPhase;

        public bool Dead => health == null || health.Dead;
        public Vector3 Center => transform.position + Vector3.up * centerHeight;
        protected GameManager GM => GameManager.Instance;

        protected virtual void Awake()
        {
            health = GetComponent<Health>();
            if (!health) health = gameObject.AddComponent<Health>();
            health.OnDeath += Die;
            strafeSign = Random.value < 0.5f ? -1f : 1f;
            bobPhase = Random.value * 10f;
            cooldown = Random.Range(0.3f, 1.2f);
        }

        protected virtual void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
        protected virtual void OnDisable() { Active.Remove(this); }

        protected Vector3 PlayerFlat
        {
            get { var p = GM.head.position; p.y = 0; return p; }
        }

        protected float DistToPlayer
        {
            get { var d = transform.position - PlayerFlat; d.y = 0; return d.magnitude; }
        }

        public EnemyAnimator anim;           // 외부 모델이 있으면 사용

        protected void Go(St s)
        {
            state = s; stateTime = 0f;
            if (!anim) return;
            if (s == St.Windup) anim.Windup(isBoss ? 1.2f : 0.8f);
            else if (s == St.Attack) { if (isBoss) anim.Windup(1.5f); else anim.Move(true); }
        }

        protected virtual void Update()
        {
            if (Dead || GM == null) return;
            float dt = Time.deltaTime;
            stateTime += dt;
            cooldown -= dt;

            if (state == St.Spawning)
            {
                spawnT += dt / 0.5f;
                transform.localScale = Vector3.one * Mathf.SmoothStep(0.01f, 1f, Mathf.Clamp01(spawnT));
                if (spawnT >= 1f) Go(St.Move);
                return;
            }
            if (!GM.CombatRunning || passive)
            {
                if (passive) FacePlayer(dt);
                Animate(dt, false);
                hitPunch = Mathf.MoveTowards(hitPunch, 0f, dt * 5f);
                if (body) body.localScale = Vector3.one * (1f + 0.15f * hitPunch);
                return;
            }

            if (stunTime > 0f)
            {
                // 패링당해 기절: 행동 정지, 머리 위에 별 파티클
                stunTime -= dt;
                if (Random.value < dt * 12f)
                    Fx.Burst(Center + Vector3.up * (centerHeight + 0.6f), new Color(1f, 0.95f, 0.5f), 1, 0.6f, 0.08f, 0.4f);
                if (stunTime <= 0f) { SetEyes(1f); Go(St.Move); }
            }
            else Think(dt);

            // 넉백과 밀어내기
            if (knockVel.sqrMagnitude > 0.01f)
            {
                transform.position += knockVel * dt;
                knockVel = Vector3.Lerp(knockVel, Vector3.zero, dt * 6f);
            }
            Separate(dt);
            ClampArena();
            Animate(dt, state == St.Move);

            hitPunch = Mathf.MoveTowards(hitPunch, 0f, dt * 5f);
            if (body) body.localScale = Vector3.one * (1f + 0.15f * hitPunch);
        }

        protected virtual void Think(float dt)
        {
            switch (kind)
            {
                case EnemyKind.Grunt: ThinkGrunt(dt); break;
                case EnemyKind.Archer: ThinkArcher(dt); break;
                case EnemyKind.Charger: ThinkCharger(dt); break;
                case EnemyKind.Wisp: ThinkWisp(dt); break;
            }
        }

        // ---------- 근접병 ----------
        void ThinkGrunt(float dt)
        {
            FacePlayer(dt);
            switch (state)
            {
                case St.Move:
                    if (DistToPlayer > 1.25f) MoveTowardsPlayer(speed, dt);
                    else if (cooldown <= 0f) { Go(St.Windup); Sfx.Play("enemy_shot", Center, 0.4f, 0.3f); }
                    break;
                case St.Windup:
                    SetEyes(2.5f);
                    if (stateTime > 0.75f)
                    {
                        if (DistToPlayer < 1.9f) GM.MeleeHitPlayer(damage, transform.position, this);
                        SetEyes(1f);
                        cooldown = 1.4f;
                        Go(St.Move);
                    }
                    break;
            }
        }

        // ---------- 원거리 ----------
        void ThinkArcher(float dt)
        {
            FacePlayer(dt);
            float d = DistToPlayer;
            switch (state)
            {
                case St.Move:
                    if (d > 11f) MoveTowardsPlayer(speed, dt);
                    else if (d < 7.5f) MoveTowardsPlayer(-speed * 0.7f, dt);
                    else Strafe(speed * 0.45f, dt);
                    if (cooldown <= 0f && d < 14f) Go(St.Windup);
                    break;
                case St.Windup:
                    SetEyes(1f + stateTime * 3f);
                    if (stateTime > 0.85f)
                    {
                        var from = Center + transform.forward * 0.4f + Vector3.up * 0.3f;
                        var dir = (GM.PlayerChest - from).normalized;
                        var p = Projectile.Spawn(from, dir * 7f, false, damage, 0.18f, accent, 0.28f);
                        p.homing = 0.35f;
                        Sfx.Play("enemy_shot", from, 0.8f);
                        SetEyes(1f);
                        cooldown = Random.Range(2.6f, 3.6f);
                        Go(St.Move);
                    }
                    break;
            }
        }

        // ---------- 돌진 ----------
        void ThinkCharger(float dt)
        {
            float d = DistToPlayer;
            switch (state)
            {
                case St.Move:
                    FacePlayer(dt);
                    if (d > 8.5f || cooldown > 0f) MoveTowardsPlayer(speed, dt);
                    if (d <= 9f && cooldown <= 0f) { Go(St.Windup); Sfx.Play("roar", Center, 0.35f, 0.2f); }
                    if (d < 1.3f && cooldown > 0f) MoveTowardsPlayer(-speed, dt);
                    break;
                case St.Windup:
                    FacePlayer(dt * 3f);
                    SetEyes(1f + stateTime * 3f);
                    if (body) body.localPosition = new Vector3(Mathf.Sin(stateTime * 60f) * 0.03f, body.localPosition.y, 0);
                    if (stateTime > 1.0f)
                    {
                        chargeDir = PlayerFlat - transform.position; chargeDir.y = 0; chargeDir.Normalize();
                        Go(St.Attack);
                    }
                    break;
                case St.Attack:
                    transform.position += chargeDir * 9f * dt;
                    if (Random.value < 0.5f) Fx.Spray(transform.position + Vector3.up * 0.2f, -chargeDir, accent * 0.8f, 1, 2f, 0.6f, 0.15f, 0.3f);
                    if (DistToPlayer < 1.25f)
                    {
                        GM.MeleeHitPlayer(damage, transform.position, this);
                        knockVel = -chargeDir * 6f;
                        End();
                    }
                    else if (stateTime > 2f) End();
                    break;
            }

            void End()
            {
                SetEyes(1f);
                cooldown = Random.Range(3f, 4.5f);
                Go(St.Move);
            }
        }

        // ---------- 비행 ----------
        void ThinkWisp(float dt)
        {
            var target = GM.head.position;
            switch (state)
            {
                case St.Move:
                {
                    var flat = transform.position - PlayerFlat; flat.y = 0;
                    float r = flat.magnitude;
                    float wantR = Mathf.Max(4.5f, r - speed * dt);
                    var tangent = Vector3.Cross(Vector3.up, flat.normalized) * strafeSign;
                    var desired = PlayerFlat + (flat.normalized * wantR + tangent * speed * dt * 1.5f).normalized * wantR;
                    desired.y = 2.2f + Mathf.Sin(Time.time * 2f + bobPhase) * 0.5f;
                    transform.position = Vector3.MoveTowards(transform.position, desired, speed * 1.5f * dt);
                    FacePlayer(dt);
                    if (cooldown <= 0f && r < 7f) Go(St.Windup);
                    break;
                }
                case St.Windup:
                    SetEyes(1f + stateTime * 4f);
                    FacePlayer(dt * 4f);
                    if (stateTime > 0.6f) { chargeDir = (target - Center).normalized; Go(St.Attack); }
                    break;
                case St.Attack:
                    transform.position += chargeDir * 6.5f * dt;
                    if (Vector3.Distance(Center, target) < 0.55f || Vector3.Distance(Center, GM.PlayerChest) < 0.5f)
                    {
                        if (GM.ParryActive && Vector3.Distance(Center, GM.recognizer.DefenseCenter) < 1.3f)
                        {
                            GM.Parry(Center);
                            GM.DealDamage(this, health.max * 2f, Center);   // 패링하면 정령은 즉사
                            return;
                        }
                        if (GM.ShieldUp && Vector3.Distance(Center, GM.recognizer.DefenseCenter) < 1.3f)
                        {
                            GM.OnShieldBlocked(damage);
                            Sfx.Play("shield_hit", Center);
                            health.Damage(health.max * 0.5f, Center);
                        }
                        else GM.DamagePlayer(damage, Center);
                        Retreat();
                    }
                    else if (stateTime > 1.6f || transform.position.y < 0.4f) Retreat();
                    break;
                case St.Recover:
                    transform.position += (-chargeDir + Vector3.up * 0.8f).normalized * 4f * dt;
                    if (stateTime > 0.8f) Go(St.Move);
                    break;
            }

            void Retreat()
            {
                SetEyes(1f);
                cooldown = Random.Range(3.5f, 5f);
                Go(St.Recover);
            }
        }

        // ---------- 공통 ----------
        protected void FacePlayer(float dt)
        {
            var to = GM.head.position - transform.position; to.y = 0;
            if (to.sqrMagnitude < 1e-4f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-dt * 8f));
        }

        protected void MoveTowardsPlayer(float spd, float dt)
        {
            var to = PlayerFlat - transform.position; to.y = 0;
            if (to.sqrMagnitude < 1e-4f) return;
            transform.position += to.normalized * spd * dt;
        }

        protected void Strafe(float spd, float dt)
        {
            var to = PlayerFlat - transform.position; to.y = 0;
            var tangent = Vector3.Cross(Vector3.up, to.normalized) * strafeSign;
            transform.position += tangent * spd * dt;
            if (Random.value < dt * 0.3f) strafeSign = -strafeSign;
        }

        void Separate(float dt)
        {
            if (kind == EnemyKind.Wisp) return;
            foreach (var o in Active)
            {
                if (o == this || o.Dead || o.kind == EnemyKind.Wisp) continue;
                var d = transform.position - o.transform.position; d.y = 0;
                float min = radius + o.radius;
                float m = d.magnitude;
                if (m < min && m > 1e-4f)
                {
                    float push = (min - m) * (o.isBoss ? 1f : 0.5f);
                    if (!isBoss) transform.position += d / m * push * Mathf.Min(1f, dt * 10f);
                }
            }
        }

        void ClampArena()
        {
            var p = transform.position;
            var flat = new Vector3(p.x, 0, p.z);
            if (flat.magnitude > 24f) { flat = flat.normalized * 24f; p.x = flat.x; p.z = flat.z; }
            // 플레이어와 겹치지 않도록
            var toP = flat - PlayerFlat;
            float minD = isBoss ? 3.5f : (kind == EnemyKind.Wisp ? 0f : 0.75f);
            if (minD > 0f && toP.magnitude < minD) { var f = PlayerFlat + toP.normalized * minD; p.x = f.x; p.z = f.z; }
            if (kind != EnemyKind.Wisp) p.y = 0f;
            transform.position = p;
        }

        protected virtual void Animate(float dt, bool walking)
        {
            if (anim)
            {
                if (stunTime > 0f) anim.Stunned();
                else if (state == St.Move || state == St.Recover) { if (walking || kind == EnemyKind.Wisp) anim.Move(false); else anim.Idle(); }
                else if (state == St.Spawning) anim.Idle();
                return;
            }
            if (!body) return;
            float t = Time.time * (walking ? 8f : 2f) + bobPhase;
            var lp = body.localPosition;
            lp.y = Mathf.Abs(Mathf.Sin(t)) * (walking ? 0.06f : 0.02f);
            if (state != St.Windup) lp.x = 0;
            body.localPosition = lp;
            if (arms != null)
            {
                for (int i = 0; i < arms.Length; i++)
                {
                    if (!arms[i]) continue;
                    float raise = state == St.Windup ? -110f * Mathf.Clamp01(stateTime / 0.5f) : 0f;
                    arms[i].localRotation = Quaternion.Euler(raise + Mathf.Sin(t + i * Mathf.PI) * (walking ? 30f : 5f), 0, 0);
                }
            }
        }

        protected void SetEyes(float intensity)
        {
            if (eyes == null) return;
            foreach (var e in eyes) if (e) e.sharedMaterial = Mats.Glow(accent, 2.5f * Mathf.Min(intensity, 4f));
        }

        protected float stunTime;
        public bool Stunned => stunTime > 0f;
        /// <summary>공격 준비 중 (레이더에서 깜빡임 표시).</summary>
        public bool IsWindingUp => state == St.Windup || (state == St.Attack && !isBoss);

        /// <summary>패링으로 기절. 공격 준비가 취소된다.</summary>
        public virtual void Stun(float seconds, Vector3 knock)
        {
            if (Dead) return;
            stunTime = Mathf.Max(stunTime, seconds);
            if (!isBoss) knockVel += new Vector3(knock.x, 0, knock.z);
            cooldown = Mathf.Max(cooldown, 0.8f);
            SetEyes(0.3f);
            Go(St.Recover);
            hitPunch = 1f;
        }

        public virtual void Hit(float dmg, Vector3 point, bool crit, Vector3 knock)
        {
            if (Dead) return;
            hitPunch = 1f;
            if (anim) anim.Hit();
            if (!isBoss) knockVel += new Vector3(knock.x, 0, knock.z);
            health.Damage(dmg, point, crit);
        }

        protected virtual void Die()
        {
            Active.Remove(this);
            Fx.Burst(Center, accent, isBoss ? 160 : 40, isBoss ? 8f : 4f, isBoss ? 0.3f : 0.14f, 0.9f);
            Fx.Flash(Center, accent, isBoss ? 6f : 1.6f, 0.3f, true);
            Sfx.Play("death", Center, isBoss ? 1f : 0.7f);
            if (GM) GM.OnEnemyKilled(this);
            Destroy(gameObject);
        }
    }
}
