using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Megaton
{
    /// <summary>
    /// 로비 주민 NPC 대화. NPC를 바라보면 머리 위에 말풍선, 내 손이 닿는 곳(NPC 쪽)에 질문 버튼 4개가 뜬다.
    /// 버튼을 누르면 Gemini(에디터에서 키가 있을 때만)가 대답하고, 키가 없거나 실패하면 고정 대답을 한다.
    /// </summary>
    public class NpcChat : MonoBehaviour
    {
        public const int MaxHistory = 12;   // 최근 6턴(질문+대답)
        const float ShowAngle = 28f, HideAngle = 45f;

        Transform bubble, pad;
        Text bubbleText, statusText;
        readonly List<GeminiClient.Turn> history = new List<GeminiClient.Turn>();
        string fullReply = "";
        float revealed;
        bool busy, open;
        float lookAwayTime;

        static readonly string[] QuestionKeys = { "npc_q_where", "npc_q_portal", "npc_q_tips", "npc_q_who" };

        GameManager GM => GameManager.Instance;
        public IReadOnlyList<GeminiClient.Turn> History => history;
        public string CurrentReply => fullReply;
        public bool IsOpen => open;

        void Start()
        {
            fullReply = Loc.Get("npc_greet");
            revealed = fullReply.Length;
        }

        void Update()
        {
            if (!GM) return;
            var head = GM.head;
            var npcHead = transform.position + Vector3.up * 1.6f;
            float ang = Vector3.Angle(head.forward, npcHead - head.position);

            // 바라보면 열고, 크게 벗어난 채 1.5초 지나면 닫기 (질문 버튼을 누르느라 고개를 숙여도 유지)
            if (!open && ang < ShowAngle) Open();
            else if (open)
            {
                bool padLooked = pad && Vector3.Angle(head.forward, pad.position - head.position) < 35f;
                lookAwayTime = (ang > HideAngle && !padLooked) ? lookAwayTime + Time.unscaledDeltaTime : 0f;
                if (lookAwayTime > 1.5f) Close();
            }

            if (open && bubbleText)
            {
                // 타자 효과
                if (revealed < fullReply.Length)
                {
                    revealed = Mathf.Min(fullReply.Length, revealed + Time.unscaledDeltaTime * 32f);
                    bubbleText.text = fullReply.Substring(0, (int)revealed);
                }
                else if (busy) bubbleText.text = new string('.', 1 + (int)(Time.unscaledTime * 3f) % 3);
                else bubbleText.text = fullReply;
                // 말풍선은 항상 나를 바라봄
                bubble.rotation = Quaternion.LookRotation(bubble.position - head.position);
            }
        }

        void Open()
        {
            open = true;
            lookAwayTime = 0f;
            var head = GM.head;
            bool xr = GM.rig.XRActive;

            // 말풍선: NPC 머리 위
            bubble = new GameObject("NpcBubble").transform;
            bubble.SetParent(transform.parent ? transform.parent : transform, false);   // NPC가 몸을 돌려도 말풍선·버튼은 제자리
            bubble.position = transform.position + Vector3.up * 2.25f;
            const float w = 0.9f, h = 0.32f;
            UiTheme.RoundedQuad(bubble, new Vector3(0, 0, 0.004f), new Vector2(w, h), 0.06f, UiTheme.Surface, "Bubble", UiTheme.QueuePanel);
            UiKit.Label(bubble, Loc.Get(GeminiClient.Available ? "npc_name_ai" : "npc_name"), new Vector3(0, h * 0.5f - 0.04f, 0), 0.026f, UiTheme.InkMuted, w - 0.08f, TextAnchor.MiddleLeft, FontStyle.Bold);
            bubbleText = UiKit.Label(bubble, "", new Vector3(0, -0.02f, 0), 0.036f, UiTheme.Ink, w - 0.08f, TextAnchor.MiddleLeft);
            statusText = UiKit.Label(bubble, "", new Vector3(0, -h * 0.5f + 0.03f, 0), 0.02f, UiTheme.InkMuted, w - 0.08f, TextAnchor.MiddleRight);

            // 질문 버튼: 내 앞, NPC 쪽 방향으로 손 닿는 거리
            var toNpc = transform.position - head.position; toNpc.y = 0f; toNpc.Normalize();
            float reach = xr ? 0.45f : 0.8f;
            pad = new GameObject("NpcQuestions").transform;
            pad.SetParent(transform.parent ? transform.parent : transform, false);
            pad.position = head.position + toNpc * reach + Vector3.up * (xr ? -0.22f : -0.12f);
            pad.rotation = Quaternion.LookRotation(pad.position - head.position);
            const float bw = 0.22f, bh = 0.044f, gap = 0.008f;
            float ph = 0.03f + QuestionKeys.Length * (bh + gap) + 0.02f;
            UiTheme.RoundedQuad(pad, new Vector3(0, -ph * 0.5f + 0.02f, 0.004f), new Vector2(bw + 0.03f, ph), UiTheme.RadiusLg, UiTheme.Surface, "Pad", UiTheme.QueuePanel);
            UiKit.Label(pad, Loc.Get("npc_ask"), new Vector3(0, 0.005f, 0), 0.013f, UiTheme.InkMuted, bw, TextAnchor.MiddleCenter, FontStyle.Bold);
            float y = -0.03f;
            foreach (var key in QuestionKeys)
            {
                var k = key;
                PokeButton.Create(pad, Loc.Get(k), new Vector3(0, y, 0), new Vector2(bw, bh), ButtonStyle.Secondary, () => Ask(k), 0.0135f);
                y -= bh + gap;
            }
        }

        void Close()
        {
            open = false;
            if (bubble) Destroy(bubble.gameObject);
            if (pad) Destroy(pad.gameObject);
            bubble = pad = null;
            bubbleText = statusText = null;
        }

        /// <summary>질문하기 (버튼, 테스트). 대답을 기다리는 중에는 무시.</summary>
        public void Ask(string questionKey)
        {
            if (busy) return;
            busy = true;
            string question = Loc.Get(questionKey);
            AddTurn(true, question);
            fullReply = "";
            revealed = 0f;
            if (statusText) statusText.text = "";

            if (!GeminiClient.Available) { Reply(Loc.Get(questionKey + "_a"), false); return; }
            StartCoroutine(GeminiClient.Generate(SystemPrompt(), history, text =>
            {
                if (string.IsNullOrEmpty(text)) Reply(Loc.Get(questionKey + "_a"), true);
                else Reply(text, false);
            }));
        }

        void Reply(string text, bool aiFailed)
        {
            AddTurn(false, text);
            fullReply = text;
            revealed = 0f;
            busy = false;
            if (statusText) statusText.text = aiFailed ? Loc.Get("npc_ai_failed") : "";
            Sfx.Play2D("click", 0.4f);
        }

        void AddTurn(bool fromUser, string text)
        {
            history.Add(new GeminiClient.Turn { fromUser = fromUser, text = text });
            while (history.Count > MaxHistory) history.RemoveAt(0);
            // Gemini 대화는 user 로 시작해야 하므로 맨 앞이 model 이면 버린다
            while (history.Count > 0 && !history[0].fromUser) history.RemoveAt(0);
        }

        static string SystemPrompt()
        {
            string lang = Loc.Korean ? "한국어 존댓말" : "English";
            return
                "You are a friendly villager standing in the lobby village of the VR game MEGATON. " +
                $"Reply in {lang}, 1-2 short sentences, warm and a little playful. Never use emoji. " +
                "Only use these facts; if asked something else, say you don't know. " +
                "Facts: The player fights with bare-hand spells using hand tracking. Five spells: " +
                "Megaton Punch (make a fist and punch forward), Megaton Fire (push an open palm), " +
                "Megaton Thunder (hold a finger-gun), Megaton Defense (raise both palms; raising them right before a hit is a parry that reflects projectiles and stuns enemies), " +
                "Megaton Blast (when the gauge is full, press palms together then spread wide). " +
                "In the lobby there are five portals: Tutorial, Starlit Altar, Twilight Forest, Volcanic Wastes, Frozen Tundra. " +
                "Put a hand inside a portal for a moment to enter. Each map has 10 waves; wave 5 has a guardian boss and wave 10 the Colossus. " +
                "Level-ups let the player pick one of three upgrades. The portals are on the opposite side from the bonfire and the title sign; turn around to find them." +
                "You live in this village and have watched many heroes go through the portals.";
        }
    }
}
