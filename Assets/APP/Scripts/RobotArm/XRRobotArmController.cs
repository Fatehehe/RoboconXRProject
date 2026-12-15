using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Hands;
using VContainer;

namespace RoboconXR.RobotArm
{
    /// <summary>
    /// Drives a shoulder-attached Pacific Rim / Real Steel robot arm using live XR hand tracking,
    /// analytical 2-bone IK, articulated fingers, and view-clearing cockpit scaling/offsets.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(30000)]
    public sealed class XRRobotArmController : MonoBehaviour
    {
        private static readonly List<XRHandSubsystem> s_Subsystems = new List<XRHandSubsystem>();

        [Header("Scene References")]
        [SerializeField]
        [Tooltip("Shoulder anchor component keeping the robot shoulder attached to the player.")]
        private PlayerShoulderAnchor _shoulderAnchor;

        [SerializeField]
        [Tooltip("Analytical 2-bone IK solver on the robot arm.")]
        private TwoBoneArmIK _armIK;

        [SerializeField]
        [Tooltip("Optional articulated finger driver for rigged hands like RobotArms.")]
        private RobotHandFingerDriver _fingerDriver;

        [SerializeField]
        [Tooltip("Optional XROrigin reference used to resolve Camera Offset tracking space.")]
        private XROrigin _xrOrigin;

        [SerializeField]
        [Tooltip("Transform representing XRHandSubsystem coordinate space (typically XR Origin/Camera Offset).")]
        private Transform _trackingSpace;

        [Header("Hand Tracking")]
        [SerializeField]
        [Tooltip("Which tracked user hand controls this robot arm.")]
        private Handedness _handedness = Handedness.Left;

        [SerializeField]
        [Tooltip("XRHand joint used as the IK wrist target.")]
        private XRHandJointID _targetJoint = XRHandJointID.Wrist;

        [SerializeField]
        [Tooltip("Also update during Application.onBeforeRender to match visionOS/PolySpatial hand & head pose updates.")]
        private bool _updateBeforeRender = true;

        [Header("Real Steel / Pacific Rim Cockpit Mapping")]
        [SerializeField]
        [Tooltip("Approximate human shoulder offset from Main Camera in horizontal torso space, used as the reference origin for hand reach scaling.")]
        private Vector3 _humanShoulderLocalOffset = new Vector3(-0.18f, -0.20f, 0f);

        [SerializeField, Range(0.25f, 4f)]
        [Tooltip("Scales user hand displacement from human shoulder onto the robot arm (2.6x fits 3x Pacific Rim RobotArms).")]
        private float _reachMultiplier = 2.6f;

        [SerializeField]
        [Tooltip("Forward/vertical cockpit clearance offset in torso space so the giant robot hand stays clear of your view.")]
        private Vector3 _targetLocalOffset = new Vector3(0f, -0.05f, 0.28f);

        [SerializeField, Min(0f)]
        [Tooltip("Minimum distance (meters) from the player's camera so the robot wrist never clips into your face.")]
        private float _minHeadClearance = 0.65f;

        [SerializeField]
        [Tooltip("Optional Euler angle tweak applied to the target wrist orientation.")]
        private Vector3 _wristEulerOffset = Vector3.zero;

        [Header("Smoothing & Idle Pose")]
        [SerializeField, Min(0f)]
        [Tooltip("Target position smoothing speed (0 = instant 1:1 tracking).")]
        private float _positionSmoothSpeed;

        [SerializeField, Min(0f)]
        [Tooltip("Target rotation smoothing speed (0 = instant 1:1 tracking).")]
        private float _rotationSmoothSpeed;

        [SerializeField]
        [Tooltip("Relaxed wrist offset relative to the robot shoulder when hand tracking is unavailable.")]
        private Vector3 _idleHandLocalOffset = new Vector3(0.05f, -1.05f, 0.65f);

        [SerializeField]
        [Tooltip("Relaxed wrist finger-forward direction in torso space when hand tracking is unavailable.")]
        private Vector3 _idleFingersLocalDir = new Vector3(0f, -0.82f, 0.57f);

        [SerializeField, Min(0.1f)]
        [Tooltip("Blend speed back toward the idle pose when hand tracking is lost.")]
        private float _idleReturnSpeed = 6f;

        [Header("Editor / Debug Fallback")]
        [SerializeField]
        [Tooltip("If assigned, always drives IK from this Transform instead of XR hand tracking.")]
        private Transform _debugTargetOverride;

        [SerializeField]
        [Tooltip("Optional wrist transform (e.g. L_Wrist or R_Wrist) used in Editor Play Mode when no XRHandSubsystem is running.")]
        private Transform _fallbackWristTransform;

        [SerializeField]
        [Tooltip("When true and no XRHandSubsystem is running, falls back to FallbackWristTransform for Editor testing.")]
        private bool _useFallbackWhenSubsystemUnavailable = true;

        private IHandService _handService;
        private XRHandSubsystem _handSubsystem;
        private Vector3 _smoothedTargetPos;
        private Quaternion _smoothedTargetRot = Quaternion.identity;
        private bool _hasSmoothedTarget;
        private int _lastSmoothedFrame = -1;

        /// <summary>Injects optional VContainer dependencies if the scene scope registers this component.</summary>
        [Inject]
        public void Construct(IHandService handService, XROrigin xrOrigin = null)
        {
            _handService = handService;
            if (xrOrigin != null)
                _xrOrigin = xrOrigin;
        }

        private void Reset()
        {
            ResolveDependencies();
        }

        private void Awake()
        {
            ResolveDependencies();
        }

        private void OnEnable()
        {
            ResolveDependencies();
            _hasSmoothedTarget = false;
            _lastSmoothedFrame = -1;

            if (_updateBeforeRender)
                Application.onBeforeRender += HandleBeforeRender;
        }

        private void OnDisable()
        {
            Application.onBeforeRender -= HandleBeforeRender;
        }

        private void LateUpdate()
        {
            UpdateRobotArm(Time.deltaTime, isBeforeRender: false);
        }

        [BeforeRenderOrder(500)]
        private void HandleBeforeRender()
        {
            if (!_updateBeforeRender || !isActiveAndEnabled)
                return;

            UpdateRobotArm(Time.deltaTime, isBeforeRender: true);
        }

        private void UpdateRobotArm(float deltaTime, bool isBeforeRender)
        {
            if (_armIK == null)
                return;

            // Advance exponential smoothing at most once per Unity frame even when BeforeRender also fires.
            bool advanceSmoothing = !isBeforeRender || _lastSmoothedFrame != Time.frameCount;
            if (advanceSmoothing)
                _lastSmoothedFrame = Time.frameCount;

            if (_shoulderAnchor != null)
                _shoulderAnchor.UpdateAnchor(deltaTime, allowSmoothing: advanceSmoothing);

            Quaternion torsoYaw = _shoulderAnchor != null
                ? _shoulderAnchor.TorsoYawRotation
                : Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

            Transform headTransform = _shoulderAnchor != null && _shoulderAnchor.HeadTransform != null
                ? _shoulderAnchor.HeadTransform
                : (_xrOrigin != null && _xrOrigin.Camera != null ? _xrOrigin.Camera.transform : null);

            Vector3 shoulderPos = _armIK.UpperArm != null ? _armIK.UpperArm.position : transform.position;
            Vector3 humanShoulderPos = headTransform != null
                ? headTransform.position + torsoYaw * _humanShoulderLocalOffset
                : shoulderPos;

            bool hasLiveSubsystem = TryGetRunningHandSubsystem(out XRHandSubsystem subsystem);
            XRHand activeXrHand = default;
            bool hasLiveTrackedXrHand = false;

            if (hasLiveSubsystem)
            {
                activeXrHand = _handedness == Handedness.Left ? subsystem.leftHand : subsystem.rightHand;
                hasLiveTrackedXrHand = activeXrHand.isTracked;
            }

            bool hasTrackedPose = TryResolveHandWorldPose(
                hasLiveSubsystem,
                in activeXrHand,
                hasLiveTrackedXrHand,
                out Vector3 rawWristPos,
                out Quaternion rawWristRot);

            Vector3 desiredTargetPos;
            Quaternion desiredTargetRot;
            if (hasTrackedPose)
            {
                Vector3 humanArmDelta = rawWristPos - humanShoulderPos;
                desiredTargetPos = shoulderPos + humanArmDelta * _reachMultiplier + torsoYaw * _targetLocalOffset;

                if (_minHeadClearance > 0f && headTransform != null)
                {
                    desiredTargetPos = EnforceHeadClearance(
                        desiredTargetPos,
                        headTransform.position,
                        torsoYaw * Vector3.forward,
                        _minHeadClearance);
                }

                desiredTargetRot = rawWristRot * Quaternion.Euler(_wristEulerOffset);
            }
            else
            {
                desiredTargetPos = shoulderPos + torsoYaw * _idleHandLocalOffset;
                Vector3 idleDir = _idleFingersLocalDir.sqrMagnitude > 1e-5f
                    ? _idleFingersLocalDir.normalized
                    : new Vector3(0f, -0.82f, 0.57f);
                Vector3 idleHandBack = _handedness == Handedness.Left
                    ? new Vector3(-0.75f, 0.35f, 0.55f).normalized
                    : new Vector3(0.75f, 0.35f, 0.55f).normalized;
                desiredTargetRot = torsoYaw * Quaternion.LookRotation(idleDir, idleHandBack);
            }

            if (!_hasSmoothedTarget)
            {
                _smoothedTargetPos = desiredTargetPos;
                _smoothedTargetRot = desiredTargetRot;
                _hasSmoothedTarget = true;
            }
            else if (advanceSmoothing)
            {
                float posRate = hasTrackedPose ? _positionSmoothSpeed : _idleReturnSpeed;
                float rotRate = hasTrackedPose ? _rotationSmoothSpeed : _idleReturnSpeed;

                _smoothedTargetPos = posRate <= 0f
                    ? desiredTargetPos
                    : Vector3.Lerp(_smoothedTargetPos, desiredTargetPos, 1f - Mathf.Exp(-posRate * Mathf.Max(0f, deltaTime)));

                _smoothedTargetRot = rotRate <= 0f
                    ? desiredTargetRot
                    : Quaternion.Slerp(_smoothedTargetRot, desiredTargetRot, 1f - Mathf.Exp(-rotRate * Mathf.Max(0f, deltaTime)));
            }
            else
            {
                if (hasTrackedPose && _positionSmoothSpeed <= 0f)
                    _smoothedTargetPos = desiredTargetPos;
                if (hasTrackedPose && _rotationSmoothSpeed <= 0f)
                    _smoothedTargetRot = desiredTargetRot;
            }

            _armIK.Solve(_smoothedTargetPos, _smoothedTargetRot);

            if (_fingerDriver != null)
            {
                bool allowFallbackFingers = !hasLiveSubsystem && _useFallbackWhenSubsystemUnavailable && _debugTargetOverride == null;
                _fingerDriver.UpdateFingers(
                    in activeXrHand,
                    hasLiveTrackedXrHand,
                    _handedness,
                    allowFallbackFingers,
                    deltaTime,
                    advanceSmoothing);
            }
        }

        private static Vector3 EnforceHeadClearance(Vector3 targetPos, Vector3 headPos, Vector3 fallbackForward, float minClearance)
        {
            Vector3 fromHead = targetPos - headPos;
            float distSqr = fromHead.sqrMagnitude;
            if (distSqr >= minClearance * minClearance)
                return targetPos;

            Vector3 pushDir = distSqr > 1e-6f ? fromHead.normalized : fallbackForward;
            return headPos + pushDir * minClearance;
        }

        private bool TryResolveHandWorldPose(
            bool hasLiveSubsystem,
            in XRHand activeXrHand,
            bool hasLiveTrackedXrHand,
            out Vector3 worldPos,
            out Quaternion worldRot)
        {
            if (_debugTargetOverride != null)
            {
                worldPos = _debugTargetOverride.position;
                worldRot = _debugTargetOverride.rotation;
                return true;
            }

            if (hasLiveSubsystem)
            {
                if (hasLiveTrackedXrHand && activeXrHand.GetJoint(_targetJoint).TryGetPose(out Pose localPose))
                {
                    TransformPoseToWorld(localPose, out worldPos, out worldRot);
                    return true;
                }

                worldPos = default;
                worldRot = Quaternion.identity;
                return false;
            }

            if (_handService != null && _handService.TryGetJointPose(_handedness, _targetJoint, out Pose servicePose))
            {
                TransformPoseToWorld(servicePose, out worldPos, out worldRot);
                return true;
            }

            if (_useFallbackWhenSubsystemUnavailable && _fallbackWristTransform != null)
            {
                worldPos = _fallbackWristTransform.position;
                worldRot = _fallbackWristTransform.rotation;
                return true;
            }

            worldPos = default;
            worldRot = Quaternion.identity;
            return false;
        }

        private void TransformPoseToWorld(Pose trackingSpacePose, out Vector3 worldPos, out Quaternion worldRot)
        {
            if (_trackingSpace != null)
            {
                worldPos = _trackingSpace.TransformPoint(trackingSpacePose.position);
                worldRot = _trackingSpace.rotation * trackingSpacePose.rotation;
            }
            else
            {
                worldPos = trackingSpacePose.position;
                worldRot = trackingSpacePose.rotation;
            }
        }

        private bool TryGetRunningHandSubsystem(out XRHandSubsystem subsystem)
        {
            if (_handSubsystem != null && _handSubsystem.running)
            {
                subsystem = _handSubsystem;
                return true;
            }

            s_Subsystems.Clear();
            SubsystemManager.GetSubsystems(s_Subsystems);
            for (int i = 0; i < s_Subsystems.Count; i++)
            {
                if (s_Subsystems[i] != null && s_Subsystems[i].running)
                {
                    _handSubsystem = s_Subsystems[i];
                    subsystem = _handSubsystem;
                    return true;
                }
            }

            _handSubsystem = null;
            subsystem = null;
            return false;
        }

        private void ResolveDependencies()
        {
            if (_shoulderAnchor == null)
                _shoulderAnchor = GetComponent<PlayerShoulderAnchor>();

            if (_armIK == null)
                _armIK = GetComponentInChildren<TwoBoneArmIK>(true);

            if (_fingerDriver == null)
                _fingerDriver = GetComponentInChildren<RobotHandFingerDriver>(true);

            if (_xrOrigin == null)
                _xrOrigin = FindFirstObjectByType<XROrigin>();

            if (_trackingSpace == null && _xrOrigin != null && _xrOrigin.CameraFloorOffsetObject != null)
                _trackingSpace = _xrOrigin.CameraFloorOffsetObject.transform;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (!_hasSmoothedTarget || _armIK == null || _armIK.UpperArm == null)
                return;

            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(_smoothedTargetPos, 0.04f);
            Gizmos.DrawLine(_armIK.UpperArm.position, _smoothedTargetPos);
        }
#endif
    }
}
