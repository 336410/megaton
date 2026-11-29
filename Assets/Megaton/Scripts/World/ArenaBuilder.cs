using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Megaton
{
    /// <summary>Night~Snow 는 전투 맵(포털로 선택), Lobby 는 시작 로비 평지.</summary>
    public enum ArenaTheme { Night = 0, Forest = 1, Volcano = 2, Snow = 3, Lobby = 4 }

    /// <summary>
    /// 경기장. 테마 4종(밤하늘 제단, 황혼의 숲, 화산 용암지대, 설원) 중 하나로 조립한다.
    /// 숲/화산/설원의 나무와 바위는 Quaternius Ultimate Nature Pack(CC0) 모델을 사용.
    /// </summary>
    public class ArenaBuilder : MonoBehaviour
    {
        Light sun;
        Bloom bloom;
        ParticleSystem ambientFx;
        Transform world;
        public ArenaTheme Theme { get; private set; }
        public const int ThemeCount = 4;   // 고를 수 있는 전투 맵 수 (로비 제외)

        class Def
        {
            public Color bg, fog, ambSky, ambEq, ambGround, sunColor, floor, platform, runeA, runeB;
            public float fogDensity, sunIntensity, bloom = 1.1f;
            public Vector3 sunEuler = new Vector3(50f, -30f, 0f);
            public bool stars, moon, pillars, lava;
            public int particles; // 0 불씨(상승), 1 반딧불, 2 눈, 3 화산재
        }

        static Def DefOf(ArenaTheme t)
        {
            switch (t)
            {
                case ArenaTheme.Forest: return new Def
                {
                    bg = new Color(0.32f, 0.38f, 0.42f), fog = new Color(0.3f, 0.36f, 0.34f), fogDensity = 0.022f,
                    ambSky = new Color(0.55f, 0.6f, 0.7f), ambEq = new Color(0.3f, 0.35f, 0.25f), ambGround = new Color(0.1f, 0.12f, 0.07f),
                    sunColor = new Color(1f, 0.82f, 0.6f), sunIntensity = 1.15f, sunEuler = new Vector3(28f, 60f, 0f),
                    floor = new Color(0.2f, 0.28f, 0.13f), platform = new Color(0.35f, 0.32f, 0.27f),
                    runeA = new Color(0.5f, 1f, 0.45f), runeB = new Color(1f, 0.85f, 0.35f), particles = 1, bloom = 0.8f,
                };
                case ArenaTheme.Volcano: return new Def
                {
                    bg = new Color(0.3f, 0.11f, 0.07f), fog = new Color(0.32f, 0.13f, 0.08f), fogDensity = 0.02f,
                    ambSky = new Color(0.7f, 0.42f, 0.35f), ambEq = new Color(0.55f, 0.3f, 0.2f), ambGround = new Color(0.6f, 0.25f, 0.08f),
                    sunColor = new Color(1f, 0.7f, 0.5f), sunIntensity = 1.3f, sunEuler = new Vector3(40f, 160f, 0f),
                    floor = new Color(0.2f, 0.15f, 0.13f), platform = new Color(0.28f, 0.2f, 0.16f),
                    runeA = new Color(1f, 0.4f, 0.08f), runeB = new Color(1f, 0.2f, 0.05f), particles = 3, lava = true, bloom = 1.3f,
                };
                case ArenaTheme.Snow: return new Def
                {
                    bg = new Color(0.62f, 0.7f, 0.8f), fog = new Color(0.72f, 0.8f, 0.88f), fogDensity = 0.024f,
                    ambSky = new Color(0.75f, 0.82f, 0.95f), ambEq = new Color(0.55f, 0.62f, 0.72f), ambGround = new Color(0.45f, 0.5f, 0.58f),
                    sunColor = new Color(0.92f, 0.95f, 1f), sunIntensity = 1.05f, sunEuler = new Vector3(32f, -120f, 0f),
                    floor = new Color(0.85f, 0.89f, 0.95f), platform = new Color(0.6f, 0.68f, 0.78f),
                    runeA = new Color(0.35f, 0.8f, 1f), runeB = new Color(0.6f, 0.5f, 1f), particles = 2, moon = false, bloom = 0.6f,
                };
                case ArenaTheme.Lobby: return new Def
                {
                    // 해 질 녘 마을 광장: 밝은 라벤더빛 하늘과 따뜻한 햇살 (마을 건물과 NPC가 잘 보이게)
                    bg = new Color(0.62f, 0.6f, 0.78f), fog = new Color(0.68f, 0.62f, 0.74f), fogDensity = 0.011f,
                    ambSky = new Color(0.85f, 0.82f, 0.95f), ambEq = new Color(0.7f, 0.62f, 0.62f), ambGround = new Color(0.38f, 0.34f, 0.34f),
                    sunColor = new Color(1f, 0.86f, 0.7f), sunIntensity = 1.5f, sunEuler = new Vector3(32f, -40f, 0f),
                    floor = new Color(0.42f, 0.4f, 0.38f), platform = new Color(0.5f, 0.46f, 0.55f),
                    runeA = new Color(0.45f, 0.37f, 0.9f), runeB = new Color(0.91f, 0.24f, 0.48f),
                    stars = false, moon = false, particles = 0, bloom = 0.6f,
                };
                default: return new Def
                {
                    bg = new Color(0.03f, 0.02f, 0.07f), fog = new Color(0.07f, 0.05f, 0.14f), fogDensity = 0.012f,
                    ambSky = new Color(0.25f, 0.22f, 0.45f), ambEq = new Color(0.15f, 0.1f, 0.25f), ambGround = new Color(0.05f, 0.04f, 0.08f),
                    sunColor = new Color(0.65f, 0.7f, 1f), sunIntensity = 0.9f,
                    floor = new Color(0.1f, 0.09f, 0.14f), platform = new Color(0.16f, 0.14f, 0.22f),
                    runeA = new Color(0.45f, 0.35f, 1f), runeB = new Color(1f, 0.45f, 0.75f),
                    stars = true, moon = true, pillars = true, particles = 0,
                };
            }
        }

        public static string ThemeName(ArenaTheme t) => Loc.Get("theme_" + t.ToString().ToLowerInvariant());

        public static ArenaBuilder Build(Transform parent, ArenaTheme theme)
        {
            var go = new GameObject("Arena");
            go.transform.SetParent(parent, false);
            var a = go.AddComponent<ArenaBuilder>();
            a.Rebuild(theme);
            return a;
        }

        /// <summary>테마를 바꿔 경기장을 다시 만든다.</summary>
        public void Rebuild(ArenaTheme theme)
        {
            Theme = theme;
            if (world) Destroy(world.gameObject);
            world = new GameObject("World_" + theme).transform;
            world.SetParent(transform, false);
            Construct(theme);
            ApplyQuality(GameManager.HighQuality);
        }

        void Construct(ArenaTheme theme)
        {
            var d = DefOf(theme);
            var rnd = new System.Random(1234 + (int)theme * 77);
            float R() => (float)rnd.NextDouble();

            // 하늘/안개/환경광
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = d.fogDensity;
            RenderSettings.fogColor = d.fog;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = d.ambSky;
            RenderSettings.ambientEquatorColor = d.ambEq;
            RenderSettings.ambientGroundColor = d.ambGround;
            RenderSettings.skybox = null;
            var cam = Camera.main;
            if (cam) cam.backgroundColor = d.bg;

            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(world, false);
            sunGo.transform.rotation = Quaternion.Euler(d.sunEuler);
            sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = d.sunColor;
            sun.intensity = d.sunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.7f;

            // 바닥
            if (d.lava)
            {
                // 용암 바다 위에 떠 있는 현무암 제단
                Part(PrimitiveType.Cylinder, new Vector3(0, -1.6f, 0), new Vector3(300f, 0.1f, 300f), Mats.Glow(new Color(1f, 0.32f, 0.05f), 2.2f));
                Part(PrimitiveType.Cylinder, new Vector3(0, -0.5f, 0), new Vector3(54f, 0.5f, 54f), Mats.Lit(d.floor, 0.25f)).gameObject.name = "Floor";
                for (int i = 0; i < 24; i++)
                {
                    // 바닥 틈 사이로 보이는 용암 균열
                    var rot = Quaternion.Euler(0, R() * 360f, 0);
                    float r0 = 8f + R() * 14f;
                    var crack = Part(PrimitiveType.Cube, rot * new Vector3(0, 0.004f, r0), new Vector3(0.12f + R() * 0.15f, 0.01f, 2f + R() * 5f), Mats.Glow(d.runeA, 2.5f));
                    crack.transform.rotation = rot * Quaternion.Euler(0, (R() - 0.5f) * 70f, 0);
                    crack.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            else
            {
                Part(PrimitiveType.Cylinder, new Vector3(0, -0.5f, 0), new Vector3(300f, 0.5f, 300f), Mats.Lit(d.floor, theme == ArenaTheme.Snow ? 0.55f : 0.3f)).gameObject.name = "Floor";
            }
            Part(PrimitiveType.Cylinder, new Vector3(0, -0.02f, 0), new Vector3(3.2f, 0.03f, 3.2f), Mats.Lit(d.platform, 0.6f, 0.3f));

            // 바닥 고리 (거리감 단서. 테마 색). 로비는 내 자리 고리 하나만 둔 평지
            RingOf(1.5f, 0.04f, d.runeA, 2.5f);
            if (theme != ArenaTheme.Lobby)
            {
                RingOf(6f, 0.05f, d.runeA * 0.8f, 1.6f);
                RingOf(12f, 0.06f, d.runeB * 0.7f, 1.4f);
                RingOf(24.5f, 0.12f, d.runeB, 2f);
            }
            if (theme == ArenaTheme.Night)
            {
                for (int i = 0; i < 12; i++)
                {
                    var dir = Quaternion.Euler(0, i * 30f, 0);
                    var p = Part(PrimitiveType.Cube, dir * new Vector3(0, 0.005f, 15f), new Vector3(0.05f, 0.01f, 18f), Mats.Glow(d.runeA * 0.6f, 1.2f));
                    p.transform.rotation = dir;
                }
            }
            if (d.pillars) BuildPillars(d, R);
            if (theme == ArenaTheme.Lobby) BuildVillage(R);
            BuildNatureProps(theme, R);
            BuildBackdrop(theme, d, R);
            if (d.stars) BuildStars();
            if (d.moon) BuildMoon();
            BuildAmbientParticles(d);
            BuildPostFx(d);
        }

        // ---------------- 밤하늘 제단 고유 ----------------
        void BuildPillars(Def d, System.Func<float> R)
        {
            for (int i = 0; i < 12; i++)
            {
                float ang = i * 30f + 15f;
                var rot = Quaternion.Euler(0, ang, 0);
                float h = 6f + R() * 8f;
                var pos = rot * new Vector3(0, 0, 28f);
                var pillar = Part(PrimitiveType.Cube, pos + Vector3.up * (h * 0.5f - 0.5f), new Vector3(1.8f, h, 1.8f), Mats.Lit(new Color(0.14f, 0.12f, 0.2f), 0.2f));
                pillar.transform.rotation = rot * Quaternion.Euler(0, 45f, (R() - 0.5f) * 6f);
                var strip = Part(PrimitiveType.Cube, pos + Vector3.up * (h * 0.5f) - rot * Vector3.forward * 0.95f, new Vector3(0.15f, h * 0.8f, 0.05f), Mats.Glow(i % 2 == 0 ? d.runeA : d.runeB, 2f));
                strip.transform.rotation = rot;
                var cap = Part(PrimitiveType.Sphere, pos + Vector3.up * (h + 0.8f), Vector3.one * 0.7f, Mats.Glow(i % 2 == 0 ? d.runeA : d.runeB, 3f));
                cap.gameObject.AddComponent<Bob>().amp = 0.25f;
            }
            for (int i = 0; i < 26; i++)
            {
                float ang = R() * 360f;
                float r = 34f + R() * 25f;
                var pos = Quaternion.Euler(0, ang, 0) * new Vector3(0, 0, r) + Vector3.up * (2f + R() * 18f);
                var rock = Part(PrimitiveType.Cube, pos, Vector3.one * (1f + R() * 3.5f), Mats.Lit(new Color(0.13f, 0.11f, 0.18f), 0.1f));
                rock.transform.rotation = Quaternion.Euler(R() * 360f, R() * 360f, R() * 360f);
                rock.gameObject.AddComponent<Bob>().amp = 0.4f + R();
                if (R() < 0.4f)
                {
                    var crystal = Part(PrimitiveType.Cube, pos + Vector3.up * 1.6f, new Vector3(0.3f, 1.2f, 0.3f), Mats.Glow(R() < 0.5f ? d.runeA : d.runeB, 2.5f));
                    crystal.transform.rotation = Quaternion.Euler(0, R() * 90f, 15f);
                    crystal.gameObject.AddComponent<Bob>().amp = 0.4f;
                }
            }
        }

        // ---------------- 자연물 (외부 모델) ----------------
        void BuildNatureProps(ArenaTheme theme, System.Func<float> R)
        {
            var a = MegatonAssets.I;
            if (!a || theme == ArenaTheme.Night || theme == ArenaTheme.Lobby) return;
            GameObject[] trees, small;
            Color? treeTint = null, smallTint = null;
            bool volcano = theme == ArenaTheme.Volcano;
            switch (theme)
            {
                case ArenaTheme.Forest: trees = a.forestTrees; small = a.forestSmall; break;
                case ArenaTheme.Snow: trees = a.snowTrees; small = a.snowSmall; break;
                default:
                    trees = a.volcanoTrees; small = a.volcanoRocks;
                    // 원래 질감/음영은 살리고 색만 그을린 톤으로
                    treeTint = new Color(0.45f, 0.33f, 0.28f);   // 그을린 나무
                    smallTint = new Color(0.55f, 0.45f, 0.42f);  // 현무암
                    break;
            }

            // 나무 숲 (적이 나타나는 반경 12~17m를 가리지 않도록 22m 밖)
            int treeCount = volcano ? 70 : 90;
            for (int i = 0; i < treeCount && trees != null && trees.Length > 0; i++)
            {
                float ang = R() * 360f;
                float r = 22f + Mathf.Pow(R(), 0.7f) * 30f;
                var pos = Quaternion.Euler(0, ang, 0) * new Vector3(0, 0, r);
                float h = volcano ? 4.5f + R() * 3.5f : 5f + R() * 4f;
                Place(trees[(int)(R() * trees.Length) % trees.Length], pos, h, R() * 360f, treeTint);
            }
            // 바위/덤불/통나무 (반경 18~28m). 긴 물체가 거대해지지 않도록 가장 긴 변 기준으로 크기 맞춤
            for (int i = 0; i < 45 && small != null && small.Length > 0; i++)
            {
                float ang = R() * 360f;
                float r = 18f + R() * 10f;
                var pos = Quaternion.Euler(0, ang, 0) * new Vector3(0, 0, r);
                float size = volcano ? 1f + R() * 1.8f : 0.8f + R() * 1.4f;
                Place(small[(int)(R() * small.Length) % small.Length], pos, size, R() * 360f, smallTint, true, true);
            }

            if (volcano && small != null && small.Length > 0)
            {
                // 큰 현무암 바위 몇 개 (지형감)
                for (int i = 0; i < 8; i++)
                {
                    float ang = R() * 360f;
                    var pos = Quaternion.Euler(0, ang, 0) * new Vector3(0, 0, 25f + R() * 6f);
                    Place(small[(int)(R() * small.Length) % small.Length], pos, 3.5f + R() * 2.5f, R() * 360f, smallTint, true, true);
                }
                // 경기장 바깥쪽 용암 웅덩이 (바위 테두리 + 빛나는 용암)
                for (int i = 0; i < 9; i++)
                {
                    float ang = i * 40f + R() * 25f;
                    float r = 19f + R() * 9f;
                    var pos = Quaternion.Euler(0, ang, 0) * new Vector3(0, 0, r);
                    float d0 = 2.5f + R() * 3f;
                    var rim = Part(PrimitiveType.Cylinder, pos + Vector3.up * 0.02f, new Vector3(d0 + 0.8f, 0.03f, (d0 + 0.8f) * (0.7f + R() * 0.3f)), Mats.Lit(new Color(0.1f, 0.07f, 0.06f), 0.1f));
                    rim.transform.rotation = Quaternion.Euler(0, R() * 180f, 0);
                    var pool = Part(PrimitiveType.Cylinder, pos + Vector3.up * 0.05f, new Vector3(d0, 0.02f, d0 * 0.7f), Mats.Glow(new Color(1f, 0.38f, 0.06f), 2.6f));
                    pool.transform.rotation = rim.transform.rotation;
                    pool.shadowCastingMode = ShadowCastingMode.Off;
                    pool.gameObject.AddComponent<LavaPulse>();
                }
                // 경기장 안쪽 자갈 (숲의 풀/꽃처럼 바닥 디테일)
                for (int i = 0; i < 50; i++)
                {
                    float ang = R() * 360f;
                    float r = 2.5f + R() * 12f;
                    Place(small[(int)(R() * small.Length) % small.Length], Quaternion.Euler(0, ang, 0) * new Vector3(0, 0, r), 0.2f + R() * 0.35f, R() * 360f, smallTint, false, true);
                }
            }
            // 숲: 경기장 안 작은 풀/꽃 (시야를 가리지 않는 높이)
            if (theme == ArenaTheme.Forest && a.forestSmall != null)
            {
                var grass = System.Array.FindAll(a.forestSmall, g => g && (g.name.StartsWith("Grass") || g.name.StartsWith("Flowers") || g.name.StartsWith("Plant")));
                for (int i = 0; i < 60 && grass.Length > 0; i++)
                {
                    float ang = R() * 360f;
                    float r = 2.5f + R() * 12f;
                    Place(grass[(int)(R() * grass.Length) % grass.Length], Quaternion.Euler(0, ang, 0) * new Vector3(0, 0, r), 0.3f + R() * 0.3f, R() * 360f, null, false, true);
                }
            }
        }

        /// <param name="size">byLongestSide=false 이면 높이(m), true 이면 가장 긴 변(m).</param>
        void Place(GameObject prefab, Vector3 pos, float size, float yaw, Color? tint, bool shadows = true, bool byLongestSide = false)
        {
            if (!prefab) return;
            var go = Instantiate(prefab, world);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) { Destroy(go); return; }
            var b = ModelUtil.TrueBounds(go);
            float measured = byLongestSide ? Mathf.Max(b.size.x, b.size.y, b.size.z) : b.size.y;
            float s = size / Mathf.Max(0.01f, measured);
            go.transform.localScale *= s;
            // 바닥에 정확히 붙이고, 피벗이 모델 중심과 멀리 떨어진 경우(마을 건물 등)를 대비해 가로 위치도 목표 지점에 맞춤
            b = ModelUtil.TrueBounds(go);
            go.transform.position += new Vector3(pos.x - b.center.x, pos.y - b.min.y - 0.05f, pos.z - b.center.z);
            foreach (var r in rs)
            {
                r.shadowCastingMode = shadows && GameManager.HighQuality ? ShadowCastingMode.On : ShadowCastingMode.Off;
                if (tint.HasValue)
                {
                    var mats = r.sharedMaterials;
                    for (int k = 0; k < mats.Length; k++) mats[k] = Tinted(mats[k], tint.Value);
                    r.sharedMaterials = mats;
                }
            }
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        }

        static readonly System.Collections.Generic.Dictionary<(Material, Color), Material> tintCache =
            new System.Collections.Generic.Dictionary<(Material, Color), Material>();

        /// <summary>원본 머티리얼 색에 색조를 곱한 복사본 (질감/음영 유지, 원본별로 1개만 생성).</summary>
        static Material Tinted(Material src, Color tint)
        {
            if (!src) return src;
            if (tintCache.TryGetValue((src, tint), out var m) && m) return m;
            m = new Material(src) { name = src.name + "_Tinted" };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", m.GetColor("_BaseColor") * tint);
            else if (m.HasProperty("_Color")) m.SetColor("_Color", m.GetColor("_Color") * tint);
            return tintCache[(src, tint)] = m;
        }

        // ---------------- 로비 마을 광장 (Quaternius Medieval Village Pack) ----------------
        /// <summary>
        /// 로비 평지를 둘러싼 작은 중세 마을. 건물은 반경 16~21m에 광장을 바라보게,
        /// 모닥불·우물·장터는 반경 5~9m 광장에 둔다. 파일이 없으면 아무것도 만들지 않는다.
        /// </summary>
        void BuildVillage(System.Func<float> R)
        {
            var a = MegatonAssets.I;
            if (!a) return;

            // 건물: 원형으로 고르게, 광장을 바라보게
            var buildings = a.villageBuildings;
            if (buildings != null && buildings.Length > 0)
            {
                int n = Mathf.Max(8, buildings.Length);
                for (int i = 0; i < n; i++)
                {
                    var prefab = buildings[i % buildings.Length];
                    float ang = i * 360f / n + (R() - 0.5f) * 10f;
                    float r = 16f + R() * 5f;
                    var pos = Quaternion.Euler(0, ang, 0) * new Vector3(0, 0, r);
                    float h = prefab.name.StartsWith("Bell_Tower") ? 12f : prefab.name.StartsWith("Mill") ? 11f :
                              prefab.name.StartsWith("Inn") ? 7.5f : prefab.name.StartsWith("Stable") ? 5f : 6.5f;
                    // 정면이 광장 쪽을 향하도록 (모델 앞방향 +Z 기준)
                    float yaw = ang + 180f;
                    Place(prefab, pos, h, yaw, null);
                }
            }

            // 광장 소품
            void Prop(GameObject p, float ang, float r, float size, bool longest = true)
            {
                if (!p) return;
                var pos = Quaternion.Euler(0, ang, 0) * new Vector3(0, 0, r);
                Place(p, pos, size, ang + 180f + (R() - 0.5f) * 30f, null, true, longest);
            }
            if (a.bonfire)
            {
                Prop(a.bonfire, 180f, 6f, 1.4f);
                // 모닥불 불빛과 불티
                var fire = new GameObject("BonfireLight");
                fire.transform.SetParent(world, false);
                fire.transform.position = Quaternion.Euler(0, 180f, 0) * new Vector3(0, 0, 6f) + Vector3.up * 0.8f;
                var l = fire.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(1f, 0.6f, 0.25f); l.range = 9f; l.intensity = 2.2f; l.shadows = LightShadows.None;
                fire.AddComponent<FireFlicker>();
            }
            Prop(a.well, 135f, 8f, 2.2f);
            if (a.marketStands != null)
                for (int i = 0; i < a.marketStands.Length; i++) Prop(a.marketStands[i], i == 0 ? 220f : 250f, 8.5f, 2.6f);
            if (a.villageProps != null && a.villageProps.Length > 0)
            {
                // 벤치는 모닥불 둘레, 통·상자·수레·건초는 장터와 건물 앞에 흩어 놓기
                for (int i = 0; i < 14; i++)
                {
                    var p = a.villageProps[i % a.villageProps.Length];
                    bool bench = p.name.StartsWith("Bench");
                    float ang = bench ? 180f + (i % 2 == 0 ? -25f : 25f) : 100f + R() * 200f;
                    float r = bench ? 4.3f : 9.5f + R() * 4f;
                    float size = bench ? 1.6f : p.name.StartsWith("Cart") ? 2.4f : p.name.StartsWith("Hay") ? 1.3f : 0.9f;
                    Prop(p, ang, r, size);
                }
            }
            if (a.fence)
                for (int i = 0; i < 10; i++) Prop(a.fence, 120f + i * 12f, 13.5f, 2.2f);
            if (a.villageRocks != null && a.villageRocks.Length > 0)
                for (int i = 0; i < 10; i++) Prop(a.villageRocks[i % a.villageRocks.Length], R() * 360f, 11f + R() * 3f, 0.6f + R() * 0.8f);
        }

        // ---------------- 원경 ----------------
        void BuildBackdrop(ArenaTheme theme, Def d, System.Func<float> R)
        {
            for (int i = 0; i < 18; i++)
            {
                float ang = i * 20f + R() * 10f;
                float h = 20f + R() * 30f;
                var pos = Quaternion.Euler(0, ang, 0) * new Vector3(0, 0, 110f + R() * 30f);
                Color c = theme switch
                {
                    ArenaTheme.Forest => new Color(0.15f, 0.2f, 0.18f),
                    ArenaTheme.Snow => new Color(0.82f, 0.87f, 0.94f),
                    ArenaTheme.Volcano => new Color(0.07f, 0.04f, 0.04f),
                    _ => new Color(0.05f, 0.04f, 0.1f),
                };
                var m = Part(PrimitiveType.Cube, pos + Vector3.up * (h * 0.3f - 8f), new Vector3(30f, h, 30f), Mats.Unlit(c));
                m.transform.rotation = Quaternion.Euler(0, ang, 45f);
                m.shadowCastingMode = ShadowCastingMode.Off;
                if (theme == ArenaTheme.Volcano && i % 4 == 0)
                {
                    // 분화구 불빛
                    var top = Part(PrimitiveType.Sphere, pos + Vector3.up * (h * 0.3f - 8f + h * 0.7f), Vector3.one * 6f, Mats.Glow(new Color(1f, 0.35f, 0.05f), 3f));
                    top.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        void BuildMoon()
        {
            var moon = Part(PrimitiveType.Sphere, Quaternion.Euler(-28f, 150f, 0) * new Vector3(0, 0, 160f), Vector3.one * 18f, Mats.Unlit(new Color(0.85f, 0.85f, 1f)));
            moon.shadowCastingMode = ShadowCastingMode.Off;
            var halo = Part(PrimitiveType.Quad, moon.transform.position * 0.98f, Vector3.one * 60f, Mats.Additive(new Color(0.5f, 0.5f, 1f, 0.35f)));
            halo.gameObject.AddComponent<Billboard>();
        }

        void BuildStars()
        {
            var stars = new GameObject("Stars").AddComponent<ParticleSystem>();
            stars.transform.SetParent(world, false);
            var sm = stars.main; sm.loop = false; sm.playOnAwake = false; sm.maxParticles = 600; sm.startLifetime = 1e6f; sm.startSpeed = 0;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            var se = stars.emission; se.enabled = false;
            var ss = stars.shape; ss.enabled = false;
            var sr = stars.GetComponent<ParticleSystemRenderer>();
            sr.sharedMaterial = Mats.Additive(Color.white);
            sr.maxParticleSize = 0.02f;
            stars.Play();
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < 600; i++)
            {
                var dd = Random.onUnitSphere; dd.y = Mathf.Abs(dd.y) * 0.9f + 0.1f;
                ep.position = dd.normalized * 180f;
                ep.startSize = 0.4f + Random.value * 0.9f;
                ep.startColor = Color.Lerp(new Color(0.7f, 0.7f, 1f), new Color(1f, 0.8f, 0.9f), Random.value);
                stars.Emit(ep, 1);
            }
        }

        /// <summary>테마별 공중 입자: 불씨 / 반딧불 / 눈 / 화산재.</summary>
        void BuildAmbientParticles(Def d)
        {
            ambientFx = new GameObject("AmbientFx").AddComponent<ParticleSystem>();
            ambientFx.transform.SetParent(world, false);
            var em = ambientFx.main;
            em.loop = true;
            em.simulationSpace = ParticleSystemSimulationSpace.World;
            em.maxParticles = 1200;
            var ee = ambientFx.emission;
            var esh = ambientFx.shape;
            esh.shapeType = ParticleSystemShapeType.Circle;
            esh.rotation = new Vector3(-90f, 0, 0);
            var ecol = ambientFx.colorOverLifetime; ecol.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            ecol.color = g;
            switch (d.particles)
            {
                case 1: // 반딧불
                    em.startLifetime = 6f; em.startSpeed = 0.15f; em.startSize = 0.06f; em.gravityModifier = -0.002f;
                    em.startColor = new ParticleSystem.MinMaxGradient(new Color(0.8f, 1f, 0.3f), new Color(1f, 0.9f, 0.4f));
                    ee.rateOverTime = 30f; esh.radius = 20f; ambientFx.transform.localPosition = Vector3.up * 1f;
                    var noise = ambientFx.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 0.3f;
                    break;
                case 2: // 눈
                    em.startLifetime = 9f; em.startSpeed = 0f; em.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f); em.gravityModifier = 0.03f;
                    em.startColor = new Color(1f, 1f, 1f, 0.9f);
                    ee.rateOverTime = 260f; esh.radius = 28f; ambientFx.transform.localPosition = Vector3.up * 14f;
                    var vel = ambientFx.velocityOverLifetime; vel.enabled = true; vel.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.6f); vel.y = new ParticleSystem.MinMaxCurve(-1.2f, -0.8f); vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
                    break;
                case 3: // 화산재와 불티
                    em.startLifetime = 8f; em.startSpeed = 0.6f; em.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f); em.gravityModifier = -0.02f;
                    em.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.45f, 0.1f), new Color(1f, 0.15f, 0.05f));
                    ee.rateOverTime = 90f; esh.radius = 26f;
                    break;
                default: // 불씨
                    em.startLifetime = 9f; em.startSpeed = 0.25f; em.startSize = 0.05f; em.gravityModifier = -0.01f;
                    em.startColor = new ParticleSystem.MinMaxGradient(d.runeA, d.runeB);
                    ee.rateOverTime = 35f; esh.radius = 22f;
                    break;
            }
            var er = ambientFx.GetComponent<ParticleSystemRenderer>();
            er.sharedMaterial = Mats.Additive(Color.white);
            ambientFx.Play();
        }

        void BuildPostFx(Def d)
        {
            var vgo = new GameObject("PostFX");
            vgo.transform.SetParent(world, false);
            var volume = vgo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(d.bloom);
            bloom.threshold.Override(0.95f);
            bloom.scatter.Override(0.65f);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.25f);
            ca.saturation.Override(10f);
            volume.sharedProfile = profile;
        }

        void RingOf(float radius, float width, Color c, float intensity)
        {
            int segs = Mathf.Clamp((int)(radius * 10f), 24, 160);
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * Mathf.PI * 2f / segs;
                float len = 2f * Mathf.PI * radius / segs * 1.02f;
                var pos = new Vector3(Mathf.Sin(a0), 0, Mathf.Cos(a0)) * radius + Vector3.up * 0.006f;
                var seg = Part(PrimitiveType.Cube, pos, new Vector3(len, 0.012f, width), Mats.Glow(c, intensity));
                seg.transform.rotation = Quaternion.Euler(0, a0 * Mathf.Rad2Deg + 90f, 0);
                seg.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        MeshRenderer Part(PrimitiveType t, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(t);
            var col = go.GetComponent<Collider>();
            // 바닥만 썬더 레이캐스트용 콜라이더 유지
            if (!(t == PrimitiveType.Cylinder && scale.x > 40f && pos.y > -1f)) Destroy(col);
            go.transform.SetParent(world, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            return r;
        }

        public void ApplyQuality(bool high)
        {
            if (sun) sun.shadows = high ? LightShadows.Soft : LightShadows.None;
            if (bloom) bloom.active = high;
            if (ambientFx)
            {
                var e = ambientFx.emission;
                float baseRate = Theme == ArenaTheme.Snow ? 260f : Theme == ArenaTheme.Volcano ? 90f : Theme == ArenaTheme.Forest ? 30f : 35f;
                e.rateOverTime = high ? baseRate : baseRate * 0.35f;
            }
        }
    }

    /// <summary>용암 웅덩이가 천천히 일렁이며 밝아졌다 어두워지고, 가끔 불티를 튀긴다.</summary>
    public class LavaPulse : MonoBehaviour
    {
        Material mat;
        Color baseEmission;
        float phase, sparkT;
        void Start()
        {
            var r = GetComponent<Renderer>();
            mat = r ? r.sharedMaterial : null;
            if (mat && mat.HasProperty("_EmissionColor")) baseEmission = mat.GetColor("_EmissionColor");
            phase = Random.value * 10f;
        }
        void Update()
        {
            // 공유 머티리얼이므로 모든 웅덩이가 같은 리듬으로 일렁임 (값은 시간 기준이라 여러 번 써도 같음)
            if (mat) mat.SetColor("_EmissionColor", baseEmission * (0.85f + 0.2f * Mathf.Sin(Time.time * 1.7f)));
            sparkT -= Time.deltaTime;
            if (sparkT <= 0f)
            {
                sparkT = 0.6f + Random.value * 1.4f;
                var s = transform.localScale;
                var p = transform.position + new Vector3((Random.value - 0.5f) * s.x * 0.8f, 0.1f, (Random.value - 0.5f) * s.z * 0.8f);
                Fx.Spray(p, Vector3.up, new Color(1f, 0.5f, 0.1f), 4, 2.5f, 0.35f, 0.07f, 0.8f);
            }
        }
    }

    /// <summary>모닥불 불빛 일렁임 + 불티.</summary>
    public class FireFlicker : MonoBehaviour
    {
        Light l; float baseI, sparkT;
        void Start() { l = GetComponent<Light>(); baseI = l ? l.intensity : 1f; }
        void Update()
        {
            if (l) l.intensity = baseI * (0.8f + 0.25f * Mathf.PerlinNoise(Time.time * 6f, 0.3f));
            sparkT -= Time.deltaTime;
            if (sparkT <= 0f)
            {
                sparkT = 0.15f + Random.value * 0.25f;
                Fx.Spray(transform.position, Vector3.up, new Color(1f, 0.55f, 0.15f), 2, 1.5f, 0.3f, 0.04f, 1f);
            }
        }
    }

    public class Bob : MonoBehaviour
    {
        public float amp = 0.3f;
        Vector3 start; float phase;
        void Start() { start = transform.position; phase = Random.value * 10f; }
        void Update() => transform.position = start + Vector3.up * Mathf.Sin(Time.time * 0.6f + phase) * amp;
    }
}
