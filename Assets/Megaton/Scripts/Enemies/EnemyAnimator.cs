using UnityEngine;

namespace Megaton
{
    /// <summary>
    /// Quaternius 몬스터 모델의 레거시 애니메이션 재생기.
    /// 클립 이름은 "CharacterArmature|Walk" 형식이라 끝부분으로 찾는다.
    /// </summary>
    public class EnemyAnimator : MonoBehaviour
    {
        Animation anim;
        string idle, move, run, attack, hit;
        string current;

        public static EnemyAnimator Attach(GameObject model, bool flying)
        {
            var a = model.GetComponentInChildren<Animation>();
            if (!a) return null;
            var ea = model.AddComponent<EnemyAnimator>();
            ea.anim = a;
            ea.idle = ea.Find(flying ? "Flying_Idle" : "Idle");
            ea.move = ea.Find(flying ? "Flying_Idle" : "Walk");
            ea.run = ea.Find(flying ? "Fast_Flying" : "Run");
            ea.attack = ea.Find(flying ? "Headbutt" : "Punch") ?? ea.Find("Weapon");
            ea.hit = ea.Find("HitReact");
            foreach (AnimationState s in a)
            {
                bool loop = s.name.EndsWith("Idle") || s.name.EndsWith("Walk") || s.name.EndsWith("Run") || s.name.EndsWith("Flying");
                s.wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever;
            }
            if (ea.hit != null) { a[ea.hit].layer = 1; a[ea.hit].wrapMode = WrapMode.Once; }
            a.playAutomatically = false;
            a.cullingType = AnimationCullingType.BasedOnRenderers;
            ea.Play(ea.idle, 0f);
            return ea;
        }

        string Find(string suffix)
        {
            foreach (AnimationState s in anim)
                if (s.name.EndsWith("|" + suffix) || s.name == suffix) return s.name;
            return null;
        }

        void Play(string clip, float fade, float speed = 1f)
        {
            if (clip == null || !anim) return;
            anim[clip].speed = speed;
            if (current == clip) return;
            current = clip;
            if (fade <= 0f) anim.Play(clip);
            else anim.CrossFade(clip, fade);
        }

        public void Idle() => Play(idle, 0.2f);
        public void Move(bool fast) => Play(fast ? (run ?? move) : move, 0.2f);
        public void Windup(float duration) => Play(attack, 0.1f, Mathf.Clamp(1f / Mathf.Max(0.3f, duration), 0.6f, 2f));
        public void Hit()
        {
            if (hit == null || !anim) return;
            anim[hit].time = 0f;
            anim[hit].weight = 0.6f;
            anim.Blend(hit, 0.6f, 0.05f);
        }
        public void Stunned() => Play(hit ?? idle, 0.1f, 0.5f);
    }
}
