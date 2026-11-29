using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace Megaton
{
    /// <summary>검지 끝 표식 (UI 버튼 누르기용).</summary>
    public class Fingertip : MonoBehaviour
    {
        public bool isLeft;
    }

    /// <summary>
    /// XR Hands 서브시스템에서 관절을 읽어 월드 좌표 HandFrame을 만들고,
    /// 네온 손 모양을 그린다.
    /// </summary>
    public class HandTrackingSource : MonoBehaviour
    {
        public Transform rigRoot;
        public readonly HandFrame left = new HandFrame { isLeft = true };
        public readonly HandFrame right = new HandFrame { isLeft = false };
        public bool AnyHandEverTracked { get; private set; }
        public float TimeSinceTracked { get; private set; } = 999f;

        XRHandSubsystem subsystem;
        static readonly List<XRHandSubsystem> tmp = new List<XRHandSubsystem>();
        HandVisual leftVis, rightVis;
        Vector3 lastPalmL, lastPalmR;
        bool hadL, hadR;

        public HandFrame Get(bool isLeft) => isLeft ? left : right;

        void Awake()
        {
            leftVis = new HandVisual(transform, true);
            rightVis = new HandVisual(transform, false);
        }

        void Update()
        {
            if (subsystem == null || !subsystem.running)
            {
                subsystem = null;
                SubsystemManager.GetSubsystems(tmp);
                foreach (var s in tmp) if (s.running) { subsystem = s; break; }
            }

            bool lt = false, rt = false;
            if (subsystem != null)
            {
                lt = Read(subsystem.leftHand, left);
                rt = Read(subsystem.rightHand, right);
            }
            left.tracked = lt;
            right.tracked = rt;

            float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
            UpdateVelocity(left, ref lastPalmL, ref hadL, dt);
            UpdateVelocity(right, ref lastPalmR, ref hadR, dt);

            if (lt || rt) { AnyHandEverTracked = true; TimeSinceTracked = 0f; }
            else TimeSinceTracked += Time.unscaledDeltaTime;

            leftVis.Update(left);
            rightVis.Update(right);
        }

        bool Read(XRHand hand, HandFrame f)
        {
            if (!hand.isTracked) return false;
            var root = rigRoot ? rigRoot : transform;
            for (int i = 0; i < J.Count; i++)
            {
                var joint = hand.GetJoint(XRHandJointIDUtility.FromIndex(i));
                if (joint.TryGetPose(out Pose p))
                {
                    f.j[i] = root.TransformPoint(p.position);
                    if (i == J.Palm) f.palmRot = root.rotation * p.rotation;
                }
            }
            return true;
        }

        static void UpdateVelocity(HandFrame f, ref Vector3 last, ref bool had, float dt)
        {
            if (!f.tracked) { had = false; f.velocity = Vector3.zero; return; }
            var p = f.PalmPos;
            if (had)
            {
                var v = (p - last) / dt;
                // 지수 평활 (반응성 유지)
                f.velocity = Vector3.Lerp(f.velocity, v, 1f - Mathf.Exp(-dt * 30f));
            }
            last = p;
            had = true;
        }

        /// <summary>판정된 손 모양에 따라 손 색을 바꿔 피드백을 준다.</summary>
        public void SetPoseFeedback(bool isLeft, PoseKind kind, bool casting)
        {
            (isLeft ? leftVis : rightVis).SetPose(kind, casting);
        }

        /// <summary>데스크톱 모드 등에서 손을 숨긴다.</summary>
        public void SetVisible(bool v)
        {
            leftVis.forceHidden = !v;
            rightVis.forceHidden = !v;
        }

        class HandVisual
        {
            readonly GameObject root;
            readonly Transform[] joints = new Transform[J.Count];
            readonly LineRenderer[] fingers = new LineRenderer[5];
            readonly Fingertip tip;
            Material jointMat, lineMat;
            Color baseColor;
            public bool forceHidden;
            PoseKind lastKind = PoseKind.None;
            bool lastCasting;

            static readonly int[][] chains =
            {
                new[] { J.Wrist, J.ThumbMeta, J.ThumbProx, J.ThumbDistal, J.ThumbTip },
                new[] { J.Wrist, J.IndexMeta, J.IndexProx, J.IndexInter, J.IndexDistal, J.IndexTip },
                new[] { J.Wrist, J.MiddleMeta, J.MiddleProx, J.MiddleInter, J.MiddleDistal, J.MiddleTip },
                new[] { J.Wrist, J.RingMeta, J.RingProx, J.RingInter, J.RingDistal, J.RingTip },
                new[] { J.Wrist, J.LittleMeta, J.LittleProx, J.LittleInter, J.LittleDistal, J.LittleTip },
            };

            public HandVisual(Transform parent, bool isLeft)
            {
                root = new GameObject(isLeft ? "LeftHandVisual" : "RightHandVisual");
                root.transform.SetParent(parent, false);
                baseColor = isLeft ? new Color(0.25f, 0.8f, 1f) : new Color(0.45f, 0.65f, 1f);
                jointMat = Mats.AdditiveInstance(baseColor);
                lineMat = Mats.AdditiveInstance(baseColor * 0.8f);
                lineMat.SetTexture("_BaseMap", null);

                for (int i = 0; i < J.Count; i++)
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.Destroy(q.GetComponent<Collider>());
                    q.name = "j" + i;
                    q.transform.SetParent(root.transform, false);
                    float s = (i == J.Palm) ? 0.035f : (i == J.Wrist ? 0.03f : 0.022f);
                    if (i == J.ThumbTip || i == J.IndexTip || i == J.MiddleTip || i == J.RingTip || i == J.LittleTip) s = 0.026f;
                    q.transform.localScale = Vector3.one * s;
                    q.GetComponent<MeshRenderer>().sharedMaterial = jointMat;
                    q.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    q.AddComponent<Billboard>();
                    joints[i] = q.transform;
                }
                for (int c = 0; c < 5; c++)
                {
                    var go = new GameObject("finger" + c);
                    go.transform.SetParent(root.transform, false);
                    var lr = go.AddComponent<LineRenderer>();
                    lr.positionCount = chains[c].Length;
                    lr.widthMultiplier = 0.009f;
                    lr.sharedMaterial = lineMat;
                    lr.useWorldSpace = true;
                    lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    lr.numCapVertices = 2;
                    fingers[c] = lr;
                }

                var tipGo = new GameObject(isLeft ? "LeftIndexTip" : "RightIndexTip");
                tipGo.transform.SetParent(root.transform, false);
                var sc = tipGo.AddComponent<SphereCollider>();
                sc.isTrigger = true;
                sc.radius = 0.012f;
                var rb = tipGo.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
                tip = tipGo.AddComponent<Fingertip>();
                tip.isLeft = isLeft;
                root.SetActive(false);
            }

            public void Update(HandFrame f)
            {
                bool show = f.tracked && !forceHidden;
                if (root.activeSelf != show) root.SetActive(show);
                if (!show) return;
                for (int i = 0; i < J.Count; i++) joints[i].position = f.j[i];
                for (int c = 0; c < 5; c++)
                {
                    var ch = chains[c];
                    for (int k = 0; k < ch.Length; k++) fingers[c].SetPosition(k, f.j[ch[k]]);
                }
                tip.transform.position = f.j[J.IndexTip];
            }

            public void SetPose(PoseKind kind, bool casting)
            {
                if (kind == lastKind && casting == lastCasting) return;
                lastKind = kind; lastCasting = casting;
                Color c = kind switch
                {
                    PoseKind.Fist => new Color(1f, 0.35f, 0.25f),
                    PoseKind.Open => new Color(1f, 0.6f, 0.15f),
                    PoseKind.FingerGun => new Color(1f, 0.95f, 0.3f),
                    _ => baseColor,
                };
                if (casting) c *= 1.6f;
                Mats.SetColor(jointMat, c);
                Mats.SetColor(lineMat, c * 0.8f);
            }
        }
    }

    /// <summary>항상 메인 카메라를 바라보는 쿼드.</summary>
    public class Billboard : MonoBehaviour
    {
        static Camera cam;
        void LateUpdate()
        {
            if (!cam) cam = Camera.main;
            if (cam) transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
        }
    }
}
