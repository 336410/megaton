using NativeWebSocket;   // Assets/ThirdParty/NativeWebSocket (Apache 2.0)
using UnityEngine;


public class EDITHWebSocket : MonoBehaviour
{
    WebSocket websocket;
    string lastLogged;

    /// <summary>EDITH 서버가 보내는 손동작 메시지 형식.</summary>
    [System.Serializable]
    class GestureMessage
    {
        public string hand;
        public string gesture;
        public float x;
        public float y;
    }

    /// <summary>
    /// 메가톤 게임 씬이 시작되면 이 스크립트를 자동으로 붙인다 (씬에 직접 붙일 필요 없음).
    /// Unity 테스트처럼 다른 씬으로 시작할 때는 붙이지 않는다.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindAnyObjectByType<EDITHWebSocket>()) return;
        if (!FindAnyObjectByType<Megaton.Bootstrap>()) return;
        var go = new GameObject("EDITHWebSocket");
        DontDestroyOnLoad(go);
        go.AddComponent<EDITHWebSocket>();
    }


    async void Start()
    {
        websocket = new WebSocket("ws://127.0.0.1:8765");


        websocket.OnOpen += () =>
        {
            Debug.Log("EDITH Python 연결 성공!");
            failures = 0;
        };


        websocket.OnError += (e) =>
        {
            // 서버가 아직 안 켜져 있으면 2초마다 다시 시도하므로, 오류는 처음 한 번만 알린다
            if (failures++ == 0) Debug.LogWarning("EDITH 서버에 연결하지 못했어요 (" + e + "). 서버를 켜면 자동으로 다시 연결돼요.");
        };


        websocket.OnClose += (e) =>
        {
            if (failures == 0) Debug.Log("WebSocket 연결 종료");
            retryAt = Time.unscaledTime + 2f;
        };


        websocket.OnMessage += (bytes) =>
        {
            string message = System.Text.Encoding.UTF8.GetString(bytes);

            // {"hand":"Right","gesture":"fist","x":0.5,"y":0.4} → 게임 기술 입력으로 넘김
            GestureMessage data = null;
            try { data = JsonUtility.FromJson<GestureMessage>(message); } catch { }
            if (data == null || string.IsNullOrEmpty(data.hand))
            {
                Debug.Log("Python 데이터 수신: " + message);
                return;
            }
            Megaton.ExternalGestures.Receive(data.hand, data.gesture, data.x, data.y);

            // 초당 30번 오므로 손동작이 바뀔 때만 기록
            string key = data.hand + ":" + data.gesture;
            if (key != lastLogged)
            {
                lastLogged = key;
                Debug.Log("Python 데이터 수신: " + message);
            }
        };


        await websocket.Connect();
    }


    void Update()
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        websocket?.DispatchMessageQueue();
#endif
        // 연결이 끊겼거나 처음에 실패했으면 2초마다 다시 연결 (서버를 나중에 켜도 됨)
        if (websocket != null && websocket.State == WebSocketState.Closed && retryAt > 0f && Time.unscaledTime >= retryAt)
        {
            retryAt = 0f;
            _ = websocket.Connect();
        }
    }

    float retryAt;
    int failures;


    async void OnApplicationQuit()
    {
        if (websocket != null)
        {
            await websocket.Close();
        }
    }
}