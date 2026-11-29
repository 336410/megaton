using System.Collections.Generic;
using UnityEngine;

namespace Megaton
{
    /// <summary>
    /// 머티리얼 공급자. 빌드에 셰이더 변형이 포함되도록 에디터 빌더가
    /// Resources/MegatonMats 에 템플릿 머티리얼을 만들어 둔다.
    /// </summary>
    public static class Mats
    {
        public const string ResPath = "MegatonMats/";
        static readonly Dictionary<string, Material> templates = new Dictionary<string, Material>();
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        static Texture2D softDot;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        static Material Template(string name)
        {
            if (templates.TryGetValue(name, out var m) && m) return m;
            m = Resources.Load<Material>(ResPath + name);
            if (!m)
            {
                // 에디터에서 빌더 실행 전에도 동작하도록 대체 생성
                string shader = name switch
                {
                    "M_Lit" => "Universal Render Pipeline/Lit",
                    "M_LitEmissive" => "Universal Render Pipeline/Lit",
                    "M_Unlit" => "Universal Render Pipeline/Unlit",
                    _ => "Universal Render Pipeline/Particles/Unlit",
                };
                var sh = Shader.Find(shader);
                if (!sh) sh = Shader.Find("Sprites/Default");
                m = new Material(sh) { name = name };
                if (name == "M_LitEmissive") m.EnableKeyword("_EMISSION");
                if (name == "M_Additive") MakeTransparent(m, true);
                if (name == "M_Transparent") MakeTransparent(m, false);
            }
            templates[name] = m;
            return m;
        }

        /// <summary>URP 머티리얼을 투명(알파 또는 가산)으로 설정. 에디터 빌더에서도 사용.</summary>
        public static void MakeTransparent(Material m, bool additive)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", 5f);                          // SrcAlpha (URP 가산 모드와 동일)
            m.SetFloat("_DstBlend", additive ? 1f : 10f);         // One / OneMinusSrcAlpha
            m.SetFloat("_SrcBlendAlpha", 1f);
            m.SetFloat("_DstBlendAlpha", additive ? 1f : 10f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = 3000;
        }

        static string Key(string kind, Color c) =>
            kind + ((int)(c.r * 255)).ToString("x2") + ((int)(c.g * 255)).ToString("x2") +
            ((int)(c.b * 255)).ToString("x2") + ((int)(Mathf.Clamp01(c.a) * 255)).ToString("x2");

        /// <summary>불투명 라이팅 머티리얼.</summary>
        public static Material Lit(Color c, float smooth = 0.3f, float metal = 0f)
        {
            string k = Key("lit" + smooth + metal, c);
            if (cache.TryGetValue(k, out var m) && m) return m;
            m = new Material(Template("M_Lit"));
            m.SetColor(BaseColor, c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            return cache[k] = m;
        }

        /// <summary>발광 머티리얼(블룸과 함께 네온 효과).</summary>
        public static Material Glow(Color c, float intensity = 2.5f)
        {
            string k = Key("glow" + intensity, c);
            if (cache.TryGetValue(k, out var m) && m) return m;
            m = new Material(Template("M_LitEmissive"));
            m.SetColor(BaseColor, c * 0.6f);
            m.SetColor(EmissionColor, c * intensity);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return cache[k] = m;
        }

        public static Material Unlit(Color c)
        {
            string k = Key("unlit", c);
            if (cache.TryGetValue(k, out var m) && m) return m;
            m = new Material(Template("M_Unlit"));
            m.SetColor(BaseColor, c);
            return cache[k] = m;
        }

        /// <summary>가산 파티클/빔 머티리얼 (부드러운 원 텍스처).</summary>
        public static Material Additive(Color c, bool soft = true)
        {
            string k = Key("add" + soft, c);
            if (cache.TryGetValue(k, out var m) && m) return m;
            m = new Material(Template("M_Additive"));
            m.SetColor(BaseColor, c);
            if (soft) m.SetTexture(BaseMap, SoftDot);
            return cache[k] = m;
        }

        /// <summary>알파 투명 머티리얼 (실드, 패널).</summary>
        public static Material Transparent(Color c)
        {
            string k = Key("tr", c);
            if (cache.TryGetValue(k, out var m) && m) return m;
            m = new Material(Template("M_Transparent"));
            m.SetColor(BaseColor, c);
            return cache[k] = m;
        }

        /// <summary>독립적으로 색을 바꿀 수 있는 인스턴스 (페이드 효과용).</summary>
        public static Material AdditiveInstance(Color c)
        {
            var m = new Material(Template("M_Additive"));
            m.SetColor(BaseColor, c);
            m.SetTexture(BaseMap, SoftDot);
            return m;
        }

        public static Material TransparentInstance(Color c)
        {
            var m = new Material(Template("M_Transparent"));
            m.SetColor(BaseColor, c);
            return m;
        }

        public static void SetColor(Material m, Color c) => m.SetColor(BaseColor, c);

        public static Texture2D SoftDot
        {
            get
            {
                if (softDot) return softDot;
                const int n = 64;
                softDot = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SoftDot" };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    byte b = (byte)(a * 255);
                    px[y * n + x] = new Color32(255, 255, 255, b);
                }
                softDot.SetPixels32(px);
                softDot.Apply(false, true);
                return softDot;
            }
        }
    }
}
