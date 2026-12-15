using UnityEngine;

namespace RoboconXR.RobotArm
{
    /// <summary>
    /// Analytical two-bone inverse kinematics solver with elbow pole hint, optional forearm twist
    /// distribution, and wrist orientation matching for segmented and rigged robot arms.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TwoBoneArmIK : MonoBehaviour
    {
        [Header("Arm Chain")]
        [SerializeField]
        [Tooltip("Shoulder / upper arm transform (e.g. UpperArm_R or Mecha+arm).")]
        private Transform _upperArm;

        [SerializeField]
        [Tooltip("Elbow / forearm transform (e.g. Forearm_R or Arm_2).")]
        private Transform _forearm;

        [SerializeField]
        [Tooltip("Optional forearm rotator/twist bone driven by wrist pronation/supination.")]
        private Transform _forearmTwist;

        [SerializeField]
        [Tooltip("Wrist / hand transform (e.g. Hand_R or Arm_3).")]
        private Transform _hand;

        [Header("Standalone IK Targets")]
        [SerializeField]
        [Tooltip("Optional target transform used when SolveInLateUpdate is enabled.")]
        private Transform _target;

        [SerializeField]
        [Tooltip("Optional elbow pole hint transform that controls which way the elbow bends.")]
        private Transform _poleHint;

        [SerializeField]
        [Tooltip("Enable when using TwoBoneArmIK standalone without an external controller like XRRobotArmController.")]
        private bool _solveInLateUpdate;

        [SerializeField]
        [Tooltip("When true, rotates the hand segment to match the target wrist orientation.")]
        private bool _driveHandRotation = true;

        [SerializeField, Range(0f, 1f)]
        [Tooltip("Share of wrist twist around the forearm bone axis applied to ForearmTwist.")]
        private float _forearmTwistWeight = 0.65f;

        [Header("Model Local Axes")]
        [SerializeField]
        [Tooltip("Direction from upperArm/forearm pivot toward its child joint in local space (RobotArms uses +Y; Mecha+arm uses -Z).")]
        private Vector3 _boneAimLocalAxis = new Vector3(0f, 1f, 0f);

        [SerializeField]
        [Tooltip("Local axis pointing toward the back of the elbow / pole side (RobotArms uses -Z; Mecha+arm uses +Y).")]
        private Vector3 _elbowBackLocalAxis = new Vector3(0f, 0f, -1f);

        [SerializeField]
        [Tooltip("Local axis pointing toward the fingertips on the hand mesh (RobotArms Hand_R uses +Y; Mecha+arm Arm_3 uses -Z).")]
        private Vector3 _handFingersLocalAxis = new Vector3(0f, 1f, 0f);

        [SerializeField]
        [Tooltip("Local axis pointing out the back (dorsal side) of the hand mesh (RobotArms Hand_R uses +Z; Mecha+arm Arm_3 uses -X).")]
        private Vector3 _handBackLocalAxis = new Vector3(0f, 0f, 1f);

        [SerializeField]
        [Tooltip("Maps Unity XRHand Wrist convention (+Z fingers, +Y back of hand) onto the mecha hand local axes.")]
        private bool _matchXRHandWristConvention = true;

        [Header("Reach Limits")]
        [SerializeField, Range(0.85f, 0.9999f)]
        [Tooltip("Maximum reach ratio of (L1 + L2) to avoid collinear lock at full extension.")]
        private float _maxReachRatio = 0.999f;

        [SerializeField, Min(0.01f)]
        [Tooltip("Minimum reach distance from shoulder to wrist target.")]
        private float _minReachDistance = 0.04f;

        [SerializeField]
        [Tooltip("Softly eases the final 8% of extension so punching out feels smooth rather than snapping.")]
        private bool _softClampExtension = true;

        private Quaternion _boneLocalBasisInv = Quaternion.identity;
        private Vector3 _elbowHingeLocalAxis = Vector3.right;
        private Vector3 _normalizedBoneAxis = Vector3.up;
        private Quaternion _wristLocalToTargetOffset = Quaternion.identity;
        private Quaternion _forearmTwistRestLocalRot = Quaternion.identity;
        private Quaternion _handRestLocalRot = Quaternion.identity;
        private bool _hasCapturedRestPose;

        /// <summary>Upper arm (shoulder) transform.</summary>
        public Transform UpperArm => _upperArm;

        /// <summary>Forearm (elbow) transform.</summary>
        public Transform Forearm => _forearm;

        /// <summary>Optional forearm twist bone transform.</summary>
        public Transform ForearmTwist => _forearmTwist;

        /// <summary>Hand (wrist) transform.</summary>
        public Transform Hand => _hand;

        /// <summary>Optional elbow pole hint transform.</summary>
        public Transform PoleHint
        {
            get => _poleHint;
            set => _poleHint = value;
        }

        /// <summary>Current world-space length from shoulder pivot to elbow pivot.</summary>
        public float UpperArmLength =>
            _upperArm != null && _forearm != null ? Vector3.Distance(_upperArm.position, _forearm.position) : 0f;

        /// <summary>Current world-space length from elbow pivot to wrist pivot.</summary>
        public float ForearmLength =>
            _forearm != null && _hand != null ? Vector3.Distance(_forearm.position, _hand.position) : 0f;

        /// <summary>Maximum straight-arm reach from shoulder to wrist.</summary>
        public float TotalReach => UpperArmLength + ForearmLength;

        /// <summary>Last solved world-space elbow position.</summary>
        public Vector3 LastSolvedElbowPosition { get; private set; }

        /// <summary>Last solved clamped wrist target position.</summary>
        public Vector3 LastSolvedTargetPosition { get; private set; }

        private void Awake()
        {
            AutoResolveChain();
            RefreshRestPose();
            RefreshAxes();
        }

        private void OnValidate()
        {
            AutoResolveChain();
            RefreshAxes();
        }

        private void LateUpdate()
        {
            if (!_solveInLateUpdate || _target == null)
                return;

            Solve(_target.position, _target.rotation);
        }

        /// <summary>
        /// Assigns the arm transforms and refreshes rest pose and cached basis rotations.
        /// </summary>
        public void SetChain(Transform upperArm, Transform forearm, Transform hand, Transform poleHint = null, Transform forearmTwist = null)
        {
            _upperArm = upperArm;
            _forearm = forearm;
            _hand = hand;
            _forearmTwist = forearmTwist;
            if (poleHint != null)
                _poleHint = poleHint;

            _hasCapturedRestPose = false;
            RefreshRestPose();
            RefreshAxes();
        }

        /// <summary>
        /// Captures the neutral rest local rotations of ForearmTwist and Hand for twist computation.
        /// </summary>
        public void RefreshRestPose()
        {
            if (_forearmTwist != null)
                _forearmTwistRestLocalRot = _forearmTwist.localRotation;

            if (_hand != null)
                _handRestLocalRot = _hand.localRotation;

            _hasCapturedRestPose = true;
        }

        /// <summary>
        /// Recomputes cached local bone/wrist basis transforms from the serialized local axes.
        /// </summary>
        public void RefreshAxes()
        {
            _normalizedBoneAxis = _boneAimLocalAxis.sqrMagnitude > 1e-6f ? _boneAimLocalAxis.normalized : Vector3.up;
            Vector3 elbowBack = Vector3.ProjectOnPlane(_elbowBackLocalAxis, _normalizedBoneAxis);
            if (elbowBack.sqrMagnitude < 1e-6f)
                elbowBack = Mathf.Abs(Vector3.Dot(_normalizedBoneAxis, Vector3.back)) < 0.9f ? Vector3.back : Vector3.up;
            elbowBack.Normalize();

            Quaternion boneLocalBasis = Quaternion.LookRotation(_normalizedBoneAxis, elbowBack);
            _boneLocalBasisInv = Quaternion.Inverse(boneLocalBasis);
            _elbowHingeLocalAxis = Vector3.Cross(elbowBack, _normalizedBoneAxis).normalized;

            if (_matchXRHandWristConvention)
            {
                Vector3 fingers = _handFingersLocalAxis.sqrMagnitude > 1e-6f ? _handFingersLocalAxis.normalized : Vector3.up;
                Vector3 handBack = Vector3.ProjectOnPlane(_handBackLocalAxis, fingers);
                if (handBack.sqrMagnitude < 1e-6f)
                    handBack = Mathf.Abs(Vector3.Dot(fingers, Vector3.forward)) < 0.9f ? Vector3.forward : Vector3.left;
                handBack.Normalize();

                _wristLocalToTargetOffset = Quaternion.Inverse(Quaternion.LookRotation(fingers, handBack));
            }
            else
            {
                _wristLocalToTargetOffset = Quaternion.identity;
            }
        }

        /// <summary>
        /// Solves 2-bone IK using the assigned <see cref="PoleHint"/> (or a default back-downward pole).
        /// </summary>
        public void Solve(Vector3 targetWorldPos, Quaternion targetWorldRot)
        {
            Vector3 fallbackPole = _upperArm != null
                ? _upperArm.position + GetReferenceSpaceRotation() * new Vector3(0f, -0.45f, -0.35f)
                : targetWorldPos + Vector3.back + Vector3.down;

            Vector3 polePos = _poleHint != null ? _poleHint.position : fallbackPole;
            Solve(targetWorldPos, targetWorldRot, polePos);
        }

        /// <summary>
        /// Analytically solves upper arm, forearm, hand, and optional forearm twist rotations.
        /// </summary>
        public void Solve(Vector3 targetWorldPos, Quaternion targetWorldRot, Vector3 poleWorldPos)
        {
            if (_upperArm == null || _forearm == null || _hand == null)
                return;

            if (!_hasCapturedRestPose)
                RefreshRestPose();

            float l1 = UpperArmLength;
            float l2 = ForearmLength;
            if (l1 < 1e-4f || l2 < 1e-4f)
                return;

            Vector3 shoulderPos = _upperArm.position;
            Vector3 toTarget = targetWorldPos - shoulderPos;
            float rawDist = toTarget.magnitude;

            Vector3 targetDir = rawDist > 1e-5f ? toTarget / rawDist : GetReferenceSpaceRotation() * Vector3.forward;

            float minReach = Mathf.Max(_minReachDistance, Mathf.Abs(l1 - l2) + 0.005f);
            float maxReach = Mathf.Max(minReach + 0.005f, (l1 + l2) * _maxReachRatio);
            float clampedDist = ComputeClampedReach(rawDist, minReach, maxReach);

            // Law of cosines for shoulder angle alpha inside the shoulder-elbow-wrist triangle.
            float cosAlpha = Mathf.Clamp((l1 * l1 + clampedDist * clampedDist - l2 * l2) / (2f * l1 * clampedDist), -1f, 1f);
            float sinAlpha = Mathf.Sqrt(Mathf.Max(0f, 1f - cosAlpha * cosAlpha));

            Vector3 poleNormal = ComputeBendPlaneUp(shoulderPos, targetDir, poleWorldPos);

            Vector3 upperDirWorld = (targetDir * cosAlpha + poleNormal * sinAlpha).normalized;
            Vector3 elbowPos = shoulderPos + upperDirWorld * l1;
            Vector3 clampedWristPos = shoulderPos + targetDir * clampedDist;
            Vector3 forearmDirWorld = (clampedWristPos - elbowPos).normalized;

            Quaternion upperWorldRot = Quaternion.LookRotation(upperDirWorld, poleNormal) * _boneLocalBasisInv;
            _upperArm.rotation = upperWorldRot;

            // Keep the forearm aligned to the elbow's mechanical hinge axis so it bends cleanly without twisting.
            Vector3 worldHingeAxis = upperWorldRot * _elbowHingeLocalAxis;
            Vector3 forearmBackWorld = Vector3.Cross(forearmDirWorld, worldHingeAxis);
            if (forearmBackWorld.sqrMagnitude < 1e-6f)
                forearmBackWorld = poleNormal;
            else
                forearmBackWorld.Normalize();

            Quaternion forearmWorldRot = Quaternion.LookRotation(forearmDirWorld, forearmBackWorld) * _boneLocalBasisInv;
            _forearm.rotation = forearmWorldRot;

            if (_driveHandRotation)
                _hand.rotation = targetWorldRot * _wristLocalToTargetOffset;

            ApplyForearmTwist(forearmWorldRot);

            LastSolvedElbowPosition = elbowPos;
            LastSolvedTargetPosition = clampedWristPos;
        }

        private void ApplyForearmTwist(Quaternion forearmWorldRot)
        {
            if (_forearmTwist == null || _forearmTwistWeight <= 0f)
                return;

            Quaternion handRelativeToForearm = Quaternion.Inverse(forearmWorldRot) * _hand.rotation;
            Quaternion delta = Quaternion.Inverse(_handRestLocalRot) * handRelativeToForearm;
            Vector3 proj = Vector3.Project(new Vector3(delta.x, delta.y, delta.z), _normalizedBoneAxis);
            float twistSqr = proj.sqrMagnitude + delta.w * delta.w;
            if (twistSqr <= 1e-6f)
                return;

            Quaternion twist = new Quaternion(proj.x, proj.y, proj.z, delta.w);
            twist.Normalize();
            if (twist.w < 0f)
                twist = new Quaternion(-twist.x, -twist.y, -twist.z, -twist.w);

            Quaternion weightedTwist = Quaternion.Slerp(Quaternion.identity, twist, _forearmTwistWeight);
            _forearmTwist.localRotation = _forearmTwistRestLocalRot * weightedTwist;
        }

        private float ComputeClampedReach(float rawDist, float minReach, float maxReach)
        {
            if (rawDist <= minReach)
                return minReach;

            if (!_softClampExtension)
                return Mathf.Min(rawDist, maxReach);

            float softStart = Mathf.Lerp(minReach, maxReach, 0.92f);
            if (rawDist <= softStart)
                return rawDist;

            float span = Mathf.Max(1e-4f, maxReach - softStart);
            float excess = rawDist - softStart;
            return softStart + span * (1f - Mathf.Exp(-excess / span));
        }

        private Vector3 ComputeBendPlaneUp(Vector3 shoulderPos, Vector3 targetDir, Vector3 poleWorldPos)
        {
            Vector3 poleOffset = Vector3.ProjectOnPlane(poleWorldPos - shoulderPos, targetDir);
            if (poleOffset.sqrMagnitude > 1e-6f)
                return poleOffset.normalized;

            Quaternion refRot = GetReferenceSpaceRotation();
            Vector3 fallback = Vector3.ProjectOnPlane(refRot * (Vector3.back + Vector3.down * 0.5f), targetDir);
            if (fallback.sqrMagnitude > 1e-6f)
                return fallback.normalized;

            fallback = Vector3.ProjectOnPlane(refRot * Vector3.left, targetDir);
            return fallback.sqrMagnitude > 1e-6f ? fallback.normalized : Vector3.up;
        }

        private Quaternion GetReferenceSpaceRotation()
        {
            return _upperArm != null && _upperArm.parent != null
                ? _upperArm.parent.rotation
                : Quaternion.identity;
        }

        private void AutoResolveChain()
        {
            if (_upperArm == null)
                _upperArm = transform;

            if (_forearm == null && _upperArm.childCount > 0)
                _forearm = _upperArm.Find("Forearm_L") ?? _upperArm.Find("Forearm_R") ?? _upperArm.GetChild(0);

            if (_hand == null && _forearm != null)
            {
                _hand = _forearm.Find("Hand_L")
                    ?? _forearm.Find("Hand_R")
                    ?? (_forearm.childCount > 0 ? _forearm.GetChild(0) : null);
            }

            if (_forearmTwist == null && _forearm != null)
                _forearmTwist = _forearm.Find("ForearmTwist_L") ?? _forearm.Find("ForearmTwist_R");
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (_upperArm == null || _forearm == null || _hand == null)
                return;

            Vector3 shoulder = _upperArm.position;
            Vector3 elbow = _forearm.position;
            Vector3 wrist = _hand.position;

            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(shoulder, elbow);
            Gizmos.DrawLine(elbow, wrist);
            Gizmos.DrawSphere(shoulder, 0.03f);
            Gizmos.DrawSphere(elbow, 0.025f);
            Gizmos.DrawSphere(wrist, 0.022f);

            if (_poleHint != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawLine(elbow, _poleHint.position);
                Gizmos.DrawWireSphere(_poleHint.position, 0.03f);
            }

            Gizmos.color = new Color(0.5f, 0.8f, 1f, 0.2f);
            Gizmos.DrawWireSphere(shoulder, TotalReach);
        }
#endif
    }
}
