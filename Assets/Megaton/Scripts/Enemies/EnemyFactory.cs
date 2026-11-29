using System.Collections.Generic;
using UnityEngine;

namespace Megaton
{
    /// <summary>프리미티브로 적 외형을 조립한다 (외부 에셋 없음).</summary>
    public static class EnemyFactory
    {
        static readonly Color Dark = new Color(0.09f, 0.08f, 0.13f);
        static readonly Color Stone = new Color(0.22f, 0.2f, 0.26f);

        /// <summary>몬스터 종류별 고유 색 (몸체 색조, 눈, 등장 포털, 사망 이펙트에 사용).</summary>
        public static Color AccentOf(EnemyKind kind, bool finalBoss = false)
        {
            switch (kind)
            {
                case EnemyKind.Grunt: return new Color(1f, 0.2f, 0.35f);    // 빨강
                case EnemyKind.Archer: return new Color(0.2f, 1f, 0.8f);    // 청록
                case EnemyKind.Charger: return new Color(1f, 0.55f, 0.1f);  // 주황
                case EnemyKind.Wisp: return new Color(0.75f, 0.4f, 1f);     // 보라
                default: return finalBoss ? new Color(1f, 0.25f, 0.2f) : new Color(0.3f, 0.7f, 1f);
            }
        }

        /// <summary>어두운 바탕에 고유 색을 섞은 몸체 머티리얼.</summary>
        static Material Tinted(Color baseColor, Color accent, float amount, float smooth) =>
            Mats.Lit(Color.Lerp(baseColor, accent, amount), smooth);

        /// <summary>종류별 모델 키(m)와 능력치. 외부 모델/프리미티브 외형 모두 같은 능력치를 쓴다.</summary>
        struct Spec { public float height, hp, speed, dmg, xp; }
        static Spec SpecOf(EnemyKind k, bool final) => k switch
        {
            EnemyKind.Grunt => new Spec { height = 1.9f, hp = 45f, speed = 1.7f, dmg = 10f, xp = 10f },
            EnemyKind.Archer => new Spec { height = 1.9f, hp = 32f, speed = 1.4f, dmg = 8f, xp = 12f },
            EnemyKind.Charger => new Spec { height = 1.7f, hp = 75f, speed = 1.5f, dmg = 18f, xp = 16f },
            EnemyKind.Wisp => new Spec { height = 1.0f, hp = 22f, speed = 2.6f, dmg = 8f, xp = 8f },
            _ => final ? new Spec { height = 6.5f, hp = 2200f, speed = 0.9f, dmg = 22f, xp = 300f }
                       : new Spec { height = 4.8f, hp = 900f, speed = 0.9f, dmg = 16f, xp = 120f },
        };

        public static EnemyBase Create(EnemyKind kind, Vector3 pos, float hpScale, float dmgScale, bool finalBoss = false)
        {
            var assets = MegatonAssets.I;
            var modelPrefab = assets ? assets.MonsterFor(kind, finalBoss) : null;
            if (modelPrefab) return CreateFromModel(modelPrefab, kind, pos, hpScale, dmgScale, finalBoss);
            return CreatePrimitive(kind, pos, hpScale, dmgScale, finalBoss);
        }

        /// <summary>Quaternius 모델로 적 생성. 키에 맞춰 크기를 맞추고 발밑에 고유 색 고리를 둔다.</summary>
        static EnemyBase CreateFromModel(GameObject prefab, EnemyKind kind, Vector3 pos, float hpScale, float dmgScale, bool finalBoss)
        {
            var spec = SpecOf(kind, finalBoss);
            var c = AccentOf(kind, finalBoss);
            bool boss = kind == EnemyKind.Golem;
            bool flying = kind == EnemyKind.Wisp;

            var root = new GameObject(kind.ToString());
            root.transform.position = flying ? new Vector3(pos.x, 2.5f, pos.z) : pos;
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);

            var model = Object.Instantiate(prefab, body);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;

            // 크기 맞추기 (렌더러 경계 기준)
            var b = Bounds(model);
            float h = Mathf.Max(0.01f, b.size.y);
            float s = spec.height / h;
            model.transform.localScale *= s;
            b = Bounds(model);
            var offset = root.transform.position - new Vector3(b.center.x, flying ? b.center.y : b.min.y, b.center.z);
            model.transform.position += offset;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = GameManager.HighQuality ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = false;
            }

            EnemyBase e;
            Transform core = null;
            if (boss)
            {
                var bc = root.AddComponent<BossController>();
                bc.finalBoss = finalBoss;
                e = bc;
                // 가슴의 빛나는 약점
                core = Part(body, PrimitiveType.Sphere, new Vector3(0, spec.height * 0.55f, Mathf.Max(0.3f, b.extents.z * 0.9f)), Vector3.one * spec.height * 0.09f, Mats.Glow(c, 4f)).transform;
                bc.core = core;
            }
            else e = root.AddComponent<EnemyBase>();

            // 발밑 고유 색 고리 (멀리서도 종류 구분)
            float ringD = Mathf.Max(0.9f, Mathf.Max(b.size.x, b.size.z) * 0.9f);
            if (flying)
            {
                // 비행 정령은 고리 대신 고유 색 후광
                var halo = Part(body, PrimitiveType.Quad, Vector3.zero, Vector3.one * spec.height * 1.6f, Mats.Additive(c * 0.6f));
                halo.gameObject.AddComponent<Billboard>();
            }
            else
            {
                var ring = Part(root.transform, PrimitiveType.Cylinder, new Vector3(0, 0.02f, 0), new Vector3(ringD, 0.005f, ringD), Mats.Additive(c * 0.8f, false));
                ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            float radius = Mathf.Clamp(Mathf.Max(b.size.x, b.size.z) * 0.45f, 0.3f, boss ? 2.5f : 1f);
            Setup(e, kind, c, spec.hp, spec.speed, spec.dmg, radius, flying ? 0f : spec.height * 0.55f, spec.xp);
            e.body = body;
            e.arms = new Transform[0];
            e.eyes = core ? new Renderer[] { core.GetComponent<Renderer>() } : new Renderer[0];
            e.anim = EnemyAnimator.Attach(model, flying);
            e.health.Init(e.health.max * hpScale);
            e.damage *= dmgScale;
            root.transform.localScale = Vector3.one * 0.01f;
            return e;
        }

        // 렌더러 bounds 는 뼈대 스케일(100) 때문에 틀리므로 실제 메시로 잰다
        static Bounds Bounds(GameObject go) => ModelUtil.TrueBounds(go);

        static EnemyBase CreatePrimitive(EnemyKind kind, Vector3 pos, float hpScale, float dmgScale, bool finalBoss)
        {
            var root = new GameObject(kind.ToString());
            root.transform.position = pos;
            root.transform.localScale = Vector3.one * 0.01f;
            var body = new GameObject("Body").transform;
            body.SetParent(root.transform, false);

            EnemyBase e;
            var eyes = new List<Renderer>();
            var arms = new List<Transform>();
            Transform core = null;

            switch (kind)
            {
                case EnemyKind.Grunt:
                {
                    var c = AccentOf(kind);
                    e = root.AddComponent<EnemyBase>();
                    Part(body, PrimitiveType.Capsule, new Vector3(0, 0.85f, 0), new Vector3(0.6f, 0.62f, 0.45f), Tinted(Dark, c, 0.35f, 0.5f));
                    Part(body, PrimitiveType.Sphere, new Vector3(0, 1.62f, 0.02f), Vector3.one * 0.42f, Tinted(Dark, c, 0.35f, 0.5f));
                    Part(body, PrimitiveType.Cube, new Vector3(0, 1.15f, 0.2f), new Vector3(0.5f, 0.06f, 0.06f), Mats.Glow(c, 1.5f));
                    eyes.Add(Part(body, PrimitiveType.Sphere, new Vector3(-0.09f, 1.66f, 0.18f), Vector3.one * 0.08f, Mats.Glow(c)));
                    eyes.Add(Part(body, PrimitiveType.Sphere, new Vector3(0.09f, 1.66f, 0.18f), Vector3.one * 0.08f, Mats.Glow(c)));
                    Part(body, PrimitiveType.Cube, new Vector3(-0.14f, 1.9f, 0), new Vector3(0.05f, 0.22f, 0.05f), Mats.Glow(c, 1f)).transform.localRotation = Quaternion.Euler(0, 0, 20);
                    Part(body, PrimitiveType.Cube, new Vector3(0.14f, 1.9f, 0), new Vector3(0.05f, 0.22f, 0.05f), Mats.Glow(c, 1f)).transform.localRotation = Quaternion.Euler(0, 0, -20);
                    arms.Add(Arm(body, new Vector3(-0.38f, 1.3f, 0), 0.62f, 0.13f, Tinted(Dark, c, 0.35f, 0.5f), Mats.Glow(c, 1.5f)));
                    arms.Add(Arm(body, new Vector3(0.38f, 1.3f, 0), 0.62f, 0.13f, Tinted(Dark, c, 0.35f, 0.5f), Mats.Glow(c, 1.5f)));
                    Setup(e, kind, c, 45f, 1.7f, 10f, 0.45f, 1.1f, 10f);
                    break;
                }
                case EnemyKind.Archer:
                {
                    var c = AccentOf(kind);
                    e = root.AddComponent<EnemyBase>();
                    Part(body, PrimitiveType.Cylinder, new Vector3(0, 0.9f, 0), new Vector3(0.38f, 0.75f, 0.38f), Tinted(Dark, c, 0.35f, 0.6f));
                    Part(body, PrimitiveType.Cube, new Vector3(0, 1.75f, 0), new Vector3(0.34f, 0.34f, 0.34f), Tinted(Dark, c, 0.35f, 0.6f)).transform.localRotation = Quaternion.Euler(45, 0, 45);
                    eyes.Add(Part(body, PrimitiveType.Sphere, new Vector3(0, 1.76f, 0.2f), Vector3.one * 0.13f, Mats.Glow(c, 3f)));
                    eyes.Add(Part(body, PrimitiveType.Sphere, new Vector3(0, 2.25f, 0), Vector3.one * 0.18f, Mats.Glow(c, 3f)));
                    var ring = Part(body, PrimitiveType.Cylinder, new Vector3(0, 1.2f, 0), new Vector3(0.75f, 0.015f, 0.75f), Mats.Glow(c, 1.2f));
                    ring.gameObject.AddComponent<Spinner>().speed = 90f;
                    Setup(e, kind, c, 32f, 1.4f, 8f, 0.4f, 1.3f, 12f);
                    break;
                }
                case EnemyKind.Charger:
                {
                    var c = AccentOf(kind);
                    e = root.AddComponent<EnemyBase>();
                    Part(body, PrimitiveType.Cube, new Vector3(0, 0.75f, 0), new Vector3(1.1f, 0.9f, 1.5f), Tinted(Stone, c, 0.3f, 0.2f));
                    Part(body, PrimitiveType.Cube, new Vector3(0, 0.95f, 0.85f), new Vector3(0.8f, 0.6f, 0.5f), Tinted(Stone, c, 0.3f, 0.2f));
                    Part(body, PrimitiveType.Cube, new Vector3(-0.45f, 1.35f, 0.95f), new Vector3(0.12f, 0.5f, 0.12f), Mats.Glow(c, 1.5f)).transform.localRotation = Quaternion.Euler(40, 0, 25);
                    Part(body, PrimitiveType.Cube, new Vector3(0.45f, 1.35f, 0.95f), new Vector3(0.12f, 0.5f, 0.12f), Mats.Glow(c, 1.5f)).transform.localRotation = Quaternion.Euler(40, 0, -25);
                    eyes.Add(Part(body, PrimitiveType.Sphere, new Vector3(-0.2f, 1.05f, 1.1f), Vector3.one * 0.12f, Mats.Glow(c)));
                    eyes.Add(Part(body, PrimitiveType.Sphere, new Vector3(0.2f, 1.05f, 1.1f), Vector3.one * 0.12f, Mats.Glow(c)));
                    Part(body, PrimitiveType.Cube, new Vector3(0, 1.25f, -0.1f), new Vector3(0.15f, 0.12f, 1.3f), Mats.Glow(c, 1.2f));
                    for (int i = 0; i < 4; i++)
                        Part(body, PrimitiveType.Cube, new Vector3(i < 2 ? -0.4f : 0.4f, 0.2f, i % 2 == 0 ? 0.5f : -0.5f), new Vector3(0.25f, 0.4f, 0.25f), Tinted(Dark, c, 0.25f, 0.3f));
                    Setup(e, kind, c, 75f, 1.5f, 18f, 0.8f, 0.9f, 16f);
                    break;
                }
                case EnemyKind.Wisp:
                {
                    var c = AccentOf(kind);
                    e = root.AddComponent<EnemyBase>();
                    root.transform.position = new Vector3(pos.x, 2.5f, pos.z);
                    eyes.Add(Part(body, PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.35f, Mats.Glow(c, 3f)));
                    var halo = Part(body, PrimitiveType.Quad, Vector3.zero, Vector3.one * 1.1f, Mats.Additive(c * 0.8f));
                    halo.gameObject.AddComponent<Billboard>();
                    for (int i = 0; i < 3; i++)
                    {
                        var shard = Part(body, PrimitiveType.Cube, Quaternion.Euler(0, i * 120f, 0) * new Vector3(0.38f, 0, 0), new Vector3(0.08f, 0.22f, 0.08f), Mats.Glow(c, 2f));
                        shard.transform.localRotation = Quaternion.Euler(0, i * 120f, 30f);
                    }
                    body.gameObject.AddComponent<Spinner>().speed = 120f;
                    Setup(e, kind, c, 22f, 2.6f, 8f, 0.35f, 0f, 8f);
                    break;
                }
                default: // Golem 보스
                {
                    var c = AccentOf(kind, finalBoss);
                    var boss = root.AddComponent<BossController>();
                    boss.finalBoss = finalBoss;
                    e = boss;
                    float s = finalBoss ? 1.45f : 1.1f;
                    var stone = Tinted(Stone, c, 0.2f, 0.15f);
                    Part(body, PrimitiveType.Cube, new Vector3(0, 2.4f, 0) * s, new Vector3(2.2f, 1.9f, 1.3f) * s, stone);
                    Part(body, PrimitiveType.Cube, new Vector3(0, 1.1f, 0) * s, new Vector3(1.6f, 0.9f, 1.0f) * s, stone);
                    Part(body, PrimitiveType.Cube, new Vector3(0, 3.65f, 0.1f) * s, new Vector3(0.9f, 0.7f, 0.8f) * s, stone);
                    Part(body, PrimitiveType.Cube, new Vector3(-0.5f, 0.35f, 0) * s, new Vector3(0.6f, 0.8f, 0.7f) * s, stone);
                    Part(body, PrimitiveType.Cube, new Vector3(0.5f, 0.35f, 0) * s, new Vector3(0.6f, 0.8f, 0.7f) * s, stone);
                    eyes.Add(Part(body, PrimitiveType.Cube, new Vector3(-0.2f, 3.7f, 0.5f) * s, new Vector3(0.18f, 0.08f, 0.05f) * s, Mats.Glow(c, 3f)));
                    eyes.Add(Part(body, PrimitiveType.Cube, new Vector3(0.2f, 3.7f, 0.5f) * s, new Vector3(0.18f, 0.08f, 0.05f) * s, Mats.Glow(c, 3f)));
                    core = Part(body, PrimitiveType.Sphere, new Vector3(0, 2.5f, 0.62f) * s, Vector3.one * 0.6f * s, Mats.Glow(c, 4f)).transform;
                    for (int i = 0; i < 6; i++)
                    {
                        var rune = Part(body, PrimitiveType.Cube, new Vector3((i % 3 - 1) * 0.6f, 1.9f + (i / 3) * 1.1f, 0.66f) * s, new Vector3(0.08f, 0.35f, 0.02f) * s, Mats.Glow(c, 1.6f));
                        rune.transform.localRotation = Quaternion.Euler(0, 0, i * 25f);
                    }
                    arms.Add(Arm(body, new Vector3(-1.45f, 3.0f, 0) * s, 2.0f * s, 0.55f * s, stone, Mats.Glow(c, 2f)));
                    arms.Add(Arm(body, new Vector3(1.45f, 3.0f, 0) * s, 2.0f * s, 0.55f * s, stone, Mats.Glow(c, 2f)));
                    for (int i = 0; i < 4; i++)
                    {
                        var rock = Part(root.transform, PrimitiveType.Cube, new Vector3(Mathf.Cos(i * 1.57f) * 2.2f, 4.3f, Mathf.Sin(i * 1.57f) * 2.2f) * s, Vector3.one * 0.35f * s, stone);
                        rock.transform.localRotation = Random.rotation;
                    }
                    boss.core = core;
                    Setup(e, kind, c, finalBoss ? 2200f : 900f, 0.9f, finalBoss ? 22f : 16f, 1.5f * s, 2.5f * s, finalBoss ? 300f : 120f);
                    break;
                }
            }

            e.body = body;
            e.arms = arms.ToArray();
            e.eyes = eyes.ToArray();
            e.health.Init(e.health.max * hpScale);
            e.damage *= dmgScale;
            return e;
        }

        static void Setup(EnemyBase e, EnemyKind kind, Color accent, float hp, float speed, float dmg, float radius, float centerH, float xp)
        {
            e.kind = kind;
            e.accent = accent;
            e.health.Init(hp);
            e.speed = speed;
            e.damage = dmg;
            e.radius = radius;
            e.centerHeight = centerH;
            e.xp = xp;
        }

        static Renderer Part(Transform parent, PrimitiveType t, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(t);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            if (!GameManager.HighQuality) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        /// <summary>어깨 피벗을 가진 팔 (아래로 늘어짐).</summary>
        static Transform Arm(Transform parent, Vector3 shoulder, float length, float thick, Material m, Material fist)
        {
            var pivot = new GameObject("Arm").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = shoulder;
            Part(pivot, PrimitiveType.Cube, new Vector3(0, -length * 0.45f, 0), new Vector3(thick, length * 0.9f, thick), m);
            Part(pivot, PrimitiveType.Cube, new Vector3(0, -length * 0.95f, 0), Vector3.one * thick * 1.5f, fist);
            return pivot;
        }
    }

    public class Spinner : MonoBehaviour
    {
        public float speed = 90f;
        void Update() => transform.Rotate(0, speed * Time.deltaTime, 0, Space.Self);
    }
}
