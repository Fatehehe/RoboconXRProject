using System.Collections.Generic;
using RoboconXR.Core;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR;
using VContainer;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
#endif

namespace RoboconXR.RobotArm
{
    /// <summary>
    /// Keeps the pilot seated inside the mech cockpit at startup (and optionally follows player movement)
    /// while preserving horizontal level orientation.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(29900)]
    public sealed class CockpitAnchor : MonoBehaviour
    {
        private static readonly List<XRInputSubsystem> s_InputSubsystems = new List<XRInputSubsystem>();

        [Header("Player Head Reference")]
        [SerializeField]
        [Tooltip("Player head/camera transform (auto-resolved from XROrigin.Camera or Camera.main if omitted).")]
        private Transform _headTransform;

        [Header("Cockpit Framing")]
        [SerializeField]
        [Tooltip("Offset from the player's eye position to the upright cockpit origin in horizontal yaw space.")]
        private Vector3 _cockpitOffsetFromEye = new Vector3(0f, -1.16f, -0.14f);

        [SerializeField]
        [Tooltip("Optional local Euler rotation offset applied to this cockpit root (0,0,0 when wrapping Cockpit_Blockout inside an upright parent).")]
        private Vector3 _cockpitModelLocalEuler = Vector3.zero;

        [Header("Follow Mode")]
        [SerializeField]
        [Tooltip("Aligns the cockpit around the player's initial head pose on Start and when XR HMD tracking settles.")]
        private bool _alignToHeadOnStart = true;

        [SerializeField]
        [Tooltip("Duration (seconds) after Start to keep re-centering while XR/visionOS subsystems initialize.")]
        [Min(0f)]
        private float _startupSettleSeconds = 1.5f;

        [SerializeField]
        [Tooltip("Re-centers once when a tracked XR HMD pose first arrives after Start (handles async visionOS/ImmersiveSpace startup).")]
        private bool _realignOnTrackingAcquired = true;

        [SerializeField]
        [Tooltip("Keeps the player's head inside the interior cockpit bounds so late tracking jumps or standing never leaves you above/outside the canopy.")]
        private bool _keepHeadInsideCockpit = true;

        [SerializeField]
        [Tooltip("When enabled, the entire cockpit moves continuously with the player's head position & yaw. Keep off to lean naturally inside a grounded cockpit.")]
        private bool _followPlayerContinuously;

        private XRRigService _rigService;
        private bool _hasAlignedWithTrackedHmd;
        private bool _isTurningFacing;
        private float _startTime;
        private float _trackingAcquiredTime;
        private Vector3 _lastHeadOffsetLocalPos;
        private int _lastEvaluatedFrame = -1;

        public Quaternion HorizontalYaw
        {
            get
            {
                Quaternion modelOffsetRot = Quaternion.Euler(_cockpitModelLocalEuler);
                Quaternion cockpitBaseRot = transform.rotation * Quaternion.Inverse(modelOffsetRot);
                return ExtractHorizontalYaw(cockpitBaseRot * Vector3.forward, cockpitBaseRot * Vector3.up, Quaternion.identity);
            }
        }

        public Vector3 ExpectedEyeWorldPosition => transform.position - HorizontalYaw * _cockpitOffsetFromEye;

        public bool IsSettlingStartup
        {
            get
            {
                if (!_alignToHeadOnStart)
                    return false;

                float elapsed = Time.unscaledTime - _startTime;
                bool hasXrInput = IsAnyXrInputPresent();
                if (!hasXrInput)
                    return elapsed < 0.05f;

                return elapsed < _startupSettleSeconds ||
                       (_hasAlignedWithTrackedHmd && (Time.unscaledTime - _trackingAcquiredTime) < 0.5f);
            }
        }

        /// <summary>Injects centralized XR rig service.</summary>
        [Inject]
        public void Construct(XRRigService rigService = null)
        {
            _rigService = rigService;
            ResolveHeadTransform();
        }

        private void Awake()
        {
            ResolveHeadTransform();
        }

        private void OnEnable()
        {
            InputTracking.trackingAcquired += HandleTrackingAcquired;
            Application.onBeforeRender += HandleBeforeRender;
            ResetStartupTrackingState();
        }

        private void OnDisable()
        {
            InputTracking.trackingAcquired -= HandleTrackingAcquired;
            Application.onBeforeRender -= HandleBeforeRender;
        }

        private void Start()
        {
            ResolveHeadTransform();
            ResetStartupTrackingState();
            if (_alignToHeadOnStart)
                RecenterToHead();
        }

        private void LateUpdate()
        {
            EvaluateAlignment(isBeforeRender: false);
        }

        [BeforeRenderOrder(400)]
        private void HandleBeforeRender()
        {
            if (!isActiveAndEnabled)
                return;

            EvaluateAlignment(isBeforeRender: true);
        }

        /// <summary>
        /// Places the cockpit around the player's current eye position and horizontal facing direction.
        /// </summary>
        public void RecenterToHead()
        {
            if (_headTransform == null)
            {
                ResolveHeadTransform();
                if (_headTransform == null)
                    return;
            }

            Quaternion yawRot = ExtractHorizontalYaw(_headTransform.forward, _headTransform.up, Quaternion.identity);
            Vector3 worldPos = _headTransform.position + yawRot * _cockpitOffsetFromEye;
            Quaternion worldRot = yawRot * Quaternion.Euler(_cockpitModelLocalEuler);
            transform.SetPositionAndRotation(worldPos, worldRot);
            _lastHeadOffsetLocalPos = GetHeadOffsetLocalPosition();
            _isTurningFacing = false;
        }

        /// <summary>
        /// Smoothly rotates the cockpit horizontal yaw toward <paramref name="targetYaw"/> while keeping
        /// <see cref="ExpectedEyeWorldPosition"/> fixed as the seated head-lean origin.
        /// </summary>
        public void UpdateFacingYaw(Quaternion targetYaw, float turnSpeed, float deadzoneDeg, float deltaTime)
        {
            if (_followPlayerContinuously || IsSettlingStartup)
                return;

            float dt = Mathf.Max(0f, deltaTime);
            if (dt <= 0f)
                return;

            Quaternion currentYaw = HorizontalYaw;
            float angleDeg = Quaternion.Angle(currentYaw, targetYaw);

            float enterDeadzone = Mathf.Max(0.5f, deadzoneDeg);
            const float settleStopDeg = 0.35f;

            if (!_isTurningFacing)
            {
                if (angleDeg <= enterDeadzone)
                    return;

                _isTurningFacing = true;
            }

            Quaternion nextYaw;
            if (angleDeg <= settleStopDeg || turnSpeed <= 0f)
            {
                nextYaw = targetYaw;
                _isTurningFacing = false;
            }
            else
            {
                float t = 1f - Mathf.Exp(-turnSpeed * dt);
                nextYaw = Quaternion.Slerp(currentYaw, targetYaw, t);
            }

            Vector3 seatEyeAnchor = ExpectedEyeWorldPosition;
            Vector3 nextPos = seatEyeAnchor + nextYaw * _cockpitOffsetFromEye;
            Quaternion nextRot = nextYaw * Quaternion.Euler(_cockpitModelLocalEuler);
            transform.SetPositionAndRotation(nextPos, nextRot);
        }

        private void EvaluateAlignment(bool isBeforeRender)
        {
            if (_headTransform == null)
            {
                ResolveHeadTransform();
                if (_headTransform == null)
                    return;
            }

            if (_followPlayerContinuously)
            {
                RecenterToHead();
                return;
            }

            if (!_alignToHeadOnStart)
                return;

            // Track Camera Offset changes (e.g., XROrigin.MoveOffsetHeight after XR subsystem startup).
            Vector3 currentOffsetLocalPos = GetHeadOffsetLocalPosition();
            if ((currentOffsetLocalPos - _lastHeadOffsetLocalPos).sqrMagnitude > 1e-6f)
            {
                RecenterToHead();
                return;
            }

            bool hasXrInput = IsAnyXrInputPresent();
            bool isHmdTracked = TryGetTrackedHmdPosition(out Vector3 hmdPos);
            bool isHmdNonZero = isHmdTracked && hmdPos.sqrMagnitude > 1e-4f;

            if (_realignOnTrackingAcquired && !_hasAlignedWithTrackedHmd && isHmdNonZero)
            {
                _hasAlignedWithTrackedHmd = true;
                _trackingAcquiredTime = Time.unscaledTime;
                RecenterToHead();
                return;
            }

            // Advance wall-clock settle checks cleanly across Dynamic/LateUpdate and BeforeRender passes.
            float elapsedSinceStart = Time.unscaledTime - _startTime;
            bool inInitialNoXrSettle = !hasXrInput && elapsedSinceStart < 0.05f;
            bool inXrStartupSettle = hasXrInput && (
                elapsedSinceStart < _startupSettleSeconds ||
                (_hasAlignedWithTrackedHmd && (Time.unscaledTime - _trackingAcquiredTime) < 0.5f));

            if (inInitialNoXrSettle || inXrStartupSettle)
            {
                RecenterToHead();
                return;
            }

            if (_keepHeadInsideCockpit && (!isBeforeRender || _lastEvaluatedFrame != Time.frameCount))
            {
                _lastEvaluatedFrame = Time.frameCount;
                KeepHeadInsideCockpitEnvelope();
            }
        }

        private void KeepHeadInsideCockpitEnvelope()
        {
            Quaternion cockpitYaw = HorizontalYaw;
            Vector3 expectedEyeWorld = ExpectedEyeWorldPosition;
            Vector3 deviationLocal = Quaternion.Inverse(cockpitYaw) * (_headTransform.position - expectedEyeWorld);

            // Large jump (e.g., late ARKit localization) re-centers directly onto the pilot's eyes.
            if (Mathf.Abs(deviationLocal.y) > 0.45f || new Vector2(deviationLocal.x, deviationLocal.z).magnitude > 0.65f)
            {
                RecenterToHead();
                return;
            }

            Vector3 overflowLocal = new Vector3(
                ComputeAxisOverflow(deviationLocal.x, -0.35f, 0.35f),
                ComputeAxisOverflow(deviationLocal.y, -0.28f, 0.25f),
                ComputeAxisOverflow(deviationLocal.z, -0.35f, 0.35f));

            if (overflowLocal.sqrMagnitude > 1e-8f)
                transform.position += cockpitYaw * overflowLocal;
        }

        private static float ComputeAxisOverflow(float value, float min, float max)
        {
            if (value < min)
                return value - min;
            if (value > max)
                return value - max;
            return 0f;
        }

        public static Quaternion ExtractHorizontalYaw(Vector3 forward, Vector3 up, Quaternion fallback)
        {
            Vector3 flatForward = Vector3.ProjectOnPlane(forward, Vector3.up);
            if (flatForward.sqrMagnitude < 1e-4f)
            {
                Vector3 backup = forward.y > 0f ? -up : up;
                flatForward = Vector3.ProjectOnPlane(backup, Vector3.up);
            }

            return flatForward.sqrMagnitude > 1e-4f
                ? Quaternion.LookRotation(flatForward.normalized, Vector3.up)
                : fallback;
        }

        private void HandleTrackingAcquired(XRNodeState nodeState)
        {
            if (!_alignToHeadOnStart || !_realignOnTrackingAcquired || nodeState.nodeType != XRNode.Head)
                return;

            _hasAlignedWithTrackedHmd = true;
            _trackingAcquiredTime = Time.unscaledTime;
            RecenterToHead();
        }

        private void ResetStartupTrackingState()
        {
            _startTime = Time.unscaledTime;
            _trackingAcquiredTime = _startTime;
            _hasAlignedWithTrackedHmd = TryGetTrackedHmdPosition(out Vector3 hmdPos) && hmdPos.sqrMagnitude > 1e-4f;
            _lastHeadOffsetLocalPos = GetHeadOffsetLocalPosition();
            _lastEvaluatedFrame = -1;
        }

        private Vector3 GetHeadOffsetLocalPosition()
        {
            return _headTransform != null && _headTransform.parent != null
                ? _headTransform.parent.localPosition
                : Vector3.zero;
        }

        private static bool IsAnyXrInputPresent()
        {
            s_InputSubsystems.Clear();
            SubsystemManager.GetSubsystems(s_InputSubsystems);
            for (int i = 0; i < s_InputSubsystems.Count; i++)
            {
                if (s_InputSubsystems[i] != null && s_InputSubsystems[i].running)
                    return true;
            }

#if ENABLE_INPUT_SYSTEM
            var hmd = InputSystem.GetDevice<XRHMD>();
            if (hmd != null && hmd.added)
                return true;
#endif
            return false;
        }

        private static bool TryGetTrackedHmdPosition(out Vector3 position)
        {
#if ENABLE_INPUT_SYSTEM
            var hmd = InputSystem.GetDevice<XRHMD>();
            if (hmd != null && hmd.added)
            {
                var trackingState = (UnityEngine.XR.InputTrackingState)hmd.trackingState.ReadValue();
                if ((trackingState & UnityEngine.XR.InputTrackingState.Position) != 0)
                {
                    position = hmd.centerEyePosition.ReadValue();
                    return true;
                }
            }
#endif
            var headDevice = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (headDevice.isValid &&
                headDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out bool isTracked) &&
                isTracked &&
                headDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.centerEyePosition, out position))
            {
                return true;
            }

            position = Vector3.zero;
            return false;
        }

        private void ResolveHeadTransform()
        {
            if (_headTransform != null)
                return;

            if (_rigService != null && _rigService.HeadTransform != null)
            {
                _headTransform = _rigService.HeadTransform;
                return;
            }

            var xrOrigin = FindFirstObjectByType<XROrigin>();
            if (xrOrigin != null && xrOrigin.Camera != null)
            {
                _headTransform = xrOrigin.Camera.transform;
                return;
            }

            if (Camera.main != null)
                _headTransform = Camera.main.transform;
        }
    }
}
