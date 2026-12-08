using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Megaton.Tests
{
    /// <summary>
    /// 로비 포털 안에 들어갈 맵 미리보기 사진을 실제 게임 화면으로 찍어
    /// Assets/Megaton/Resources/Megaton/PortalPreviews/{이름}.png 로 저장한다 (둥근 모양으로 바깥은 투명).
    /// 맵을 고친 뒤 환경변수 MEGATON_BAKE_PREVIEWS=1 로 이 테스트를 돌리면 사진이 새로 바뀐다.
    /// 평소 테스트 실행에서는 아무것도 하지 않는다.
    /// </summary>
    public class PortalPreviewBake
    {
        const int Size = 512;

        [UnityTest]
        public IEnumerator BakePortalPreviews()
        {
            if (System.Environment.GetEnvironmentVariable("MEGATON_BAKE_PREVIEWS") != "1")
            {
                Assert.Ignore("MEGATON_BAKE_PREVIEWS=1 일 때만 사진을 찍음");
                yield break;
            }
            SaveSystem.DisablePersistence = true;
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene("Megaton");
            yield return null; yield return null;
            var gm = GameManager.Instance;
            string dir = Path.Combine(Application.dataPath, "Megaton/Resources/Megaton/PortalPreviews");
            Directory.CreateDirectory(dir);

            // 전투 맵 4종: 적·HUD 없이 경기장 가운데에서 바라본 풍경
            var views = new (ArenaTheme theme, float yaw, float pitch)[]
            {
                (ArenaTheme.Night, 20f, -6f), (ArenaTheme.Forest, 30f, -4f),
                (ArenaTheme.Volcano, 200f, -3f), (ArenaTheme.Snow, 60f, -5f),
            };
            gm.lobby.Hide();
            gm.hud.SetVisible(false);
            gm.menus.Hide();
            foreach (var v in views)
            {
                gm.arena.Rebuild(v.theme);
                yield return new WaitForSeconds(1.5f);   // 공중 입자(반딧불·눈·불티)가 퍼질 시간
                gm.rig.cam.transform.localRotation = Quaternion.Euler(v.pitch, v.yaw, 0f);
                Save(gm.rig.cam, Path.Combine(dir, v.theme + ".png"));
            }

            // 튜토리얼: 글자 없이 몬스터(오크) 한 마리를 정면에서 찍은 사진 — 밝은 마을 광장을 배경으로
            gm.arena.Rebuild(ArenaTheme.Lobby);
            gm.lobby.Hide();
            gm.hud.SetVisible(false);
            var a = MegatonAssets.I;
            if (a && a.grunt)
            {
                var cam = gm.rig.cam;
                cam.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
                var fwd = cam.transform.forward; fwd.y = 0f; fwd.Normalize();
                var spot = new Vector3(cam.transform.position.x, 0f, cam.transform.position.z) + fwd * 2.9f;
                var model = Object.Instantiate(a.grunt);
                model.transform.position = spot;
                model.transform.rotation = Quaternion.LookRotation(-fwd) * a.grunt.transform.localRotation;
                var b = ModelUtil.TrueBounds(model);
                model.transform.localScale *= 1.9f / Mathf.Max(0.01f, b.size.y);
                b = ModelUtil.TrueBounds(model);
                model.transform.position += new Vector3(spot.x - b.center.x, -b.min.y, spot.z - b.center.z);
                EnemyAnimator.Attach(model, false);
                yield return new WaitForSeconds(1.2f);   // 숨 쉬는 동작 중간쯤
                b = ModelUtil.TrueBounds(model);
                cam.transform.LookAt(b.center + Vector3.up * 0.1f);
                Save(cam, Path.Combine(dir, "Tutorial.png"));
                Object.Destroy(model);
            }
        }

        /// <summary>정사각형으로 찍고, 가장자리를 부드럽게 둥근 모양으로 잘라 저장.</summary>
        static void Save(Camera cam, string path)
        {
            float fov = cam.fieldOfView;
            cam.fieldOfView = 62f;
            var rt = new RenderTexture(Size, Size, 24);
            var prevTarget = cam.targetTexture;
            float prevAspect = cam.aspect;
            cam.targetTexture = rt;
            cam.aspect = 1f;
            // 카메라에 붙은 화면 글자(데스크톱 안내 문구 등)는 사진에서 빼기
            var canvases = new System.Collections.Generic.List<Canvas>();
            foreach (var t in Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None))
            {
                if (t.text != Loc.Get("flat_mode")) continue;
                var c = t.GetComponentInParent<Canvas>();
                if (c && c.enabled) { c.enabled = false; canvases.Add(c); }
            }
            cam.Render();
            foreach (var c in canvases) c.enabled = true;
            RenderTexture.active = rt;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            var px = tex.GetPixels32();
            // 포털 창은 작아서 어두운 맵(밤하늘)은 거의 검게 보임 → 평균 밝기가 낮으면 최대 1.8배까지 밝힘
            double lum = 0;
            foreach (var c in px) lum += (0.2126 * c.r + 0.7152 * c.g + 0.0722 * c.b) / 255.0;
            lum /= px.Length;
            float gain = Mathf.Clamp(0.34f / Mathf.Max(0.01f, (float)lum), 1f, 1.8f);
            if (gain > 1.01f)
                for (int i = 0; i < px.Length; i++)
                {
                    var c = px[i];
                    px[i] = new Color32((byte)Mathf.Min(255, c.r * gain), (byte)Mathf.Min(255, c.g * gain), (byte)Mathf.Min(255, c.b * gain), 255);
                }
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float dx = (x + 0.5f) / Size * 2f - 1f, dy = (y + 0.5f) / Size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                byte a = (byte)(Mathf.Clamp01((1f - d) / 0.03f) * 255);
                px[y * Size + x].a = a;
            }
            tex.SetPixels32(px);
            tex.Apply();
            cam.targetTexture = prevTarget;
            cam.aspect = prevAspect;
            cam.ResetAspect();
            cam.fieldOfView = fov;
            RenderTexture.active = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(rt);
            Object.Destroy(tex);
        }
    }
}
