using UnityEngine;

namespace Megaton
{
    /// <summary>플레이어/적 투사체. 물리 엔진 대신 거리 판정을 사용한다.</summary>
    public class Projectile : MonoBehaviour
    {
        public bool fromPlayer;
        public Vector3 velocity;
        public float radius = 0.2f;
        public float damage = 10f;
        public float explodeRadius = 0f;
        public Color color = Color.white;
        public float life = 4f;
        public bool reflected;
        public float homing;              // 적 투사체 유도 강도
        public System.Action<Projectile, Vector3> onExplode;
        float trailTimer;

        public static Projectile Spawn(Vector3 pos, Vector3 vel, bool fromPlayer, float damage, float radius, Color color, float visualSize)
        {
            var go = new GameObject(fromPlayer ? "PlayerShot" : "EnemyShot");
            go.transform.position = pos;
            var p = go.AddComponent<Projectile>();
            p.fromPlayer = fromPlayer;
            p.velocity = vel;
            p.damage = damage;
            p.radius = radius;
            p.color = color;

            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(go.transform, false);
            core.transform.localScale = Vector3.one * visualSize * 0.55f;
            var mr = core.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Mats.Glow(color, 4f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var halo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(halo.GetComponent<Collider>());
            halo.transform.SetParent(go.transform, false);
            halo.transform.localScale = Vector3.one * visualSize * 2.2f;
            var hr = halo.GetComponent<MeshRenderer>();
            hr.sharedMaterial = Mats.Additive(color * 0.9f);
            hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            halo.AddComponent<Billboard>();
            return p;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            life -= dt;
            var gm = GameManager.Instance;
            if (gm == null || life <= 0f) { Explode(transform.position, false); return; }

            if (!fromPlayer && homing > 0f && !reflected)
            {
                var to = (gm.PlayerChest - transform.position).normalized * velocity.magnitude;
                velocity = Vector3.RotateTowards(velocity, to, homing * dt, 0f);
            }

            var p0 = transform.position;
            var p1 = p0 + velocity * dt;
            transform.position = p1;

            trailTimer -= dt;
            if (trailTimer <= 0f)
            {
                trailTimer = 0.03f;
                Fx.Spray(p1, -velocity.normalized, color, 2, 1.2f, 0.5f, radius * 0.8f, 0.35f);
            }

            if (fromPlayer || reflected)
            {
                foreach (var e in EnemyBase.Active)
                {
                    if (e.Dead) continue;
                    if (SegmentDistance(p0, p1, e.Center) < radius + e.radius)
                    {
                        if (explodeRadius <= 0f) gm.DealDamage(e, damage, e.Center, knock: velocity.normalized * 2f);
                        Explode(p1, true);
                        return;
                    }
                }
                if (p1.y < 0.05f) { Explode(new Vector3(p1.x, 0.05f, p1.z), true); return; }
                if (p1.sqrMagnitude > 60f * 60f) { Destroy(gameObject); return; }
            }
            else
            {
                // 디펜스로 막기
                if (gm.ShieldUp && Vector3.Distance(p1, gm.recognizer.DefenseCenter) < 0.9f + radius)
                {
                    // 패링: 가장 가까운 적에게 4배 피해로 되받아친다
                    if (gm.ParryActive)
                    {
                        gm.Parry(p1);
                        var target = SpellCaster.FindTarget(p1, -velocity.normalized, 45f, 40f);
                        var dir = target ? (target.Center - p1).normalized : (gm.head.forward + Vector3.up * 0.1f).normalized;
                        reflected = true;
                        fromPlayer = true;
                        velocity = dir * Mathf.Max(velocity.magnitude * 2f, 14f);
                        damage = Mathf.Max(damage * 4f, 30f);
                        color = new Color(0.75f, 0.95f, 1f);
                        life = 3f;
                        return;
                    }
                    Sfx.Play("shield_hit", p1, 0.9f);
                    Fx.Burst(p1, new Color(0.4f, 0.9f, 1f), 14, 3f, 0.08f, 0.35f);
                    gm.OnShieldBlocked(damage);
                    if (gm.stats.defenseReflect)
                    {
                        reflected = true;
                        fromPlayer = true;
                        velocity = (gm.head.forward * 0.4f + (-velocity.normalized)).normalized * velocity.magnitude * 1.6f;
                        damage *= 3f;
                        color = new Color(0.4f, 0.9f, 1f);
                        life = 3f;
                        return;
                    }
                    Destroy(gameObject);
                    return;
                }
                if (Vector3.Distance(p1, gm.head.position) < 0.3f + radius || Vector3.Distance(p1, gm.PlayerChest) < 0.35f + radius)
                {
                    gm.DamagePlayer(damage, p0);
                    Fx.Burst(p1, color, 12, 2f, 0.08f, 0.3f);
                    Destroy(gameObject);
                    return;
                }
                if (p1.y < 0f || p1.sqrMagnitude > 60f * 60f) { Destroy(gameObject); return; }
            }
        }

        void Explode(Vector3 at, bool hit)
        {
            if (hit && onExplode != null) onExplode(this, at);
            else if (hit) Fx.Burst(at, color, 10, 2f, 0.08f, 0.3f);
            Destroy(gameObject);
        }

        public static float SegmentDistance(Vector3 a, Vector3 b, Vector3 p)
        {
            var ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 1e-6f) return Vector3.Distance(a, p);
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2);
            return Vector3.Distance(a + ab * t, p);
        }
    }
}
