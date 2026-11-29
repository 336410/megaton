using UnityEngine;

namespace Megaton
{
    /// <summary>
    /// 씬 진입점. 게임에 필요한 모든 오브젝트를 코드로 조립한다.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class Bootstrap : MonoBehaviour
    {
        void Awake()
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            SaveSystem.Load();
            GameManager.HighQuality = SaveSystem.Data.highQuality;

            var root = transform;
            Sfx.Init(root);
            Fx.Init(root);

            var rig = PlayerRig.Create(root);
            var arena = ArenaBuilder.Build(root, ArenaTheme.Lobby);   // 시작은 로비 평지

            var handsGo = new GameObject("Hands");
            handsGo.transform.SetParent(root, false);
            var hands = handsGo.AddComponent<HandTrackingSource>();
            hands.rigRoot = rig.offset;

            var recGo = new GameObject("Gestures");
            recGo.transform.SetParent(root, false);
            var rec = recGo.AddComponent<GestureRecognizer>();
            rec.source = hands;
            rec.head = rig.Head;

            var caster = recGo.AddComponent<SpellCaster>();
            caster.recognizer = rec;

            var wavesGo = new GameObject("Waves");
            wavesGo.transform.SetParent(root, false);
            var waves = wavesGo.AddComponent<WaveDirector>();

            var hud = Hud.Create(root, rig.cam);
            var menus = Menus.Create(root);
            var tutorial = Tutorial.Create(root);
            var lobby = Lobby.Create(root);

            var gmGo = new GameObject("GameManager");
            gmGo.transform.SetParent(root, false);
            gmGo.SetActive(false);
            var gm = gmGo.AddComponent<GameManager>();
            gm.rig = rig;
            gm.hands = hands;
            gm.recognizer = rec;
            gm.caster = caster;
            gm.waves = waves;
            gm.hud = hud;
            gm.menus = menus;
            gm.tutorial = tutorial;
            gm.lobby = lobby;
            gm.arena = arena;
            gmGo.SetActive(true);
        }
    }
}
