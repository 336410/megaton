using System;
using System.Collections.Generic;
using UnityEngine;

namespace Megaton
{
    /// <summary>
    /// 손이 닿는 거리(약 0.5m)에 띄우는 메뉴. 검지로 눌러 선택한다.
    /// 왼손 손바닥을 얼굴 쪽으로 돌리면 손목 위에 일시정지 버튼이 나타난다.
    /// </summary>
    public class Menus : MonoBehaviour
    {
        Transform root;
        Action backAction;
        PokeButton wristButton;
        Transform wristRoot;

        GameManager GM => GameManager.Instance;

        public static Menus Create(Transform parent)
        {
            var go = new GameObject("Menus");
            go.transform.SetParent(parent, false);
            var m = go.AddComponent<Menus>();
            m.root = new GameObject("MenuRoot").transform;
            m.root.SetParent(go.transform, false);
            m.wristRoot = new GameObject("WristMenu").transform;
            m.wristRoot.SetParent(go.transform, false);
            // 아이콘 버튼 (원형, 44mm)
            m.wristButton = PokeButton.Create(m.wristRoot, "II", Vector3.zero, new Vector2(0.044f, 0.044f), ButtonStyle.Icon, () => GameManager.Instance.Pause(), 0.018f);
            m.wristRoot.gameObject.SetActive(false);
            return m;
        }

        void Clear()
        {
            for (int i = root.childCount - 1; i >= 0; i--) Destroy(root.GetChild(i).gameObject);
        }

        const float RefollowAngle = 50f; // 메뉴가 시선에서 이만큼 벗어나면 다시 앞으로 옴
        Vector3 targetPos;
        Quaternion targetRot;
        float offViewTime;
        bool following;

        /// <summary>
        /// 실제 시선 정중앙에 메뉴를 놓는다.
        /// 하늘이나 바닥을 보고 있어도 보이는 곳에 뜨고, 정확히 위를 봐도 방향이 틀어지지 않는다.
        /// 이미 보이는 메뉴를 다시 그릴 때(설정 변경 등)는 위치를 유지한다.
        /// </summary>
        void Place()
        {
            if (root.gameObject.activeSelf && AngleFromGaze() < RefollowAngle * 0.8f) return;
            ComputeTarget();
            root.SetPositionAndRotation(targetPos, targetRot);
            root.gameObject.SetActive(true);
            offViewTime = 0f;
            following = false;
        }

        /// <summary>
        /// 시선 정중앙에 화면과 평행하게 배치 (하늘/바닥을 보고 있어도 잘리거나 기울어지지 않음).
        /// 위쪽 방향도 머리 기울기에 맞춰 글자가 똑바로 보이게 한다.
        /// </summary>
        void ComputeTarget()
        {
            var head = GM.head;
            var dir = head.forward;
            float dist = GM.rig.XRActive ? 0.5f : 0.6f;
            // VR에서는 손으로 누르기 편하게 시선보다 살짝 아래 (머리 기준 아래쪽)
            targetPos = head.position + dir * dist - head.up * (GM.rig.XRActive ? 0.06f : 0f);
            targetRot = Quaternion.LookRotation(dir, head.up);
        }

        float AngleFromGaze()
        {
            var head = GM.head;
            return Vector3.Angle(head.forward, root.position - head.position);
        }

        /// <summary>메뉴 창이 열려 있는지 (로비 커서 제어용).</summary>
        public bool IsOpen => root && root.gameObject.activeSelf;

        public void Hide()
        {
            Clear();
            root.gameObject.SetActive(false);
        }

        // ---------------- 공통 레이아웃 (포인트 디자인 시스템) ----------------
        // 시트: surface 면 + 모서리 28 / 제목 ink / 보조 줄 ink-muted / 버튼 54mm, 간격 8mm
        const float SheetW = 0.40f, BtnW = 0.34f, BtnH = 0.054f, BtnGap = 0.008f, Pad = 0.024f;

        void Layout(string title, string sub, List<(string label, Action act, ButtonStyle style)> buttons, float titleSize = 0.028f, string caption = null)
        {
            Clear();
            Place();
            float titleH = titleSize * UiKit.TextScale * 1.3f;
            float subH = string.IsNullOrEmpty(sub) ? 0f : 0.016f * UiKit.TextScale * 1.4f * (sub.Split('\n').Length) + 0.006f;
            float btnsH = buttons.Count * BtnH + (buttons.Count - 1) * BtnGap;
            float capH = string.IsNullOrEmpty(caption) ? 0f : 0.03f;
            float h = Pad + titleH + subH + 0.016f + btnsH + capH + Pad;

            float top = h * 0.5f;
            UiKit.Panel(root, new Vector3(0, 0, 0.004f), new Vector2(SheetW, h), UiTheme.Surface, UiTheme.RadiusXl);
            float y = top - Pad - titleH * 0.5f;
            UiKit.Label(root, title, new Vector3(0, y, 0), titleSize, UiTheme.Ink, SheetW - Pad * 2, TextAnchor.MiddleCenter, FontStyle.Bold);
            y -= titleH * 0.5f;
            if (subH > 0f)
            {
                y -= subH * 0.5f;
                UiKit.Label(root, sub, new Vector3(0, y, 0), 0.016f, UiTheme.InkMuted, SheetW - Pad * 2);
                y -= subH * 0.5f;
            }
            y -= 0.016f;
            for (int i = 0; i < buttons.Count; i++)
            {
                var bt = buttons[i];
                y -= BtnH * 0.5f;
                PokeButton.Create(root, bt.label, new Vector3(0, y, 0), new Vector2(BtnW, BtnH), bt.style, bt.act, 0.018f);
                y -= BtnH * 0.5f + BtnGap;
            }
            if (capH > 0f)
                UiKit.Label(root, caption, new Vector3(0, y - capH * 0.5f + BtnGap, 0), 0.012f, UiTheme.InkMuted, SheetW - Pad * 2);
            RaiseQueues(root);
        }

        /// <summary>
        /// 메뉴는 HUD보다 항상 위에 보이도록 그리기 순서를 한 단계 올린다
        /// (HUD: 패널 2980 / 면 2990 / 글자 3000 → 메뉴: +130).
        /// </summary>
        void RaiseQueues(Transform t)
        {
            const int Offset = 130;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
                if (r.sharedMaterial && r.sharedMaterial.renderQueue < 3100) r.sharedMaterial.renderQueue += Offset;
            foreach (var g in t.GetComponentsInChildren<UnityEngine.UI.Text>(true))
            {
                var m = new Material(g.materialForRendering) { renderQueue = 3000 + Offset };
                g.material = m;
            }
        }

        // 타이틀 메뉴는 시작 로비(Lobby)로 바뀌었다: 포털로 맵/튜토리얼 선택, 안내판에서 설정·종료

        public static void Quit()
        {
            SaveSystem.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void ShowPause()
        {
            Layout(Loc.Get("paused"), "", new List<(string, Action, ButtonStyle)>
            {
                (Loc.Get("resume"), () => GM.Resume(), ButtonStyle.Primary),
                (Loc.Get("settings"), () => ShowSettings(ShowPause), ButtonStyle.Secondary),
                (Loc.Get("to_title"), () => GM.ShowTitle(), ButtonStyle.Danger),
            });
        }

        public void ShowHandsLost()
        {
            Clear();
            Place();
            UiKit.Panel(root, new Vector3(0, 0.03f, 0.004f), new Vector2(SheetW, 0.13f), UiTheme.Surface, UiTheme.RadiusXl);
            UiKit.Label(root, Loc.Get("hands_lost_title"), new Vector3(0, 0.06f, 0), 0.026f, UiTheme.Ink, SheetW - Pad * 2, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Label(root, Loc.Get("no_hands"), new Vector3(0, 0.01f, 0), 0.015f, UiTheme.InkMuted, SheetW - Pad * 2);
            RaiseQueues(root);
        }

        public void ShowSettings(Action back)
        {
            backAction = back;
            var d = SaveSystem.Data;
            string sensLabel = d.sensitivity < 0.75f ? (Loc.Korean ? "엄격" : "Strict") : d.sensitivity > 1.25f ? (Loc.Korean ? "매우 쉬움" : "Very easy") :
                d.sensitivity > 1.05f ? (Loc.Korean ? "쉬움" : "Easy") : d.sensitivity < 0.95f ? (Loc.Korean ? "조금 엄격" : "Slightly strict") : (Loc.Korean ? "보통" : "Normal");
            Layout(Loc.Get("settings"), "", new List<(string, Action, ButtonStyle)>
            {
                (Loc.Get("language"), () => { d.korean = !d.korean; Apply(); }, ButtonStyle.Secondary),
                (Loc.Get(d.seated ? "seated_on" : "seated_off"), () => { d.seated = !d.seated; Apply(); }, ButtonStyle.Secondary),
                (Loc.F("sensitivity", sensLabel), () => { d.sensitivity = d.sensitivity >= 1.39f ? 0.6f : Mathf.Round((d.sensitivity + 0.2f) * 10f) / 10f; Apply(); }, ButtonStyle.Secondary),
                (Loc.F("volume", Mathf.RoundToInt(d.volume * 100)), () => { d.volume = d.volume >= 0.99f ? 0f : Mathf.Min(1f, d.volume + 0.2f); Apply(); }, ButtonStyle.Secondary),
                (Loc.Get(d.highQuality ? "quality_hi" : "quality_lo"), () => { d.highQuality = !d.highQuality; Apply(); }, ButtonStyle.Secondary),
                (Loc.Get("recenter"), () => { GM.rig.Calibrate(d.seated); }, ButtonStyle.Secondary),
                (Loc.Get("back"), () => backAction?.Invoke(), ButtonStyle.Primary),
            });

            void Apply()
            {
                SaveSystem.Save();
                GM.ApplySettings();
                ShowSettings(backAction);
            }
        }

        /// <summary>
        /// 강화 선택: surface 시트 위에 row 카드 3장. 카드 색은 기술 분류를 알려주는 작은 점에만 쓰고,
        /// 이름 ink / 설명 ink-muted / 이미 가진 강화는 회색 배지로 단계 표시.
        /// </summary>
        public void ShowUpgrades(List<Upgrade> choices)
        {
            Clear();
            Place();
            float w = 0.17f, ch = 0.21f, gap = 0.012f;
            float sheetW = choices.Count * w + (choices.Count - 1) * gap + Pad * 2;
            float titleH = 0.028f * UiKit.TextScale * 1.3f;
            float sheetH = Pad + titleH + 0.016f + ch + Pad;
            UiKit.Panel(root, new Vector3(0, 0, 0.004f), new Vector2(sheetW, sheetH), UiTheme.Surface, UiTheme.RadiusXl);
            float top = sheetH * 0.5f;
            UiKit.Label(root, Loc.Get("levelup_title"), new Vector3(0, top - Pad - titleH * 0.5f, 0), 0.028f, UiTheme.Ink, sheetW - Pad * 2, TextAnchor.MiddleCenter, FontStyle.Bold);
            float cy = top - Pad - titleH - 0.016f - ch * 0.5f;
            for (int i = 0; i < choices.Count; i++)
            {
                var u = choices[i];
                float x = (i - (choices.Count - 1) * 0.5f) * (w + gap);
                var b = PokeButton.Create(root, "", new Vector3(x, cy, 0), new Vector2(w, ch), ButtonStyle.Card, () => GM.ChooseUpgrade(u));
                var c = b.Content;
                float inner = w - 0.028f;
                // 분류 점 (기술 색) + 이름
                UiTheme.RoundedQuad(c, new Vector3(-inner * 0.5f + 0.006f, ch * 0.5f - 0.028f, -0.002f), new Vector2(0.012f, 0.012f), 0.006f, u.color, "Dot", UiTheme.QueueDetail);
                UiKit.Label(c, u.Name, new Vector3(0.006f, ch * 0.5f - 0.028f, -0.002f), 0.018f, UiTheme.Ink, inner - 0.012f, TextAnchor.MiddleLeft, FontStyle.Bold);
                UiKit.Label(c, u.Desc, new Vector3(0, -0.005f, -0.002f), 0.0135f, UiTheme.InkMuted, inner, TextAnchor.MiddleLeft);
                int st = GM.upgrades.Stacks(u.id);
                if (st > 0)
                {
                    var badgePos = new Vector3(-inner * 0.5f + 0.022f, -ch * 0.5f + 0.022f, -0.002f);
                    UiTheme.RoundedQuad(c, badgePos, new Vector2(0.044f, 0.02f), 0.01f, UiTheme.BadgeBg, "Badge", UiTheme.QueueDetail);
                    UiKit.Label(c, "Lv " + (st + 1), badgePos + new Vector3(0, 0, -0.001f), 0.011f, UiTheme.Ink, 0.044f, TextAnchor.MiddleCenter, FontStyle.Bold);
                }
            }
            RaiseQueues(root);
        }

        public void ShowResult(bool victory, int wave, int kills, int level)
        {
            var buttons = new List<(string, Action, ButtonStyle)>();
            if (victory) buttons.Add((Loc.Get("endless"), () => GM.ContinueEndless(), ButtonStyle.Primary));
            buttons.Add((Loc.Get("retry"), () => GM.StartRun(), victory ? ButtonStyle.Secondary : ButtonStyle.Primary));
            buttons.Add((Loc.Get("to_title"), () => GM.ShowTitle(), ButtonStyle.Secondary));
            Layout(Loc.Get(victory ? "result_victory" : "result_defeat"), Loc.F("result", wave, kills, level) + "\n" + Loc.F("best", SaveSystem.Data.bestWave), buttons);
        }
        void Update()
        {
            if (!GM) return;

            // 메뉴가 열려 있는데 시선이 크게 벗어나 있으면 잠시 후 부드럽게 시선 앞으로 이동
            if (root.gameObject.activeSelf)
            {
                if (AngleFromGaze() > RefollowAngle) offViewTime += Time.unscaledDeltaTime;
                else offViewTime = 0f;
                if (offViewTime > 0.6f) { ComputeTarget(); offViewTime = 0f; following = true; }
                if (following)
                {
                    float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 6f);
                    root.SetPositionAndRotation(Vector3.Lerp(root.position, targetPos, k), Quaternion.Slerp(root.rotation, targetRot, k));
                    if ((root.position - targetPos).sqrMagnitude < 1e-5f) following = false;
                }
            }
            // 손목 일시정지 버튼
            bool show = false;
            if (GM.rig.XRActive && (GM.State == GameState.Playing || GM.State == GameState.Tutorial))
            {
                var L = GM.hands.left;
                if (L.tracked)
                {
                    var toHead = (GM.head.position - L.PalmPos).normalized;
                    if (Vector3.Dot(L.PalmNormal, toHead) > 0.65f && L.velocity.magnitude < 0.5f)
                    {
                        show = true;
                        var wrist = L.j[J.Wrist];
                        wristRoot.position = wrist + Vector3.up * 0.07f - L.FingersDir * 0.02f;
                        wristRoot.rotation = Quaternion.LookRotation(wristRoot.position - GM.head.position);
                    }
                }
            }
            if (wristRoot.gameObject.activeSelf != show) wristRoot.gameObject.SetActive(show);
        }
    }
}
