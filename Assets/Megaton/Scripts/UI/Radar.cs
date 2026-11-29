using System.Collections.Generic;
using UnityEngine;

namespace Megaton
{
    /// <summary>
    /// 원형 레이더 미니맵. 내가 바라보는 방향이 항상 위쪽.
    /// 적은 종류별 고유 색 점, 보스는 큰 점, 범위 밖 적은 테두리에 작게 표시.
    /// </summary>
    public class Radar : MonoBehaviour
    {
        public float range = 20f;      // 레이더 반경(m)
        float radius;                  // 레이더 화면 반지름(m)
        readonly List<Transform> dots = new List<Transform>();
        readonly List<MeshRenderer> dotRenderers = new List<MeshRenderer>();
        Transform dotRoot;
        static Texture2D discTex, dotTex;

        GameManager GM => GameManager.Instance;

        public static Radar Create(Transform parent, Vector3 localPos, float radius)
        {
            var go = new GameObject("Radar");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var r = go.AddComponent<Radar>();
            r.radius = radius;
            r.Build();
            return r;
        }

        void Build()
        {
            // 배경 원판 (테두리 + 거리 고리)
            var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(bg.GetComponent<Collider>());
            bg.name = "Disc";
            bg.transform.SetParent(transform, false);
            bg.transform.localScale = Vector3.one * radius * 2.15f;
            var m = Mats.TransparentInstance(Color.white);
            m.SetTexture("_BaseMap", DiscTex);
            m.renderQueue = UiTheme.QueuePanel + 5;   // HUD 패널 위, 점 아래
            var mr = bg.GetComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 시야 방향 표시 (위쪽으로 향하는 옅은 부채꼴 대신 작은 삼각형)
            var me = MakeDot(new Color(1f, 1f, 1f), radius * 0.09f);
            me.localPosition = new Vector3(0, 0, -0.002f);
            var nose = MakeDot(new Color(1f, 1f, 1f, 0.7f), radius * 0.05f);
            nose.localPosition = new Vector3(0, radius * 0.12f, -0.002f);

            dotRoot = new GameObject("Dots").transform;
            dotRoot.SetParent(transform, false);
        }

        Transform MakeDot(Color c, float size, Transform parent = null)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(parent ? parent : transform, false);
            q.transform.localScale = Vector3.one * size;
            var mr = q.GetComponent<MeshRenderer>();
            var mat = Mats.TransparentInstance(c);
            mat.SetTexture("_BaseMap", DotTex);
            mat.renderQueue = UiTheme.QueueDetail;
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return q.transform;
        }

        /// <summary>
        /// 월드 상대 위치를 레이더 좌표(-1~1)로 변환. 바라보는 방향(yaw)이 +Y(위).
        /// 범위 밖이면 테두리(길이 1)에 붙이고 outside=true.
        /// </summary>
        public static Vector2 ToRadar(Vector3 relative, float headYawDeg, float range, out bool outside)
        {
            var flat = new Vector3(relative.x, 0f, relative.z);
            var local = Quaternion.Euler(0f, -headYawDeg, 0f) * flat;
            var v = new Vector2(local.x, local.z) / range;
            outside = v.magnitude > 1f;
            if (outside) v = v.normalized;
            return v;
        }

        void LateUpdate()
        {
            if (!GM) return;
            var head = GM.head;
            var f = head.forward; f.y = 0f;
            float yaw = f.sqrMagnitude > 1e-4f ? Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg : 0f;
            // 패널 회전과 상관없이 실제 머리 방향 기준으로 배치 → '내 시선 = 위쪽'
            var enemies = EnemyBase.Active;
            int n = 0;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (!e || e.Dead) continue;
                var p = ToRadar(e.transform.position - head.position, yaw, range, out bool outside);
                var dot = GetDot(n++);
                float size = radius * (e.isBoss ? 0.2f : 0.11f) * (outside ? 0.65f : 1f);
                dot.localScale = Vector3.one * size;
                dot.localPosition = new Vector3(p.x * radius * 0.92f, p.y * radius * 0.92f, -0.003f);
                var c = e.accent; c.a = outside ? 0.55f : 1f;
                // 공격 준비 중인 적은 깜빡여서 위험 표시
                if (e.passive == false && e.Stunned == false && e.IsWindingUp) c = Color.Lerp(c, Color.white, 0.5f + 0.5f * Mathf.Sin(Time.time * 25f));
                Mats.SetColor(dotRenderers[n - 1].sharedMaterial, c);
            }
            for (int i = n; i < dots.Count; i++) if (dots[i].gameObject.activeSelf) dots[i].gameObject.SetActive(false);
        }

        Transform GetDot(int i)
        {
            while (dots.Count <= i)
            {
                var d = MakeDot(Color.white, radius * 0.1f, dotRoot);
                dots.Add(d);
                dotRenderers.Add(d.GetComponent<MeshRenderer>());
            }
            var t = dots[i];
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            return t;
        }

        static Texture2D DiscTex
        {
            get
            {
                if (discTex) return discTex;
                const int n = 128;
                discTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    Color c = UiTheme.Row; c.a = d < 0.93f ? 1f : 0f;   // row 회색 원판
                    // 테두리, 절반 거리 고리, 십자선
                    float rim = Mathf.Clamp01(1f - Mathf.Abs(d - 0.92f) / 0.025f);
                    float half = Mathf.Clamp01(1f - Mathf.Abs(d - 0.46f) / 0.012f) * 0.5f;
                    float cross = (Mathf.Abs(dx) < 0.008f || Mathf.Abs(dy) < 0.008f) && d < 0.9f ? 0.25f : 0f;
                    float line = Mathf.Max(rim, Mathf.Max(half, cross));
                    if (line > 0f) c = Color.Lerp(c, rim > 0.5f ? UiTheme.Control : UiTheme.Track * 1.25f, line);   // 테두리 control, 안쪽 선 track
                    // 위쪽(내 시선) 부채꼴을 살짝 밝게
                    float ang = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;
                    if (d < 0.9f && Mathf.Abs(ang) < 35f && dy > 0f) c = Color.Lerp(c, UiTheme.Primary, 0.14f);   // 내 시야는 primary 를 아주 옅게
                    px[y * n + x] = c;
                }
                discTex.SetPixels32(px);
                discTex.Apply(false, true);
                return discTex;
            }
        }

        static Texture2D DotTex
        {
            get
            {
                if (dotTex) return dotTex;
                const int n = 32;
                dotTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    byte a = (byte)(Mathf.Clamp01((1f - d) / 0.15f) * 255);
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
                dotTex.SetPixels32(px);
                dotTex.Apply(false, true);
                return dotTex;
            }
        }
    }
}
