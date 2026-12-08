using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Megaton
{
    public enum GameState { Title, Tutorial, Playing, LevelUp, Paused, HandsLost, GameOver, Victory }

    /// <summary>게임 흐름 총괄.</summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }
        public static bool HighQuality = true;

        public PlayerRig rig;
        public HandTrackingSource hands;
        public GestureRecognizer recognizer;
        public SpellCaster caster;
        public WaveDirector waves;
        public Hud hud;
        public Menus menus;
        public Lobby lobby;
        public Tutorial tutorial;
        public ArenaBuilder arena;

        public PlayerStats stats = new PlayerStats();
        public readonly UpgradeSystem upgrades = new UpgradeSystem();
        readonly System.Random rng = new System.Random();

        public GameState State { get; private set; } = GameState.Title;
        GameState stateBeforePause;
        public bool godMode;          // 테스트용
        public bool autoChooseUpgrades; // 테스트용
        public event System.Action<string> OnTracked;

        public Transform head => rig.Head;
        public bool CombatRunning => State == GameState.Playing;
        public bool TutorialRunning => State == GameState.Tutorial;
        /// <summary>방패가 실제로 막고 있는 상태. 마나가 바닥나면 손을 내릴 때까지 깨진 상태로 유지.</summary>
        public bool ShieldUp => recognizer.DefenseActive && !ShieldBroken && stats.mana > 0f;
        public bool ShieldBroken { get; private set; }
        /// <summary>손바닥을 들어 올린 직후 이 시간 안에 막으면 패링.</summary>
        public const float ParryWindow = 0.35f;
        /// <summary>손을 내린 뒤 이 시간이 지나야 다음 패링 기회가 생긴다 (연타 방지).</summary>
        public const float ParryRearm = 0.4f;
        /// <summary>방패를 다시 세우려면 필요한 마나.</summary>
        public const float ShieldRestoreMana = 20f;
        public float ShieldHeldTime { get; private set; }
        public bool ParryActive => ShieldUp && ShieldHeldTime < ParryWindow;
        public int parries;
        bool shieldRaised;
        float shieldLoweredAt = -10f;
        /// <summary>디펜스 자세 또는 썬더 유지 중 (마나 재생 멈춤). 깨진 방패를 들고 있어도 재생되지 않는다.</summary>
        public bool Channeling => recognizer.DefenseActive || Time.time - lastThunderShot < 0.3f;
        float lastThunderShot = -10f;
        /// <summary>썬더가 실제로 발사됐을 때만 마나 재생을 멈춘다 (마나가 없어 못 쏘는 동안은 재생됨).</summary>
        public void MarkThunderShot() => lastThunderShot = Time.time;
        public Vector3 PlayerChest
        {
            get { var p = head.position; p.y = Mathf.Max(0.5f, p.y - 0.45f); return p; }
        }
        float waveClearTimer = -1f;
        float hitSoundCooldown;
        float handsLostTime;
        float runTime;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        void Start()
        {
            ApplySettings();
            ShowTitle();
        }

        // ---------------- 흐름 ----------------
        /// <summary>시작 로비: 평지에 포털(튜토리얼 + 맵 4종)과 안내판. GameState.Title 이 로비 상태.</summary>
        public void ShowTitle()
        {
            Time.timeScale = 1f;
            waves.ResetAll();
            tutorial.Stop();
            State = GameState.Title;
            hud.SetVisible(false);
            menus.Hide();
            if (arena.Theme != ArenaTheme.Lobby) arena.Rebuild(ArenaTheme.Lobby);
            rig.FaceYaw(Lobby.BonfireYaw);   // 로비에 들어오면 모닥불·마을 광장 쪽을 바라보며 시작
            lobby.Show();
            rig.SetCursor(!rig.XRActive);   // PC 화면: 커서 숨기고 마우스로 바로 둘러보기
            Sfx.SetMusicIntensity(0f);
        }

        /// <summary>맵 포털로 입장: 그 맵으로 경기장을 만들고 바로 1웨이브 시작.</summary>
        public void EnterMap(ArenaTheme theme)
        {
            SaveSystem.Data.theme = (int)theme;
            SaveSystem.Save();
            lobby.Hide();
            arena.Rebuild(theme);
            StartRun();
        }

        public void StartTutorial()
        {
            Time.timeScale = 1f;
            waves.ResetAll();
            stats = new PlayerStats();
            State = GameState.Tutorial;
            lobby.Hide();
            if (arena.Theme == ArenaTheme.Lobby) arena.Rebuild(ArenaTheme.Night);
            menus.Hide();
            hud.SetVisible(true);
            rig.SetCursor(true);
            tutorial.Begin();
        }

        public void TutorialFinished()
        {
            SaveSystem.Data.tutorialDone = true;
            SaveSystem.Save();
            tutorial.Stop();
            ShowTitle();   // 튜토리얼이 끝나면 로비로 돌아가 맵을 고른다
        }

        public void StartRun()
        {
            Time.timeScale = 1f;
            waves.ResetAll();
            tutorial.Stop();
            stats = new PlayerStats();
            upgrades.Reset();
            runTime = 0f;
            State = GameState.Playing;
            lobby.Hide();
            menus.Hide();
            hud.SetVisible(true);
            hud.ClearBoss();
            rig.SetCursor(true);
            NextWave();
        }

        void NextWave()
        {
            State = GameState.Playing;
            menus.Hide();
            rig.SetCursor(true);
            waves.StartNextWave();
            bool boss = WaveDirector.Plan(waves.wave, waves.endless).finalBoss || WaveDirector.Plan(waves.wave, waves.endless).miniBoss;
            hud.Banner(waves.wave > WaveDirector.FinalWave ? Loc.F("wave_endless", waves.wave - WaveDirector.FinalWave) : Loc.F("wave", waves.wave),
                boss ? new Color(1f, 0.4f, 0.35f) : new Color(0.7f, 0.85f, 1f));
            Sfx.Play2D("wave", 0.8f);
            Sfx.SetMusicIntensity(Mathf.Clamp01(waves.wave / 8f));
        }

        void Update()
        {
            hitSoundCooldown -= Time.unscaledDeltaTime;
            recognizer.simulated = !rig.XRActive;
            UpdateShieldState();
            hands.SetVisible(rig.XRActive);
            HandleKeyboard();
            HandleWebcamGestures();
            HandleHandsLost();

            if (State == GameState.Playing)
            {
                runTime += Time.deltaTime;
                stats.Tick(Time.deltaTime, Channeling);
                if (godMode) stats.hp = stats.maxHp;

                if (waves.WaveCleared && waveClearTimer < 0f)
                {
                    waves.MarkWaveDone();
                    waveClearTimer = 1.8f;
                    hud.Banner(Loc.Get("wave_clear"), new Color(0.5f, 1f, 0.6f));
                    hud.ClearBoss();
                    stats.hp = Mathf.Min(stats.maxHp, stats.hp + stats.maxHp * 0.15f); // 웨이브 사이 소량 회복
                    stats.mana = stats.maxMana;
                }
                if (waveClearTimer >= 0f)
                {
                    waveClearTimer -= Time.deltaTime;
                    if (waveClearTimer < 0f) AfterWave();
                }
            }
            else if (State == GameState.Tutorial)
            {
                stats.Tick(Time.deltaTime, Channeling);
                stats.hp = stats.maxHp;
            }
        }

        void AfterWave()
        {
            if (stats.pendingLevelUps > 0) { ShowLevelUp(); return; }
            if (waves.wave == WaveDirector.FinalWave && !waves.endless) { Victory(); return; }
            NextWave();
        }

        void ShowLevelUp()
        {
            State = GameState.LevelUp;
            rig.SetCursor(false);
            var choices = upgrades.RollChoices(3, rng);
            if (choices.Count == 0) { stats.pendingLevelUps = 0; AfterWave(); return; }
            Sfx.Play2D("levelup", 0.9f);
            hud.Banner(Loc.Get("level_up"), new Color(0.6f, 1f, 0.7f));   // 전투 알림은 느낌표 유지 (예외)
            if (autoChooseUpgrades) { ChooseUpgrade(choices[0]); return; }
            menus.ShowUpgrades(choices);
        }

        public void ChooseUpgrade(Upgrade u)
        {
            upgrades.Apply(u, stats);
            stats.pendingLevelUps = Mathf.Max(0, stats.pendingLevelUps - 1);
            hud.Banner(u.Name, u.color);
            menus.Hide();
            AfterWave();
        }

        void Victory()
        {
            State = GameState.Victory;
            SaveSystem.Data.victories++;
            RecordRun();
            hud.Banner(Loc.Get("victory"), new Color(1f, 0.85f, 0.3f));
            Sfx.Play2D("victory", 1f);
            rig.SetCursor(false);
            menus.ShowResult(true, waves.wave, stats.kills, stats.level);
        }

        public void ContinueEndless()
        {
            waves.endless = true;
            stats.hp = stats.maxHp;
            NextWave();
        }

        void GameOver()
        {
            State = GameState.GameOver;
            RecordRun();
            foreach (var p in FindObjectsByType<Projectile>(FindObjectsSortMode.None)) Destroy(p.gameObject);
            hud.Banner(Loc.Get("game_over"), new Color(1f, 0.3f, 0.3f));
            Sfx.Play2D("defeat", 1f);
            rig.SetCursor(false);
            StartCoroutine(ShowResultLater());
        }

        IEnumerator ShowResultLater()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            if (State == GameState.GameOver) menus.ShowResult(false, waves.wave, stats.kills, stats.level);
        }

        void RecordRun()
        {
            SaveSystem.Data.bestWave = Mathf.Max(SaveSystem.Data.bestWave, waves.wave);
            SaveSystem.Data.totalKills += stats.kills;
            SaveSystem.Save();
        }

        // ---------------- 일시정지 ----------------
        public void Pause()
        {
            if (State != GameState.Playing && State != GameState.Tutorial) return;
            stateBeforePause = State;
            State = GameState.Paused;
            Time.timeScale = 0f;
            rig.SetCursor(false);
            menus.ShowPause();
        }

        public void Resume()
        {
            if (State != GameState.Paused && State != GameState.HandsLost) return;
            State = stateBeforePause;
            Time.timeScale = 1f;
            rig.SetCursor(true);
            menus.Hide();
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus && !Application.isEditor) Pause();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) Pause();
        }

        /// <summary>
        /// PC 화면 모드에서 웹캠 손동작(EDITH 서버)을 기술로 바꾼다. 키보드 1~5와 함께 쓸 수 있다.
        /// 주먹=펀치, 손바닥=파이어(바꾼 순간마다) / 검지=썬더, 엄지 척=디펜스(유지) / 집기=폭발.
        /// 조준은 웹캠 화면 속 손 위치 쪽.
        /// </summary>
        void HandleWebcamGestures()
        {
            if (rig.XRActive) { ExternalGestures.ClearEdges(); return; }
            bool live = State == GameState.Playing || State == GameState.Tutorial;
            if (!live) { ExternalGestures.ClearEdges(); return; }   // 로비·메뉴에서 생긴 동작이 나중에 터지지 않게

            while (ExternalGestures.TryConsumeEdge(out var e))
            {
                var ray = WebcamRay(e.pos);
                switch (e.gesture)
                {
                    case "fist": recognizer.SimPunch(ray); break;
                    case "open_palm": recognizer.SimFire(ray); break;
                    case "pinch": recognizer.SimBlast(); break;
                }
            }

            if (autoPilotActive) return;
            bool thunder = ExternalGestures.Held("point", out var pointPos);
            bool defense = ExternalGestures.Held("thumbs_up");
            if (thunder)
            {
                var ray = WebcamRay(pointPos);
                recognizer.simAim = new Ray(ray.origin, AimAssistDir(ray));
            }
            // 키보드(3·4번)와 웹캠 중 하나라도 유지 중이면 발동
            if (Keyboard.current == null) { recognizer.simThunder = thunder; recognizer.simDefense = defense; }
            else { recognizer.simThunder |= thunder; recognizer.simDefense |= defense; }
        }

        /// <summary>웹캠 화면 속 손 위치(0~1, y 위→아래)를 게임 화면의 조준 광선으로.</summary>
        Ray WebcamRay(Vector2 camPos)
        {
            // 웹캠 가장자리까지 손을 뻗지 않아도 되도록 가운데 70% 범위를 화면 전체로 확장
            float vx = Mathf.Clamp01((camPos.x - 0.15f) / 0.7f);
            float vy = Mathf.Clamp01(1f - (camPos.y - 0.15f) / 0.7f);
            return rig.cam.ViewportPointToRay(new Vector3(vx, vy, 0f));
        }

        void HandleKeyboard()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (State == GameState.Title)
                {
                    // 로비: 전투의 일시정지처럼 Esc 로 설정 창 열기/닫기 (창이 열렸을 때만 커서가 보임)
                    if (menus.IsOpen) menus.Hide();
                    else menus.ShowSettings(() => menus.Hide());
                }
                else if (State == GameState.Paused) Resume();
                else Pause();
            }
            if (rig.XRActive) return;

            // 데스크톱: 로비와 전투 모두 1인칭 게임처럼 커서를 숨기고 가운데 고정.
            // 메뉴(설정·일시정지·강화 선택·결과)가 열려 있을 때만 커서가 보인다.
            // 매 프레임 다시 적용해서, 에디터 창 포커스를 잃었다 돌아와도 숨김이 유지된다.
            bool wantLock = (State == GameState.Title || State == GameState.Playing || State == GameState.Tutorial) && !menus.IsOpen;
            bool lockLost = wantLock && Cursor.lockState != CursorLockMode.Locked;
            rig.SetCursor(wantLock);
            bool lobbyLocked = State == GameState.Title && wantLock;

            // 데스크톱 미리보기: 키보드로 기술 사용
            recognizer.simulated = !rig.XRActive;
            var aim = new Ray(head.position, head.forward);
            recognizer.simAim = new Ray(head.position + head.right * 0.15f - head.up * 0.15f, AimAssistDir(aim));
            bool live = State == GameState.Playing || State == GameState.Tutorial;
            if (!live) { recognizer.simThunder = recognizer.simDefense = false; }
            else
            {
                if (kb.digit1Key.wasPressedThisFrame) recognizer.SimPunch(aim);
                if (kb.digit2Key.wasPressedThisFrame) recognizer.SimFire(aim);
                if (kb.digit5Key.wasPressedThisFrame) recognizer.SimBlast();
                if (!autoPilotActive)
                {
                    recognizer.simThunder = kb.digit3Key.isPressed;
                    recognizer.simDefense = kb.digit4Key.isPressed;
                }
            }

            // 클릭: 커서가 보이면 마우스 위치, 로비에서 시점 모드면 화면 가운데 조준점으로 선택
            var mouse = Mouse.current;
            bool unlocked = Cursor.lockState != CursorLockMode.Locked;
            // 잠겨 있어야 하는데 풀려 있던 상태의 클릭은 다시 잠그기만 하고 아무것도 선택하지 않는다
            if (lockLost) return;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && (unlocked || lobbyLocked))
            {
                var ray = unlocked ? rig.cam.ScreenPointToRay(mouse.position.ReadValue())
                                   : rig.cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                if (Physics.Raycast(ray, out var hit, 10f, ~0, QueryTriggerInteraction.Collide))
                {
                    var b = hit.collider.GetComponent<PokeButton>();
                    if (b) b.Press();
                    var portal = hit.collider.GetComponent<LobbyPortalHit>();
                    if (portal) portal.lobby.Enter(portal.index);
                }
            }
        }

        [System.NonSerialized] public bool autoPilotActive;

        Vector3 AimAssistDir(Ray aim)
        {
            var t = SpellCaster.FindTarget(aim.origin, aim.direction, 6f, 40f);
            return t ? (t.Center - aim.origin).normalized : aim.direction;
        }

        void HandleHandsLost()
        {
            if (!rig.XRActive || !hands.AnyHandEverTracked) return;
            bool noHands = !hands.left.tracked && !hands.right.tracked;
            if (State == GameState.Playing && noHands)
            {
                handsLostTime += Time.unscaledDeltaTime;
                if (handsLostTime > 2.5f)
                {
                    stateBeforePause = State;
                    State = GameState.HandsLost;
                    Time.timeScale = 0f;
                    menus.ShowHandsLost();
                }
            }
            else if (State == GameState.HandsLost && !noHands)
            {
                handsLostTime += Time.unscaledDeltaTime; // 손이 돌아오면 잠깐 기다렸다가 재개
                if (handsLostTime > 0.8f) { handsLostTime = 0f; Resume(); }
            }
            else if (!noHands) handsLostTime = 0f;
            if (State == GameState.HandsLost && noHands) handsLostTime = 0f;
        }

        // ---------------- 전투 ----------------
        public float DealDamage(EnemyBase e, float baseDmg, Vector3 point, bool fromUlt = false, Vector3 knock = default)
        {
            if (!e || e.Dead) return 0f;
            float dmg = stats.RollDamage(baseDmg, out bool crit);
            float before = e.health.current;
            e.Hit(dmg, point, crit, knock);
            float applied = before - Mathf.Max(0f, e.health.current);
            if (applied <= 0f) return 0f;
            if (State == GameState.Playing) stats.OnDealtDamage(applied, fromUlt);
            Fx.Number(point + Vector3.up * 0.3f, applied, crit);
            if (hitSoundCooldown <= 0f)
            {
                hitSoundCooldown = 0.05f;
                Sfx.Play(crit ? "crit" : "hit", point, crit ? 0.8f : 0.5f, 0.15f);
            }
            return applied;
        }

        public void DamagePlayer(float dmg, Vector3 from, bool big = false)
        {
            if (State != GameState.Playing) return;
            float d = stats.TakeDamage(dmg);
            hud.DamageFlash(Mathf.Clamp01(d / 25f) * (big ? 1.4f : 1f), from);
            Sfx.Play2D("hurt", 0.8f);
            if (stats.Dead) GameOver();
        }

        public void MeleeHitPlayer(float dmg, Vector3 from, EnemyBase attacker = null)
        {
            if (State != GameState.Playing) return;
            var to = from - head.position; to.y = 0;
            var f = head.forward; f.y = 0;
            if (ParryActive && Vector3.Angle(f, to) < 75f)
            {
                Parry(attacker ? attacker.Center : from);
                if (attacker)
                {
                    var push = attacker.transform.position - head.position; push.y = 0;
                    attacker.Stun(1.8f, push.normalized * 5f);
                    DealDamage(attacker, stats.punchDmg * 0.5f, attacker.Center);
                }
                return;
            }
            if (ShieldUp && Vector3.Angle(f, to) < 75f)
            {
                OnShieldBlocked(dmg);
                Sfx.Play2D("shield_hit", 0.8f);
                Fx.Burst(recognizer.DefenseCenter, new Color(0.4f, 0.9f, 1f), 14, 3f, 0.08f, 0.35f);
                dmg *= 1f - stats.defenseBlock;
                if (dmg < 0.5f) return;
            }
            DamagePlayer(dmg, from);
        }

        /// <summary>
        /// 방패 자세 추적. 패링 타이머는 손을 '들어 올린 순간'에만 시작되고,
        /// 마나가 바닥나면 방패가 깨져 손을 내리고 마나가 회복될 때까지 다시 막을 수 없다.
        /// </summary>
        void UpdateShieldState()
        {
            bool raised = recognizer.DefenseActive;
            if (raised)
            {
                if (!shieldRaised)
                {
                    // 방금 내렸다가 바로 다시 든 경우는 패링 기회 없음
                    bool rearmed = Time.unscaledTime - shieldLoweredAt >= ParryRearm;
                    ShieldHeldTime = rearmed ? 0f : ParryWindow;
                }
                ShieldHeldTime += Time.deltaTime;
                if (!ShieldBroken && stats.mana <= 0.01f)
                {
                    ShieldBroken = true;
                    stats.mana = 0f;
                    Sfx.Play2D("hurt", 0.5f);
                    Fx.Burst(recognizer.DefenseCenter, new Color(0.4f, 0.8f, 1f), 25, 3f, 0.08f, 0.5f);
                    hud.Hint(Loc.Get("shield_broken"));
                }
            }
            else
            {
                if (shieldRaised) shieldLoweredAt = Time.unscaledTime;
                ShieldHeldTime = 0f;
                if (ShieldBroken && stats.mana >= ShieldRestoreMana) ShieldBroken = false;
            }
            shieldRaised = raised;
        }

        /// <summary>패링 성공 연출과 보상 (마나 +15, 궁극기 +12, 짧은 슬로모션).</summary>
        public void Parry(Vector3 at)
        {
            parries++;
            stats.mana = Mathf.Min(stats.maxMana, stats.mana + 15f);
            stats.ult = Mathf.Min(100f, stats.ult + 12f * stats.ultCharge);
            var c = new Color(0.75f, 0.95f, 1f);
            Fx.Ring(at, (at - head.position).normalized, c, 1.6f, 0.3f);
            Fx.Burst(at, c, 30, 5f, 0.1f, 0.4f);
            Fx.Flash(at, Color.white, 1.2f, 0.18f, true);
            Sfx.Play2D("parry", 1f);
            hud.Hint(Loc.Get("parry"));
            hud.ImpactFlash(0.8f);
            SlowMo(0.25f, 0.2f);
            Track("block");
            Track("parry");
        }

        public void OnShieldBlocked(float dmg)
        {
            stats.ult = Mathf.Min(100f, stats.ult + dmg * 0.4f * stats.ultCharge);
            Track("block");
        }

        public void OnEnemyKilled(EnemyBase e)
        {
            if (State == GameState.Playing)
            {
                stats.kills++;
                stats.AddXp(e.xp);
                Fx.Spray(e.Center, (PlayerChest - e.Center).normalized, new Color(0.5f, 1f, 0.6f), 8, 6f, 0.2f, 0.07f, 0.6f);
            }
            if (e is BossController) hud.ClearBoss();
            Track("kill");
        }

        public void Haptic(float strength)
        {
            // 손 추적에는 진동이 없으므로 짧은 화면 반짝임으로 타격감을 준다
            hud.ImpactFlash(strength);
        }

        public void Track(string what) => OnTracked?.Invoke(what);

        public void SlowMo(float scale, float duration) => StartCoroutine(SlowMoRoutine(scale, duration));

        IEnumerator SlowMoRoutine(float scale, float duration)
        {
            if (State != GameState.Playing && State != GameState.Tutorial) yield break;
            Time.timeScale = scale;
            yield return new WaitForSecondsRealtime(duration);
            if (State == GameState.Playing || State == GameState.Tutorial) Time.timeScale = autoTimeScale;
        }

        [System.NonSerialized] public float autoTimeScale = 1f;

        // ---------------- 설정 ----------------
        public void ApplySettings()
        {
            var d = SaveSystem.Data;
            Loc.Korean = d.korean;
            HighQuality = d.highQuality;
            Sfx.SetVolume(d.volume);
            arena.ApplyQuality(d.highQuality);
            UnityEngine.XR.XRSettings.eyeTextureResolutionScale = d.highQuality ? 1.0f : 0.8f;
            QualitySettings.shadows = d.highQuality ? ShadowQuality.All : ShadowQuality.Disable;
            rig.Calibrate(d.seated);
            hud.Relocalize();
        }
    }
}
