using System.Collections.Generic;
using UnityEngine;

namespace Megaton
{
    /// <summary>절차적 이펙트 (파티클, 충격파 고리, 번개, 섬광, 데미지 숫자).</summary>
    public class Fx : MonoBehaviour
    {
        static Fx inst;
        ParticleSystem ps;
        static Texture2D ringTex;
        int activeNumbers, activeLights;

        public static void Init(Transform parent)
        {
            if (inst) return;
            var go = new GameObject("Fx");
            go.transform.SetParent(parent, false);
            inst = go.AddComponent<Fx>();
            inst.ps = go.AddComponent<ParticleSystem>();
            var main = inst.ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = 4000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 0.6f;
            main.startSpeed = 0f;
            main.gravityModifier = 0.25f;
            var emission = inst.ps.emission; emission.enabled = false;
            var shape = inst.ps.shape; shape.enabled = false;
            var col = inst.ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size = inst.ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0.2f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Mats.Additive(Color.white);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.maxParticleSize = 2f;
            inst.ps.Play();
        }

        /// <summary>구형으로 흩어지는 입자.</summary>
        public static void Burst(Vector3 pos, Color c, int count, float speed, float size = 0.12f, float life = 0.6f)
        {
            if (!inst) return;
            if (!GameManager.HighQuality) count = Mathf.Max(1, count / 2);
            var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                ep.position = pos;
                ep.velocity = Random.onUnitSphere * speed * Random.Range(0.35f, 1f);
                ep.startColor = c;
                ep.startSize = size * Random.Range(0.6f, 1.4f);
                ep.startLifetime = life * Random.Range(0.6f, 1.2f);
                inst.ps.Emit(ep, 1);
            }
        }

        /// <summary>한 방향 원뿔로 뿜어지는 입자.</summary>
        public static void Spray(Vector3 pos, Vector3 dir, Color c, int count, float speed, float spread, float size = 0.1f, float life = 0.4f)
        {
            if (!inst) return;
            if (!GameManager.HighQuality) count = Mathf.Max(1, count / 2);
            var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                var d = Vector3.Slerp(dir, Random.onUnitSphere, spread).normalized;
                ep.position = pos;
                ep.velocity = d * speed * Random.Range(0.5f, 1f);
                ep.startColor = c;
                ep.startSize = size * Random.Range(0.6f, 1.4f);
                ep.startLifetime = life * Random.Range(0.6f, 1.2f);
                inst.ps.Emit(ep, 1);
            }
        }

        /// <summary>퍼져 나가는 충격파 고리.</summary>
        public static void Ring(Vector3 pos, Vector3 normal, Color c, float radius, float time = 0.35f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(normal);
            var m = Mats.AdditiveInstance(c);
            m.SetTexture("_BaseMap", RingTex);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var a = go.AddComponent<FxAnim>();
            a.Setup(m, c, 0.1f, radius * 2f, time);
        }

        /// <summary>둥근 섬광.</summary>
        public static void Flash(Vector3 pos, Color c, float size, float time = 0.2f, bool light = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            go.transform.position = pos;
            var m = Mats.AdditiveInstance(c);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<Billboard>();
            var a = go.AddComponent<FxAnim>();
            a.Setup(m, c, size * 0.4f, size, time);
            if (light && inst && inst.activeLights < 6 && GameManager.HighQuality)
            {
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = c;
                l.range = size * 4f;
                l.intensity = 3f;
                l.shadows = LightShadows.None;
                a.light = l;
                inst.activeLights++;
                a.onDone = () => { if (inst) inst.activeLights--; };
            }
        }

        /// <summary>지그재그 번개선.</summary>
        public static void Bolt(Vector3 from, Vector3 to, Color c, float width = 0.04f)
        {
            var go = new GameObject("bolt");
            var lr = go.AddComponent<LineRenderer>();
            int segs = Mathf.Clamp((int)(Vector3.Distance(from, to) * 2f), 4, 24);
            lr.positionCount = segs + 1;
            var dir = to - from;
            var side = Vector3.Cross(dir, Vector3.up).normalized;
            if (side.sqrMagnitude < 0.1f) side = Vector3.right;
            var up = Vector3.Cross(side, dir).normalized;
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                var p = Vector3.Lerp(from, to, t);
                if (i > 0 && i < segs)
                {
                    float amp = 0.25f * Mathf.Sin(t * Mathf.PI);
                    p += side * Random.Range(-amp, amp) + up * Random.Range(-amp, amp);
                }
                lr.SetPosition(i, p);
            }
            var m = Mats.AdditiveInstance(c);
            m.SetTexture("_BaseMap", null);
            lr.sharedMaterial = m;
            lr.widthMultiplier = width;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var a = go.AddComponent<FxAnim>();
            a.SetupLine(m, c, lr, 0.1f);
        }

        /// <summary>떠오르는 데미지 숫자.</summary>
        public static void Number(Vector3 pos, float amount, bool crit)
        {
            if (!inst || inst.activeNumbers > 40) return;
            inst.activeNumbers++;
            var go = new GameObject("dmg");
            go.transform.position = pos + Random.insideUnitSphere * 0.15f;
            // 거리에 비례해 글자 크기를 키워 멀리서도 읽히게
            var cam = Camera.main;
            float dist = cam ? Vector3.Distance(cam.transform.position, pos) : 5f;
            float size = Mathf.Clamp(dist * 0.035f, 0.08f, 0.6f) * (crit ? 1.4f : 1f);
            var t = UiKit.Text(go.transform, Mathf.CeilToInt(amount).ToString() + (crit ? "!" : ""), Vector3.zero, size,
                crit ? new Color(1f, 0.85f, 0.2f) : Color.white, size * 6f, TextAnchor.MiddleCenter, FontStyle.Bold);
            go.AddComponent<Billboard>();
            var f = go.AddComponent<FloatUp>();
            f.text = t;
            f.onDone = () => { if (inst) inst.activeNumbers--; };
        }

        static Texture2D RingTex
        {
            get
            {
                if (ringTex) return ringTex;
                const int n = 128;
                ringTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.85f) / 0.12f);
                    a *= a;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
                ringTex.SetPixels32(px);
                ringTex.Apply(false, true);
                return ringTex;
            }
        }
    }

    /// <summary>크기 확대 + 페이드 후 삭제.</summary>
    public class FxAnim : MonoBehaviour
    {
        Material m; Color c; float s0, s1, time, t;
        LineRenderer line;
        public Light light;
        public System.Action onDone;

        public void Setup(Material mat, Color col, float startSize, float endSize, float duration)
        {
            m = mat; c = col; s0 = startSize; s1 = endSize; time = duration;
            transform.localScale = Vector3.one * s0;
        }

        public void SetupLine(Material mat, Color col, LineRenderer lr, float duration)
        {
            m = mat; c = col; line = lr; time = duration; s0 = s1 = -1;
        }

        void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / time);
            if (s0 >= 0) transform.localScale = Vector3.one * Mathf.Lerp(s0, s1, 1f - (1f - k) * (1f - k));
            var col = c; col.a = c.a * (1f - k);
            Mats.SetColor(m, col);
            if (light) light.intensity = 3f * (1f - k);
            if (k >= 1f) { onDone?.Invoke(); Destroy(m); Destroy(gameObject); }
        }
    }

    public class FloatUp : MonoBehaviour
    {
        public UnityEngine.UI.Text text;
        public System.Action onDone;
        float t;
        void Update()
        {
            t += Time.deltaTime;
            transform.position += Vector3.up * Time.deltaTime * 0.8f;
            var c = text.color; c.a = 1f - Mathf.Clamp01((t - 0.4f) / 0.4f); text.color = c;
            if (t > 0.8f) { onDone?.Invoke(); Destroy(gameObject); }
        }
    }
}
