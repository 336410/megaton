using UnityEngine;

namespace Megaton
{
    /// <summary>제스처 이벤트를 받아 메가톤 기술 5종을 시전한다.</summary>
    public class SpellCaster : MonoBehaviour
    {
        public GestureRecognizer recognizer;
        MegatonThunder thunder;
        MegatonDefense defense;
        float noManaHint;

        GameManager GM => GameManager.Instance;

        void Start()
        {
            thunder = new MegatonThunder();
            defense = new MegatonDefense(transform);
            recognizer.OnPunch += (o, d) => { if (GM.CombatRunning || GM.TutorialRunning) MegatonPunch.Cast(GM, o, d); };
            recognizer.OnFire += (o, d) => { if ((GM.CombatRunning || GM.TutorialRunning) && !MegatonFire.Cast(GM, o, d)) NoMana(); };
            recognizer.OnBlast += c => { if (GM.CombatRunning || GM.TutorialRunning) MegatonBlast.Cast(GM, c); };
            recognizer.OnBlastCharged += () =>
            {
                if (!(GM.CombatRunning || GM.TutorialRunning)) return;
                Sfx.Play2D("blast_charge", GM.stats.UltReady ? 1f : 0.4f);
                if (!GM.stats.UltReady) GM.hud.Hint(Loc.Korean ? "궁극기 게이지가 아직 부족해요" : "Ultimate gauge not full yet");
            };
        }

        void Update()
        {
            noManaHint -= Time.deltaTime;
            bool active = GM.CombatRunning || GM.TutorialRunning;
            if (!thunder.Update(GM, recognizer, Time.deltaTime, active)) NoMana();
            defense.Update(GM, recognizer, Time.deltaTime, active);

            // 폭발 충전 중 양손 사이 빛
            if (active && recognizer.BlastCharge01 > 0f && !recognizer.simulated)
            {
                var c = (GM.hands.left.PalmPos + GM.hands.right.PalmPos) * 0.5f;
                if (Random.value < 0.5f) Fx.Burst(c, GM.stats.UltReady ? new Color(0.9f, 0.5f, 1f) : new Color(0.4f, 0.4f, 0.5f), 2, 0.6f * recognizer.BlastCharge01, 0.05f, 0.3f);
            }
        }

        void NoMana()
        {
            if (noManaHint > 0f) return;
            noManaHint = 1.5f;
            GM.hud.Hint(Loc.Get("no_mana"));
        }

        /// <summary>조준 보정: 방향 근처 원뿔 안의 가장 가까운 각도의 적.</summary>
        public static EnemyBase FindTarget(Vector3 origin, Vector3 dir, float maxAngle, float range)
        {
            EnemyBase best = null;
            float bestAng = maxAngle;
            foreach (var e in EnemyBase.Active)
            {
                if (e.Dead) continue;
                var to = e.Center - origin;
                float dist = to.magnitude;
                if (dist > range) continue;
                // 큰 적일수록 판정 각도를 넓힌다
                float ang = Vector3.Angle(dir, to) - Mathf.Rad2Deg * Mathf.Atan2(e.radius, dist);
                if (ang < bestAng) { bestAng = ang; best = e; }
            }
            return best;
        }
    }

    public static class MegatonPunch
    {
        static readonly Color C = new Color(1f, 0.35f, 0.25f);

        public static void Cast(GameManager gm, Vector3 origin, Vector3 dir)
        {
            var s = gm.stats;
            var head = gm.head.position;
            var flatDir = dir; flatDir.y *= 0.5f; flatDir.Normalize();
            int hits = 0;
            foreach (var e in EnemyBase.Active.ToArray())
            {
                if (e.Dead) continue;
                var to = e.Center - head;
                var toFlat = to; toFlat.y = 0;
                float dist = toFlat.magnitude - e.radius;
                if (dist > s.punchRange) continue;
                float ang = Vector3.Angle(flatDir, to);
                bool close = dist < 1.8f && ang < 80f;
                if (ang < s.punchCone || close)
                {
                    gm.DealDamage(e, s.punchDmg, e.Center, knock: toFlat.normalized * 6f);
                    hits++;
                }
            }
            Fx.Ring(origin + dir * 0.4f, dir, C, 1.1f, 0.3f);
            Fx.Ring(origin + dir * 1.6f, dir, C * 0.8f, 2.2f, 0.4f);
            Fx.Spray(origin + dir * 0.3f, dir, C, 36, 14f, 0.25f, 0.12f, 0.35f);
            Fx.Flash(origin + dir * 0.3f, new Color(1f, 0.6f, 0.4f), 0.5f, 0.15f, true);
            Sfx.Play("punch", origin, 1f);
            if (hits > 0) gm.Haptic(0.6f);
            gm.Track("punch");
        }
    }

    public static class MegatonFire
    {
        static readonly Color C = new Color(1f, 0.5f, 0.1f);

        public static bool Cast(GameManager gm, Vector3 origin, Vector3 dir)
        {
            var s = gm.stats;
            if (!s.SpendMana(s.fireCost)) return false;
            var target = SpellCaster.FindTarget(origin, dir, 12f, 40f);
            if (target) dir = Vector3.Slerp(dir, (target.Center - origin).normalized, 0.75f);
            Launch(gm, origin, dir, s.fireDmg, s.fireRadius, 0.5f);
            for (int i = 0; i < Mathf.RoundToInt(s.fireSplit); i++)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    var d = Quaternion.AngleAxis(side * (8f + i * 6f), Vector3.up) * dir;
                    Launch(gm, origin, d, s.fireDmg * 0.5f, s.fireRadius * 0.6f, 0.3f);
                }
            }
            Fx.Spray(origin, dir, C, 18, 5f, 0.35f, 0.1f, 0.3f);
            Sfx.Play("fire", origin, 0.9f);
            gm.Track("fire");
            return true;
        }

        static void Launch(GameManager gm, Vector3 origin, Vector3 dir, float dmg, float radius, float size)
        {
            var p = Projectile.Spawn(origin, dir * 16f, true, dmg, 0.25f, C, size);
            p.explodeRadius = radius;
            p.onExplode = (proj, at) =>
            {
                foreach (var e in EnemyBase.Active.ToArray())
                {
                    if (e.Dead) continue;
                    float d = Vector3.Distance(e.Center, at) - e.radius;
                    if (d > radius) continue;
                    float fall = Mathf.Lerp(1f, 0.5f, Mathf.Clamp01(d / radius));
                    gm.DealDamage(e, proj.damage * fall, e.Center, knock: (e.Center - at).normalized * 3f);
                }
                Fx.Burst(at, C, 45, radius * 2.2f, 0.18f, 0.6f);
                Fx.Burst(at, new Color(1f, 0.85f, 0.3f), 15, radius * 1.2f, 0.12f, 0.4f);
                Fx.Flash(at, C, radius * 1.4f, 0.3f, true);
                Fx.Ring(at + Vector3.up * 0.05f, Vector3.up, C, radius, 0.35f);
                Sfx.Play("fire_boom", at, 1f);
            };
        }
    }

    public class MegatonThunder
    {
        static readonly Color C = new Color(1f, 0.95f, 0.45f);
        float timerL, timerR;

        /// <summary>마나가 모자라면 false.</summary>
        public bool Update(GameManager gm, GestureRecognizer r, float dt, bool active)
        {
            timerL -= dt; timerR -= dt;
            if (!active) return true;
            bool ok = true;
            if (r.TryGetThunderRay(true, out var rayL)) ok &= Fire(gm, rayL, ref timerL);
            if (r.TryGetThunderRay(false, out var rayR)) ok &= Fire(gm, rayR, ref timerR);
            return ok;
        }

        bool Fire(GameManager gm, Ray ray, ref float timer)
        {
            if (timer > 0f) return true;
            var s = gm.stats;
            if (!s.SpendMana(s.thunderCost)) { timer = 0.25f; return false; }
            timer = s.thunderInterval;
            gm.MarkThunderShot();

            var target = SpellCaster.FindTarget(ray.origin, ray.direction, 7f * SaveSystem.Data.sensitivity, 40f);
            Vector3 end;
            if (target)
            {
                end = target.Center + Random.insideUnitSphere * target.radius * 0.4f;
                gm.DealDamage(target, s.thunderDmg, end, knock: ray.direction * 0.6f);
                Fx.Burst(end, C, 6, 3f, 0.06f, 0.2f);
                // 연쇄
                var from = target;
                var hitSet = new System.Collections.Generic.HashSet<EnemyBase> { target };
                for (int i = 0; i < s.thunderChain; i++)
                {
                    EnemyBase next = null; float best = 7f;
                    foreach (var e in EnemyBase.Active)
                    {
                        if (e.Dead || hitSet.Contains(e)) continue;
                        float d = Vector3.Distance(e.Center, from.Center);
                        if (d < best) { best = d; next = e; }
                    }
                    if (!next) break;
                    Fx.Bolt(from.Center, next.Center, C, 0.03f);
                    gm.DealDamage(next, s.thunderDmg * 0.7f, next.Center);
                    hitSet.Add(next);
                    from = next;
                }
            }
            else
            {
                if (Physics.Raycast(ray, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore)) end = hit.point;
                else end = ray.origin + ray.direction * 25f;
            }
            Fx.Bolt(ray.origin, end, C, 0.035f);
            Fx.Flash(ray.origin, C, 0.12f, 0.08f);
            Sfx.Play("thunder", ray.origin, 0.45f, 0.15f);
            gm.Track("thunder");
            return true;
        }
    }

    public class MegatonDefense
    {
        readonly Transform shield;
        readonly Material mat, edgeMat;
        float show;
        bool wasUp;

        public MegatonDefense(Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = "MegatonDefense";
            go.transform.SetParent(parent, false);
            mat = Mats.TransparentInstance(new Color(0.3f, 0.85f, 1f, 0.25f));
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var edge = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(edge.GetComponent<Collider>());
            edge.transform.SetParent(go.transform, false);
            edge.transform.localPosition = new Vector3(0, 0, -0.6f);
            edge.transform.localScale = Vector3.one * 1.25f;
            edgeMat = Mats.AdditiveInstance(new Color(0.4f, 0.9f, 1f, 0.8f));
            edgeMat.SetTexture("_BaseMap", null);
            var er = edge.GetComponent<MeshRenderer>();
            er.sharedMaterial = Mats.Additive(new Color(0.3f, 0.8f, 1f, 0.5f));
            er.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shield = go.transform;
            go.SetActive(false);
        }

        public void Update(GameManager gm, GestureRecognizer r, float dt, bool active)
        {
            bool up = active && gm.ShieldUp;
            if (up) gm.stats.mana = Mathf.Max(0f, gm.stats.mana - gm.stats.defenseDrain * dt);
            show = Mathf.MoveTowards(show, up ? 1f : 0f, dt * 8f);
            Sfx.SetShield(up);
            if (up && !wasUp) { Sfx.Play2D("shield_hit", 0.5f); gm.Track("defense"); }
            wasUp = up;

            shield.gameObject.SetActive(show > 0.01f);
            if (show > 0.01f)
            {
                var fwd = gm.head.forward;
                shield.position = r.DefenseCenter + fwd * 0.1f;
                shield.rotation = Quaternion.LookRotation(fwd);
                // 패링 구간에는 방패가 하얗게 번쩍이며 살짝 커진다
                bool parry = gm.ParryActive;
                float pk = parry ? 1f - gm.ShieldHeldTime / GameManager.ParryWindow : 0f;
                shield.localScale = new Vector3(1.7f, 1.3f, 0.25f) * show * (1f + 0.15f * pk);
                var baseCol = new Color(0.3f, 0.85f, 1f, 0.22f + 0.08f * Mathf.Sin(Time.time * 10f));
                Mats.SetColor(mat, Color.Lerp(baseCol, new Color(0.95f, 1f, 1f, 0.6f), pk));
            }
        }
    }

    public static class MegatonBlast
    {
        static readonly Color C = new Color(0.85f, 0.45f, 1f);

        public static void Cast(GameManager gm, Vector3 center)
        {
            var s = gm.stats;
            if (!s.UltReady)
            {
                Fx.Burst(center, new Color(0.5f, 0.5f, 0.6f), 10, 1f, 0.06f, 0.3f);
                gm.hud.Hint(Loc.Korean ? "궁극기 게이지가 아직 부족해요" : "Ultimate gauge not full yet");
                return;
            }
            s.ult = 0f;
            var head = gm.head.position;
            foreach (var e in EnemyBase.Active.ToArray())
            {
                if (e.Dead) continue;
                var to = e.Center - head; to.y = 0;
                float d = to.magnitude;
                if (d > s.blastRadius + e.radius) continue;
                float fall = Mathf.Lerp(1f, 0.5f, d / s.blastRadius);
                gm.DealDamage(e, s.blastDmg * fall, e.Center, fromUlt: true, knock: to.normalized * 10f);
            }
            foreach (var p in Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None))
                if (!p.fromPlayer) Object.Destroy(p.gameObject);

            var ground = new Vector3(head.x, 0.1f, head.z);
            Fx.Ring(ground, Vector3.up, C, s.blastRadius, 0.8f);
            Fx.Ring(ground + Vector3.up * 0.5f, Vector3.up, Color.white, s.blastRadius * 0.7f, 0.6f);
            Fx.Flash(center, Color.white, 4f, 0.4f, true);
            Fx.Flash(center, C, 9f, 0.7f);
            for (int i = 0; i < 6; i++)
            {
                var a = i * 60f;
                Fx.Spray(ground + Vector3.up * 0.3f, Quaternion.AngleAxis(a, Vector3.up) * Vector3.forward, C, 25, 16f, 0.2f, 0.25f, 0.7f);
            }
            Sfx.Play2D("blast", 1f);
            gm.SlowMo(0.25f, 0.35f);
            gm.Haptic(1f);
            gm.Track("blast");
        }
    }
}
