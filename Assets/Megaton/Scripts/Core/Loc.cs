using System.Collections.Generic;

namespace Megaton
{
    /// <summary>한국어/영어 문자열 테이블.</summary>
    public static class Loc
    {
        public static bool Korean = true;

        static readonly Dictionary<string, string[]> T = new Dictionary<string, string[]>
        {
            // 공통 / 타이틀
            {"title", new[]{"메가톤", "MEGATON"}},
            {"subtitle", new[]{"손으로 싸우는 VR 액션 RPG", "A hand-tracked VR action RPG"}},
            {"start", new[]{"시작", "START"}},
            {"tutorial", new[]{"튜토리얼", "TUTORIAL"}},
            {"settings", new[]{"설정", "SETTINGS"}},
            {"map", new[]{"맵: {0}", "Map: {0}"}},
            {"theme_night", new[]{"밤하늘 제단", "Starlit Altar"}},
            {"theme_forest", new[]{"황혼의 숲", "Twilight Forest"}},
            {"theme_volcano", new[]{"화산 용암지대", "Volcanic Wastes"}},
            {"theme_snow", new[]{"설원", "Frozen Tundra"}},
            {"theme_lobby", new[]{"로비", "Lobby"}},
            // 로비 주민 NPC (질문 + AI 없을 때 고정 대답)
            {"npc_name", new[]{"마을 주민", "Villager"}},
            {"npc_name_ai", new[]{"마을 주민 · AI", "Villager · AI"}},
            {"npc_greet", new[]{"어서 와요, 용사님. 궁금한 게 있으면 물어보세요.", "Welcome, hero. Ask me anything."}},
            {"npc_ask", new[]{"질문하기", "Ask"}},
            {"npc_ai_failed", new[]{"AI 연결 실패", "AI unavailable"}},
            {"npc_q_where", new[]{"여긴 어디예요?", "Where am I?"}},
            {"npc_q_where_a", new[]{"메가톤 마을 광장이에요. 포털 너머에서 마물들이 몰려오고 있어요.", "This is Megaton's village square. Monsters pour in beyond the portals."}},
            {"npc_q_portal", new[]{"포털은 뭐예요?", "What are the portals?"}},
            {"npc_q_portal_a", new[]{"손을 포털 안에 잠깐 넣으면 그 맵으로 떠나요. 처음이면 튜토리얼부터 해 보세요.", "Hold your hand inside a portal to travel there. Try the tutorial first."}},
            {"npc_q_tips", new[]{"싸우는 요령 알려줘요", "Any combat tips?"}},
            {"npc_q_tips_a", new[]{"공격이 닿기 직전에 양 손바닥을 들면 패링이에요. 되받아치고 적을 기절시켜요.", "Raise both palms right before a hit to parry. It reflects shots and stuns foes."}},
            {"npc_q_who", new[]{"누구세요?", "Who are you?"}},
            {"npc_q_who_a", new[]{"이 마을에서 오래 일한 주민이에요. 포털로 떠나는 용사들을 많이 봤죠.", "Just a villager who's worked here for years. I've seen many heroes leave through those portals."}},
            {"total_kills", new[]{"누적 처치 {0}", "Total kills {0}"}},
            {"quit", new[]{"종료", "QUIT"}},
            {"back", new[]{"뒤로", "BACK"}},
            {"resume", new[]{"계속하기", "RESUME"}},
            {"retry", new[]{"다시 하기", "RETRY"}},
            {"to_title", new[]{"로비로", "LOBBY"}},
            {"endless", new[]{"무한 모드", "ENDLESS"}},
            {"paused", new[]{"일시정지", "PAUSED"}},
            {"poke_hint", new[]{"검지로 눌러 선택", "Poke to select"}},
            {"best", new[]{"최고 기록: {0} 웨이브", "Best: Wave {0}"}},
            {"no_hands", new[]{"컨트롤러를 내려놓고 손을 앞으로 보여주세요", "Put the controllers down and show your hands"}},
            {"hands_lost_title", new[]{"손을 찾지 못했어요", "Hands not found"}},
            {"flat_mode", new[]{"데스크톱 미리보기 모드 (VR 헤드셋 없음)  |  마우스: 시점  클릭: 포털·버튼 선택  1~5: 기술  Esc: 설정/일시정지", "Desktop preview (no VR headset)  |  Mouse: look  Click: select portal/button  1-5: spells  Esc: settings/pause"}},

            // 설정
            {"language", new[]{"언어: 한국어", "Language: English"}},
            {"seated_on", new[]{"자세: 앉아서", "Posture: Seated"}},
            {"seated_off", new[]{"자세: 서서", "Posture: Standing"}},
            {"sensitivity", new[]{"인식 민감도: {0}", "Gesture sensitivity: {0}"}},
            {"volume", new[]{"볼륨: {0}%", "Volume: {0}%"}},
            {"quality_hi", new[]{"그래픽: 높음", "Graphics: High"}},
            {"quality_lo", new[]{"그래픽: 낮음", "Graphics: Low"}},
            {"recenter", new[]{"키 높이 재조정", "Recalibrate height"}},

            // 기술
            {"punch", new[]{"메가톤 펀치", "Megaton Punch"}},
            {"fire", new[]{"메가톤 파이어", "Megaton Fire"}},
            {"thunder", new[]{"메가톤 썬더", "Megaton Thunder"}},
            {"defense", new[]{"메가톤 디펜스", "Megaton Defense"}},
            {"blast", new[]{"메가톤 폭발", "Megaton Blast"}},
            {"punch_how", new[]{"주먹을 쥐고 앞으로 힘껏 내지르세요", "Make a fist and punch forward hard"}},
            {"fire_how", new[]{"손바닥을 앞으로 펴고 빠르게 밀어내세요", "Open your palm forward and push it out quickly"}},
            {"thunder_how", new[]{"손가락 총 모양(검지만 펴기)을 유지하면 번개가 연사돼요", "Hold a finger-gun (index finger only) to fire lightning"}},
            {"defense_how", new[]{"공격이 닿기 직전에 양 손바닥을 앞으로 들어 올리면 패링! 되받아쳐요", "Raise both palms forward right before a hit lands to PARRY it back"}},
            {"parry", new[]{"패링!", "PARRY!"}},
            {"shield_broken", new[]{"방패가 깨졌어요! 손을 내려 마나를 회복하세요", "Shield broken! Lower your hands to recover mana"}},
            {"blast_how", new[]{"게이지가 차면: 양 손바닥을 마주 붙였다가 크게 벌리세요", "When the gauge is full: press palms together, then spread wide"}},

            // 튜토리얼
            {"tut_intro", new[]{"메가톤에 오신 걸 환영해요!\n손동작으로 5가지 기술을 쓸 수 있어요.\n허수아비를 공격하며 익혀 보세요.", "Welcome to MEGATON!\nYou cast 5 spells with your hands.\nPractice on the dummies."}},
            {"tut_step", new[]{"{0}\n{1}\n({2}/{3})", "{0}\n{1}\n({2}/{3})"}},
            {"tut_done", new[]{"완벽해요! 이제 진짜 전투를 시작하세요.", "Perfect! You're ready for real combat."}},
            {"tut_skip", new[]{"건너뛰기", "SKIP"}},

            // HUD
            {"wave", new[]{"웨이브 {0}", "WAVE {0}"}},
            {"wave_endless", new[]{"무한 웨이브 {0}", "ENDLESS WAVE {0}"}},
            {"boss_wave", new[]{"보스 출현!", "BOSS INCOMING!"}},
            {"lv", new[]{"Lv.{0}", "Lv.{0}"}},
            {"ult_ready", new[]{"궁극기 준비", "Ultimate ready"}},
            {"no_mana", new[]{"마나 부족", "Out of mana"}},
            {"level_up", new[]{"레벨 업!", "LEVEL UP!"}},
            {"levelup_title", new[]{"강화 선택", "Choose an upgrade"}},
            {"result_victory", new[]{"승리했어요", "Victory"}},
            {"result_defeat", new[]{"패배했어요", "Defeated"}},
            {"wave_clear", new[]{"웨이브 클리어!", "WAVE CLEAR!"}},
            {"game_over", new[]{"패배...", "DEFEATED..."}},
            {"victory", new[]{"승리! 거신을 쓰러뜨렸어요!", "VICTORY! The Colossus has fallen!"}},
            {"result", new[]{"도달 웨이브 {0}  |  처치 {1}  |  레벨 {2}", "Wave {0}  |  Kills {1}  |  Level {2}"}},
            {"boss_name", new[]{"거신 메가골렘", "Colossus Megagolem"}},
            {"miniboss_name", new[]{"수호 골렘", "Guardian Golem"}},
            {"behind", new[]{"뒤!", "BEHIND!"}},
        };

        public static string Get(string key)
        {
            if (T.TryGetValue(key, out var v)) return Korean ? v[0] : v[1];
            return key;
        }

        public static string F(string key, params object[] args) => string.Format(Get(key), args);

        public static bool Has(string key) => T.ContainsKey(key);
    }
}
