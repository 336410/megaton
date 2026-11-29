using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Megaton
{
    /// <summary>
    /// Google Gemini 텍스트 생성 호출 (개발 테스트 전용).
    /// API 키는 Unity 에디터에서만 읽는다: ① 환경변수 GEMINI_API_KEY ② 프로젝트 루트(Assets 밖) .env.
    /// 출시 빌드에는 키를 읽는 코드가 컴파일되지 않아 키가 들어갈 경로가 없다 → NPC는 고정 대답으로 동작.
    /// 키 값은 절대 로그에 남기지 않는다.
    /// </summary>
    public static class GeminiClient
    {
        public const string DefaultModel = "gemini-3.5-flash-lite";   // 안정·저비용 (2026-11 Google 문서 기준)
        public const string DefaultEndpoint = "https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent";

        static bool loaded;
        static string apiKey, model, endpoint;

        /// <summary>키가 있어 실제 AI 호출이 가능한지 (빌드에서는 항상 false).</summary>
        public static bool Available { get { Load(); return !string.IsNullOrEmpty(apiKey); } }

        /// <summary>테스트용: 설정을 다시 읽거나 강제로 비운다.</summary>
        public static void ResetForTests(bool disable)
        {
            loaded = disable;
            apiKey = null;
            model = DefaultModel;
            endpoint = DefaultEndpoint;
        }

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            model = DefaultModel;
            endpoint = DefaultEndpoint;
#if UNITY_EDITOR
            // ① 환경변수 (사용자 → 프로세스 순)
            apiKey = Env("GEMINI_API_KEY");
            model = Env("GEMINI_MODEL") ?? model;
            endpoint = Env("GEMINI_ENDPOINT") ?? endpoint;
            // ② 프로젝트 루트 .env (Application.dataPath = .../메가톤/Assets → 부모 폴더)
            try
            {
                var path = System.IO.Path.Combine(System.IO.Directory.GetParent(Application.dataPath).FullName, ".env");
                if (System.IO.File.Exists(path))
                {
                    var env = ParseDotEnv(System.IO.File.ReadAllText(path));
                    if (string.IsNullOrEmpty(apiKey) && env.TryGetValue("GEMINI_API_KEY", out var k)) apiKey = k;
                    if (env.TryGetValue("GEMINI_MODEL", out var m) && !string.IsNullOrEmpty(m)) model = m;
                    if (env.TryGetValue("GEMINI_ENDPOINT", out var e) && !string.IsNullOrEmpty(e)) endpoint = e;
                }
            }
            catch (Exception ex) { Debug.LogWarning("[NPC] .env 를 읽지 못했어요: " + ex.Message); }
            Debug.Log("[NPC] Gemini " + (string.IsNullOrEmpty(apiKey) ? "키 없음 → 고정 대답 사용" : "키 확인됨, 모델 " + model));
#endif
        }

#if UNITY_EDITOR
        static string Env(string name)
        {
            var v = Environment.GetEnvironmentVariable(name, EnvironmentVariableTarget.User);
            if (string.IsNullOrEmpty(v)) v = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrEmpty(v) ? null : v.Trim();
        }
#endif

        /// <summary>.env 텍스트 파싱: KEY=VALUE, # 주석, 따옴표 제거.</summary>
        public static Dictionary<string, string> ParseDotEnv(string text)
        {
            var d = new Dictionary<string, string>();
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                if (line.StartsWith("export ")) line = line.Substring(7).Trim();
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var key = line.Substring(0, eq).Trim();
                var val = line.Substring(eq + 1).Trim();
                if (val.Length >= 2 && (val[0] == '"' && val[val.Length - 1] == '"' || val[0] == '\'' && val[val.Length - 1] == '\''))
                    val = val.Substring(1, val.Length - 2);
                d[key] = val;
            }
            return d;
        }

        public struct Turn { public bool fromUser; public string text; }

        /// <summary>요청 JSON 생성 (시스템 지시 + 대화 기록).</summary>
        public static string BuildRequestJson(string system, IList<Turn> history)
        {
            var sb = new StringBuilder();
            sb.Append("{\"systemInstruction\":{\"parts\":[{\"text\":").Append(Json(system)).Append("}]},\"contents\":[");
            for (int i = 0; i < history.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append("{\"role\":\"").Append(history[i].fromUser ? "user" : "model").Append("\",\"parts\":[{\"text\":")
                  .Append(Json(history[i].text)).Append("}]}");
            }
            sb.Append("],\"generationConfig\":{\"maxOutputTokens\":200,\"temperature\":0.8}}");
            return sb.ToString();
        }

        // 응답 파싱용 (JsonUtility 는 필드 이름이 일치하는 클래스만 읽는다)
        [Serializable] class Part { public string text; }
        [Serializable] class Content { public Part[] parts; }
        [Serializable] class Candidate { public Content content; public string finishReason; }
        [Serializable] class Response { public Candidate[] candidates; }

        /// <summary>응답 JSON 에서 첫 후보의 텍스트를 이어 붙여 반환. 없으면 null.</summary>
        public static string ParseResponseText(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                var r = JsonUtility.FromJson<Response>(json);
                if (r?.candidates == null || r.candidates.Length == 0) return null;
                var parts = r.candidates[0].content?.parts;
                if (parts == null) return null;
                var sb = new StringBuilder();
                foreach (var p in parts) if (!string.IsNullOrEmpty(p.text)) sb.Append(p.text);
                var s = sb.ToString().Trim();
                return s.Length == 0 ? null : s;
            }
            catch { return null; }
        }

        /// <summary>
        /// 대화 요청. 성공하면 onDone(텍스트), 실패(키 없음·네트워크·오류 응답)면 onDone(null).
        /// </summary>
        public static IEnumerator Generate(string system, IList<Turn> history, Action<string> onDone)
        {
            Load();
            if (string.IsNullOrEmpty(apiKey)) { onDone(null); yield break; }
            var url = endpoint.Replace("{model}", model);
            var body = Encoding.UTF8.GetBytes(BuildRequestJson(system, history));
            using (var req = new UnityWebRequest(url, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(body);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("x-goog-api-key", apiKey);
                req.timeout = 15;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    // 응답 본문은 오류 설명만 담고 키는 포함하지 않는다
                    Debug.LogWarning($"[NPC] Gemini 호출 실패 ({req.responseCode}): {req.error}\n{Truncate(req.downloadHandler?.text, 400)}");
                    onDone(null);
                    yield break;
                }
                onDone(ParseResponseText(req.downloadHandler.text));
            }
        }

        static string Truncate(string s, int n) => string.IsNullOrEmpty(s) ? "" : (s.Length <= n ? s : s.Substring(0, n) + "…");

        static string Json(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (var c in s ?? "")
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }
    }
}
