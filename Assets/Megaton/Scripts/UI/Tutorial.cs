using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Megaton
{
    /// <summary>
    /// 기술 5종을 하나씩 직접 해 보며 익히는 튜토리얼.
    /// 허수아비는 공격하지 않고, 디펜스 단계에서는 피해 없는 연습용 구체가 날아온다.
    /// </summary>
    public class Tutorial : MonoBehaviour
    {
        struct Step { public string key, track; public int need; }

        static readonly Step[] Steps =
        {
            new Step { key = "punch", track = "punch", need = 3 },
            new Step { key = "fire", track = "fire", need = 3 },
            new Step { key = "thunder", track = "thunder", need = 12 },
            new Step { key = "defense", track = "block", need = 2 },
            new Step { key = "blast", track = "blast", need = 1 },
        };

        Transform board;
        Text text;
        PokeButton skip;
        int step = -1, count;
        float introT, shotT, doneT = -1f;
        readonly List<EnemyBase> dummies = new List<EnemyBase>();
        public bool Running { get; private set; }

        GameManager GM => GameManager.Instance;

        public static Tutorial Create(Transform parent)
        {
            var go = new GameObject("Tutorial");
            go.transform.SetParent(parent, false);
            return go.AddComponent<Tutorial>();
        }

        public void Begin()
        {
            Stop();
            Running = true;
            GM.OnTracked += OnTracked;
            board = new GameObject("TutorialBoard").transform;
            board.SetParent(transform, false);
            var f = Quaternion.Euler(0f, GM.head.rotation.eulerAngles.y, 0f) * Vector3.forward; // 위를 보고 있어도 방향 유지
            board.position = new Vector3(GM.head.position.x, GM.head.position.y + 0.55f, GM.head.position.z) + f * 2.4f;
            board.rotation = Quaternion.LookRotation(f);
            // 2.4m 거리라 메뉴(0.5m)보다 약 4.8배 크게: 모서리 28mm → 0.13m
            UiKit.Panel(board, new Vector3(0, 0, 0.02f), new Vector2(1.9f, 0.62f), UiTheme.Surface, 0.13f);
            text = UiKit.Label(board, Loc.Get("tut_intro"), Vector3.zero, 0.07f, UiTheme.Ink, 1.75f);
            skip = PokeButton.Create(transform, Loc.Get("tut_skip"), Vector3.zero, new Vector2(0.14f, 0.05f), ButtonStyle.Secondary, () => GM.TutorialFinished(), 0.016f);
            var right = Vector3.Cross(Vector3.up, f);
            skip.transform.position = GM.head.position + f * 0.45f + right * 0.32f - Vector3.up * 0.3f;
            skip.transform.rotation = Quaternion.LookRotation(skip.transform.position - GM.head.position);
            step = -1;
            introT = 4f;
        }

        public void Stop()
        {
            if (GM) GM.OnTracked -= OnTracked;
            Running = false;
            foreach (var d in dummies) if (d) Destroy(d.gameObject);
            dummies.Clear();
            if (board) Destroy(board.gameObject);
            if (skip) Destroy(skip.gameObject);
            doneT = -1f;
        }

        void OnTracked(string what)
        {
            if (!Running || step < 0 || step >= Steps.Length) return;
            if (what != Steps[step].track) return;
            count++;
            Refresh();
            if (count >= Steps[step].need)
            {
                Sfx.Play2D("levelup", 0.7f);
                Next();
            }
        }

        void Next()
        {
            step++;
            count = 0;
            if (step >= Steps.Length)
            {
                text.text = Loc.Get("tut_done");
                doneT = 2.5f;
                return;
            }
            EnsureDummies();
            if (Steps[step].key == "blast") GM.stats.ult = 100f;
            GM.stats.mana = GM.stats.maxMana;
            Refresh();
        }

        void Refresh()
        {
            if (step < 0 || step >= Steps.Length) return;
            var s = Steps[step];
            // 제목 ink 굵게 / 동작 설명 ink-muted (튜토리얼은 설명 문장 예외) / 진행 수 primary-text
            text.text = "<b>" + Loc.Get(s.key) + "</b>\n<color=#A8A8A8>" + Loc.Get(s.key + "_how") + "</color>\n<color=#9D8FEC>" + count + " / " + s.need + "</color>";
            if (!GM.rig.XRActive)
                text.text += Loc.Korean ? "\n(키보드 " + (step + 1) + "번)" : "\n(Keyboard " + (step + 1) + ")";
        }

        void EnsureDummies()
        {
            dummies.RemoveAll(d => !d || d.Dead);
            var f = Quaternion.Euler(0f, GM.head.rotation.eulerAngles.y, 0f) * Vector3.forward; // 위를 보고 있어도 방향 유지
            var right = Vector3.Cross(Vector3.up, f);
            Vector3[] spots = { f * 3f, f * 7f + right * 2.5f, f * 7f - right * 2.5f };
            while (dummies.Count < 3)
            {
                var pos = spots[dummies.Count]; pos.y = 0;
                var d = EnemyFactory.Create(EnemyKind.Grunt, pos, 1000f, 0f);
                d.passive = true;
                d.xp = 0;
                dummies.Add(d);
            }
            foreach (var d in dummies) d.health.current = d.health.max;
        }

        void Update()
        {
            if (!Running) return;
            if (introT > 0f)
            {
                introT -= Time.deltaTime;
                if (introT <= 0f) Next();
                return;
            }
            if (doneT >= 0f)
            {
                doneT -= Time.deltaTime;
                if (doneT < 0f) GM.TutorialFinished();
                return;
            }
            dummies.RemoveAll(d => !d);
            foreach (var d in dummies) if (d && d.health.current < d.health.max * 0.5f) d.health.current = d.health.max;

            // 디펜스 단계: 연습용 구체 발사
            if (step >= 0 && step < Steps.Length && Steps[step].key == "defense" && dummies.Count > 0)
            {
                shotT -= Time.deltaTime;
                if (shotT <= 0f)
                {
                    shotT = 2.2f;
                    var from = dummies[0].Center + Vector3.up * 0.3f;
                    var p = Projectile.Spawn(from, (GM.PlayerChest - from).normalized * 3.5f, false, 0f, 0.2f, new Color(0.3f, 1f, 0.8f), 0.3f);
                    p.homing = 0.6f;
                }
            }
        }
    }
}
