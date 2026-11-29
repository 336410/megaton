using System.Collections.Generic;
using UnityEngine;

namespace Megaton
{
    /// <summary>
    /// 포인트 디자인 시스템 · 조합 4(남보라와 분홍) · 다크 모드 토큰.
    /// 메뉴/HUD 패널/알림/레이더 같은 UI 화면에만 쓰고, 전투 색(몬스터·기술·체력·피격)은 예외로 둔다.
    /// VR 크기 환산: 1px ≈ 1mm (메뉴 거리 0.5m 기준).
    /// </summary>
    public static class UiTheme
    {
        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        // 회색 (중간 회색, 다크)
        public static readonly Color Bg = Hex("#1E1E1E");
        public static readonly Color Surface = Hex("#262626");
        public static readonly Color Row = Hex("#2E2E2E");
        public static readonly Color Track = Hex("#3D3D3D");
        public static readonly Color Control = Hex("#808080");
        public static readonly Color Ink = Hex("#F2F2F2");
        public static readonly Color InkMuted = Hex("#A8A8A8");
        public static readonly Color ToastBg = Hex("#3F3F3F");
        public static readonly Color BadgeBg = Hex("#3B3B3B");

        // 조합 4 · 남보라와 분홍 (다크)
        public static readonly Color Primary = Hex("#725FE4");      // 주 버튼 면 (흰 글자 4.5:1)
        public static readonly Color OnPrimary = Color.white;
        public static readonly Color PrimaryIcon = Hex("#7966E6");  // 아이콘·점·막대
        public static readonly Color PrimaryText = Hex("#9D8FEC");  // 글자로 쓰는 primary
        public static readonly Color Point = Hex("#E83E7A");        // 눈여겨볼 한 곳
        public static readonly Color Danger = Hex("#ED716B");       // 삭제/종료 글자

        // 모서리 (mm → m)
        public const float RadiusMd = 0.016f;   // 버튼
        public const float RadiusLg = 0.020f;   // 카드·패널
        public const float RadiusXl = 0.028f;   // 큰 패널

        // 모션
        public const float PressScale = 0.97f, PressScaleKey = 0.95f;
        public const float PressDuration = 0.14f, ReleaseDuration = 0.55f;

        /// <summary>cubic-bezier(x1,y1,x2,y2) 이징. t=0..1</summary>
        public static float Bezier(float x1, float y1, float x2, float y2, float t)
        {
            t = Mathf.Clamp01(t);
            // x(u)=t 를 뉴턴법으로 풀고 y(u) 반환
            float u = t;
            for (int i = 0; i < 6; i++)
            {
                float x = Cubic(x1, x2, u) - t;
                float dx = CubicD(x1, x2, u);
                if (Mathf.Abs(dx) < 1e-5f) break;
                u = Mathf.Clamp01(u - x / dx);
            }
            return Cubic(y1, y2, u);
        }
        static float Cubic(float a, float b, float u) => 3f * a * u * (1 - u) * (1 - u) + 3f * b * u * u * (1 - u) + u * u * u;
        static float CubicD(float a, float b, float u) => 3f * a * (1 - u) * (1 - u) + 6f * (b - a) * u * (1 - u) + 3f * (1 - b) * u * u;

        public static float EaseSquish(float t) => Bezier(0.3f, 0f, 0.5f, 1f, t);
        public static float EaseSpring(float t) => Bezier(0.3f, 1.25f, 0.5f, 1f, t);

        /// <summary>다크 모드 상태 변화: 눌림/호버 때 밝게 (알파 유지).</summary>
        public static Color Lighten(Color c, float amount)
        {
            var l = Color.Lerp(c, Color.white, amount);
            l.a = c.a;
            return l;
        }

        // ---------------- 둥근 사각형 ----------------
        static readonly Dictionary<int, Texture2D> roundTex = new Dictionary<int, Texture2D>();

        /// <summary>가로세로 비율과 모서리 반경에 맞춘 둥근 사각형 알파 텍스처.</summary>
        public static Texture2D RoundedTex(Vector2 sizeMeters, float radiusMeters)
        {
            float aspect = sizeMeters.x / Mathf.Max(0.001f, sizeMeters.y);
            int w = aspect >= 1f ? 256 : Mathf.Max(16, Mathf.RoundToInt(256 * aspect));
            int h = aspect >= 1f ? Mathf.Max(16, Mathf.RoundToInt(256 / aspect)) : 256;
            float pxPerM = w / sizeMeters.x;
            int r = Mathf.Clamp(Mathf.RoundToInt(radiusMeters * pxPerM), 1, Mathf.Min(w, h) / 2);
            int key = w * 100003 + h * 101 + r;
            if (roundTex.TryGetValue(key, out var tex) && tex) return tex;

            tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Rounded" };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, r, w - r), cy = Mathf.Clamp(y + 0.5f, r, h - r);
                float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                float a = Mathf.Clamp01(r - d + 0.5f);
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return roundTex[key] = tex;
        }

        /// <summary>둥근 사각형 면 (UI 패널·버튼·카드).</summary>
        // 반투명 UI 그리기 순서: 배경 패널 → 버튼/카드 면 → 점·배지 → 글자(UI 캔버스 3000).
        // 거리로 정렬하면 큰 배경이 작은 글자를 덮을 수 있어 큐를 고정한다.
        public const int QueuePanel = 2980, QueueFace = 2990, QueueDetail = 2995;

        public static MeshRenderer RoundedQuad(Transform parent, Vector3 localPos, Vector2 size, float radius, Color color, string name = "Surface", int queue = QueueFace)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(q.GetComponent<Collider>());
            q.name = name;
            q.transform.SetParent(parent, false);
            q.transform.localPosition = localPos;
            q.transform.localScale = new Vector3(size.x, size.y, 1f);
            var m = Mats.TransparentInstance(color);
            m.SetTexture("_BaseMap", RoundedTex(size, radius));
            m.renderQueue = queue;
            var mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }
    }
}
