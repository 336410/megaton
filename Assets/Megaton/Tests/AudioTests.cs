using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Megaton.Tests
{
    /// <summary>실제 녹음 효과음(Kenney CC0)이 합성음 대신 쓰이는지 확인.</summary>
    public class AudioTests
    {
        [UnityTest]
        public IEnumerator RecordedClips_ReplaceSynth()
        {
            SaveSystem.DisablePersistence = true;
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Megaton");
            yield return null; yield return null;
            foreach (var k in new[] { "punch", "fire", "fire_boom", "thunder", "parry", "hit", "click", "victory" })
                Assert.IsTrue(Sfx.UsesRecorded(k), k + " 효과음이 녹음 파일을 써야 함");
            Assert.IsFalse(Sfx.UsesRecorded("roar"), "녹음 파일이 없는 소리는 합성음 유지");
            Sfx.Play("punch", Vector3.zero);   // 오류 없이 재생
            Sfx.Play2D("click");
        }
    }
}
