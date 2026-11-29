using NUnit.Framework;
using UnityEngine;

namespace Megaton.Tests
{
    /// <summary>NPC AI 대화: 실제 API를 부르지 않고 파싱·폴백·기록 제한만 검사.</summary>
    public class NpcChatTests
    {
        [TearDown] public void Reset() => GeminiClient.ResetForTests(false);

        [Test]
        public void DotEnv_ParsesKeysQuotesAndComments()
        {
            var d = GeminiClient.ParseDotEnv("# 주석\nGEMINI_API_KEY=\"abc\"\nexport GEMINI_MODEL = 'm1'\nBROKEN\n\n");
            Assert.AreEqual("abc", d["GEMINI_API_KEY"]);
            Assert.AreEqual("m1", d["GEMINI_MODEL"]);
            Assert.IsFalse(d.ContainsKey("BROKEN"));
        }

        [Test]
        public void Response_TextIsExtracted()
        {
            const string json = "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"안녕\"},{\"text\":\"하세요\"}],\"role\":\"model\"},\"finishReason\":\"STOP\"}]}";
            Assert.AreEqual("안녕하세요", GeminiClient.ParseResponseText(json));
            Assert.IsNull(GeminiClient.ParseResponseText("{\"error\":{\"code\":403}}"));
            Assert.IsNull(GeminiClient.ParseResponseText("not json"));
        }

        [Test]
        public void Request_EscapesTextAndUsesRoles()
        {
            var json = GeminiClient.BuildRequestJson("sys \"q\"", new[]
            {
                new GeminiClient.Turn { fromUser = true, text = "a\nb" },
                new GeminiClient.Turn { fromUser = false, text = "c" },
            });
            StringAssert.Contains("\"systemInstruction\"", json);
            StringAssert.Contains("sys \\\"q\\\"", json);
            StringAssert.Contains("a\\nb", json);
            StringAssert.Contains("\"role\":\"user\"", json);
            StringAssert.Contains("\"role\":\"model\"", json);
        }

        [Test]
        public void NoKey_UsesCannedAnswer_AndHistoryIsCapped()
        {
            GeminiClient.ResetForTests(true);   // 키 없음 강제
            Assert.IsFalse(GeminiClient.Available);
            Loc.Korean = true;
            var go = new GameObject("npc");
            var chat = go.AddComponent<NpcChat>();
            for (int i = 0; i < 10; i++) chat.Ask("npc_q_tips");
            Assert.AreEqual(Loc.Get("npc_q_tips_a"), chat.CurrentReply, "키가 없으면 고정 대답");
            Assert.LessOrEqual(chat.History.Count, NpcChat.MaxHistory, "대화 기록은 6턴까지만");
            Assert.IsTrue(chat.History[0].fromUser, "Gemini 대화는 user 로 시작");
            Object.DestroyImmediate(go);
        }
    }
}
