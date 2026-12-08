using System;
using System.Collections.Generic;
using UnityEngine;

namespace Megaton
{
    /// <summary>NPC 가 플레이어 쪽으로 천천히 몸을 돌린다 (가까이 보거나 지나갈 때 살아 있는 느낌).</summary>
    public class NpcLook : MonoBehaviour
    {
        void Update()
        {
            var gm = GameManager.Instance;
            if (!gm) return;
            var to = gm.head.position - transform.position; to.y = 0f;
            if (to.sqrMagnitude < 1e-4f) return;
            var target = Quaternion.LookRotation(to);
            // 정면에서 40° 넘게 벗어났을 때만 천천히 돌아봄
            if (Quaternion.Angle(transform.rotation, target) > 40f || turning)
            {
                turning = Quaternion.Angle(transform.rotation, target) > 2f;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, target, 60f * Time.deltaTime);
            }
        }
        bool turning;
        void Start()
        {
            var gm = GameManager.Instance;
            if (!gm) return;
            var to = gm.head.position - transform.position; to.y = 0f;
            if (to.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(to);
        }
    }

    /// <summary>
    /// 포털 안 미리보기 사진을 아주 천천히 확대·축소해 창 너머 풍경이 살아 있는 느낌을 준다
    /// (가장자리가 투명한 둥근 사진이라 사진 대신 판을 같이 키웠다 줄였다 한다).
    /// </summary>
    public class PreviewDrift : MonoBehaviour
    {
        Vector3 baseScale; float phase;
        public void Init(Material m) { baseScale = transform.localScale; phase = UnityEngine.Random.value * 6f; }
        void Update()
        {
            float s = 1f + 0.015f * Mathf.Sin(Time.unscaledTime * 0.5f + phase);
            transform.localScale = baseScale * s;
        }
    }

    /// <summary>포털 충돌체 (PC 화면에서 마우스로 클릭할 때 사용).</summary>
    public class LobbyPortalHit : MonoBehaviour
    {
        public Lobby lobby;
        public int index;
    }

    /// <summary>
    /// 시작 로비. 평지에 서면 손 닿는 거리에 포털 5개(튜토리얼 + 맵 4종)가 반원으로 떠 있고,
    /// 손을 포털 안에 잠깐 넣고 있으면 충전되며 입장한다. 오른쪽 안내판에서 기록·설정·종료.
    /// </summary>
    public class Lobby : MonoBehaviour
    {
        public const float ChargeTime = 0.45f;   // 손을 넣고 있어야 하는 시간
        /// <summary>마을 광장 모닥불의 방향(월드 각도)과 거리 — ArenaBuilder.BuildVillage 와 같은 값.</summary>
        public const float BonfireYaw = 180f, BonfireDist = 6f;
        /// <summary>주민 NPC 위치: 모닥불 방향에서 왼쪽으로 몇 도 (시작 화면 안, 포털 반대편).</summary>
        public const float NpcAngle = -32f;
        const float PortalDiameter = 0.2f;   // 포털 모양을 만드는 기준 크기 (테두리·사진·이름표가 이 값에 맞춰져 있음)
        const float PortalScale = 2.3f;      // 실제로 보이는 크기 배율 → 지름 약 46cm

        class Portal
        {
            public Transform root, ring, core;
            public Material ringMat, coreMat;
            public Color color;
            public Action enter;
            public float charge, sparkT;
        }

        readonly List<Portal> portals = new List<Portal>();
        Transform content;
        bool entering;
        public bool Active { get; private set; }
        public int PortalCount => portals.Count;
        static Texture2D ringTex;

        GameManager GM => GameManager.Instance;

        public static Lobby Create(Transform parent)
        {
            var go = new GameObject("Lobby");
            go.transform.SetParent(parent, false);
            return go.AddComponent<Lobby>();
        }

        // ---------------- 열기/닫기 ----------------
        public void Show()
        {
            Hide();
            Active = true;
            entering = false;
            content = new GameObject("LobbyContent").transform;
            content.SetParent(transform, false);

            var head = GM.head;
            bool xr = GM.rig.XRActive;
            float yaw = head.rotation.eulerAngles.y;
            var basis = Quaternion.Euler(0f, yaw, 0f);
            var headFlat = new Vector3(head.position.x, 0f, head.position.z);
            float reach = xr ? 0.7f : 1.3f;                         // 손 닿는 거리 (커진 포털끼리 겹치지 않게, PC는 조금 더 멀리)
            float chestY = head.position.y - (xr ? 0.3f : 0.12f);

            // 포털: 튜토리얼 + 맵 4종 (왼쪽 → 오른쪽)
            var defs = new List<(string label, Color color, Action enter, bool isNew)>
            {
                (Loc.Get("tutorial"), UiTheme.PrimaryIcon, () => GM.StartTutorial(), !SaveSystem.Data.tutorialDone),
                (ArenaBuilder.ThemeName(ArenaTheme.Night), new Color(0.55f, 0.45f, 1f), () => GM.EnterMap(ArenaTheme.Night), false),
                (ArenaBuilder.ThemeName(ArenaTheme.Forest), new Color(0.45f, 0.95f, 0.45f), () => GM.EnterMap(ArenaTheme.Forest), false),
                (ArenaBuilder.ThemeName(ArenaTheme.Volcano), new Color(1f, 0.45f, 0.1f), () => GM.EnterMap(ArenaTheme.Volcano), false),
                (ArenaBuilder.ThemeName(ArenaTheme.Snow), new Color(0.6f, 0.9f, 1f), () => GM.EnterMap(ArenaTheme.Snow), false),
            };
            // 포털은 표지판(모닥불 쪽) 반대편에 반원으로 → 시작하면 표지판을 보고, 뒤로 돌면 포털
            float step = xr ? 46f : 34f;   // VR은 손 닿는 거리라 각도를 넓혀 간격 확보, PC는 멀리 있어 좁혀도 안 겹침
            var portalBasis = Quaternion.Euler(0f, BonfireYaw + 180f, 0f);
            for (int i = 0; i < defs.Count; i++)
            {
                float ang = (i - (defs.Count - 1) * 0.5f) * step;
                var pos = headFlat + portalBasis * (Quaternion.Euler(0f, ang, 0f) * Vector3.forward) * reach;
                pos.y = chestY;
                portals.Add(MakePortal(i, pos, defs[i].label, defs[i].color, defs[i].enter, defs[i].isNew));
            }

            // 제목 표지판: 모닥불 바로 뒤 광장에 땅에 박아 세움. 간판 높이는 포털과 비슷한 가슴 높이
            const float signScale = 1.35f;
            var titlePos = Quaternion.Euler(0f, BonfireYaw, 0f) * new Vector3(0f, 0f, BonfireDist + 2.4f);
            titlePos.y = chestY + 0.15f * signScale;   // 판자 가운데(제목과 부제 사이)가 포털 높이에 오도록
            var title = new GameObject("LobbyTitle").transform;
            title.SetParent(content, false);
            title.position = titlePos;
            title.localScale = Vector3.one * signScale;
            // 위아래로 기울이지 않고 똑바로 세워 나를 바라보게
            var faceDir = titlePos - head.position; faceDir.y = 0f;
            title.rotation = Quaternion.LookRotation(faceDir.sqrMagnitude > 1e-4f ? faceDir : basis * Vector3.forward);
            BuildTitleSign(title);

            SpawnNpc(headFlat, basis);
        }

        /// <summary>
        /// 마을 분위기에 맞춘 판타지 로고: 나무 판자 간판 위에 금색 제목(진한 갈색 테두리 + 그림자)과 크림색 부제.
        /// 간판이 뒤를 막아 줘서 뒤쪽 나무·건물과 글자가 섞이지 않는다.
        /// </summary>
        static void BuildTitleSign(Transform title)
        {
            // 표지판 기둥 2개: 땅(월드 y=0)부터 간판 위로 조금 솟게, 끝은 뾰족한 말뚝 머리
            var postMat = Mats.Lit(new Color(0.33f, 0.21f, 0.12f), 0.1f);
            float groundLocal = -title.position.y / Mathf.Max(0.01f, title.lossyScale.y);   // 간판 기준 땅 높이
            float topLocal = 0.5f;
            foreach (float x in new[] { -0.85f, 0.85f })
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(post.GetComponent<Collider>());
                post.name = "SignPost";
                post.transform.SetParent(title, false);
                post.transform.localPosition = new Vector3(x, (groundLocal + topLocal) * 0.5f, 0.16f);
                post.transform.localScale = new Vector3(0.16f, topLocal - groundLocal, 0.16f);
                post.GetComponent<MeshRenderer>().sharedMaterial = postMat;
                var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);   // 45° 돌린 머리
                UnityEngine.Object.Destroy(cap.GetComponent<Collider>());
                cap.transform.SetParent(title, false);
                cap.transform.localPosition = new Vector3(x, topLocal, 0.16f);
                cap.transform.localRotation = Quaternion.Euler(0, 0, 45f);
                cap.transform.localScale = new Vector3(0.113f, 0.113f, 0.16f);
                cap.GetComponent<MeshRenderer>().sharedMaterial = postMat;
                // 밑동을 받치는 돌 몇 개
                for (int k = 0; k < 3; k++)
                {
                    var st = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    UnityEngine.Object.Destroy(st.GetComponent<Collider>());
                    st.transform.SetParent(title, false);
                    st.transform.localPosition = new Vector3(x + (k - 1) * 0.16f, groundLocal + 0.04f, 0.16f + ((k % 2) * 2 - 1) * 0.12f);
                    st.transform.localScale = new Vector3(0.18f, 0.1f, 0.15f);
                    st.GetComponent<MeshRenderer>().sharedMaterial = Mats.Lit(new Color(0.5f, 0.5f, 0.5f), 0.1f);
                }
            }

            // 판자 3장 (색을 조금씩 달리하고 살짝 비뚤게) — 글자 뒤(+z)에 둔다
            var woods = new[] { new Color(0.47f, 0.31f, 0.18f), new Color(0.41f, 0.27f, 0.16f), new Color(0.5f, 0.33f, 0.2f) };
            for (int i = 0; i < 3; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(p.GetComponent<Collider>());
                p.name = "SignPlank";
                p.transform.SetParent(title, false);
                p.transform.localPosition = new Vector3((i - 1) * 0.02f, 0.17f - i * 0.3f, 0.07f);
                p.transform.localRotation = Quaternion.Euler(0, 0, (i - 1) * 0.8f);
                p.transform.localScale = new Vector3(2.15f, 0.29f, 0.07f);
                p.GetComponent<MeshRenderer>().sharedMaterial = Mats.Lit(woods[i], 0.15f);
            }
            // 위아래 진한 테두리 들보와 네 모서리 쇠못
            var trim = Mats.Lit(new Color(0.24f, 0.15f, 0.09f), 0.1f);
            var iron = Mats.Lit(new Color(0.3f, 0.3f, 0.32f), 0.5f, 0.6f);
            foreach (float y in new[] { 0.35f, -0.61f })
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(b.GetComponent<Collider>());
                b.name = "SignTrim";
                b.transform.SetParent(title, false);
                b.transform.localPosition = new Vector3(0, y, 0.07f);
                b.transform.localScale = new Vector3(2.35f, 0.08f, 0.12f);
                b.GetComponent<MeshRenderer>().sharedMaterial = trim;
                foreach (float x in new[] { -1.02f, 1.02f })
                {
                    var n = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    UnityEngine.Object.Destroy(n.GetComponent<Collider>());
                    n.transform.SetParent(title, false);
                    n.transform.localPosition = new Vector3(x, y, 0.005f);
                    n.transform.localScale = Vector3.one * 0.05f;
                    n.GetComponent<MeshRenderer>().sharedMaterial = iron;
                }
            }

            // 금색 제목: 진한 갈색 외곽선 + 아래로 떨어지는 그림자로 새긴 듯한 입체감
            var t = UiKit.Text(title, Loc.Get("title"), Vector3.zero, 0.3f, new Color(1f, 0.83f, 0.42f), 4f, TextAnchor.MiddleCenter, FontStyle.Bold);
            var ol = t.GetComponent<UnityEngine.UI.Outline>();
            if (ol) { ol.effectColor = new Color(0.22f, 0.12f, 0.05f, 1f); ol.effectDistance = new Vector2(5f, -5f); }
            var sh = t.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            sh.effectColor = new Color(0.12f, 0.06f, 0.02f, 0.9f);
            sh.effectDistance = new Vector2(0f, -10f);
            var sub = UiKit.Text(title, Loc.Get("subtitle"), new Vector3(0f, -0.43f, 0f), 0.085f, new Color(0.97f, 0.91f, 0.78f), 4f);
            var sol = sub.GetComponent<UnityEngine.UI.Outline>();
            if (sol) sol.effectColor = new Color(0.2f, 0.11f, 0.05f, 0.9f);
        }

        /// <summary>
        /// 주민 NPC. 모닥불 쪽 왼쪽 앞 2.8m에 서서 가만히 숨 쉬는(Idle) 동작을 하며 가끔 나를 바라본다.
        /// 모델 파일이 없으면 만들지 않는다.
        /// </summary>
        void SpawnNpc(Vector3 headFlat, Quaternion basis)
        {
            var a = MegatonAssets.I;
            if (!a || !a.lobbyNpc) return;
            // 모닥불 쪽(시작할 때 보이는 광장) 왼쪽 벤치 옆. 포털은 반대편이라 겹치지 않는다
            var pos = headFlat + Quaternion.Euler(0f, BonfireYaw + NpcAngle, 0f) * Vector3.forward * 2.8f;
            pos.y = 0f;
            var root = new GameObject("LobbyNpc").transform;
            root.SetParent(content, false);
            root.position = pos;
            var model = Instantiate(a.lobbyNpc, root);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            // 뼈 기준 실제 키로 1.75m 에 맞추고 발을 바닥에
            var b = ModelUtil.TrueBounds(model);
            model.transform.localScale *= 1.75f / Mathf.Max(0.01f, b.size.y);
            b = ModelUtil.TrueBounds(model);
            model.transform.position += new Vector3(pos.x - b.center.x, -b.min.y, pos.z - b.center.z);
            foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
            // FBX 머티리얼이 금속(Metallic)으로 들어와 밤 조명에서 새까맣게 보이므로 비금속·무광으로 보정
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var mats = r.materials;
                foreach (var m in mats)
                {
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
                    // 피부 색이 FBX에서 검정으로 들어오는 경우 살구색으로 보정 (얼굴 눈·입은 별도 머티리얼이라 영향 없음)
                    if (m.name.StartsWith("Skin") && m.HasProperty("_BaseColor"))
                    {
                        var c = m.GetColor("_BaseColor");
                        // FBX 값은 무채색 짙은 회색(0.12)이라 밤 조명에서 검게 보임 → 살구색
                        if (c.r + c.g + c.b < 0.6f) m.SetColor("_BaseColor", new Color(0.93f, 0.74f, 0.6f));
                    }
                }
                r.materials = mats;
            }
            // 밤 로비에서도 보이도록 머리 위 은은한 조명
            var lamp = new GameObject("NpcLight").AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            lamp.transform.localPosition = new Vector3(0f, 2.4f, 0.6f);
            lamp.type = LightType.Point; lamp.range = 4f; lamp.intensity = 1.6f;
            lamp.color = new Color(1f, 0.85f, 0.65f); lamp.shadows = LightShadows.None;
            var anim = EnemyAnimator.Attach(model, false);
            if (anim) anim.Idle();
            root.gameObject.AddComponent<NpcLook>();
            root.gameObject.AddComponent<NpcChat>();   // 바라보면 말풍선 + 질문 버튼 (Gemini 또는 고정 대답)
        }

        public void Hide()
        {
            Active = false;
            portals.Clear();
            if (content) Destroy(content.gameObject);
            content = null;
        }

        // ---------------- 포털 ----------------
        Portal MakePortal(int index, Vector3 pos, string label, Color color, Action enter, bool isNew)
        {
            var p = new Portal { color = color, enter = enter };
            p.root = new GameObject("Portal_" + index).transform;
            p.root.SetParent(content, false);
            p.root.position = pos;
            p.root.rotation = Quaternion.LookRotation(pos - GM.head.position);
            p.root.localScale = Vector3.one * PortalScale;

            // 안쪽: 그 맵의 작은 풍경(미니어처)이 들여다보이고, 앞에 옅은 마법 일렁임이 겹친다
            BuildDiorama(p.root, index);
            var core = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(p.root, false);
            core.transform.localPosition = new Vector3(0, 0, -0.006f);
            core.transform.localScale = Vector3.one * PortalDiameter * 0.95f;
            p.coreMat = Mats.AdditiveInstance(color * 0.2f);
            var cr = core.GetComponent<MeshRenderer>();
            cr.sharedMaterial = p.coreMat;
            cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            p.core = core.transform;

            // 테두리: 맵마다 다른 재료와 모양 (튜토리얼=나무, 밤=선돌과 초승달, 숲=이끼 덩굴, 화산=갈라진 현무암, 설원=얼음 결정)
            p.ring = BuildFrame(p.root, index);

            // 이름표: 포털 아래 작은 나무 명판 + 크림색 글자 (제목 표지판과 같은 재질감)
            var tagPos = new Vector3(0, -PortalDiameter * 0.5f - 0.04f, 0f);
            var plaque = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(plaque.GetComponent<Collider>());
            plaque.transform.SetParent(p.root, false);
            plaque.transform.localPosition = tagPos + new Vector3(0, 0, 0.008f);
            plaque.transform.localScale = new Vector3(0.14f, 0.036f, 0.012f);
            plaque.GetComponent<MeshRenderer>().sharedMaterial = Mats.Lit(new Color(0.45f, 0.3f, 0.18f), 0.15f);
            UiKit.Text(p.root, label, tagPos, 0.0125f, new Color(0.98f, 0.92f, 0.78f), 0.135f, TextAnchor.MiddleCenter, FontStyle.Bold, false);
            if (isNew)
            {
                // 처음 해 보는 곳: 명판 모서리의 작은 금빛 별 (글자 없이)
                var star = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(star.GetComponent<Collider>());
                star.transform.SetParent(p.root, false);
                star.transform.localPosition = tagPos + new Vector3(0.068f, 0.016f, 0f);
                star.transform.localRotation = Quaternion.Euler(0, 0, 45f);
                star.transform.localScale = Vector3.one * 0.012f;
                star.GetComponent<MeshRenderer>().sharedMaterial = Mats.Glow(new Color(1f, 0.8f, 0.3f), 1.5f);
            }

            // PC 화면 클릭용 충돌체
            var col = p.root.gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = PortalDiameter * 0.55f;
            var hit = p.root.gameObject.AddComponent<LobbyPortalHit>();
            hit.lobby = this;
            hit.index = index;
            return p;
        }

        // ---------------- 포털 모양 (맵별) ----------------
        // index: 0 튜토리얼, 1 밤하늘 제단, 2 황혼의 숲, 3 화산 용암지대, 4 설원 (포털 목록 순서와 같음)

        /// <summary>작은 도형 하나 (그림자·충돌체 없음).</summary>
        static Transform Bit(Transform parent, PrimitiveType t, Vector3 lp, Vector3 scale, Material m, float rotZ = 0f, float rotX = 0f)
        {
            var g = GameObject.CreatePrimitive(t);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = lp;
            g.transform.localRotation = Quaternion.Euler(rotX, 0f, rotZ);
            g.transform.localScale = scale;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }

        /// <summary>테두리 고리: 조각을 원형으로 이어 붙이고 맵별 장식을 단다.</summary>
        static Transform BuildFrame(Transform root, int kind)
        {
            var ring = new GameObject("Frame").transform;
            ring.SetParent(root, false);
            float rr = PortalDiameter * 0.56f;
            int blocks = 12;
            Material a, b;
            var rnd = new System.Random(31 + kind);
            float J() => (float)rnd.NextDouble() - 0.5f;
            switch (kind)
            {
                case 0: a = Mats.Lit(new Color(0.55f, 0.37f, 0.21f), 0.15f); b = Mats.Lit(new Color(0.47f, 0.31f, 0.17f), 0.15f); blocks = 10; break; // 나무
                case 1: a = Mats.Lit(new Color(0.5f, 0.52f, 0.58f), 0.1f); b = Mats.Lit(new Color(0.42f, 0.44f, 0.5f), 0.1f); break;                // 푸른 돌
                case 2: a = Mats.Lit(new Color(0.42f, 0.29f, 0.17f), 0.1f); b = Mats.Lit(new Color(0.36f, 0.24f, 0.14f), 0.1f); blocks = 9; break;  // 거친 통나무
                case 3: a = Mats.Lit(new Color(0.17f, 0.14f, 0.13f), 0.2f); b = Mats.Lit(new Color(0.23f, 0.18f, 0.16f), 0.2f); blocks = 9; break;  // 현무암
                default: a = Mats.Lit(new Color(0.78f, 0.9f, 0.98f), 0.85f); b = Mats.Lit(new Color(0.66f, 0.82f, 0.95f), 0.85f); break;           // 얼음
            }
            for (int i = 0; i < blocks; i++)
            {
                float ang = i * Mathf.PI * 2f / blocks;
                var dir = new Vector3(Mathf.Sin(ang), Mathf.Cos(ang), 0f);
                float gap = kind == 3 ? 0.78f : 0.94f;                       // 현무암은 틈을 벌려 속불이 보이게
                float thick = kind == 2 ? 0.034f + J() * 0.01f : 0.03f;     // 통나무는 굵기가 들쭉날쭉
                Bit(ring, PrimitiveType.Cube, dir * (rr + J() * (kind >= 2 ? 0.006f : 0.002f)),
                    new Vector3(2f * Mathf.PI * rr / blocks * gap, thick, thick), i % 2 == 0 ? a : b,
                    -ang * Mathf.Rad2Deg + J() * (kind >= 2 ? 10f : 3f));
            }

            switch (kind)
            {
                case 0: // 쇠띠 4개 + 위에 걸린 작은 과녁
                {
                    var iron = Mats.Lit(new Color(0.32f, 0.32f, 0.34f), 0.5f, 0.6f);
                    for (int i = 0; i < 4; i++)
                    {
                        float ang = (i * 90f + 45f) * Mathf.Deg2Rad;
                        Bit(ring, PrimitiveType.Cube, new Vector3(Mathf.Sin(ang), Mathf.Cos(ang), 0f) * rr, new Vector3(0.008f, 0.036f, 0.036f), iron, -ang * Mathf.Rad2Deg);
                    }
                    var top = new Vector3(0f, rr + 0.028f, -0.004f);
                    Bit(ring, PrimitiveType.Cylinder, top, new Vector3(0.036f, 0.003f, 0.036f), Mats.Lit(new Color(0.92f, 0.88f, 0.78f), 0.2f), 0f, 90f);
                    Bit(ring, PrimitiveType.Cylinder, top + new Vector3(0, 0, -0.002f), new Vector3(0.024f, 0.003f, 0.024f), Mats.Lit(new Color(0.75f, 0.2f, 0.15f), 0.2f), 0f, 90f);
                    Bit(ring, PrimitiveType.Cylinder, top + new Vector3(0, 0, -0.004f), new Vector3(0.01f, 0.003f, 0.01f), Mats.Lit(new Color(0.92f, 0.88f, 0.78f), 0.2f), 0f, 90f);
                    break;
                }
                case 1: // 고리 바깥으로 뻗은 작은 선돌 6개 + 위에 초승달
                {
                    var stone = Mats.Lit(new Color(0.46f, 0.48f, 0.54f), 0.1f);
                    for (int i = 0; i < 6; i++)
                    {
                        float ang = (i * 60f + 30f) * Mathf.Deg2Rad;
                        var dir = new Vector3(Mathf.Sin(ang), Mathf.Cos(ang), 0f);
                        Bit(ring, PrimitiveType.Cube, dir * (rr + 0.022f), new Vector3(0.014f, 0.03f + J() * 0.008f, 0.016f), stone, -ang * Mathf.Rad2Deg);
                    }
                    var moon = Mats.Glow(new Color(0.85f, 0.9f, 1f), 0.9f);
                    for (int i = 0; i < 5; i++)
                    {
                        float ang = (-60f + i * 30f) * Mathf.Deg2Rad;
                        float w = 1f - Mathf.Abs(i - 2) * 0.28f;
                        Bit(ring, PrimitiveType.Cube, new Vector3(Mathf.Sin(ang) * 0.016f, rr + 0.03f + Mathf.Cos(ang) * 0.016f, -0.004f),
                            new Vector3(0.011f, 0.006f * w + 0.003f, 0.006f), moon, -ang * Mathf.Rad2Deg);
                    }
                    break;
                }
                case 2: // 이끼 뭉치 + 잎 + 아래로 늘어진 덩굴
                {
                    var moss = Mats.Lit(new Color(0.3f, 0.5f, 0.2f), 0.1f);
                    var leaf = Mats.Lit(new Color(0.42f, 0.66f, 0.26f), 0.1f);
                    for (int i = 0; i < 7; i++)
                    {
                        float ang = (float)rnd.NextDouble() * Mathf.PI * 2f;
                        var dir = new Vector3(Mathf.Sin(ang), Mathf.Cos(ang), 0f);
                        Bit(ring, PrimitiveType.Sphere, dir * rr + new Vector3(0, 0, -0.01f), new Vector3(0.024f, 0.016f, 0.02f), moss, -ang * Mathf.Rad2Deg);
                        Bit(ring, PrimitiveType.Cube, dir * (rr + 0.018f), new Vector3(0.012f, 0.004f, 0.008f), leaf, -ang * Mathf.Rad2Deg + 35f);
                    }
                    for (int i = 0; i < 5; i++)   // 오른쪽 위에서 늘어진 덩굴
                        Bit(ring, PrimitiveType.Cube, new Vector3(rr * 0.75f + J() * 0.004f, rr * 0.6f - i * 0.013f, -0.012f), new Vector3(0.004f, 0.013f, 0.004f), moss, J() * 25f);
                    Bit(ring, PrimitiveType.Cube, new Vector3(rr * 0.75f, rr * 0.6f - 0.068f, -0.012f), new Vector3(0.01f, 0.004f, 0.007f), leaf, 30f);
                    break;
                }
                case 3: // 바위 틈 사이로 새어 나오는 용암 빛 + 위로 솟은 뾰족 바위
                {
                    var lava = Mats.Glow(new Color(1f, 0.35f, 0.06f), 1.6f);
                    for (int i = 0; i < blocks; i++)
                    {
                        float ang = (i + 0.5f) * Mathf.PI * 2f / blocks;
                        Bit(ring, PrimitiveType.Cube, new Vector3(Mathf.Sin(ang), Mathf.Cos(ang), 0f) * rr + new Vector3(0, 0, 0.004f), new Vector3(0.008f, 0.022f, 0.02f), lava, -ang * Mathf.Rad2Deg);
                    }
                    var rock = Mats.Lit(new Color(0.15f, 0.12f, 0.11f), 0.2f);
                    Bit(ring, PrimitiveType.Cube, new Vector3(-0.012f, rr + 0.02f, 0f), new Vector3(0.016f, 0.03f, 0.016f), rock, 20f);
                    Bit(ring, PrimitiveType.Cube, new Vector3(0.01f, rr + 0.024f, 0f), new Vector3(0.014f, 0.036f, 0.014f), rock, -14f);
                    break;
                }
                default: // 바깥으로 돋은 얼음 결정
                {
                    var ice = Mats.Lit(new Color(0.85f, 0.95f, 1f), 0.9f);
                    float[] angs = { 0f, 35f, -40f, 150f, 200f, 95f, -100f };
                    foreach (float d in angs)
                    {
                        float ang = d * Mathf.Deg2Rad;
                        var dir = new Vector3(Mathf.Sin(ang), Mathf.Cos(ang), 0f);
                        float len = 0.022f + (float)rnd.NextDouble() * 0.02f;
                        Bit(ring, PrimitiveType.Cube, dir * (rr + len * 0.45f), new Vector3(0.009f, len, 0.009f), ice, -ang * Mathf.Rad2Deg + J() * 20f);
                    }
                    break;
                }
            }
            return ring;
        }

        /// <summary>
        /// 포털 안쪽 미니어처: 뒤에 하늘 원판, 아래에 둥근 땅, 그 위에 맵의 대표 풍경을 손톱만 하게 세운다
        /// (안을 들여다보면 어떤 맵인지 바로 알 수 있게). 포털 앞면(-z) 뒤쪽(+z)에 둔다.
        /// </summary>
        static void BuildDiorama(Transform root, int kind)
        {
            var d = new GameObject("Diorama").transform;
            d.SetParent(root, false);
            float inner = PortalDiameter * 0.5f;

            // 실제 게임 화면으로 찍어 둔 미리보기 사진이 있으면 그것을 둥근 창처럼 보여 준다
            // (Tests/PortalPreviewBake 가 Resources/Megaton/PortalPreviews 에 저장). 없으면 아래 미니어처로 대신.
            string[] names = { "Tutorial", "Night", "Forest", "Volcano", "Snow" };
            var photo = Resources.Load<Texture2D>("Megaton/PortalPreviews/" + names[Mathf.Clamp(kind, 0, names.Length - 1)]);
            if (photo)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(q.GetComponent<Collider>());
                q.name = "Preview";
                q.transform.SetParent(d, false);
                q.transform.localPosition = new Vector3(0f, 0f, 0.004f);
                q.transform.localScale = Vector3.one * inner * 2f * 0.97f;
                var m = Mats.TransparentInstance(Color.white);
                m.SetTexture("_BaseMap", photo);
                var r = q.GetComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                q.AddComponent<PreviewDrift>().Init(m);
                return;
            }
            Color sky, ground;
            switch (kind)
            {
                case 0: sky = new Color(0.62f, 0.8f, 0.98f); ground = new Color(0.4f, 0.56f, 0.28f); break;
                case 1: sky = new Color(0.08f, 0.1f, 0.2f); ground = new Color(0.18f, 0.22f, 0.18f); break;
                case 2: sky = new Color(0.95f, 0.66f, 0.42f); ground = new Color(0.24f, 0.36f, 0.16f); break;
                case 3: sky = new Color(0.4f, 0.12f, 0.07f); ground = new Color(0.16f, 0.12f, 0.11f); break;
                default: sky = new Color(0.72f, 0.82f, 0.92f); ground = new Color(0.92f, 0.95f, 1f); break;
            }
            // 하늘 원판 (빛을 받지 않는 그림처럼) + 둥근 땅
            Bit(d, PrimitiveType.Cylinder, new Vector3(0, 0, 0.05f), new Vector3(inner * 2f, 0.002f, inner * 2f), Mats.Unlit(sky), 0f, 90f);
            float gy = -inner * 0.45f;
            Bit(d, PrimitiveType.Cylinder, new Vector3(0, gy, 0.02f), new Vector3(inner * 1.5f, 0.004f, 0.06f), Mats.Lit(ground, 0.1f));
            var rnd = new System.Random(77 + kind);
            float R() => (float)rnd.NextDouble();

            switch (kind)
            {
                case 0: // 훈련장: 허수아비와 과녁, 나무 울타리
                {
                    var wood = Mats.Lit(new Color(0.5f, 0.34f, 0.2f), 0.2f);
                    var straw = Mats.Lit(new Color(0.85f, 0.72f, 0.4f), 0.2f);
                    Bit(d, PrimitiveType.Cube, new Vector3(-0.02f, gy + 0.022f, 0.025f), new Vector3(0.004f, 0.044f, 0.004f), wood);
                    Bit(d, PrimitiveType.Cube, new Vector3(-0.02f, gy + 0.034f, 0.025f), new Vector3(0.03f, 0.004f, 0.004f), wood);
                    Bit(d, PrimitiveType.Cube, new Vector3(-0.02f, gy + 0.03f, 0.025f), new Vector3(0.013f, 0.018f, 0.009f), straw);
                    Bit(d, PrimitiveType.Sphere, new Vector3(-0.02f, gy + 0.047f, 0.025f), Vector3.one * 0.011f, straw);
                    var tgt = new Vector3(0.025f, gy + 0.024f, 0.03f);
                    Bit(d, PrimitiveType.Cylinder, tgt, new Vector3(0.026f, 0.002f, 0.026f), Mats.Lit(new Color(0.92f, 0.88f, 0.78f), 0.2f), 0f, 90f);
                    Bit(d, PrimitiveType.Cylinder, tgt + new Vector3(0, 0, -0.0015f), new Vector3(0.016f, 0.002f, 0.016f), Mats.Lit(new Color(0.75f, 0.2f, 0.15f), 0.2f), 0f, 90f);
                    Bit(d, PrimitiveType.Cube, tgt + new Vector3(0, -0.016f, 0.002f), new Vector3(0.003f, 0.02f, 0.003f), wood);
                    for (int i = 0; i < 4; i++)
                        Bit(d, PrimitiveType.Cube, new Vector3(-0.045f + i * 0.03f, gy + 0.008f, 0.045f), new Vector3(0.003f, 0.016f, 0.003f), wood);
                    Bit(d, PrimitiveType.Cube, new Vector3(0f, gy + 0.011f, 0.045f), new Vector3(0.095f, 0.003f, 0.002f), wood);
                    break;
                }
                case 1: // 밤하늘 제단: 별, 달, 둥글게 선 작은 선돌과 화톳불
                {
                    var star = Mats.Glow(new Color(1f, 0.95f, 0.85f), 1.2f);
                    for (int i = 0; i < 9; i++)
                    {
                        float a = R() * Mathf.PI * 2f, r = (0.3f + R() * 0.6f) * inner;
                        var sp = new Vector3(Mathf.Cos(a) * r, Mathf.Abs(Mathf.Sin(a)) * r * 0.9f + 0.005f, 0.044f);
                        Bit(d, PrimitiveType.Cube, sp, Vector3.one * (0.002f + R() * 0.002f), star, 45f);
                    }
                    Bit(d, PrimitiveType.Sphere, new Vector3(0.03f, 0.045f, 0.044f), new Vector3(0.016f, 0.016f, 0.002f), Mats.Glow(new Color(0.85f, 0.9f, 1f), 1f));
                    var stone = Mats.Lit(new Color(0.55f, 0.57f, 0.62f), 0.1f);
                    for (int i = 0; i < 7; i++)
                    {
                        float a = Mathf.PI * (0.05f + i * 0.15f);
                        Bit(d, PrimitiveType.Cube, new Vector3(Mathf.Cos(a) * 0.045f, gy + 0.012f, 0.025f + Mathf.Sin(a) * 0.022f), new Vector3(0.007f, 0.022f + R() * 0.008f, 0.005f), stone, (R() - 0.5f) * 8f);
                    }
                    Bit(d, PrimitiveType.Cube, new Vector3(0f, gy + 0.005f, 0.015f), new Vector3(0.006f, 0.008f, 0.006f), Mats.Glow(new Color(1f, 0.6f, 0.25f), 1.8f), 45f);
                    break;
                }
                case 2: // 황혼의 숲: 키 다른 나무 세 그루와 덤불
                {
                    var trunk = Mats.Lit(new Color(0.38f, 0.25f, 0.15f), 0.1f);
                    Material[] leaves = { Mats.Lit(new Color(0.28f, 0.5f, 0.2f), 0.1f), Mats.Lit(new Color(0.36f, 0.58f, 0.22f), 0.1f), Mats.Lit(new Color(0.22f, 0.42f, 0.18f), 0.1f) };
                    float[] xs = { -0.035f, 0.005f, 0.038f };
                    for (int i = 0; i < 3; i++)
                    {
                        float h = 0.026f + R() * 0.022f;
                        float z = 0.02f + R() * 0.02f;
                        Bit(d, PrimitiveType.Cube, new Vector3(xs[i], gy + h * 0.5f, z), new Vector3(0.004f, h, 0.004f), trunk);
                        Bit(d, PrimitiveType.Sphere, new Vector3(xs[i], gy + h + 0.008f, z), new Vector3(0.026f, 0.028f + R() * 0.008f, 0.022f), leaves[i]);
                    }
                    for (int i = 0; i < 3; i++)
                        Bit(d, PrimitiveType.Sphere, new Vector3(-0.04f + i * 0.04f + R() * 0.01f, gy + 0.004f, 0.005f), new Vector3(0.014f, 0.009f, 0.01f), leaves[i]);
                    break;
                }
                case 3: // 화산: 뒤편 화산과 분화구 불빛, 바닥의 용암 줄기
                {
                    var rock = Mats.Lit(new Color(0.2f, 0.15f, 0.13f), 0.2f);
                    Bit(d, PrimitiveType.Cube, new Vector3(0.008f, gy + 0.012f, 0.04f), new Vector3(0.045f, 0.045f, 0.01f), rock, 45f);
                    Bit(d, PrimitiveType.Cube, new Vector3(0.008f, gy + 0.042f, 0.038f), new Vector3(0.014f, 0.006f, 0.008f), Mats.Glow(new Color(1f, 0.45f, 0.1f), 2f));
                    var lava = Mats.Glow(new Color(1f, 0.38f, 0.06f), 1.8f);
                    Bit(d, PrimitiveType.Cube, new Vector3(-0.01f, gy + 0.003f, 0.02f), new Vector3(0.006f, 0.002f, 0.04f), lava, 0f, 0f).localRotation = Quaternion.Euler(0, 25f, 0);
                    Bit(d, PrimitiveType.Cube, new Vector3(0.02f, gy + 0.003f, 0.012f), new Vector3(0.004f, 0.002f, 0.028f), lava).localRotation = Quaternion.Euler(0, -35f, 0);
                    for (int i = 0; i < 3; i++)
                        Bit(d, PrimitiveType.Cube, new Vector3(-0.04f + i * 0.035f, gy + 0.008f, 0.005f + R() * 0.02f), Vector3.one * (0.01f + R() * 0.006f), rock, R() * 40f);
                    break;
                }
                default: // 설원: 눈 덮인 전나무와 눈 언덕
                {
                    var pine = Mats.Lit(new Color(0.2f, 0.36f, 0.3f), 0.1f);
                    var snow = Mats.Lit(new Color(0.96f, 0.98f, 1f), 0.4f);
                    float[] xs = { -0.033f, 0.012f, 0.04f };
                    for (int i = 0; i < 3; i++)
                    {
                        float z = 0.02f + R() * 0.02f, s = 0.8f + R() * 0.4f;
                        for (int t = 0; t < 3; t++)   // 위로 갈수록 작아지는 층
                        {
                            float w = (0.026f - t * 0.007f) * s;
                            Bit(d, PrimitiveType.Cube, new Vector3(xs[i], gy + (0.008f + t * 0.011f) * s, z), new Vector3(w, 0.01f * s, w), pine, 0f).localRotation = Quaternion.Euler(0, 45f, 0);
                            Bit(d, PrimitiveType.Cube, new Vector3(xs[i], gy + (0.0135f + t * 0.011f) * s, z), new Vector3(w * 0.8f, 0.003f, w * 0.8f), snow, 0f).localRotation = Quaternion.Euler(0, 45f, 0);
                        }
                    }
                    Bit(d, PrimitiveType.Sphere, new Vector3(-0.01f, gy, 0.01f), new Vector3(0.05f, 0.012f, 0.03f), snow);
                    break;
                }
            }
        }

        /// <summary>포털에 즉시 입장 (PC 클릭, 테스트).</summary>
        public void Enter(int index)
        {
            if (!Active || entering || index < 0 || index >= portals.Count) return;
            entering = true;
            var p = portals[index];
            Sfx.Play2D("portal", 1f);
            Fx.Flash(p.root.position, p.color, 0.8f, 0.35f, true);
            Fx.Burst(p.root.position, p.color, 40, 2.5f, 0.06f, 0.6f);
            var act = p.enter;
            Hide();
            act?.Invoke();
        }

        void Update()
        {
            if (!Active || entering || !GM) return;
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < portals.Count; i++)
            {
                var p = portals[i];
                bool inside = HandInside(p.root.position);
                p.charge = inside ? p.charge + dt / ChargeTime : Mathf.Max(0f, p.charge - dt * 3f);

                // 소용돌이 회전 + 충전될수록 커지고 밝아짐
                // (돌 고리는 돌지 않고, 안쪽 빛만 천천히 소용돌이)
                p.core.localRotation = Quaternion.Euler(0, 0, Time.unscaledTime * 60f + i * 40f);
                float k = Mathf.Clamp01(p.charge);
                float pulse = 1f + 0.02f * Mathf.Sin(Time.unscaledTime * 2f + i);
                p.core.localScale = Vector3.one * PortalDiameter * 0.95f * pulse;
                p.root.localScale = Vector3.one * PortalScale * (1f + 0.15f * k);
                Mats.SetColor(p.coreMat, p.color * (0.2f + 1.2f * k));

                p.sparkT -= dt;
                if (p.sparkT <= 0f)
                {
                    p.sparkT = inside ? 0.05f : 0.35f + UnityEngine.Random.value * 0.4f;
                    Fx.Burst(p.root.position + UnityEngine.Random.insideUnitSphere * PortalDiameter * 0.3f, p.color, inside ? 3 : 1, 0.4f, 0.025f, 0.5f);
                }
                if (inside && p.charge > 0.05f && Mathf.Repeat(p.charge, 0.25f) < dt / ChargeTime) Sfx.Play2D("blast_charge", 0.25f);
                if (p.charge >= 1f) { Enter(i); return; }
            }
        }

        /// <summary>손(손바닥 또는 검지 끝)이 포털 안에 있는지.</summary>
        bool HandInside(Vector3 center)
        {
            if (!GM.rig.XRActive) return false;
            float r = PortalDiameter * PortalScale * 0.5f;
            foreach (var h in new[] { GM.hands.left, GM.hands.right })
            {
                if (!h.tracked) continue;
                if (Vector3.Distance(h.PalmPos, center) < r || Vector3.Distance(h.j[J.IndexTip], center) < r * 0.8f) return true;
            }
            return false;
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
                    float dd = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - Mathf.Abs(dd - 0.84f) / 0.09f);
                    // 고리에 끊긴 무늬를 넣어 회전이 보이게
                    float ang = Mathf.Atan2(dy, dx);
                    a *= 0.65f + 0.35f * Mathf.Sign(Mathf.Sin(ang * 6f));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * a * 255));
                }
                ringTex.SetPixels32(px);
                ringTex.Apply(false, true);
                return ringTex;
            }
        }
    }
}
