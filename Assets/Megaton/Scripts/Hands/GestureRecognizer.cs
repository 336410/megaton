using System;
using UnityEngine;

namespace Megaton
{
    /// <summary>
    /// 손 프레임에서 메가톤 기술 동작을 인식한다.
    /// 펀치/파이어는 순간 이벤트, 썬더/디펜스는 유지 상태, 폭발은 두 단계 동작.
    /// </summary>
    public class GestureRecognizer : MonoBehaviour
    {
        public HandTrackingSource source;
        public Transform head;

        public event Action<Vector3, Vector3> OnPunch;   // origin, dir
        public event Action<Vector3, Vector3> OnFire;    // origin, dir
        public event Action<Vector3> OnBlast;            // center
        public event Action OnBlastCharged;

        // 유지 상태
        public bool ThunderLeft { get; private set; }
        public bool ThunderRight { get; private set; }
        public bool DefenseActive { get; private set; }
        public Vector3 DefenseCenter { get; private set; }
        public float BlastCharge01 { get; private set; }
        public bool BlastArmed { get; private set; }

        public PoseKind PoseLeft { get; private set; }
        public PoseKind PoseRight { get; private set; }

        /// <summary>테스트/데스크톱 모드에서 직접 주입한 상태를 우선 사용.</summary>
        public bool simulated;
        public bool simThunder, simDefense;
        public Ray simAim;

        float Sens => SaveSystem.Data.sensitivity;

        class HandState
        {
            public bool armed = true;
            public float cooldown;
            public float gunTime;
        }
        readonly HandState ls = new HandState(), rs = new HandState();

        float defenseHold, defenseGrace;
        float blastCloseTime, blastSinceOpen;

        void Update()
        {
            float dt = Time.deltaTime;
            if (simulated)
            {
                ThunderRight = simThunder;
                ThunderLeft = false;
                DefenseActive = simDefense;
                DefenseCenter = head.position + FlatForward() * 0.6f;
                return;
            }

            var L = source.left; var R = source.right;
            PoseLeft = L.tracked ? HandPose.Classify(L.j, Sens) : PoseKind.None;
            PoseRight = R.tracked ? HandPose.Classify(R.j, Sens) : PoseKind.None;

            UpdateBoth(L, R, dt);
            ThunderLeft = !DefenseActive && UpdateHand(L, ls, PoseLeft, dt);
            ThunderRight = !DefenseActive && UpdateHand(R, rs, PoseRight, dt);

            source.SetPoseFeedback(true, PoseLeft, ThunderLeft || DefenseActive);
            source.SetPoseFeedback(false, PoseRight, ThunderRight || DefenseActive);
        }

        Vector3 FlatForward()
        {
            var f = head.forward; f.y = 0;
            return f.sqrMagnitude < 1e-4f ? Vector3.forward : f.normalized;
        }

        /// <summary>한 손 동작. 썬더 유지 여부를 반환.</summary>
        bool UpdateHand(HandFrame f, HandState s, PoseKind pose, float dt)
        {
            s.cooldown -= dt;
            if (!f.tracked) { s.gunTime = 0; s.armed = true; return false; }

            var v = f.velocity;
            float speed = v.magnitude;
            var vdir = speed > 1e-3f ? v / speed : Vector3.zero;
            var fwd = head.forward;
            var toHand = f.PalmPos - head.position;

            // 재장전: 손이 거의 멈추면 다시 발동 가능
            if (!s.armed && speed < 0.6f) s.armed = true;

            if (s.armed && s.cooldown <= 0f && !DefenseActive && BlastCharge01 <= 0f)
            {
                bool movingOut = Vector3.Dot(vdir, toHand.normalized) > 0.2f && Vector3.Dot(vdir, fwd) > 0.45f;
                if (pose == PoseKind.Fist && speed > 1.6f / Sens && movingOut)
                {
                    var dir = (vdir + fwd).normalized;
                    s.armed = false; s.cooldown = 0.3f;
                    OnPunch?.Invoke(f.j[J.MiddleProx], dir);
                }
                else if (pose == PoseKind.Open && speed > 1.3f / Sens &&
                         Vector3.Dot(f.PalmNormal, fwd) > 0.45f && Vector3.Dot(vdir, f.PalmNormal) > 0.55f)
                {
                    var dir = (vdir + f.PalmNormal + fwd).normalized;
                    s.armed = false; s.cooldown = 0.3f;
                    OnFire?.Invoke(f.PalmPos + f.PalmNormal * 0.08f, dir);
                }
            }

            // 썬더: 손가락 총 모양을 잠깐 유지하면 연사
            if (pose == PoseKind.FingerGun && Vector3.Dot(f.IndexDir, fwd) > -0.2f) s.gunTime += dt;
            else s.gunTime = 0f;
            return s.gunTime > 0.12f;
        }

        void UpdateBoth(HandFrame L, HandFrame R, float dt)
        {
            bool both = L.tracked && R.tracked;
            var fwd = head.forward;

            // 디펜스: 양 손바닥을 앞으로 나란히
            bool def = false;
            if (both && PoseLeft == PoseKind.Open && PoseRight == PoseKind.Open)
            {
                float d = Vector3.Distance(L.PalmPos, R.PalmPos);
                bool palmsFwd = Vector3.Dot(L.PalmNormal, fwd) > 0.4f && Vector3.Dot(R.PalmNormal, fwd) > 0.4f;
                bool inFront = Vector3.Dot(L.PalmPos - head.position, fwd) > 0.12f && Vector3.Dot(R.PalmPos - head.position, fwd) > 0.12f;
                def = palmsFwd && inFront && d > 0.1f && d < 0.6f && L.velocity.magnitude < 1.2f && R.velocity.magnitude < 1.2f;
            }
            if (def) { defenseHold += dt; defenseGrace = 0.15f; }
            else { defenseGrace -= dt; if (defenseGrace <= 0f) defenseHold = 0f; }
            DefenseActive = defenseHold > 0.1f;
            if (DefenseActive && both) DefenseCenter = (L.PalmPos + R.PalmPos) * 0.5f + fwd * 0.15f;

            // 폭발: 양 손바닥을 마주 붙였다가(충전) 크게 벌리기
            if (both && !DefenseActive)
            {
                float d = Vector3.Distance(L.PalmPos, R.PalmPos);
                bool facing = Vector3.Dot(L.PalmNormal, R.PalmNormal) < -0.4f;
                bool openish = PoseLeft != PoseKind.Fist && PoseRight != PoseKind.Fist;
                if (d < 0.14f + 0.04f * (Sens - 1f) && facing && openish)
                {
                    blastCloseTime += dt;
                    blastSinceOpen = 0f;
                    BlastCharge01 = Mathf.Clamp01(blastCloseTime / 0.35f);
                    if (!BlastArmed && BlastCharge01 >= 1f) { BlastArmed = true; OnBlastCharged?.Invoke(); }
                }
                else if (BlastArmed)
                {
                    blastSinceOpen += dt;
                    if (d > 0.55f - 0.05f * (Sens - 1f))
                    {
                        BlastArmed = false; blastCloseTime = 0f; BlastCharge01 = 0f;
                        OnBlast?.Invoke(head.position + fwd * 2f);
                    }
                    else if (blastSinceOpen > 1.2f) { BlastArmed = false; blastCloseTime = 0f; BlastCharge01 = 0f; }
                }
                else { blastCloseTime = 0f; BlastCharge01 = 0f; }
            }
            else if (!BlastArmed) { blastCloseTime = 0f; BlastCharge01 = 0f; }
        }

        /// <summary>현재 썬더 조준 광선 (손이 둘 다 쏘면 둘 다).</summary>
        public bool TryGetThunderRay(bool isLeft, out Ray ray)
        {
            if (simulated) { ray = simAim; return !isLeft && simThunder; }
            var f = isLeft ? source.left : source.right;
            bool on = isLeft ? ThunderLeft : ThunderRight;
            ray = new Ray(f.j[J.IndexTip], f.IndexDir);
            return on && f.tracked;
        }

        // ---- 데스크톱/테스트 주입 ----
        public void SimPunch(Ray aim) => OnPunch?.Invoke(aim.origin + aim.direction * 0.4f, aim.direction);
        public void SimFire(Ray aim) => OnFire?.Invoke(aim.origin + aim.direction * 0.4f, aim.direction);
        public void SimBlast() => OnBlast?.Invoke(head.position + FlatForward() * 2f);
    }
}
