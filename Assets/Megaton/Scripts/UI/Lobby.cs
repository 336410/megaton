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
        const float PortalDiameter = 0.2f;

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
            float reach = xr ? 0.55f : 0.85f;                       // 손 닿는 거리 (PC는 화면에 다 보이도록 조금 멀리)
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
            float step = 27f;
            for (int i = 0; i < defs.Count; i++)
            {
                float ang = (i - (defs.Count - 1) * 0.5f) * step;
                var pos = headFlat + basis * (Quaternion.Euler(0f, ang, 0f) * Vector3.forward) * reach;
                pos.y = chestY;
                portals.Add(MakePortal(i, pos, defs[i].label, defs[i].color, defs[i].enter, defs[i].isNew));
            }

            // 큰 제목 (포털 위 먼 곳)
            var titlePos = headFlat + basis * Vector3.forward * 3.2f + Vector3.up * (head.position.y + 0.75f);
            var title = new GameObject("LobbyTitle").transform;
            title.SetParent(content, false);
            title.position = titlePos;
            title.rotation = Quaternion.LookRotation(titlePos - head.position);
            UiKit.Text(title, Loc.Get("title"), Vector3.zero, 0.32f, UiTheme.Ink, 4f, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Text(title, Loc.Get("subtitle"), new Vector3(0f, -0.42f, 0f), 0.09f, UiTheme.InkMuted, 4f);

            BuildKiosk(headFlat, basis, head.position.y, xr);
            SpawnNpc(headFlat, basis);
        }

        /// <summary>
        /// 아무 기능 없는 주민 NPC. 왼쪽 앞 2.4m에 서서 가만히 숨 쉬는(Idle) 동작을 하며 가끔 나를 바라본다.
        /// 모델 파일이 없으면 만들지 않는다.
        /// </summary>
        void SpawnNpc(Vector3 headFlat, Quaternion basis)
        {
            var a = MegatonAssets.I;
            if (!a || !a.lobbyNpc) return;
            // 포털 뒤에 겹치지 않도록 왼쪽 옆 (안내판은 오른쪽)
            var pos = headFlat + basis * (Quaternion.Euler(0f, -95f, 0f) * Vector3.forward) * 2.2f;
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

            // 소용돌이 안쪽 (부드러운 빛)
            var core = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(p.root, false);
            core.transform.localScale = Vector3.one * PortalDiameter * 0.95f;
            p.coreMat = Mats.AdditiveInstance(color * 0.7f);
            var cr = core.GetComponent<MeshRenderer>();
            cr.sharedMaterial = p.coreMat;
            cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            p.core = core.transform;

            // 테두리 고리
            var ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(p.root, false);
            ring.transform.localPosition = new Vector3(0, 0, -0.002f);
            ring.transform.localScale = Vector3.one * PortalDiameter * 1.15f;
            p.ringMat = Mats.AdditiveInstance(color);
            p.ringMat.SetTexture("_BaseMap", RingTex);
            var rr = ring.GetComponent<MeshRenderer>();
            rr.sharedMaterial = p.ringMat;
            rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            p.ring = ring.transform;

            // 이름표: surface 알약 + ink 글자 (디자인 시스템)
            var tagPos = new Vector3(0, -PortalDiameter * 0.5f - 0.035f, 0f);
            UiTheme.RoundedQuad(p.root, tagPos + new Vector3(0, 0, 0.002f), new Vector2(0.13f, 0.034f), 0.012f, UiTheme.Surface, "Tag", UiTheme.QueuePanel);
            UiKit.Label(p.root, label, tagPos, 0.0125f, UiTheme.Ink, 0.125f, TextAnchor.MiddleCenter, FontStyle.Bold);
            if (isNew)
            {
                // 새 것 점 (point 색, 글자 없이)
                UiTheme.RoundedQuad(p.root, tagPos + new Vector3(0.058f, 0.013f, -0.001f), new Vector2(0.01f, 0.01f), 0.005f, UiTheme.Point, "NewDot", UiTheme.QueueDetail);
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
                p.core.localRotation = Quaternion.Euler(0, 0, Time.unscaledTime * 90f + i * 40f);
                p.ring.localRotation = Quaternion.Euler(0, 0, -Time.unscaledTime * 35f);
                float k = Mathf.Clamp01(p.charge);
                float pulse = 1f + 0.04f * Mathf.Sin(Time.unscaledTime * 3f + i);
                p.root.localScale = Vector3.one * pulse * (1f + 0.2f * k);
                Mats.SetColor(p.coreMat, p.color * (0.7f + 1.3f * k));
                Mats.SetColor(p.ringMat, p.color * (1f + 1.5f * k));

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
            float r = PortalDiameter * 0.5f;
            foreach (var h in new[] { GM.hands.left, GM.hands.right })
            {
                if (!h.tracked) continue;
                if (Vector3.Distance(h.PalmPos, center) < r || Vector3.Distance(h.j[J.IndexTip], center) < r * 0.8f) return true;
            }
            return false;
        }

        // ---------------- 안내판 ----------------
        void BuildKiosk(Vector3 headFlat, Quaternion basis, float headY, bool xr)
        {
            // 오른쪽에 서 있는 안내판 (VR: 손 닿는 거리 / PC: 우클릭으로 돌아보면 보임)
            float ang = xr ? 80f : 70f;
            var pos = headFlat + basis * (Quaternion.Euler(0f, ang, 0f) * Vector3.forward) * (xr ? 0.55f : 0.85f);
            pos.y = headY - (xr ? 0.15f : 0.05f);
            var k = new GameObject("Kiosk").transform;
            k.SetParent(content, false);
            k.position = pos;
            k.rotation = Quaternion.LookRotation(pos - GM.head.position);

            // 기둥 (바닥까지)
            var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(post.GetComponent<Collider>());
            post.transform.SetParent(content, false);
            post.transform.position = new Vector3(pos.x, pos.y * 0.5f - 0.08f, pos.z) + k.forward * 0.02f;
            post.transform.localScale = new Vector3(0.03f, pos.y * 0.5f - 0.08f, 0.03f);
            post.GetComponent<MeshRenderer>().sharedMaterial = Mats.Lit(UiTheme.Row, 0.4f);

            float w = 0.26f, h = 0.25f, pad = 0.02f;
            UiKit.Panel(k, new Vector3(0, 0, 0.004f), new Vector2(w, h), UiTheme.Surface, UiTheme.RadiusLg);
            float y = h * 0.5f - pad - 0.016f;
            UiKit.Label(k, Loc.Get("title"), new Vector3(0, y, 0), 0.022f, UiTheme.Ink, w - pad * 2, TextAnchor.MiddleCenter, FontStyle.Bold);
            y -= 0.04f;
            var d = SaveSystem.Data;
            UiKit.Label(k, Loc.F("best", d.bestWave), new Vector3(0, y, 0), 0.013f, UiTheme.InkMuted, w - pad * 2);
            y -= 0.022f;
            UiKit.Label(k, Loc.F("total_kills", d.totalKills), new Vector3(0, y, 0), 0.013f, UiTheme.InkMuted, w - pad * 2);
            y -= 0.045f;
            PokeButton.Create(k, Loc.Get("settings"), new Vector3(0, y, 0), new Vector2(w - pad * 2, 0.046f), ButtonStyle.Secondary,
                () => GM.menus.ShowSettings(() => GM.menus.Hide()), 0.016f);
            y -= 0.054f;
            PokeButton.Create(k, Loc.Get("quit"), new Vector3(0, y, 0), new Vector2(w - pad * 2, 0.046f), ButtonStyle.Danger, Menus.Quit, 0.016f);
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
