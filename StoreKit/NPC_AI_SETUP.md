# 로비 주민 NPC AI 대화 설정 (개발 테스트 전용)

로비의 주민 NPC를 바라보면 질문 버튼이 뜨고, Google Gemini가 대답해요.
**Unity 에디터에서만** 동작하고, 출시 빌드에서는 키를 읽는 코드 자체가 들어가지 않아 NPC가 미리 써 둔 고정 대답을 해요.

## ⚠️ 먼저: 채팅에 붙여 넣었던 키는 폐기하세요
대화 기록에 남은 키는 유출된 것으로 보고, Google AI Studio(또는 Google Cloud 콘솔)에서 **삭제 후 새로 발급**하세요.
새 키는 채팅, 이메일, `Assets` 폴더에 넣지 마세요.

## 키 넣는 방법 (둘 중 하나)

### 방법 1. Windows 환경변수 (추천)
PowerShell에서 실행한 뒤 Unity Hub와 Unity를 다시 켜세요:
```powershell
setx GEMINI_API_KEY "새로_발급한_키"
```

### 방법 2. 프로젝트 루트 `.env` 파일
`C:\Users\yumwo\메가톤\.env` (Assets **밖**, `Assets` 폴더와 같은 위치)에 아래처럼 적으세요:
```
GEMINI_API_KEY=새로_발급한_키
# 선택
# GEMINI_MODEL=gemini-3.5-flash-lite
# GEMINI_ENDPOINT=https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent
```
- 이 파일은 Unity 빌드에 포함되지 않아요.
- 나중에 git을 쓰게 되면 `.gitignore`에 `.env`를 꼭 추가하세요.

## 확인
1. Unity 에디터에서 ▶ Play
2. Console 창에 `[NPC] Gemini 키 확인됨, 모델 …` 이 보이면 연결된 거예요 (키 값은 출력하지 않아요)
3. 로비에서 왼쪽 주민을 바라보면 말풍선과 질문 버튼 4개가 떠요 → 버튼을 누르면 AI가 대답해요
4. 말풍선에 "AI 연결 실패"가 뜨면 Console의 `[NPC] Gemini 호출 실패 (상태코드)`를 확인하세요
   - 401/403: 키가 틀렸거나, Vertex AI 키라면 `GEMINI_ENDPOINT`를 Vertex 주소로 바꿔야 해요
   - 404: `GEMINI_MODEL` 이름 확인
   - 429: 무료 사용량 한도 초과

## 출시하려면
플레이어 모두가 AI 대화를 쓰게 하려면 키를 게임에 넣으면 안 되고, 키를 가진 **중계 서버**가 필요해요. 필요해지면 말씀해 주세요.
