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
                    runeA = new Color(0.5f, 1f, 0.45f), runeB = new Color(1f, 0.85f, 0.35f), particles = 1, bloom = 0.6f,
                };
                case ArenaTheme.Volcano: return new Def
                {
                    bg = new Color(0.3f, 0.11f, 0.07f), fog = new Color(0.32f, 0.13f, 0.08f), fogDensity = 0.02f,
                    ambSky = new Color(0.7f, 0.42f, 0.35f), ambEq = new Color(0.55f, 0.3f, 0.2f), ambGround = new Color(0.6f, 0.25f, 0.08f),
                    sunColor = new Color(1f, 0.7f, 0.5f), sunIntensity = 1.3f, sunEuler = new Vector3(40f, 160f, 0f),
                    floor = new Color(0.2f, 0.15f, 0.13f), platform = new Color(0.28f, 0.2f, 0.16f),
                    runeA = new Color(1f, 0.4f, 0.08f), runeB = new Color(1f, 0.2f, 0.05f), particles = 3, lava = true, bloom = 0.9f,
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
                    // 맑은 낮 마을 광장: 파란 하늘·흰 구름, 높이 뜬 햇살, 풀빛 땅
                    bg = new Color(0.5f, 0.72f, 0.95f), fog = new Color(0.72f, 0.84f, 0.95f), fogDensity = 0.008f,
                    ambSky = new Color(0.72f, 0.84f, 1f), ambEq = new Color(0.62f, 0.66f, 0.62f), ambGround = new Color(0.34f, 0.33f, 0.28f),
                    sunColor = new Color(1f, 0.96f, 0.86f), sunIntensity = 1.6f, sunEuler = new Vector3(52f, -40f, 0f),
                    floor = new Color(0.36f, 0.5f, 0.27f), platform = new Color(0.6f, 0.56f, 0.5f),
                    runeA = new Color(0.45f, 0.37f, 0.9f), runeB = new Color(0.91f, 0.24f, 0.48f),
                    stars = false, moon = false, particles = 0, bloom = 0.6f,
                };
                default: return new Def
                {
                    // 달빛 아래 돌 유적: 푸른 달빛 + 화톳불의 따뜻한 빛 (네온 대신 자연광 대비)
                    bg = new Color(0.07f, 0.09f, 0.16f), fog = new Color(0.11f, 0.14f, 0.22f), fogDensity = 0.016f,
                    ambSky = new Color(0.45f, 0.52f, 0.72f), ambEq = new Color(0.3f, 0.32f, 0.4f), ambGround = new Color(0.12f, 0.12f, 0.13f),
                    sunColor = new Color(0.75f, 0.84f, 1f), sunIntensity = 1.15f, sunEuler = new Vector3(38f, 150f, 0f),
                    floor = new Color(0.17f, 0.2f, 0.16f), platform = new Color(0.36f, 0.35f, 0.33f),
                    runeA = new Color(0.6f, 0.75f, 1f), runeB = new Color(1f, 0.72f, 0.4f),
                    stars = true, moon = true, pillars = true, particles = 0, bloom = 0.7f,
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
                // 바닥 틈 사이로 보이는 용암 균열: 가늘고 지그재그로 꺾이며 가지가 갈라지는 붉은 주황 선
                var crackMat = Mats.Glow(new Color(1f, 0.28f, 0.04f), 1.3f);
                for (int i = 0; i < 22; i++)
                {
                    var start = Quaternion.Euler(0, R() * 360f, 0) * new Vector3(0, 0, 7f + R() * 15f);
                    float heading = R() * 360f;
                    Crack(start, heading, 5 + (int)(R() * 4f), 0.07f, crackMat, R, 2);
                }
            }
            else
            {
                Part(PrimitiveType.Cylinder, new Vector3(0, -0.5f, 0), new Vector3(300f, 0.5f, 300f), Mats.Lit(d.floor, theme == ArenaTheme.Snow ? 0.55f : 0.3f)).gameObject.name = "Floor";
            }
            Part(PrimitiveType.Cylinder, new Vector3(0, -0.02f, 0), new Vector3(3.2f, 0.03f, 3.2f), Mats.Lit(d.platform, 0.6f, 0.3f));

            // 바닥 고리 (거리감 단서. 테마 색). 로비는 내 자리 고리 하나만 둔 평지
            // 얇고 은은하게: 거리감만 주고 눈에 거슬리지 않도록 폭·밝기를 낮춤
            // 내 자리 고리만 은은히 빛나고, 나머지는 바닥에 새긴 돌 선처럼 (빛나지 않음)
            RingOf(1.5f, 0.03f, d.runeA, 0.8f);
            if (theme != ArenaTheme.Lobby)
            {
                var carved = Color.Lerp(d.floor, d.platform, 0.75f);
                RingOf(6f, 0.05f, carved, 0f);
                RingOf(12f, 0.06f, carved, 0f);
                RingOf(24.5f, 0.09f, carved, 0f);
            }
            if (d.pillars) BuildPillars(d, R);
            if (theme == ArenaTheme.Lobby) { BuildVillage(R); BuildClouds(R); }
            BuildNatureProps(theme, R);
            BuildBackdrop(theme, d, R);
            if (d.stars) BuildStars();
            if (d.moon) BuildMoon();
            BuildAmbientParticles(d);
            BuildPostFx(d);
        }

        // ---------------- 밤하늘 제단 고유 ----------------
        /// <summary>
        /// 달빛 아래 돌 유적: 둥글게 선 선돌(일부는 상인방을 얹거나 쓰러짐), 화톳불 4개,
        /// 둘레의 고목·소나무·이끼 바위 (Quaternius Nature Pack). 네온 장식 없이 달빛과 불빛만으로 분위기를 낸다.
        /// </summary>
        void BuildPillars(Def d, System.Func<float> R)
        {
            var stoneMats = new[]
            {
                Mats.Lit(new Color(0.42f, 0.42f, 0.44f), 0.08f),
                Mats.Lit(new Color(0.36f, 0.37f, 0.36f), 0.08f),
                Mats.Lit(new Color(0.47f, 0.45f, 0.42f), 0.08f),
            };
            const int stones = 16;
            float[] heights = new float[stones];
            for (int i = 0; i < stones; i++)
            {
                float ang = i * 360f / stones + (R() - 0.5f) * 6f;
                var rot = Quaternion.Euler(0, ang, 0);
                var pos = rot * new Vector3(0, 0, 27f + (R() - 0.5f) * 1.2f);
                var mat = stoneMats[(int)(R() * stoneMats.Length) % stoneMats.Length];
                bool fallen = i == 5 || i == 12;
                if (fallen)
                {
                    // 쓰러져 반쯤 묻힌 선돌
                    var f = Part(PrimitiveType.Cube, pos + Vector3.up * 0.3f, new Vector3(1.3f, 0.8f, 4.5f), mat);
                    f.transform.rotation = rot * Quaternion.Euler(0, 70f + R() * 40f, (R() - 0.5f) * 10f);
                    heights[i] = -1f;
                    continue;
                }
                float h = 3.8f + R() * 2.6f;
                heights[i] = h;
                var s = Part(PrimitiveType.Cube, pos + Vector3.up * (h * 0.5f - 0.3f), new Vector3(1.4f + R() * 0.4f, h, 0.85f), mat);
                s.transform.rotation = rot * Quaternion.Euler((R() - 0.5f) * 7f, 0, (R() - 0.5f) * 7f);
            }
            // 이웃한 두 선돌 위에 상인방 (스톤헨지처럼)
            for (int i = 0; i < stones; i += 4)
            {
                int j = (i + 1) % stones;
                if (heights[i] < 0 || heights[j] < 0) continue;
                float top = Mathf.Min(heights[i], heights[j]) - 0.3f;
                float a0 = i * 360f / stones, a1 = j * 360f / stones;
                var p0 = Quaternion.Euler(0, a0, 0) * new Vector3(0, 0, 27f);
                var p1 = Quaternion.Euler(0, a1, 0) * new Vector3(0, 0, 27f);
                var lintel = Part(PrimitiveType.Cube, (p0 + p1) * 0.5f + Vector3.up * (top + 0.35f), new Vector3(0.9f, 0.7f, Vector3.Distance(p0, p1) + 1.6f), stoneMats[0]);
                lintel.transform.rotation = Quaternion.LookRotation(p1 - p0) * Quaternion.Euler(0, 0, (R() - 0.5f) * 4f);
            }

            var a = MegatonAssets.I;
            // 화톳불 4개 (따뜻한 빛 웅덩이 → 차가운 달빛과 대비)
            for (int i = 0; i < 4; i++)
            {
                var pos = Quaternion.Euler(0, 45f + i * 90f, 0) * new Vector3(0, 0, 20f);
                if (a && a.bonfire) Place(a.bonfire, pos, 1.3f, R() * 360f, null, true, true);
                else Part(PrimitiveType.Cylinder, pos + Vector3.up * 0.25f, new Vector3(1.2f, 0.25f, 1.2f), stoneMats[1]);
                var fire = new GameObject("RuinFire");
                fire.transform.SetParent(world, false);
                fire.transform.position = pos + Vector3.up * 0.9f;
                var l = fire.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(1f, 0.6f, 0.28f); l.range = 10f; l.intensity = 2.4f; l.shadows = LightShadows.None;
                fire.AddComponent<FireFlicker>();
            }

            if (!a) return;
            var moonTint = new Color(0.78f, 0.84f, 0.95f);   // 달빛에 살짝 푸르게
            // 둘레 숲: 고목과 소나무 (적이 나오는 반경을 가리지 않게 31m 밖)
            var pines = a.forestTrees == null ? new GameObject[0] : System.Array.FindAll(a.forestTrees, g => g && g.name.StartsWith("PineTree"));
            for (int i = 0; i < 70; i++)
            {
                bool dead = R() < 0.4f || pines.Length == 0;
                var arr = dead ? a.volcanoTrees : pines;
                if (arr == null || arr.Length == 0) continue;
                float ang = R() * 360f;
                var pos = Quaternion.Euler(0, ang, 0) * new Vector3(0, 0, 31f + Mathf.Pow(R(), 0.7f) * 26f);
                Place(arr[(int)(R() * arr.Length) % arr.Length], pos, dead ? 5f + R() * 3f : 6f + R() * 5f, R() * 360f, moonTint);
            }
            // 선돌 밑동과 경기장 둘레의 바위
            var rocks = new System.Collections.Generic.List<GameObject>();
            if (a.volcanoRocks != null) rocks.AddRange(a.volcanoRocks);
            if (a.forestSmall != null) rocks.AddRange(System.Array.FindAll(a.forestSmall, g => g && g.name.StartsWith("Rock_Moss")));
            for (int i = 0; i < 40 && rocks.Count > 0; i++)
            {
                float ang = R() * 360f;
                float r = i < 16 ? 27f + (R() - 0.5f) * 3f : 18f + R() * 11f;
                Place(rocks[(int)(R() * rocks.Count) % rocks.Count], Quaternion.Euler(0, ang, 0) * new Vector3(0, 0, r), 0.7f + R() * 1.5f, R() * 360f, moonTint, true, true);
            }
            // 경기장 안 풀포기 (시야를 가리지 않는 높이)
            if (a.forestSmall != null)
            {
                var grass = System.Array.FindAll(a.forestSmall, g => g && g.name.StartsWith("Grass"));
                for (int i = 0; i < 50 && grass.Length > 0; i++)
                {
                    float ang = R() * 360f;
                    Place(grass[(int)(R() * grass.Length) % grass.Length], Quaternion.Euler(0, ang, 0) * new Vector3(0, 0, 2.5f + R() * 13f), 0.3f + R() * 0.25f, R() * 360f, new Color(0.66f, 0.72f, 0.8f), false, true);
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
            // 모델 파일 자체의 회전(블렌더 Z-위 → 유니티 Y-위 보정 -90°X 등)은 유지하고 방향(yaw)만 더한다.
            // (예전에는 이 보정을 덮어써서 마을 건물이 옆으로 누워 판자처럼 보였음)
            go.transform.rotation = Quaternion.Euler(0, yaw, 0) * prefab.transform.localRotation;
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
                Prop(a.bonfire, Lobby.BonfireYaw, Lobby.BonfireDist, 1.4f);
                // 모닥불 불빛과 불티
                var fire = new GameObject("BonfireLight");
                fire.transform.SetParent(world, false);
                fire.transform.position = Quaternion.Euler(0, Lobby.BonfireYaw, 0) * new Vector3(0, 0, Lobby.BonfireDist) + Vector3.up * 0.8f;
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
            // 먼 산: 로우폴리 바위 모델을 크게 키워 둘러 세움 (안개에 묻혀 산맥처럼 보이게)
            var a = MegatonAssets.I;
            GameObject[] peaks = null;
            if (a)
            {
                if (theme == ArenaTheme.Snow && a.snowSmall != null) peaks = System.Array.FindAll(a.snowSmall, g => g && g.name.StartsWith("Rock_Snow"));
                else if (theme == ArenaTheme.Forest && a.forestSmall != null) peaks = System.Array.FindAll(a.forestSmall, g => g && g.name.StartsWith("Rock_Moss"));
                if ((peaks == null || peaks.Length == 0) && a.volcanoRocks != null) peaks = a.volcanoRocks;
            }
            if (peaks != null && peaks.Length > 0)
            {
                Color tint = theme switch
                {
                    ArenaTheme.Forest => new Color(0.55f, 0.65f, 0.6f),
                    ArenaTheme.Snow => new Color(0.95f, 0.97f, 1f),
                    ArenaTheme.Volcano => new Color(0.32f, 0.22f, 0.2f),
                    ArenaTheme.Lobby => new Color(0.6f, 0.72f, 0.62f),   // 푸르스름한 먼 언덕
                    _ => new Color(0.4f, 0.45f, 0.6f),
                };
                for (int i = 0; i < 26; i++)
                {
                    float ang = i * (360f / 26f) + R() * 8f;
                    var pos = Quaternion.Euler(0, ang, 0) * new Vector3(0, 0, 150f + R() * 40f) + Vector3.down * 6f;
                    Place(peaks[(int)(R() * peaks.Length) % peaks.Length], pos, 40f + R() * 25f, R() * 360f, tint, false, true);
                }
                return;
            }
            // (에셋이 없을 때만) 단순한 산 모양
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

        /// <summary>로우폴리 뭉게구름: 납작한 공 여러 개를 겹친 덩어리가 하늘을 천천히 흘러간다.</summary>
        void BuildClouds(System.Func<float> R)
        {
            var white = Mats.Lit(new Color(1f, 1f, 1f), 0.05f);
            var shade = Mats.Lit(new Color(0.86f, 0.9f, 0.97f), 0.05f);
            for (int c = 0; c < 14; c++)
            {
                var root = new GameObject("Cloud").transform;
                root.SetParent(world, false);
                root.position = Quaternion.Euler(0, R() * 360f, 0) * new Vector3(0, 0, 70f + R() * 60f) + Vector3.up * (38f + R() * 18f);
                root.rotation = Quaternion.Euler(0, R() * 360f, 0);
                float s = 5f + R() * 5f;
                int puffs = 4 + (int)(R() * 4f);
                for (int i = 0; i < puffs; i++)
                {
                    var p = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(p.GetComponent<Collider>());
                    p.transform.SetParent(root, false);
                    float x = (i - puffs * 0.5f) * s * 0.55f;
                    float big = 1f - Mathf.Abs(i - puffs * 0.5f) / puffs;   // 가운데가 높고 큼
                    p.transform.localPosition = new Vector3(x, big * s * 0.35f, (R() - 0.5f) * s * 0.5f);
                    p.transform.localScale = new Vector3(s * (0.9f + big), s * (0.5f + big * 0.5f), s * (0.8f + big * 0.6f));
                    var mr = p.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = i % 3 == 0 ? shade : white;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
                root.gameObject.AddComponent<Drift>().speed = 0.4f + R() * 0.5f;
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
            // 아주 밝은 것(기술·불빛)만 은은하게 번지도록
            bloom.threshold.Override(1.05f);
            bloom.scatter.Override(0.55f);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.25f);
            ca.saturation.Override(0f);
            volume.sharedProfile = profile;
        }

        /// <summary>
        /// 지그재그 균열 한 줄기. 마디마다 방향이 ±35° 꺾이고 끝으로 갈수록 가늘어지며,
        /// 가끔 옆으로 가는 가지가 갈라진다 (depth = 남은 가지 단계).
        /// </summary>
        void Crack(Vector3 start, float heading, int segments, float width, Material mat, System.Func<float> R, int depth)
        {
            var p = start;
            for (int s = 0; s < segments; s++)
            {
                heading += (R() - 0.5f) * 70f;
                float len = 0.35f + R() * 0.7f;
                var dir = Quaternion.Euler(0, heading, 0) * Vector3.forward;
                var next = p + dir * len;
                float w = Mathf.Lerp(width, width * 0.35f, s / (float)segments);
                // 마디끼리 살짝 겹치게 길이를 늘려 틈 없이 이어지게
                var seg = Part(PrimitiveType.Cube, (p + next) * 0.5f + Vector3.up * 0.004f, new Vector3(w, 0.008f, len + w), mat);
                seg.transform.rotation = Quaternion.LookRotation(dir);
                seg.shadowCastingMode = ShadowCastingMode.Off;
                if (depth > 0 && s > 0 && R() < 0.22f)
                    Crack(next, heading + (R() < 0.5f ? -1f : 1f) * (35f + R() * 30f), 2 + (int)(R() * 3f), w * 0.75f, mat, R, depth - 1);
                p = next;
            }
        }

        void RingOf(float radius, float width, Color c, float intensity)
        {
            int segs = Mathf.Clamp((int)(radius * 10f), 24, 160);
            // intensity 0 → 빛나지 않는 돌 선 (조명을 받음)
            var mat = intensity > 0f ? Mats.Glow(c, intensity) : Mats.Lit(c, 0.2f);
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * Mathf.PI * 2f / segs;
                float len = 2f * Mathf.PI * radius / segs * 1.02f;
                var pos = new Vector3(Mathf.Sin(a0), 0, Mathf.Cos(a0)) * radius + Vector3.up * 0.006f;
                var seg = Part(PrimitiveType.Cube, pos, new Vector3(len, 0.012f, width), mat);
                // 조각의 긴 변(X)이 원의 접선 방향을 향하게 → 조각들이 이어져 매끈한 고리가 됨
                // (예전에는 +90°가 더해져 조각이 바깥쪽을 향해 점선처럼 보였음)
                seg.transform.rotation = Quaternion.Euler(0, a0 * Mathf.Rad2Deg, 0);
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

    /// <summary>구름이 경기장 중심을 축으로 아주 천천히 돈다 (도/초).</summary>
    public class Drift : MonoBehaviour
    {
        public float speed = 0.5f;
        void Update() => transform.RotateAround(Vector3.zero, Vector3.up, speed * Time.deltaTime);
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
