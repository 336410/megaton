using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Megaton.Tests
{
    /// <summary>
    /// 실제 씬을 띄우고 오토파일럿으로 튜토리얼 → 10웨이브 → 최종 보스 처치까지 자동 진행.
    /// </summary>
    public class AutoPlayTests
    {
        IEnumerator LoadGame()
        {
            SaveSystem.DisablePersistence = true;
            // 헤드셋 없는 환경에서 OpenXR 초기화 실패 로그가 나므로 무시
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Megaton");
            yield return null;
            yield return null;
            Assert.IsNotNull(GameManager.Instance, "GameManager 생성 실패");
            Assert.AreEqual(GameState.Title, GameManager.Instance.State);
        }

        [UnityTest]
        public IEnumerator Tutorial_CompletesWithSimulatedGestures()
        {
            yield return LoadGame();
            var gm = GameManager.Instance;
            gm.StartTutorial();
            Assert.AreEqual(GameState.Tutorial, gm.State);
            yield return new WaitForSeconds(4.5f);
            var aim = new Ray(gm.head.position, gm.head.forward);
            for (int i = 0; i < 3; i++) { gm.recognizer.SimPunch(aim); yield return new WaitForSeconds(0.4f); }
            for (int i = 0; i < 3; i++) { gm.recognizer.SimFire(aim); yield return new WaitForSeconds(0.4f); }
            gm.autoPilotActive = true;
            gm.recognizer.simThunder = true;
            yield return new WaitForSeconds(3f);
            gm.recognizer.simThunder = false;
            gm.recognizer.simDefense = true;
            float t = 0f;
            while (t < 12f && gm.State == GameState.Tutorial && gm.stats.ult < 100f) { t += Time.deltaTime; yield return null; }
            gm.recognizer.simDefense = false;
            gm.recognizer.SimBlast();
            yield return new WaitForSeconds(3.5f);
            Assert.AreEqual(GameState.Title, gm.State, "튜토리얼이 끝나면 로비로 돌아가야 함");
            Assert.IsTrue(gm.lobby.Active, "로비 포털이 다시 보여야 함");
            gm.autoPilotActive = false;
        }

        [UnityTest]
        public IEnumerator Lobby_PortalsEnterMapsAndTutorial()
        {
            yield return LoadGame();
            var gm = GameManager.Instance;
            Assert.IsTrue(gm.lobby.Active, "시작하면 로비");
            Assert.AreEqual(ArenaTheme.Lobby, gm.arena.Theme, "로비는 평지 테마");
            Assert.AreEqual(5, gm.lobby.PortalCount, "튜토리얼 + 맵 4종");

            // 화산 포털 (0 튜토리얼, 1 밤하늘, 2 숲, 3 화산, 4 설원)
            gm.lobby.Enter(3);
            yield return null;
            Assert.AreEqual(GameState.Playing, gm.State);
            Assert.AreEqual(ArenaTheme.Volcano, gm.arena.Theme);
            Assert.IsFalse(gm.lobby.Active, "전투 중에는 포털이 없어야 함");

            // 로비로 돌아가기 → 튜토리얼 포털
            gm.ShowTitle();
            yield return null;
            Assert.AreEqual(ArenaTheme.Lobby, gm.arena.Theme);
            Assert.IsTrue(gm.lobby.Active);
            gm.lobby.Enter(0);
            yield return null;
            Assert.AreEqual(GameState.Tutorial, gm.State);
            gm.ShowTitle();
        }

        [UnityTest]
        public IEnumerator Parry_ReflectsProjectile_LateBlockDoesNot()
        {
            yield return LoadGame();
            var gm = GameManager.Instance;
            gm.StartRun();
            gm.waves.StopAllCoroutines();
            gm.autoPilotActive = true;
            yield return null;

            // 1) 방패를 막 올린 순간 맞으면 패링 → 투사체가 플레이어 것으로 반사
            var from = gm.head.position + gm.head.forward * 1.6f;
            var p = Projectile.Spawn(from, -gm.head.forward * 6f, false, 10f, 0.2f, Color.red, 0.3f);
            yield return new WaitForSeconds(0.05f);
            gm.recognizer.simDefense = true;
            float t = 0f;
            while (p && !p.reflected && t < 1f) { t += Time.deltaTime; yield return null; }
            Assert.IsTrue(p && p.reflected && p.fromPlayer, "패링 구간에 막은 투사체는 반사돼야 함");
            Assert.AreEqual(1, gm.parries);

            // 2) 방패를 오래 들고 있다가 맞으면 일반 방어 (반사 없음, 피해 없음)
            yield return new WaitForSeconds(GameManager.ParryWindow + 0.2f);
            float hp = gm.stats.hp;
            var p2 = Projectile.Spawn(from, -gm.head.forward * 6f, false, 10f, 0.2f, Color.red, 0.3f);
            t = 0f;
            while (p2 && t < 1f) { t += Time.deltaTime; yield return null; }
            Assert.AreEqual(1, gm.parries, "늦은 방어는 패링이 아님");
            Assert.AreEqual(hp, gm.stats.hp, 0.01f, "일반 방어는 피해를 막아야 함");
            gm.recognizer.simDefense = false;
        }

        [UnityTest]
        public IEnumerator Defense_BreaksWithoutMana_AndHoldingNeverReParries()
        {
            yield return LoadGame();
            var gm = GameManager.Instance;
            gm.StartRun();
            gm.waves.StopAllCoroutines();
            gm.autoPilotActive = true;
            var r = gm.recognizer;

            // 꾹 누르고 있으면 패링 구간은 처음 0.35초뿐
            r.simDefense = true;
            yield return new WaitForSeconds(GameManager.ParryWindow + 0.1f);
            bool everParryAgain = false;
            for (float t = 0f; t < 2f; t += Time.deltaTime) { if (gm.ParryActive) everParryAgain = true; yield return null; }
            Assert.IsFalse(everParryAgain, "누르고 있는 동안 패링 구간이 다시 열리면 안 됨");

            // 마나가 바닥나면 방패가 깨지고, 들고 있는 동안은 다시 켜지지 않음 (마나 재생도 없음)
            gm.stats.mana = 1f;
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(gm.ShieldBroken, "마나가 바닥나면 방패가 깨져야 함");
            for (float t = 0f; t < 2f; t += Time.deltaTime)
            {
                Assert.IsFalse(gm.ShieldUp, "깨진 방패는 들고 있어도 막으면 안 됨");
                yield return null;
            }
            Assert.Less(gm.stats.mana, 1f, "방어 자세 중에는 마나가 재생되면 안 됨");

            // 손을 내리면 마나가 차고, 20 이상이면 다시 방어 가능
            r.simDefense = false;
            yield return new WaitForSeconds(2f);
            Assert.IsFalse(gm.ShieldBroken);
            r.simDefense = true;
            yield return null; yield return null;
            Assert.IsTrue(gm.ShieldUp);
            Assert.IsTrue(gm.ParryActive, "충분히 내렸다 다시 들면 패링 기회가 생겨야 함");

            // 내렸다가 바로 다시 들면(연타) 패링 기회 없음
            r.simDefense = false;
            yield return null; yield return null;
            r.simDefense = true;
            yield return null; yield return null;
            Assert.IsFalse(gm.ParryActive, "연타로는 패링 구간이 열리면 안 됨");
            r.simDefense = false;
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator FullRun_ReachesVictory()
        {
            yield return LoadGame();
            var gm = GameManager.Instance;
            gm.godMode = true;
            gm.autoChooseUpgrades = true;
            var pilot = gm.gameObject.AddComponent<AutoPilot>();
            pilot.timeScale = 4f;
            gm.StartRun();
            float real = 0f;
            int lastWave = 0;
            float nextDump = 30f;
            while (gm.State != GameState.Victory && real < 400f)
            {
                real += Time.unscaledDeltaTime;
                if (real > nextDump)
                {
                    // 진행이 멈췄을 때 원인 추적용 상태 기록
                    nextDump += 30f;
                    var sb = new System.Text.StringBuilder($"[AutoPlay] t={real:F0}s state={gm.State} wave={gm.waves.wave} active={gm.waves.WaveActive} cleared={gm.waves.WaveCleared} mana={gm.stats.mana:F0} enemies={EnemyBase.Active.Count}:");
                    foreach (var e in EnemyBase.Active) sb.Append($" {e.kind}(hp {e.health.current:F0}, pos {e.transform.position}, stun {e.Stunned})");
                    Debug.Log(sb.ToString());
                }
                if (gm.waves.wave != lastWave)
                {
                    lastWave = gm.waves.wave;
                    Debug.Log($"[AutoPlay] wave {lastWave} lv {gm.stats.level} kills {gm.stats.kills} t={real:F0}s");
                }
                yield return null;
            }
            Debug.Log($"[AutoPlay] 결과 {gm.State} wave {gm.waves.wave} lv {gm.stats.level} kills {gm.stats.kills} punch {pilot.punches} fire {pilot.fires} blast {pilot.blasts} thunder {pilot.thunderTime:F0}s defense {pilot.defenseTime:F0}s");
            Assert.AreEqual(GameState.Victory, gm.State, "10웨이브 최종 보스까지 진행돼야 함");

            // 무한 모드 진입 확인
            gm.ContinueEndless();
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(GameState.Playing, gm.State);
            Assert.AreEqual(WaveDirector.FinalWave + 1, gm.waves.wave);
            Time.timeScale = 1f;
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator Balance_NoGodMode_ReportsReachedWave()
        {
            yield return LoadGame();
            var gm = GameManager.Instance;
            gm.autoChooseUpgrades = true;
            var pilot = gm.gameObject.AddComponent<AutoPilot>();
            pilot.timeScale = 4f;
            gm.StartRun();
            float real = 0f;
            while (gm.State != GameState.Victory && gm.State != GameState.GameOver && real < 240f)
            {
                real += Time.unscaledDeltaTime;
                yield return null;
            }
            Debug.Log($"[Balance] 오토파일럿(무적 없음) 결과: {gm.State} wave {gm.waves.wave} lv {gm.stats.level} hp {gm.stats.hp:F0}");
            // 오토파일럿은 사람보다 서툴다: 최소 3웨이브는 넘겨야 초반 난이도가 적절
            Assert.GreaterOrEqual(gm.waves.wave, 3, "초반 난이도가 너무 높음");
            Time.timeScale = 1f;
        }
    }
}
