using System;
using UnityEngine;
using UnityEngine.UI;

namespace Megaton
{
    /// <summary>
    /// 월드 공간 UI 도구. 글꼴은 게임에 포함된 나눔스퀘어(Resources/Megaton/Fonts)를 쓰고,
    /// 파일이 없으면 Windows 기본 '맑은 고딕'으로 대신한다.
    /// </summary>
    public static class UiKit
    {
        /// <summary>전체 글자 크기 배율.</summary>
        public const float TextScale = 1.3f;

        static Font font, boldFont;
        static bool boldLooked;

        /// <summary>Resources/Megaton/Fonts 의 나눔스퀘어. bold=true 면 굵은(B/ExtraBold) 파일, 아니면 보통(R) 파일.</summary>
        static Font LoadBundled(bool bold)
        {
            var all = Resources.LoadAll<Font>("Megaton/Fonts");
            if (all == null || all.Length == 0) return null;
            // 파일 이름 끝 예: 나눔스퀘어 NanumSquareR / B / EB / L, 나눔스퀘어 네오 NanumSquareNeo-bRg / cBd / dEb / aLt
            var prefer = bold ? new[] { "squareb", "cbd", "squareeb", "deb", "bold" }
                              : new[] { "squarer", "brg", "regular" };
            foreach (var key in prefer)
                foreach (var f in all)
                    if (f.name.ToLowerInvariant().Replace("_", "").Replace("-", "").Contains(key)) return f;
            return bold ? null : all[0];
        }

        /// <summary>굵은 글꼴 파일 (없으면 null → 보통 글꼴을 굵게 그림).</summary>
        public static Font BoldFont
        {
            get
            {
                if (!boldLooked) { boldLooked = true; boldFont = LoadBundled(true); }
                return boldFont;
            }
        }

        public static Font Font
        {
            get
            {
                if (font) return font;
                // 나눔스퀘어 (네이버, SIL OFL): Resources/Megaton/Fonts 에 넣은 파일을 게임에 함께 포함
                font = LoadBundled(false);
                if (font) return font;
                try { font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Segoe UI", "Arial" }, 64); }
                catch { font = null; }
                if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        /// <summary>월드 공간 텍스트. size = 글자 높이(m).</summary>
        public static Text Text(Transform parent, string s, Vector3 localPos, float size, Color color,
            float widthMeters = 1.2f, TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal, bool outline = true)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            // 글자 크기와 상관없이 항상 고해상도(96px)로 그린 뒤 축소해서 선명하게 표시
            size *= TextScale;
            const int fs = 96;
            float metersPerUnit = size / fs;
            go.transform.localScale = Vector3.one * metersPerUnit;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(widthMeters / metersPerUnit, fs * 6f);

            var tgo = new GameObject("t", typeof(RectTransform));
            tgo.transform.SetParent(go.transform, false);
            var trt = (RectTransform)tgo.transform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            var t = tgo.AddComponent<Text>();
            // 굵은 글씨는 굵은 글꼴 파일이 있으면 그것을 그대로 사용 (가짜 굵게보다 선명)
            bool realBold = style == FontStyle.Bold && BoldFont;
            t.font = realBold ? BoldFont : Font;
            t.fontSize = fs;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = realBold ? FontStyle.Normal : style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.text = s;
            // 회색 패널 위 UI 글자는 평평하게(디자인 시스템), 허공에 뜬 전투 글자만 외곽선으로 가독성 확보
            if (outline)
            {
                var shadow = tgo.AddComponent<Outline>();
                shadow.effectColor = new Color(0, 0, 0, 0.6f);
                shadow.effectDistance = new Vector2(fs * 0.04f, -fs * 0.04f);
            }
            return t;
        }

        /// <summary>패널 위 UI 글자 (외곽선 없음).</summary>
        public static Text Label(Transform parent, string s, Vector3 localPos, float size, Color color,
            float widthMeters, TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal)
            => Text(parent, s, localPos, size, color, widthMeters, anchor, style, false);

        /// <summary>둥근 모서리 패널 (디자인 시스템 회색 면).</summary>
        public static GameObject Panel(Transform parent, Vector3 localPos, Vector2 size, Color c, float radius = UiTheme.RadiusLg)
        {
            var mr = UiTheme.RoundedQuad(parent, localPos, size, radius, c, "Panel", UiTheme.QueuePanel);
            return mr.gameObject;
        }
    }

    /// <summary>쿼드로 만든 게이지 바.</summary>
    public class Bar : MonoBehaviour
    {
        Transform fill;
        float width;
        float shown = 1f;
        public float target = 1f;

        public static Bar Create(Transform parent, Vector3 localPos, float width, float height, Color fillColor)
        {
            var go = new GameObject("Bar");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var b = go.AddComponent<Bar>();
            b.width = width;
            UiKit.Panel(go.transform, Vector3.zero, new Vector2(width + 0.006f, height + 0.006f), UiTheme.Track, (height + 0.006f) * 0.5f);
            var f = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.Object.Destroy(f.GetComponent<Collider>());
            f.transform.SetParent(go.transform, false);
            f.transform.localPosition = new Vector3(0, 0, -0.001f);
            f.transform.localScale = new Vector3(width, height, 1);
            var mr = f.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Mats.Unlit(fillColor);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            b.fill = f.transform;
            return b;
        }

        public void Set(float v01, bool instant = false)
        {
            target = Mathf.Clamp01(v01);
            if (instant) shown = target;
            Apply();
        }

        void Update()
        {
            shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * 2.5f);
            Apply();
        }

        void Apply()
        {
            if (!fill) return;
            var s = fill.localScale; s.x = Mathf.Max(0.0001f, width * shown); fill.localScale = s;
            fill.localPosition = new Vector3(-width * 0.5f + s.x * 0.5f, 0, -0.001f);
        }
    }

    /// <summary>디자인 시스템 버튼 종류.</summary>
    public enum ButtonStyle
    {
        Primary,    // 주 버튼: primary 면 + 흰 글자 (한 화면에 하나)
        Secondary,  // 보조 버튼: row 회색 면 + ink 글자
        Danger,     // 종료·삭제: row 회색 면 + danger 글자 (빨간 면 금지)
        Card,       // 강화 카드: row 면, 내용은 호출 쪽에서 채움
        Icon,       // 원형 아이콘 버튼 (손목 일시정지)
    }

    /// <summary>
    /// 검지로 누르는 버튼 (데스크톱 모드에서는 마우스 클릭).
    /// 누르면 0.97로 빠르게 꾹(140ms), 떼면 살짝 넘쳤다 돌아옴(550ms 스프링). 눌림 때 16% 밝게.
    /// </summary>
    public class PokeButton : MonoBehaviour
    {
        public Action onPress;
        public UnityEngine.UI.Text label;
        public ButtonStyle style;
        Transform visual;
        Material mat;
        Color faceColor;
        float cooldown;
        float pressT = 10f;          // 눌린 뒤 지난 시간
        float pressScale = UiTheme.PressScale;
        static float lastGlobalPress = -10f;

        public static PokeButton Create(Transform parent, string text, Vector3 localPos, Vector2 size, ButtonStyle style, Action onPress, float textSize = 0.024f)
        {
            var go = new GameObject("Button_" + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var b = go.AddComponent<PokeButton>();
            b.onPress = onPress;
            b.style = style;

            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(size.x, size.y, 0.08f);

            Color face, ink;
            float radius = UiTheme.RadiusMd;
            switch (style)
            {
                case ButtonStyle.Primary: face = UiTheme.Primary; ink = UiTheme.OnPrimary; break;
                case ButtonStyle.Danger: face = UiTheme.Row; ink = UiTheme.Danger; break;
                case ButtonStyle.Card: face = UiTheme.Row; ink = UiTheme.Ink; radius = UiTheme.RadiusLg; break;
                case ButtonStyle.Icon: face = UiTheme.Row; ink = UiTheme.Ink; radius = Mathf.Min(size.x, size.y) * 0.5f; b.pressScale = UiTheme.PressScaleKey; break;
                default: face = UiTheme.Row; ink = UiTheme.Ink; break;
            }
            b.faceColor = face;

            // 시각 요소는 visual 아래에 모아 눌림 크기 애니메이션을 함께 받는다
            b.visual = new GameObject("Visual").transform;
            b.visual.SetParent(go.transform, false);
            var mr = UiTheme.RoundedQuad(b.visual, Vector3.zero, size, radius, face, "Face");
            b.mat = mr.sharedMaterial;

            if (!string.IsNullOrEmpty(text))
                b.label = UiKit.Label(b.visual, text, new Vector3(0, 0, -0.002f), textSize, ink, size.x * 0.9f,
                    TextAnchor.MiddleCenter, style == ButtonStyle.Primary ? FontStyle.Bold : FontStyle.Normal);
            return b;
        }

        /// <summary>버튼 안에 다른 UI를 붙일 부모 (눌림 애니메이션 공유).</summary>
        public Transform Content => visual;

        public void SetText(string s) { if (label) label.text = s; }

        void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<Fingertip>() == null) return;
            Press();
        }

        public void Press()
        {
            if (cooldown > 0f || Time.unscaledTime - lastGlobalPress < 0.3f || !isActiveAndEnabled) return;
            cooldown = 0.45f;
            lastGlobalPress = Time.unscaledTime;
            pressT = 0f;
            Sfx.Play2D("click", 0.8f);
            onPress?.Invoke();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            cooldown -= dt;
            pressT += dt;
            float scale = 1f, bright = 0f;
            if (pressT < UiTheme.PressDuration)
            {
                // 누름: ease-squish 로 빠르게 꾹
                float k = UiTheme.EaseSquish(pressT / UiTheme.PressDuration);
                scale = Mathf.Lerp(1f, pressScale, k);
                bright = 0.16f * k;
            }
            else if (pressT < UiTheme.PressDuration + UiTheme.ReleaseDuration)
            {
                // 뗌: ease-spring 으로 살짝 넘쳤다 복귀
                float k = UiTheme.EaseSpring((pressT - UiTheme.PressDuration) / UiTheme.ReleaseDuration);
                scale = Mathf.LerpUnclamped(pressScale, 1f, k);
                bright = 0.16f * (1f - Mathf.Clamp01(k));
            }
            if (visual) visual.localScale = Vector3.one * scale;
            if (mat) Mats.SetColor(mat, UiTheme.Lighten(faceColor, bright));
        }

        void OnDestroy() { if (mat) Destroy(mat); }
    }
}
