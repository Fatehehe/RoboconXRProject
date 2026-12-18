using System;
using RoboconXR.Core;
using RoboconXR.Enums;
using RoboconXR.Events;
using RoboconXR.RobotArm;
using RoboconXR.UI;
using Unity.PolySpatial;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Hands;
using VContainer.Unity;

namespace RoboconXR.Gameplay
{
    /// <summary>
    /// Drives horizontal XR Origin / Mech locomotion from the pilot's head lean relative
    /// to their seated cockpit origin (gaze-aligned forward/back/strafe/diagonal), gated by
    /// the Left Hand radial <see cref="LocomotionMode"/> and rotating cockpit facing toward head yaw.
    /// </summary>
    public sealed class RobotLocomotionService : IInitializable, ITickable, IDisposable
    {
        private readonly XRRigService _rigService;
        private readonly GameConfigData _config;
        private readonly CockpitAnchor _cockpitAnchor;
        private readonly VolumeCamera _volumeCamera;
        private readonly WristMenuCoordinator _wristMenuCoordinator;

        private Vector3 _currentVelocity;
        private RobotMovementState _state = RobotMovementState.Idle;
        private LocomotionMode _mode = LocomotionMode.Idle;
        private bool _hasOriginOffset;
        private Vector3 _fallbackOriginLocalPos;

        public Vector3 CurrentVelocity => _currentVelocity;
        public float CurrentSpeed => _currentVelocity.magnitude;
        public Vector2 NormalizedLean { get; private set; }
        public RobotMovementState MovementState => _state;
        public LocomotionMode CurrentMode => _mode;

        public RobotLocomotionService(
            XRRigService rigService,
            GameConfigData config,
            CockpitAnchor cockpitAnchor = null,
            VolumeCamera volumeCamera = null,
            WristMenuCoordinator wristMenuCoordinator = null)
        {
            _rigService = rigService;
            _config = config != null ? config : GameConfigData.CreateRuntimeDefault();
            _cockpitAnchor = cockpitAnchor;
            _volumeCamera = volumeCamera;
            _wristMenuCoordinator = wristMenuCoordinator;
        }

        public void Initialize()
        {
            _currentVelocity = Vector3.zero;
            NormalizedLean = Vector2.zero;
            _mode = _config.DefaultLocomotionMode;

            SetState(RobotMovementState.Idle);
            RecalibrateOrigin();
            SyncLeftMenuInitialSelection();

            WristMenuEvents.OnHandOptionConfirmed += HandleHandOptionConfirmed;
            LocomotionEvents.TriggerLocomotionModeChanged(_mode);
        }

        public void Tick()
        {
            XROrigin origin = _rigService.Origin;
            Transform head = _rigService.HeadTransform;
            if (origin == null || head == null)
                return;

            // Keep locomotion paused while CockpitAnchor finishes initial HMD / ARKit alignment.
            if (_cockpitAnchor != null && _cockpitAnchor.IsSettlingStartup)
            {
                _currentVelocity = Vector3.zero;
                NormalizedLean = Vector2.zero;
                SetState(RobotMovementState.Idle);
                return;
            }

            if (!_hasOriginOffset && _cockpitAnchor == null)
            {
                _fallbackOriginLocalPos = origin.transform.InverseTransformPoint(head.position);
                _hasOriginOffset = true;
            }

            float dt = Mathf.Max(0f, Time.deltaTime);

            // Idle mode freezes cockpit facing and smoothly brings residual velocity to a halt.
            if (_mode == LocomotionMode.Idle)
            {
                NormalizedLean = Vector2.zero;
                ApplyVelocityStep(origin, Vector3.zero, dt);
                return;
            }

            Quaternion moveFrameYaw = ResolveMovementFrameYaw(origin, head);
            _cockpitAnchor?.UpdateFacingYaw(
                moveFrameYaw,
                _config.RobotFacingFollowSpeed,
                _config.RobotFacingDeadzoneDeg,
                dt);

            Vector3 originWorldPos = _cockpitAnchor != null
                ? _cockpitAnchor.ExpectedEyeWorldPosition
                : origin.transform.TransformPoint(_fallbackOriginLocalPos);

            Vector3 worldOffset = head.position - originWorldPos;
            worldOffset.y = 0f;

            // Express horizontal displacement relative to the live gaze heading for 360/diagonal travel.
            Vector3 localOffset = Quaternion.Inverse(moveFrameYaw) * worldOffset;
            Vector2 planarOffset = new Vector2(localOffset.x, localOffset.z);

            float deadzone = Mathf.Max(0f, _config.RobotMoveDeadzoneMeters);
            float maxLean = Mathf.Max(deadzone + 0.02f, _config.RobotMaxLeanMeters);
            float distance = planarOffset.magnitude;

            Vector3 targetVelocity = Vector3.zero;
            if (distance > deadzone)
            {
                float throttle01 = Mathf.Clamp01((distance - deadzone) / (maxLean - deadzone));
                Vector2 dir = planarOffset / distance;
                NormalizedLean = dir * throttle01;

                Vector3 moveDir = moveFrameYaw * new Vector3(dir.x, 0f, dir.y);
                moveDir.y = 0f;
                if (moveDir.sqrMagnitude > 1e-6f)
                    targetVelocity = moveDir.normalized * (throttle01 * _config.RobotMaxMoveSpeed);
            }
            else
            {
                NormalizedLean = Vector2.zero;
            }

            ApplyVelocityStep(origin, targetVelocity, dt);
        }

        public void Dispose()
        {
            WristMenuEvents.OnHandOptionConfirmed -= HandleHandOptionConfirmed;
            _currentVelocity = Vector3.zero;
            NormalizedLean = Vector2.zero;
            _hasOriginOffset = false;
        }

        /// <summary>
        /// Explicitly switches between <see cref="LocomotionMode.Idle"/> and <see cref="LocomotionMode.Moving"/>.
        /// </summary>
        public void SetLocomotionMode(LocomotionMode nextMode)
        {
            if (_mode == nextMode)
                return;

            _mode = nextMode;
            SyncLeftMenuInitialSelection();

            if (_mode == LocomotionMode.Idle)
                NormalizedLean = Vector2.zero;

            LocomotionEvents.TriggerLocomotionModeChanged(_mode);
        }

        /// <summary>
        /// Sets the pilot's current head pose as the new zero-velocity origin.
        /// </summary>
        public void RecalibrateOrigin()
        {
            _currentVelocity = Vector3.zero;
            NormalizedLean = Vector2.zero;

            if (_cockpitAnchor != null)
            {
                _cockpitAnchor.RecenterToHead();
            }
            else if (_rigService.Origin != null && _rigService.HeadTransform != null)
            {
                _fallbackOriginLocalPos = _rigService.Origin.transform.InverseTransformPoint(_rigService.HeadTransform.position);
                _hasOriginOffset = true;
            }

            SetState(RobotMovementState.Idle);
            LocomotionEvents.TriggerOriginRecalibrated();
        }

        private void ApplyVelocityStep(XROrigin origin, Vector3 targetVelocity, float dt)
        {
            bool reversingOrStopping = targetVelocity.sqrMagnitude <= 1e-6f ||
                                       Vector3.Dot(_currentVelocity, targetVelocity) < 0f;
            float rate = reversingOrStopping
                ? _config.RobotDeceleration
                : _config.RobotAcceleration;

            _currentVelocity = Vector3.MoveTowards(_currentVelocity, targetVelocity, rate * dt);
            _currentVelocity.y = 0f;

            float speed = _currentVelocity.magnitude;
            if (speed > 1e-4f)
            {
                Vector3 delta = _currentVelocity * dt;
                origin.transform.position += delta;

                if (_volumeCamera != null && !_volumeCamera.transform.IsChildOf(origin.transform))
                    _volumeCamera.transform.position += delta;
            }

            SetState(speed > 0.02f ? RobotMovementState.Moving : RobotMovementState.Idle);
            LocomotionEvents.TriggerVelocityChanged(_currentVelocity, speed);
        }

        private void HandleHandOptionConfirmed(Handedness handedness, WristOptionData option, WristConfirmTrigger trigger)
        {
            if (handedness != Handedness.Left || option == null)
                return;

            if (string.Equals(option.Key, "idle", StringComparison.OrdinalIgnoreCase))
            {
                SetLocomotionMode(LocomotionMode.Idle);
                return;
            }

            if (string.Equals(option.Key, "moving", StringComparison.OrdinalIgnoreCase))
            {
                SetLocomotionMode(LocomotionMode.Moving);
                return;
            }

            if (option.OptionId == WristMenuOptionId.Option1)
                SetLocomotionMode(LocomotionMode.Idle);
            else if (option.OptionId == WristMenuOptionId.Option2)
                SetLocomotionMode(LocomotionMode.Moving);
        }

        private void SyncLeftMenuInitialSelection()
        {
            WristMenuOptionId optionId = _mode == LocomotionMode.Moving
                ? WristMenuOptionId.Option2
                : WristMenuOptionId.Option1;

            _wristMenuCoordinator?.SetPreferredInitialOption(Handedness.Left, optionId);
        }

        private Quaternion ResolveMovementFrameYaw(XROrigin origin, Transform head)
        {
            Quaternion fallback = _cockpitAnchor != null ? _cockpitAnchor.HorizontalYaw : Quaternion.identity;
            return CockpitAnchor.ExtractHorizontalYaw(head.forward, head.up, fallback);
        }

        private void SetState(RobotMovementState nextState)
        {
            if (_state == nextState)
                return;

            _state = nextState;
            LocomotionEvents.TriggerMovementStateChanged(nextState);
        }
    }
}
