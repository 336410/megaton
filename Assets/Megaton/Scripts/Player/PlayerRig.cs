using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

namespace Megaton
{
    /// <summary>
    /// 플레이어 리그: XR 헤드셋이면 머리 추적, 없으면 데스크톱 미리보기(마우스 시점).
    /// 앉아서 하기 모드는 리그 높이를 올려 서 있는 눈높이에 맞춘다.
    /// </summary>
    public class PlayerRig : MonoBehaviour
    {
        public Transform offset;
        public Camera cam;
        public Transform Head => cam.transform;
        public bool XRActive { get; private set; }
        public bool lookEnabled = true;

        TrackedPoseDriver tpd;
        bool floorSet;
        float yaw, pitch;
        static readonly List<XRInputSubsystem> inputs = new List<XRInputSubsystem>();

        public static PlayerRig Create(Transform parent)
        {
            var root = new GameObject("PlayerRig");
            root.transform.SetParent(parent, false);
            var rig = root.AddComponent<PlayerRig>();
            rig.offset = new GameObject("CameraOffset").transform;
            rig.offset.SetParent(root.transform, false);

            var camGo = new GameObject("Head");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(rig.offset, false);
            camGo.transform.localPosition = new Vector3(0, 1.6f, 0);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 250f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.02f, 0.07f);
            cam.fieldOfView = 70f;
            camGo.AddComponent<AudioListener>();
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.None;
            rig.cam = cam;
            return rig;
        }

        void Update()
        {
            bool xr = XRSettings.isDeviceActive;
            if (xr != XRActive)
            {
                XRActive = xr;
                if (xr) EnableTracking();
                else if (tpd) tpd.enabled = false;
            }

            if (XRActive)
            {
                if (!floorSet) TrySetFloor();
                return;
            }

            // 데스크톱 미리보기
            Head.localPosition = new Vector3(0, 1.6f, 0);
            var mouse = Mouse.current;
            // 전투 중(커서 잠김)에는 마우스로, 로비·메뉴에서는 오른쪽 버튼을 누른 채 끌어서 둘러보기
            if (mouse != null && lookEnabled && (Cursor.lockState == CursorLockMode.Locked || mouse.rightButton.isPressed))
            {
                var d = mouse.delta.ReadValue() * 0.08f;
                yaw += d.x;
                pitch = Mathf.Clamp(pitch - d.y, -70f, 70f);
            }
            Head.localRotation = Quaternion.Euler(pitch, yaw, 0);
        }

        /// <summary>
        /// 바라보는 방향을 월드 기준 각도(worldYaw, 도)로 맞춘다 (로비 시작 시 모닥불 쪽을 보게).
        /// PC: 마우스 시점 값을 바꾼다. VR: 머리 위치를 축으로 리그 전체를 돌린다 (고개는 그대로).
        /// </summary>
        public void FaceYaw(float worldYaw)
        {
            if (!XRActive)
            {
                yaw = worldYaw - transform.eulerAngles.y;
                pitch = 0f;
                Head.localRotation = Quaternion.Euler(pitch, yaw, 0);
                return;
            }
            var pivot = Head.position; pivot.y = transform.position.y;
            transform.RotateAround(pivot, Vector3.up, Mathf.DeltaAngle(Head.eulerAngles.y, worldYaw));
        }

        /// <summary>테스트/오토파일럿용 시점 설정.</summary>
        public void LookAt(Vector3 worldPoint, float dt, float speed = 10f)
        {
            if (XRActive) return;
            var dir = worldPoint - Head.position;
            if (dir.sqrMagnitude < 1e-4f) return;
            var q = Quaternion.LookRotation(dir);
            var e = q.eulerAngles;
            float targetYaw = e.y, targetPitch = e.x > 180f ? e.x - 360f : e.x;
            yaw = Mathf.LerpAngle(yaw, targetYaw, 1f - Mathf.Exp(-dt * speed));
            pitch = Mathf.Lerp(pitch, targetPitch, 1f - Mathf.Exp(-dt * speed));
        }

        void EnableTracking()
        {
            if (!tpd)
            {
                tpd = cam.gameObject.AddComponent<TrackedPoseDriver>();
                tpd.positionInput = new InputActionProperty(new InputAction("HeadPos", InputActionType.Value, "<XRHMD>/centerEyePosition", expectedControlType: "Vector3"));
                tpd.rotationInput = new InputActionProperty(new InputAction("HeadRot", InputActionType.Value, "<XRHMD>/centerEyeRotation", expectedControlType: "Quaternion"));
                tpd.ignoreTrackingState = true;
                tpd.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
                tpd.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
                tpd.positionInput.action.Enable();
                tpd.rotationInput.action.Enable();
            }
            tpd.enabled = true;
            Head.localPosition = Vector3.zero;
            Head.localRotation = Quaternion.identity;
        }

        void TrySetFloor()
        {
            SubsystemManager.GetSubsystems(inputs);
            foreach (var s in inputs)
            {
                if (s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor)) { floorSet = true; s.TryRecenter(); }
            }
        }

        /// <summary>앉아서 하기: 현재 눈높이를 서 있는 높이(1.6m)로 올린다.</summary>
        public void Calibrate(bool seated)
        {
            if (!XRActive) { offset.localPosition = Vector3.zero; return; }
            if (seated)
            {
                float headY = Head.localPosition.y;
                offset.localPosition = new Vector3(0, Mathf.Clamp(1.6f - headY, 0f, 1.1f), 0);
            }
            else offset.localPosition = Vector3.zero;
        }

        public void SetCursor(bool locked)
        {
            if (XRActive) return;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
