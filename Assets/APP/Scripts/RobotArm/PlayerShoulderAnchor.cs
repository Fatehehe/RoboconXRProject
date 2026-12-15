using RoboconXR.Interfaces;
using RoboconXR.WristUI;
using Unity.XR.CoreUtils;
using UnityEngine;
using VContainer;

namespace RoboconXR.RobotArm
{
    /// <summary>
    /// Anchors a robot arm root either to an explicit cockpit side mount transform or
    /// to a player shoulder offset relative to the XR head/camera.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerShoulderAnchor : MonoBehaviour
    {
        [Header("Player & Mount References")]
        [SerializeField]
        [Tooltip("Player head/camera transform (auto-resolved from XROrigin.Camera or Camera.main if omitted).")]
        private Transform _headTransform;

        [SerializeField]
        [Tooltip("Optional cockpit side mount transform. When assigned, the shoulder stays pinned to this cockpit mount instead of moving with head leaning.")]
        private Transform _mountTransform;

        [SerializeField]
        [Tooltip("Local offset from head position (or from MountTransform when assigned) in horizontal space.")]
        private Vector3 _shoulderLocalOffset = new Vector3(-0.22f, -0.22f, -0.02f);

        [Header("Follow Behavior")]
        [SerializeField]
        [Tooltip("Aligns shoulder heading to the player's horizontal yaw when not using a MountTransform.")]
        private bool _followHorizontalYaw = true;

        [SerializeField, Min(0f)]
        [Tooltip("Horizontal yaw smoothing speed (0 = instant 1:1 lock with player heading).")]
        private float _yawFollowSpeed;

        [SerializeField, Min(0f)]
        [Tooltip("Position smoothing speed (0 = instant 1:1 lock so movement never trails).")]
        private float _positionFollowSpeed;

        private IXRRigService _rigService;
        private Quaternion _currentTorsoYaw = Quaternion.identity;
        private bool _hasInitializedPose;

        /// <summary>Active anchor mode for this shoulder.</summary>
        public RobotArmFollowMode FollowMode => _mountTransform != null
            ? RobotArmFollowMode.CockpitMount
            : RobotArmFollowMode.PlayerHeadYaw;

        /// <summary>Player head/camera transform being tracked.</summary>
        public Transform HeadTransform => _headTransform;

        /// <summary>Optional cockpit side mount transform.</summary>
        public Transform MountTransform
        {
            get => _mountTransform;
            set
            {
                _mountTransform = value;
                SnapToHead();
            }
        }

        /// <summary>Current horizontal torso/cockpit yaw rotation used to orient the shoulder anchor.</summary>
        public Quaternion TorsoYawRotation => _currentTorsoYaw;

        /// <summary>Local offset from the reference origin to the shoulder pivot.</summary>
        public Vector3 ShoulderLocalOffset
        {
            get => _shoulderLocalOffset;
            set => _shoulderLocalOffset = value;
        }

        /// <summary>Injects centralized XR rig service.</summary>
        [Inject]
        public void Construct(IXRRigService rigService = null)
        {
            _rigService = rigService;
            ResolveHeadTransform();
        }

        private void Awake()
        {
            ResolveHeadTransform();
            SnapToHead();
        }

        private void OnEnable()
        {
            ResolveHeadTransform();
            SnapToHead();
        }

        /// <summary>
        /// Assigns the head transform and snaps immediately to its current pose.
        /// </summary>
        public void SetHeadTransform(Transform headTransform)
        {
            _headTransform = headTransform;
            SnapToHead();
        }

        /// <summary>
        /// Immediately aligns the anchor to its cockpit mount or player shoulder pose without smoothing.
        /// </summary>
        public void SnapToHead()
        {
            if (_mountTransform != null)
            {
                _currentTorsoYaw = ComputeYawFromForward(_mountTransform.forward, _mountTransform.up, _currentTorsoYaw);
                Vector3 mountPos = _mountTransform.TransformPoint(_shoulderLocalOffset);
                transform.SetPositionAndRotation(mountPos, _currentTorsoYaw);
                _hasInitializedPose = true;
                return;
            }

            if (_headTransform == null)
                return;

            _currentTorsoYaw = ComputeTargetYawRotation(_headTransform, _currentTorsoYaw);
            Vector3 targetPos = _headTransform.position + _currentTorsoYaw * _shoulderLocalOffset;
            transform.SetPositionAndRotation(targetPos, _followHorizontalYaw ? _currentTorsoYaw : transform.rotation);
            _hasInitializedPose = true;
        }

        /// <summary>
        /// Updates shoulder position and horizontal yaw to stay attached to the cockpit mount or player.
        /// </summary>
        public void UpdateAnchor(float deltaTime, bool allowSmoothing = true)
        {
            if (_headTransform == null)
                ResolveHeadTransform();

            if (_mountTransform != null)
            {
                _currentTorsoYaw = ComputeYawFromForward(_mountTransform.forward, _mountTransform.up, _currentTorsoYaw);
                Vector3 mountPos = _mountTransform.TransformPoint(_shoulderLocalOffset);
                transform.SetPositionAndRotation(mountPos, _currentTorsoYaw);
                _hasInitializedPose = true;
                return;
            }

            if (_headTransform == null)
                return;

            if (!_hasInitializedPose)
            {
                SnapToHead();
                return;
            }

            if (_followHorizontalYaw)
            {
                Quaternion targetYaw = ComputeTargetYawRotation(_headTransform, _currentTorsoYaw);
                if (!allowSmoothing || _yawFollowSpeed <= 0f)
                {
                    _currentTorsoYaw = targetYaw;
                }
                else
                {
                    float t = 1f - Mathf.Exp(-_yawFollowSpeed * Mathf.Max(0f, deltaTime));
                    _currentTorsoYaw = Quaternion.Slerp(_currentTorsoYaw, targetYaw, t);
                }
            }

            Vector3 desiredPos = _headTransform.position + _currentTorsoYaw * _shoulderLocalOffset;
            Vector3 nextPos;
            if (!allowSmoothing || _positionFollowSpeed <= 0f)
            {
                nextPos = desiredPos;
            }
            else
            {
                float t = 1f - Mathf.Exp(-_positionFollowSpeed * Mathf.Max(0f, deltaTime));
                nextPos = Vector3.Lerp(transform.position, desiredPos, t);
            }

            Quaternion nextRot = _followHorizontalYaw ? _currentTorsoYaw : transform.rotation;
            transform.SetPositionAndRotation(nextPos, nextRot);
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

        private static Quaternion ComputeTargetYawRotation(Transform head, Quaternion fallback)
        {
            return ComputeYawFromForward(head.forward, head.up, fallback);
        }

        private static Quaternion ComputeYawFromForward(Vector3 forward, Vector3 up, Quaternion fallback)
        {
            Vector3 flatForward = Vector3.ProjectOnPlane(forward, Vector3.up);
            if (flatForward.sqrMagnitude < 1e-4f)
            {
                // When looking straight up or down, project up vector so yaw stays stable.
                Vector3 verticalBackup = forward.y > 0f ? -up : up;
                flatForward = Vector3.ProjectOnPlane(verticalBackup, Vector3.up);
            }

            return flatForward.sqrMagnitude > 1e-4f
                ? Quaternion.LookRotation(flatForward.normalized, Vector3.up)
                : fallback;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (_mountTransform != null)
            {
                Vector3 pos = _mountTransform.TransformPoint(_shoulderLocalOffset);
                Gizmos.color = Color.green;
                Gizmos.DrawLine(_mountTransform.position, pos);
                Gizmos.DrawWireSphere(pos, 0.04f);
                return;
            }

            if (_headTransform == null)
                return;

            Quaternion yaw = ComputeTargetYawRotation(_headTransform, Quaternion.identity);
            Vector3 shoulderPos = _headTransform.position + yaw * _shoulderLocalOffset;
            Gizmos.color = Color.green;
            Gizmos.DrawLine(_headTransform.position, shoulderPos);
            Gizmos.DrawWireSphere(shoulderPos, 0.03f);
        }
#endif
    }
}
