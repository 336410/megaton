using UnityEngine;
using UnityEngine.UI;

namespace Megaton
{
    /// <summary>
    /// 시선을 느슨하게 따라오는 HUD (체력, 마나, 궁극기, 경험치, 웨이브),
    /// 배너/힌트, 피격 비네트, 보스 체력바, 손 모양 표시.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        Transform follow, bannerRoot, bossRoot, panelT;
        Radar radar;
        Bar hp, mana, ult, xp, bossBar;
        Text hpText, waveText, lvText, poseText, bannerText, hintText, bossText, behindText, ultText, flatText;
        Renderer vignette, impact;
        MeshRenderer hintPanel;
        Renderer crosshair;
        readonly Renderer[] camHands = new Renderer[2];
        readonly Material[] camHandMats = new Material[2];
        static readonly string[] CamHandNames = { "Left", "Right" };

        /// <summary>웹캠 손동작별 표시 색 (기술 색과 맞춤).</summary>
        static Color GestureColor(string g) => g switch
        {
            "fist" => new Color(1f, 0.35f, 0.25f, 0.95f),      // 펀치
            "open_palm" => new Color(1f, 0.55f, 0.1f, 0.95f),  // 파이어
            "point" => new Color(1f, 0.95f, 0.35f, 0.95f),     // 썬더
            "thumbs_up" => new Color(0.35f, 0.85f, 1f, 0.95f), // 디펜스
            "pinch" => new Color(0.85f, 0.45f, 1f, 0.95f),     // 폭발
            _ => new Color(1f, 1f, 1f, 0.5f),
        };

        static string GestureLabel(string g) => g switch
        {
            "fist" => Loc.Get("punch"),
            "open_palm" => Loc.Get("fire"),
            "point" => Loc.Get("thunder"),
            "thumbs_up" => Loc.Get("defense"),
            "pinch" => Loc.Get("blast"),
            _ => "-",
        };
        Material vignetteMat, impactMat;
        float vignetteA, impactA, bannerT, hintT;
        BossController boss;
        bool visible = true;
        float yawSmooth;
        bool firstFrame = true;

        GameManager GM => GameManager.Instance;

        public static Hud Create(Transform parent, Camera cam)
        {
            var go = new GameObject("Hud");
            go.transform.SetParent(parent, false);
            var h = go.AddComponent<Hud>();
            h.Build(cam);
            return h;
        }

        void Build(Camera cam)
        {
            follow = new GameObject("Follow").transform;
            follow.SetParent(transform, false);

            // 하단 패널 (머리 앞 1.4m, 약간 아래)
            var panel = new GameObject("Panel").transform;
            panelT = panel;
            panel.SetParent(follow, false);
            panel.localPosition = new Vector3(0, -0.42f, 1.4f);
            panel.localRotation = Quaternion.Euler(18f, 0, 0);
            // 레이더까지 덮는 회색 패널 (1.4m 거리라 모서리 20mm → 0.04m)
            UiKit.Panel(panel, new Vector3(0.115f, 0, 0.01f), new Vector2(1.17f, 0.23f), new Color(UiTheme.Surface.r, UiTheme.Surface.g, UiTheme.Surface.b, 0.88f), 0.04f);

            hp = Bar.Create(panel, new Vector3(-0.2f, 0.055f, 0), 0.42f, 0.03f, new Color(1f, 0.3f, 0.35f));
            mana = Bar.Create(panel, new Vector3(-0.2f, 0.005f, 0), 0.42f, 0.02f, UiTheme.PrimaryIcon);   // 마나 = primary
            ult = Bar.Create(panel, new Vector3(-0.2f, -0.04f, 0), 0.42f, 0.02f, UiTheme.Point);         // 궁극기 = point (눈여겨볼 한 곳)
            hpText = UiKit.Label(panel, "", new Vector3(-0.2f, 0.056f, -0.003f), 0.018f, Color.white, 0.42f);
            ultText = UiKit.Label(panel, "", new Vector3(-0.2f, -0.072f, -0.003f), 0.015f, UiTheme.InkMuted, 0.42f);
            waveText = UiKit.Label(panel, "", new Vector3(0.24f, 0.05f, -0.003f), 0.028f, UiTheme.Ink, 0.4f, TextAnchor.MiddleCenter, FontStyle.Bold);
            lvText = UiKit.Label(panel, "", new Vector3(0.24f, 0.0f, -0.003f), 0.02f, UiTheme.InkMuted, 0.4f);
            xp = Bar.Create(panel, new Vector3(0.24f, -0.035f, 0), 0.32f, 0.012f, UiTheme.InkMuted);      // 경험치는 조용한 회색
            // 레이더 미니맵 (패널 오른쪽)
            radar = Radar.Create(panel, new Vector3(0.575f, 0f, 0f), 0.095f);
            poseText = UiKit.Label(panel, "", new Vector3(0.115f, -0.095f, -0.003f), 0.013f, UiTheme.InkMuted, 1.1f);

            // 배너 (눈높이 2m 앞)
            bannerRoot = new GameObject("Banner").transform;
            bannerRoot.SetParent(follow, false);
            bannerRoot.localPosition = new Vector3(0, 0.15f, 2.2f);
            bannerText = UiKit.Text(bannerRoot, "", Vector3.zero, 0.13f, Color.white, 2.4f, TextAnchor.MiddleCenter, FontStyle.Bold);
            // 힌트 = 토스트: toast-bg 회색 면 + ink 글자
            hintPanel = UiTheme.RoundedQuad(bannerRoot, new Vector3(0, -0.2f, 0.005f), new Vector2(1.5f, 0.15f), 0.075f, UiTheme.ToastBg, "Toast", UiTheme.QueuePanel);
            hintText = UiKit.Label(bannerRoot, "", new Vector3(0, -0.2f, 0), 0.05f, UiTheme.Ink, 1.4f);
            behindText = UiKit.Text(bannerRoot, "", new Vector3(0, -0.45f, 0), 0.09f, new Color(1f, 0.35f, 0.3f), 2.4f, TextAnchor.MiddleCenter, FontStyle.Bold);
            flatText = UiKit.Text(bannerRoot, "", new Vector3(0, 0.75f, 0), 0.035f, new Color(UiTheme.InkMuted.r, UiTheme.InkMuted.g, UiTheme.InkMuted.b, 0.8f), 2.4f);

            // 보스 체력바 (위쪽)
            bossRoot = new GameObject("Boss").transform;
            bossRoot.SetParent(follow, false);
            bossRoot.localPosition = new Vector3(0, 0.55f, 2.2f);
            bossBar = Bar.Create(bossRoot, Vector3.zero, 1.2f, 0.045f, new Color(1f, 0.25f, 0.2f));
            bossText = UiKit.Text(bossRoot, "", new Vector3(0, 0.06f, -0.003f), 0.055f, new Color(1f, 0.8f, 0.7f), 1.4f, TextAnchor.MiddleCenter, FontStyle.Bold);
            bossRoot.gameObject.SetActive(false);

            // 카메라에 붙는 피격/타격 비네트
            vignetteMat = Mats.TransparentInstance(new Color(1f, 0f, 0f, 0f));
            vignette = MakeCamQuad(cam, vignetteMat, VignetteTex(), 0.12f);
            // PC 화면 조준점 (커서가 잠겨 있을 때만): ink 점 + 옅은 테두리 없이 단순하게
            var chMat = Mats.TransparentInstance(new Color(UiTheme.Ink.r, UiTheme.Ink.g, UiTheme.Ink.b, 0.9f));
            chMat.renderQueue = 3200;
            crosshair = MakeCamQuad(cam, chMat, Mats.SoftDot, 0.3f);
            crosshair.transform.localScale = Vector3.one * 0.0035f;
            // 웹캠 손동작(EDITH) 손 위치 표시: 손마다 동작 색 점
            for (int i = 0; i < camHands.Length; i++)
            {
                camHandMats[i] = Mats.TransparentInstance(Color.white);
                camHandMats[i].renderQueue = 3200;
                camHands[i] = MakeCamQuad(cam, camHandMats[i], Mats.SoftDot, 0.3f);
                camHands[i].transform.localScale = Vector3.one * 0.012f;
            }
            impactMat = Mats.AdditiveInstance(new Color(1f, 0.9f, 0.7f, 0f));
            impactMat.SetTexture("_BaseMap", VignetteTex());
            impact = MakeCamQuad(cam, impactMat, null, 0.121f);
        }

        static Renderer MakeCamQuad(Camera cam, Material m, Texture tex, float dist)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "CamOverlay";
            q.transform.SetParent(cam.transform, false);
            q.transform.localPosition = new Vector3(0, 0, dist);
            q.transform.localScale = new Vector3(0.5f, 0.4f, 1f);
            if (tex) m.SetTexture("_BaseMap", tex);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.enabled = false;
            return r;
        }

        static Texture2D vigTex;
        static Texture2D VignetteTex()
        {
            if (vigTex) return vigTex;
            const int n = 64;
            vigTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - 0.45f) / 0.6f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(d * d * 255));
            }
            vigTex.SetPixels32(px);
            vigTex.Apply(false, true);
            return vigTex;
        }

        public void SetVisible(bool v)
        {
            visible = v;
            panelT.gameObject.SetActive(v);
            if (!v) bossRoot.gameObject.SetActive(false);
        }

        public void Relocalize() { }

        public void Banner(string s, Color c)
        {
            bannerText.text = s;
            bannerText.color = c;
            bannerT = 2.2f;
        }

        public void Hint(string s)
        {
            hintText.text = s;
            hintT = 2.5f;
        }

        public void SetBoss(BossController b, string name)
        {
            boss = b;
            bossText.text = name;
            bossBar.Set(1f, true);
            bossRoot.gameObject.SetActive(true);
        }

        public void ClearBoss()
        {
            boss = null;
            if (bossRoot) bossRoot.gameObject.SetActive(false);
        }

        public void DamageFlash(float strength, Vector3 from)
        {
            vignetteA = Mathf.Max(vignetteA, Mathf.Clamp(0.35f + strength * 0.5f, 0f, 0.85f));
        }

        public void ImpactFlash(float strength)
        {
            impactA = Mathf.Max(impactA, 0.25f * strength);
        }

        void LateUpdate()
        {
            if (!GM) return;
            float dt = Time.unscaledDeltaTime;
            var head = GM.head;

            // 수평 방향으로 느슨하게 따라오기 (멀미 방지)
            var f = head.forward; f.y = 0;
            float targetYaw = f.sqrMagnitude > 1e-4f ? Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg : yawSmooth;
            float diff = Mathf.DeltaAngle(yawSmooth, targetYaw);
            if (firstFrame) { yawSmooth = targetYaw; firstFrame = false; }
            else if (Mathf.Abs(diff) > 15f) yawSmooth += diff * (1f - Mathf.Exp(-dt * 4f));
            else yawSmooth += diff * (1f - Mathf.Exp(-dt * 0.8f));
            follow.position = head.position;
            follow.rotation = Quaternion.Euler(0, yawSmooth, 0);
            // 데스크톱 화면에서는 HUD를 더 크게
            panelT.localScale = Vector3.one * (GM.rig.XRActive ? 1.1f : 1.45f);

            // 비네트
            vignetteA = Mathf.MoveTowards(vignetteA, 0f, dt * 1.2f);
            vignette.enabled = vignetteA > 0.01f;
            Mats.SetColor(vignetteMat, new Color(0.8f, 0f, 0f, vignetteA));
            impactA = Mathf.MoveTowards(impactA, 0f, dt * 2.5f);
            impact.enabled = impactA > 0.01f;
            Mats.SetColor(impactMat, new Color(1f, 0.9f, 0.7f, impactA));

            // 배너/힌트
            bannerT -= dt;
            var bc = bannerText.color; bc.a = Mathf.Clamp01(bannerT / 0.4f); bannerText.color = bc;
            hintT -= dt;
            float ha = Mathf.Clamp01(hintT / 0.4f);
            var hc = hintText.color; hc.a = ha; hintText.color = hc;
            hintPanel.enabled = ha > 0.01f;
            var tc = UiTheme.ToastBg; tc.a = 0.92f * ha; Mats.SetColor(hintPanel.sharedMaterial, tc);

            flatText.text = GM.rig.XRActive ? "" : Loc.Get("flat_mode");
            crosshair.enabled = !GM.rig.XRActive && Cursor.lockState == CursorLockMode.Locked;

            // 웹캠 손동작: 손 위치 점 + 상단 안내에 인식 중인 기술 표시
            bool webcam = !GM.rig.XRActive && ExternalGestures.Active;
            string camInfo = "";
            for (int i = 0; i < camHands.Length; i++)
            {
                var h = ExternalGestures.Hands[CamHandNames[i]];
                bool show = webcam && h.Visible;
                camHands[i].enabled = show;
                if (!show) continue;
                float vx = Mathf.Clamp01((h.pos.x - 0.15f) / 0.7f), vy = Mathf.Clamp01(1f - (h.pos.y - 0.15f) / 0.7f);
                camHands[i].transform.position = GM.rig.cam.ViewportToWorldPoint(new Vector3(vx, vy, 0.3f));
                Mats.SetColor(camHandMats[i], GestureColor(h.gesture));
                camInfo += (camInfo.Length > 0 ? "   " : "") + (Loc.Korean ? (i == 0 ? "왼손 " : "오른손 ") : (i == 0 ? "L " : "R ")) + GestureLabel(h.gesture);
            }
            if (webcam) flatText.text = (Loc.Korean ? "웹캠 손동작 연결됨  |  " : "Webcam gestures on  |  ") + (camInfo.Length > 0 ? camInfo : (Loc.Korean ? "손이 안 보여요" : "No hands"));

            if (!visible) { behindText.text = ""; return; }

            var s = GM.stats;
            hp.Set(s.hp / s.maxHp);
            mana.Set(s.mana / s.maxMana);
            ult.Set(s.ult / 100f);
            xp.Set(s.xp / s.XpToNext);
            hpText.text = Mathf.CeilToInt(s.hp) + " / " + Mathf.CeilToInt(s.maxHp);
            // 이모지·느낌표 없이 상태만. 준비되면 point 색 글자로 눈에 띄게
            ultText.text = s.UltReady ? Loc.Get("ult_ready") : Loc.Get("blast") + " " + Mathf.FloorToInt(s.ult) + "%";
            ultText.color = s.UltReady ? UiTheme.Point : UiTheme.InkMuted;
            int w = Mathf.Max(1, GM.waves.wave);
            waveText.text = w > WaveDirector.FinalWave ? Loc.F("wave_endless", w - WaveDirector.FinalWave) : Loc.F("wave", w) + " / " + WaveDirector.FinalWave;
            if (GM.State == GameState.Tutorial) waveText.text = Loc.Get("tutorial");
            lvText.text = Loc.F("lv", s.level);

            if (GM.rig.XRActive)
                poseText.text = (Loc.Korean ? "왼손 " : "L ") + PoseName(GM.recognizer.PoseLeft) + "   |   " + (Loc.Korean ? "오른손 " : "R ") + PoseName(GM.recognizer.PoseRight);
            else poseText.text = "";

            if (boss)
            {
                bossBar.Set(boss.health.current / boss.health.max);
            }

            // 뒤쪽 근접 경고
            string behind = "";
            if (GM.CombatRunning)
            {
                foreach (var e in EnemyBase.Active)
                {
                    var to = e.transform.position - head.position; to.y = 0;
                    if (to.magnitude < 4.5f && Vector3.Dot(to.normalized, f.normalized) < 0.1f)
                    {
                        float side = Vector3.Dot(to, head.right);
                        behind = side < 0 ? "◀ " + Loc.Get("behind") : Loc.Get("behind") + " ▶";
                        break;
                    }
                }
            }
            behindText.text = behind;
        }

        static string PoseName(PoseKind k)
        {
            switch (k)
            {
                case PoseKind.Fist: return Loc.Korean ? "주먹" : "Fist";
                case PoseKind.Open: return Loc.Korean ? "손바닥" : "Palm";
                case PoseKind.FingerGun: return Loc.Korean ? "손가락 총" : "Finger gun";
                case PoseKind.None: return Loc.Korean ? "인식 안 됨" : "Not tracked";
                default: return "-";
            }
        }
    }
}
