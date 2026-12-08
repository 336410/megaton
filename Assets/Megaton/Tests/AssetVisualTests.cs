using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Megaton.Tests
{
    /// <summary>
    /// 외부 모델이 등록됐는지, 몬스터가 애니메이션과 함께 생성되는지 확인하고,
    /// 환경변수 MEGATON_SHOTS 폴더가 있으면 테마별 스크린샷을 저장한다.
    /// </summary>
    public class AssetVisualTests
    {
        [UnityTest]
        public IEnumerator Monsters_UseModels_AndThemesRender()
        {
            SaveSystem.DisablePersistence = true;
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Megaton");
            yield return null; yield return null;
            var gm = GameManager.Instance;
            Assert.IsNotNull(MegatonAssets.I, "Resources/MegatonAssets 없음");
            Assert.IsNotNull(MegatonAssets.I.grunt, "몬스터 모델 미등록");
            Assert.Greater(MegatonAssets.I.forestTrees.Length, 0, "숲 나무 미등록");

            string dir = System.Environment.GetEnvironmentVariable("MEGATON_SHOTS");
            gm.menus.Hide();
            gm.lobby.Hide();
            gm.hud.SetVisible(true); // 레이더 미니맵도 함께 촬영

            foreach (ArenaTheme theme in System.Enum.GetValues(typeof(ArenaTheme)))
            {
                gm.arena.Rebuild(theme);
                var fwd = Vector3.forward;
                // 몬스터 6종을 반원으로 배치
                var kinds = new[] { EnemyKind.Grunt, EnemyKind.Archer, EnemyKind.Charger, EnemyKind.Wisp };
                var spawned = new System.Collections.Generic.List<EnemyBase>();
                for (int i = 0; i < kinds.Length; i++)
                {
                    var pos = Quaternion.Euler(0, -36f + i * 24f, 0) * fwd * 6.5f;
                    var e = EnemyFactory.Create(kinds[i], pos, 1f, 1f);
                    e.passive = true;
                    spawned.Add(e);
                    Assert.IsNotNull(e.anim, kinds[i] + " 애니메이션 없음");
                }
                var boss = EnemyFactory.Create(EnemyKind.Golem, Quaternion.Euler(0, 40f, 0) * fwd * 14f, 1f, 1f, theme == ArenaTheme.Volcano);
                boss.passive = true;
                spawned.Add(boss);
                yield return new WaitForSeconds(1.2f);

                gm.rig.cam.transform.localRotation = Quaternion.Euler(8f, 0, 0);
                Capture(gm, dir, "theme_" + theme);
                foreach (var e in spawned) if (e) Object.Destroy(e.gameObject);
                yield return null;
            }
            // ---- 디자인 시스템 UI 화면 ----
            gm.arena.Rebuild(ArenaTheme.Night);
            yield return null;
            gm.ShowTitle();   // 시작 로비 (평지 + 포털 + 안내판)
            yield return new WaitForSeconds(0.5f);
            // 시작하면 모닥불·표지판(180°) 쪽을 보고, 포털은 반대편(0°)
            Assert.AreEqual(Lobby.BonfireYaw, gm.rig.cam.transform.eulerAngles.y, 1f, "로비 시작 시 모닥불 쪽을 봐야 함");
            gm.rig.cam.transform.localRotation = Quaternion.Euler(10f, 0, 0);
            Capture(gm, dir, "ui_lobby");
            float fov = gm.rig.cam.fieldOfView;
            gm.rig.cam.fieldOfView = 30f;   // 포털 가까이 (맵별 테두리·안쪽 풍경 확인)
            gm.rig.cam.transform.localRotation = Quaternion.Euler(7f, -36f, 0);
            Capture(gm, dir, "ui_lobby_portals_left");
            gm.rig.cam.transform.localRotation = Quaternion.Euler(7f, 36f, 0);
            Capture(gm, dir, "ui_lobby_portals_right");
            gm.rig.cam.fieldOfView = fov;
            gm.rig.cam.transform.localRotation = Quaternion.Euler(6f, Lobby.BonfireYaw + Lobby.NpcAngle, 0);
            Capture(gm, dir, "ui_lobby_npc");
            // NPC를 바라보면 말풍선 + 질문 버튼이 열리고, 질문하면 (키 없음 → 고정) 대답
            var chat = Object.FindAnyObjectByType<NpcChat>();
            if (chat)
            {
                gm.rig.LookAt(chat.transform.position + Vector3.up * 1.6f, 1f, 100f);
                yield return null; yield return null;
                Assert.IsTrue(chat.IsOpen, "NPC를 바라보면 대화가 열려야 함");
                chat.Ask("npc_q_portal");
                yield return new WaitForSeconds(3f);
                gm.rig.LookAt(chat.transform.position + Vector3.up * 1.1f, 1f, 100f);
                yield return null;
                Capture(gm, dir, "ui_lobby_npc_chat");
            }
            gm.rig.cam.transform.localRotation = Quaternion.Euler(-3f, 180f, 0);
            Capture(gm, dir, "ui_lobby_village");

            gm.menus.ShowSettings(() => { });
            yield return null;
            gm.rig.cam.transform.localRotation = Quaternion.identity;
            Capture(gm, dir, "ui_settings");

            // 하늘을 보고 있을 때 강화 선택창이 시선 정중앙에 반듯하게 뜨는지
            gm.menus.Hide();
            yield return null;
            gm.rig.cam.transform.localRotation = Quaternion.Euler(-55f, 20f, 0f);
            gm.menus.ShowUpgrades(gm.upgrades.RollChoices(3, new System.Random(3)));
            Capture(gm, dir, "ui_upgrades_sky");

            gm.menus.Hide();
            gm.lobby.Hide();
            gm.hud.SetVisible(true);
            gm.hud.Hint(Loc.Get("no_mana"));
            yield return null; yield return null;
            gm.rig.cam.transform.localRotation = Quaternion.Euler(12f, 0, 0);
            Capture(gm, dir, "ui_hud");
        }

        static void Capture(GameManager gm, string dir, string name)
        {
            if (string.IsNullOrEmpty(dir)) return;
            var cam = gm.rig.cam;
            var rt = new RenderTexture(1280, 720, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            cam.targetTexture = prev;
            RenderTexture.active = null;
            Object.Destroy(rt);
            Object.Destroy(tex);
        }
    }
}