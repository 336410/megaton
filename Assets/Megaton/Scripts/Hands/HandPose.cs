using UnityEngine;

namespace Megaton
{
    /// <summary>OpenXR 26관절 인덱스 (XRHandJointID.ToIndex 와 동일한 순서).</summary>
    public static class J
    {
        public const int Count = 26;
        public const int Wrist = 0, Palm = 1;
        public const int ThumbMeta = 2, ThumbProx = 3, ThumbDistal = 4, ThumbTip = 5;
        public const int IndexMeta = 6, IndexProx = 7, IndexInter = 8, IndexDistal = 9, IndexTip = 10;
        public const int MiddleMeta = 11, MiddleProx = 12, MiddleInter = 13, MiddleDistal = 14, MiddleTip = 15;
        public const int RingMeta = 16, RingProx = 17, RingInter = 18, RingDistal = 19, RingTip = 20;
        public const int LittleMeta = 21, LittleProx = 22, LittleInter = 23, LittleDistal = 24, LittleTip = 25;
    }

    public enum Finger { Index = 0, Middle = 1, Ring = 2, Little = 3 }

    public enum PoseKind { None, Fist, Open, FingerGun, Other }

    /// <summary>한 손의 한 프레임 데이터 (월드 좌표).</summary>
    public class HandFrame
    {
        public bool tracked;
        public bool isLeft;
        public readonly Vector3[] j = new Vector3[J.Count];
        public Quaternion palmRot = Quaternion.identity;
        public Vector3 velocity;

        public Vector3 PalmPos => j[J.Palm];
        /// <summary>손바닥이 바라보는 방향 (XR Hands 규약: 손바닥 회전의 -Y).</summary>
        public Vector3 PalmNormal => palmRot * Vector3.down;
        /// <summary>손가락이 뻗는 방향 (+Z).</summary>
        public Vector3 FingersDir => palmRot * Vector3.forward;
        public Vector3 IndexDir => (j[J.IndexTip] - j[J.IndexProx]).normalized;
    }

    /// <summary>손 모양 판정 (순수 함수. 테스트 가능).</summary>
    public static class HandPose
    {
        static int Prox(Finger f) => f switch { Finger.Index => J.IndexProx, Finger.Middle => J.MiddleProx, Finger.Ring => J.RingProx, _ => J.LittleProx };
        static int Tip(Finger f) => f switch { Finger.Index => J.IndexTip, Finger.Middle => J.MiddleTip, Finger.Ring => J.RingTip, _ => J.LittleTip };

        /// <summary>손끝-손목 거리 / 손가락뿌리-손목 거리. 펴면 약 1.9, 쥐면 약 1.0.</summary>
        public static float FingerRatio(Vector3[] j, Finger f)
        {
            float baseLen = Vector3.Distance(j[Prox(f)], j[J.Wrist]);
            if (baseLen < 0.01f) baseLen = 0.01f;
            return Vector3.Distance(j[Tip(f)], j[J.Wrist]) / baseLen;
        }

        // sensitivity가 높을수록 판정 기준이 너그러워진다.
        public static bool Extended(Vector3[] j, Finger f, float sens = 1f) => FingerRatio(j, f) > 1.55f - 0.25f * (sens - 1f);
        public static bool Curled(Vector3[] j, Finger f, float sens = 1f) => FingerRatio(j, f) < 1.30f + 0.25f * (sens - 1f);

        public static bool IsFist(Vector3[] j, float sens = 1f)
        {
            if (!Curled(j, Finger.Index, sens) || !Curled(j, Finger.Middle, sens)) return false;
            int n = (Curled(j, Finger.Ring, sens) ? 1 : 0) + (Curled(j, Finger.Little, sens) ? 1 : 0);
            return n >= 1;
        }

        public static bool IsOpen(Vector3[] j, float sens = 1f)
        {
            if (!Extended(j, Finger.Index, sens) || !Extended(j, Finger.Middle, sens)) return false;
            int n = (Extended(j, Finger.Ring, sens) ? 1 : 0) + (Extended(j, Finger.Little, sens) ? 1 : 0);
            return n >= 1;
        }

        public static bool IsFingerGun(Vector3[] j, float sens = 1f)
        {
            return Extended(j, Finger.Index, sens) && Curled(j, Finger.Middle, sens) && Curled(j, Finger.Ring, sens);
        }

        public static PoseKind Classify(Vector3[] j, float sens = 1f)
        {
            if (IsFingerGun(j, sens)) return PoseKind.FingerGun;
            if (IsFist(j, sens)) return PoseKind.Fist;
            if (IsOpen(j, sens)) return PoseKind.Open;
            return PoseKind.Other;
        }
    }
}
