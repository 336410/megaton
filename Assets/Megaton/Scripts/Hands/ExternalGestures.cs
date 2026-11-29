using System.Collections.Generic;
using UnityEngine;

namespace Megaton
{
    /// <summary>
    /// 외부 프로그램(친구의 EDITH 웹캠 손동작 서버)이 보내는 손동작을 모아 두는 곳.
    /// EDITHWebSocket 이 받은 메시지를 Receive() 로 넘기면, GameManager 가 PC 화면 모드에서 기술로 바꿔 쓴다.
    /// 손동작 이름: fist / open_palm / point / pinch / thumbs_up / unknown
    /// </summary>
    public static class ExternalGestures
    {
        /// <summary>이 시간 동안 소식이 없으면 그 손은 화면에서 사라진 것으로 본다.</summary>
        public const float StaleAfter = 0.35f;

        public class Hand
        {
            public string gesture = "unknown";
            public Vector2 pos = new Vector2(0.5f, 0.5f);   // 웹캠 화면 기준 0~1 (좌우 반전 적용됨, y는 위→아래)
            public float lastSeen = -10f;
            public bool Visible => Time.unscaledTime - lastSeen < StaleAfter;
        }

        public struct Edge { public string hand, gesture; public Vector2 pos; }

        static readonly Dictionary<string, Hand> hands = new Dictionary<string, Hand>
        {
            { "Left", new Hand() }, { "Right", new Hand() },
        };
        static readonly Queue<Edge> edges = new Queue<Edge>();
        static float lastMessage = -10f;

        /// <summary>최근에 손동작 데이터를 받고 있는지 (서버 연결 + 손이 보임).</summary>
        public static bool Active => Time.unscaledTime - lastMessage < 1f;

        public static IReadOnlyDictionary<string, Hand> Hands => hands;

        /// <summary>서버에서 받은 손동작 한 건. 동작이 바뀐 순간(새로 쥔 주먹 등)은 이벤트로 쌓는다.</summary>
        public static void Receive(string hand, string gesture, float x, float y)
        {
            if (string.IsNullOrEmpty(hand) || !hands.TryGetValue(hand, out var h)) return;
            gesture = string.IsNullOrEmpty(gesture) ? "unknown" : gesture;
            bool wasVisible = h.Visible;
            string prev = wasVisible ? h.gesture : "unknown";
            h.gesture = gesture;
            h.pos = new Vector2(Mathf.Clamp01(x), Mathf.Clamp01(y));
            h.lastSeen = Time.unscaledTime;
            lastMessage = Time.unscaledTime;
            if (prev != gesture && gesture != "unknown")
            {
                edges.Enqueue(new Edge { hand = hand, gesture = gesture, pos = h.pos });
                while (edges.Count > 8) edges.Dequeue();   // 밀린 이벤트가 한꺼번에 터지지 않게
            }
        }

        /// <summary>새로 바뀐 손동작을 하나 꺼낸다.</summary>
        public static bool TryConsumeEdge(out Edge e)
        {
            if (edges.Count > 0) { e = edges.Dequeue(); return true; }
            e = default;
            return false;
        }

        public static void ClearEdges() => edges.Clear();

        /// <summary>지금 어느 손이든 이 동작을 유지하고 있으면 true, 그 손 위치를 돌려준다.</summary>
        public static bool Held(string gesture, out Vector2 pos)
        {
            foreach (var kv in hands)
            {
                var h = kv.Value;
                if (h.Visible && h.gesture == gesture) { pos = h.pos; return true; }
            }
            pos = new Vector2(0.5f, 0.5f);
            return false;
        }

        public static bool Held(string gesture) => Held(gesture, out _);

        /// <summary>테스트용 초기화.</summary>
        public static void ResetAll()
        {
            foreach (var h in hands.Values) { h.gesture = "unknown"; h.lastSeen = -10f; }
            edges.Clear();
            lastMessage = -10f;
        }
    }
}
