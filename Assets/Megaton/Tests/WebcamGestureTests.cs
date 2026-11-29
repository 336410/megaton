using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Megaton.Tests
{
    /// <summary>웹캠 손동작(EDITH 서버 메시지) → 게임 기술 연결 검사. 실제 웹캠·서버 없이 메시지를 흉내 낸다.</summary>
    public class WebcamGestureTests
    {
        [SetUp] public void Setup() => ExternalGestures.ResetAll();
        [TearDown] public void Teardown() => ExternalGestures.ResetAll();

        [Test]
        public void Edges_OnlyWhenGestureChanges()
        {
            ExternalGestures.Receive("Right", "fist", 0.5f, 0.5f);
            ExternalGestures.Receive("Right", "fist", 0.5f, 0.5f);   // 유지 → 새 이벤트 없음
            ExternalGestures.Receive("Right", "unknown", 0.5f, 0.5f);
            ExternalGestures.Receive("Right", "fist", 0.6f, 0.4f);   // 다시 쥠 → 이벤트
            int n = 0;
            while (ExternalGestures.TryConsumeEdge(out var e)) { n++; Assert.AreEqual("fist", e.gesture); }
            Assert.AreEqual(2, n);
        }

        [Test]
        public void Held_ReportsGestureAndPosition()
        {
            ExternalGestures.Receive("Left", "point", 0.2f, 0.3f);
            Assert.IsTrue(ExternalGestures.Held("point", out var pos));
            Assert.AreEqual(0.2f, pos.x, 1e-4f);
            Assert.IsFalse(ExternalGestures.Held("thumbs_up"));
            Assert.IsTrue(ExternalGestures.Active);
        }

        [UnityTest]
        public IEnumerator Gestures_TriggerSpellsInGame()
        {
            SaveSystem.DisablePersistence = true;
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Megaton");
            yield return null; yield return null;
            var gm = GameManager.Instance;
            gm.StartRun();
            gm.waves.StopAllCoroutines();
            yield return null;

            var fired = new List<string>();
            gm.OnTracked += w => fired.Add(w);

            ExternalGestures.Receive("Right", "fist", 0.5f, 0.5f);
            yield return null; yield return null;
            Assert.Contains("punch", fired, "주먹 → 메가톤 펀치");

            ExternalGestures.Receive("Right", "open_palm", 0.5f, 0.5f);
            yield return null; yield return null;
            Assert.Contains("fire", fired, "손바닥 → 메가톤 파이어");

            // 검지 유지 → 썬더 연사 (매 프레임 메시지가 오는 상황 흉내)
            for (int i = 0; i < 20; i++) { ExternalGestures.Receive("Right", "point", 0.7f, 0.4f); yield return null; }
            Assert.Contains("thunder", fired, "검지 → 메가톤 썬더");

            // 엄지 척 유지 → 디펜스
            for (int i = 0; i < 10; i++) { ExternalGestures.Receive("Right", "thumbs_up", 0.5f, 0.5f); yield return null; }
            Assert.IsTrue(gm.recognizer.DefenseActive, "엄지 척 → 메가톤 디펜스");

            // 손이 사라지면 유지 기술도 멈춤
            yield return new WaitForSecondsRealtime(ExternalGestures.StaleAfter + 0.1f);
            yield return null;
            Assert.IsFalse(gm.recognizer.simDefense, "손이 안 보이면 디펜스 해제");

            // 로비에서 한 동작은 전투로 넘어가지 않음
            gm.ShowTitle();
            ExternalGestures.Receive("Right", "fist", 0.5f, 0.5f);
            yield return null;
            fired.Clear();
            gm.lobby.Enter(1);
            yield return null; yield return null;
            Assert.IsFalse(fired.Contains("punch"), "로비에서 쥔 주먹이 전투 시작 때 터지면 안 됨");
        }
    }
}
