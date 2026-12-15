using System;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace RoboconXR.RobotArm
{
    /// <summary>
    /// Maps live XRHand finger joint flexion (and fallback Editor hand transforms) onto the
    /// articulated finger bones of a rigged RobotArms hand.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RobotHandFingerDriver : MonoBehaviour
    {
        [Serializable]
        private struct FingerRig
        {
            public Transform Proximal;
            public Transform Intermediate;
            public Transform Distal;
        }

        [Serializable]
        private struct ThumbRig
        {
            public Transform Proximal;
            public Transform Distal;
        }

        [Header("Target Robot Hand")]
        [SerializeField]
        [Tooltip("Hand_R bone whose children are Thumb, Index, Middle, Ring, and Pinky bones.")]
        private Transform _robotHandRoot;

        [SerializeField] private FingerRig _index;
        [SerializeField] private FingerRig _middle;
        [SerializeField] private FingerRig _ring;
        [SerializeField] private FingerRig _pinky;
        [SerializeField] private ThumbRig _thumb;

        [Header("Editor Fallback Hand Root")]
        [SerializeField]
        [Tooltip("Optional XR hand wrist transform (e.g. L_Wrist or R_Wrist) used when XRHandSubsystem is inactive.")]
        private Transform _fallbackWristRoot;

        [Header("Curl Mapping")]
        [SerializeField, Range(0f, 30f)]
        [Tooltip("Multiplier/offset smoothing speed for finger joints (0 = instant).")]
        private float _smoothSpeed = 24f;

        [SerializeField, Range(0.5f, 1.5f)]
        [Tooltip("Curl multiplier applied to tracked finger flexion angles.")]
        private float _curlGain = 1.05f;

        [SerializeField, Range(0f, 1f)]
        [Tooltip("Fraction of proximal lateral splay applied to robot knuckle yaw.")]
        private float _splayWeight = 0.55f;

        [SerializeField]
        [Tooltip("Relaxed open-hand flexion angles (proximal, intermediate, distal) used when untracked.")]
        private Vector3 _idleFingerCurl = new Vector3(8f, 12f, 10f);

        private Quaternion _thumb1RestLocalRot = Quaternion.identity;
        private Quaternion _thumb2RestLocalRot = Quaternion.identity;
        private bool _hasCapturedThumbRest;

        private struct FingerRuntimeState
        {
            public float Curl1;
            public float Curl2;
            public float Curl3;
            public float Splay;
        }

        private FingerRuntimeState _indexState;
        private FingerRuntimeState _middleState;
        private FingerRuntimeState _ringState;
        private FingerRuntimeState _pinkyState;
        private float _thumbCurl1;
        private float _thumbCurl2;

        private FallbackFingerChain _fallbackIndex;
        private FallbackFingerChain _fallbackMiddle;
        private FallbackFingerChain _fallbackRing;
        private FallbackFingerChain _fallbackPinky;
        private FallbackThumbChain _fallbackThumb;
        private bool _cachedFallbacks;

        private struct FallbackFingerChain
        {
            public Transform Base;
            public Transform Proximal;
            public Transform Intermediate;
            public Transform Distal;
        }

        private struct FallbackThumbChain
        {
            public Transform Metacarpal;
            public Transform Proximal;
            public Transform Distal;
        }

        private void Awake()
        {
            AutoResolveBones();
            CaptureThumbRestPose();
        }

        private void OnValidate()
        {
            AutoResolveBones();
        }

        /// <summary>
        /// Assigns the robot hand root and fallback wrist transform, then resolves all finger bones.
        /// </summary>
        public void Initialize(Transform robotHandRoot, Transform fallbackWristRoot = null)
        {
            _robotHandRoot = robotHandRoot;
            if (fallbackWristRoot != null)
                _fallbackWristRoot = fallbackWristRoot;

            _hasCapturedThumbRest = false;
            _cachedFallbacks = false;
            AutoResolveBones();
            CaptureThumbRestPose();
        }

        /// <summary>
        /// Updates robot finger rotations from a live XRHand, or falls back to transforms/idle pose.
        /// </summary>
        public void UpdateFingers(
            in XRHand hand,
            bool isHandTracked,
            Handedness handedness,
            bool allowFallbackTransforms,
            float deltaTime,
            bool allowSmoothing)
        {
            if (!_hasCapturedThumbRest)
                CaptureThumbRestPose();

            if (isHandTracked)
            {
                UpdateFromXRHand(in hand, handedness, deltaTime, allowSmoothing);
                return;
            }

            if (allowFallbackTransforms && _fallbackWristRoot != null)
            {
                UpdateFromFallbackTransforms(handedness, deltaTime, allowSmoothing);
                return;
            }

            UpdateToIdlePose(deltaTime, allowSmoothing);
        }

        private void UpdateFromXRHand(in XRHand hand, Handedness handedness, float deltaTime, bool allowSmoothing)
        {
            bool hasWrist = hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out Pose wristPose);
            if (!hasWrist)
            {
                UpdateToIdlePose(deltaTime, allowSmoothing);
                return;
            }

            UpdateFingerFromXR(in hand, wristPose.rotation, handedness, XRHandJointID.IndexMetacarpal, XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexDistal, _index, ref _indexState, deltaTime, allowSmoothing);
            UpdateFingerFromXR(in hand, wristPose.rotation, handedness, XRHandJointID.MiddleMetacarpal, XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleDistal, _middle, ref _middleState, deltaTime, allowSmoothing);
            UpdateFingerFromXR(in hand, wristPose.rotation, handedness, XRHandJointID.RingMetacarpal, XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingDistal, _ring, ref _ringState, deltaTime, allowSmoothing);
            UpdateFingerFromXR(in hand, wristPose.rotation, handedness, XRHandJointID.LittleMetacarpal, XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleDistal, _pinky, ref _pinkyState, deltaTime, allowSmoothing);
            UpdateThumbFromXR(in hand, wristPose.rotation, deltaTime, allowSmoothing);
        }

        private void UpdateFingerFromXR(
            in XRHand hand,
            Quaternion wristRot,
            Handedness handedness,
            XRHandJointID metacarpalId,
            XRHandJointID proximalId,
            XRHandJointID intermediateId,
            XRHandJointID distalId,
            FingerRig rig,
            ref FingerRuntimeState state,
            float deltaTime,
            bool allowSmoothing)
        {
            Quaternion baseRot = hand.GetJoint(metacarpalId).TryGetPose(out Pose metaPose) ? metaPose.rotation : wristRot;
            if (!hand.GetJoint(proximalId).TryGetPose(out Pose proxPose) ||
                !hand.GetJoint(intermediateId).TryGetPose(out Pose interPose) ||
                !hand.GetJoint(distalId).TryGetPose(out Pose distPose))
                return;

            ComputeJointFlexAndSplay(baseRot, proxPose.rotation, out float flex1, out float splay);
            ComputeJointFlexAndSplay(proxPose.rotation, interPose.rotation, out float flex2, out _);
            ComputeJointFlexAndSplay(interPose.rotation, distPose.rotation, out float flex3, out _);

            ApplyFingerTargets(rig, ref state, handedness, flex1, flex2, flex3, splay, deltaTime, allowSmoothing);
        }

        private void UpdateThumbFromXR(in XRHand hand, Quaternion wristRot, float deltaTime, bool allowSmoothing)
        {
            Quaternion metaRot = hand.GetJoint(XRHandJointID.ThumbMetacarpal).TryGetPose(out Pose metaPose) ? metaPose.rotation : wristRot;
            if (!hand.GetJoint(XRHandJointID.ThumbProximal).TryGetPose(out Pose proxPose) ||
                !hand.GetJoint(XRHandJointID.ThumbDistal).TryGetPose(out Pose distPose))
                return;

            // XRHand thumb flexes inward toward palm (-Y / medial X); map relative bend delta onto Thumb_01/02.
            float curl1 = Mathf.Clamp((Quaternion.Angle(metaRot, proxPose.rotation) - 10f) * _curlGain, -5f, 55f);
            float curl2 = Mathf.Clamp((Quaternion.Angle(proxPose.rotation, distPose.rotation) - 5f) * _curlGain, -5f, 75f);

            ApplyThumbTargets(curl1, curl2, deltaTime, allowSmoothing);
        }

        private void UpdateFromFallbackTransforms(Handedness handedness, float deltaTime, bool allowSmoothing)
        {
            EnsureFallbackChains(handedness);

            UpdateFingerFromTransforms(_fallbackIndex, _index, ref _indexState, handedness, deltaTime, allowSmoothing);
            UpdateFingerFromTransforms(_fallbackMiddle, _middle, ref _middleState, handedness, deltaTime, allowSmoothing);
            UpdateFingerFromTransforms(_fallbackRing, _ring, ref _ringState, handedness, deltaTime, allowSmoothing);
            UpdateFingerFromTransforms(_fallbackPinky, _pinky, ref _pinkyState, handedness, deltaTime, allowSmoothing);

            if (_fallbackThumb.Metacarpal != null && _fallbackThumb.Proximal != null && _fallbackThumb.Distal != null)
            {
                float curl1 = Mathf.Clamp((Quaternion.Angle(_fallbackThumb.Metacarpal.rotation, _fallbackThumb.Proximal.rotation) - 10f) * _curlGain, -5f, 55f);
                float curl2 = Mathf.Clamp((Quaternion.Angle(_fallbackThumb.Proximal.rotation, _fallbackThumb.Distal.rotation) - 5f) * _curlGain, -5f, 75f);
                ApplyThumbTargets(curl1, curl2, deltaTime, allowSmoothing);
            }
        }

        private void UpdateFingerFromTransforms(
            in FallbackFingerChain src,
            FingerRig rig,
            ref FingerRuntimeState state,
            Handedness handedness,
            float deltaTime,
            bool allowSmoothing)
        {
            if (src.Base == null || src.Proximal == null || src.Intermediate == null || src.Distal == null)
                return;

            ComputeJointFlexAndSplay(src.Base.rotation, src.Proximal.rotation, out float flex1, out float splay);
            ComputeJointFlexAndSplay(src.Proximal.rotation, src.Intermediate.rotation, out float flex2, out _);
            ComputeJointFlexAndSplay(src.Intermediate.rotation, src.Distal.rotation, out float flex3, out _);

            ApplyFingerTargets(rig, ref state, handedness, flex1, flex2, flex3, splay, deltaTime, allowSmoothing);
        }

        private void UpdateToIdlePose(float deltaTime, bool allowSmoothing)
        {
            ApplyFingerTargets(_index, ref _indexState, Handedness.Left, _idleFingerCurl.x, _idleFingerCurl.y, _idleFingerCurl.z, 0f, deltaTime, allowSmoothing);
            ApplyFingerTargets(_middle, ref _middleState, Handedness.Left, _idleFingerCurl.x, _idleFingerCurl.y, _idleFingerCurl.z, 0f, deltaTime, allowSmoothing);
            ApplyFingerTargets(_ring, ref _ringState, Handedness.Left, _idleFingerCurl.x, _idleFingerCurl.y, _idleFingerCurl.z, 0f, deltaTime, allowSmoothing);
            ApplyFingerTargets(_pinky, ref _pinkyState, Handedness.Left, _idleFingerCurl.x, _idleFingerCurl.y, _idleFingerCurl.z, 0f, deltaTime, allowSmoothing);
            ApplyThumbTargets(8f, 10f, deltaTime, allowSmoothing);
        }

        private void ApplyFingerTargets(
            FingerRig rig,
            ref FingerRuntimeState state,
            Handedness handedness,
            float flex1,
            float flex2,
            float flex3,
            float splay,
            float deltaTime,
            bool allowSmoothing)
        {
            float targetC1 = Mathf.Clamp(flex1 * _curlGain, -10f, 92f);
            float targetC2 = Mathf.Clamp(flex2 * _curlGain, -5f, 100f);
            float targetC3 = Mathf.Clamp(flex3 * _curlGain, -5f, 85f);

            // In RobotArms Hand_R local space, +Z rotation moves +Y fingers toward -X (thumb on Left).
            // For mirrored Right hand, +X is thumb, so negate Z splay sign to keep outward spread anatomical.
            float splaySign = handedness == Handedness.Left ? 1f : -1f;
            float targetSplay = Mathf.Clamp(splay * _splayWeight, -18f, 18f) * splaySign;

            if (allowSmoothing && _smoothSpeed > 0f)
            {
                float t = 1f - Mathf.Exp(-_smoothSpeed * Mathf.Max(0f, deltaTime));
                state.Curl1 = Mathf.Lerp(state.Curl1, targetC1, t);
                state.Curl2 = Mathf.Lerp(state.Curl2, targetC2, t);
                state.Curl3 = Mathf.Lerp(state.Curl3, targetC3, t);
                state.Splay = Mathf.Lerp(state.Splay, targetSplay, t);
            }
            else
            {
                state.Curl1 = targetC1;
                state.Curl2 = targetC2;
                state.Curl3 = targetC3;
                state.Splay = targetSplay;
            }

            if (rig.Proximal != null)
                rig.Proximal.localRotation = Quaternion.Euler(-state.Curl1, 0f, state.Splay);
            if (rig.Intermediate != null)
                rig.Intermediate.localRotation = Quaternion.Euler(-state.Curl2, 0f, 0f);
            if (rig.Distal != null)
                rig.Distal.localRotation = Quaternion.Euler(-state.Curl3, 0f, 0f);
        }

        private void ApplyThumbTargets(float targetCurl1, float targetCurl2, float deltaTime, bool allowSmoothing)
        {
            if (allowSmoothing && _smoothSpeed > 0f)
            {
                float t = 1f - Mathf.Exp(-_smoothSpeed * Mathf.Max(0f, deltaTime));
                _thumbCurl1 = Mathf.Lerp(_thumbCurl1, targetCurl1, t);
                _thumbCurl2 = Mathf.Lerp(_thumbCurl2, targetCurl2, t);
            }
            else
            {
                _thumbCurl1 = targetCurl1;
                _thumbCurl2 = targetCurl2;
            }

            if (_thumb.Proximal != null)
                _thumb.Proximal.localRotation = _thumb1RestLocalRot * Quaternion.Euler(-_thumbCurl1, 0f, 0f);
            if (_thumb.Distal != null)
                _thumb.Distal.localRotation = _thumb2RestLocalRot * Quaternion.Euler(-_thumbCurl2, 0f, 0f);
        }

        private static void ComputeJointFlexAndSplay(Quaternion parentWorldRot, Quaternion childWorldRot, out float flexDeg, out float splayDeg)
        {
            // XRHand joint convention: +Z = along finger, +Y = dorsal back, -Y = palm, +X = thumb (Left) / pinky (Right).
            Vector3 localDir = Quaternion.Inverse(parentWorldRot) * (childWorldRot * Vector3.forward);
            flexDeg = Mathf.Atan2(-localDir.y, Mathf.Max(0.01f, localDir.z)) * Mathf.Rad2Deg;
            splayDeg = Mathf.Atan2(localDir.x, Mathf.Max(0.01f, localDir.z)) * Mathf.Rad2Deg;
        }

        private void CaptureThumbRestPose()
        {
            if (_thumb.Proximal != null)
                _thumb1RestLocalRot = _thumb.Proximal.localRotation;
            if (_thumb.Distal != null)
                _thumb2RestLocalRot = _thumb.Distal.localRotation;

            _hasCapturedThumbRest = true;
        }

        private void EnsureFallbackChains(Handedness handedness)
        {
            if (_cachedFallbacks || _fallbackWristRoot == null)
                return;

            string p = handedness == Handedness.Left ? "L_" : "R_";
            _fallbackIndex = ResolveFallbackFinger(_fallbackWristRoot, p + "Index");
            _fallbackMiddle = ResolveFallbackFinger(_fallbackWristRoot, p + "Middle");
            _fallbackRing = ResolveFallbackFinger(_fallbackWristRoot, p + "Ring");
            _fallbackPinky = ResolveFallbackFinger(_fallbackWristRoot, p + "Little");

            Transform thumbMeta = _fallbackWristRoot.Find(p + "ThumbMetacarpal");
            Transform thumbProx = thumbMeta != null ? thumbMeta.Find(p + "ThumbProximal") : null;
            Transform thumbDist = thumbProx != null ? thumbProx.Find(p + "ThumbDistal") : null;
            _fallbackThumb = new FallbackThumbChain { Metacarpal = thumbMeta, Proximal = thumbProx, Distal = thumbDist };

            _cachedFallbacks = true;
        }

        private static FallbackFingerChain ResolveFallbackFinger(Transform wrist, string prefix)
        {
            Transform meta = wrist.Find(prefix + "Metacarpal");
            Transform prox = meta != null ? meta.Find(prefix + "Proximal") : wrist.Find(prefix + "Proximal");
            Transform inter = prox != null ? prox.Find(prefix + "Intermediate") : null;
            Transform dist = inter != null ? inter.Find(prefix + "Distal") : null;
            return new FallbackFingerChain
            {
                Base = meta != null ? meta : wrist,
                Proximal = prox,
                Intermediate = inter,
                Distal = dist
            };
        }

        private void AutoResolveBones()
        {
            if (_robotHandRoot == null)
                return;

            ResolveFingerIfMissing(ref _index, "Index");
            ResolveFingerIfMissing(ref _middle, "Middle");
            ResolveFingerIfMissing(ref _ring, "Ring");
            ResolveFingerIfMissing(ref _pinky, "Pinky");

            if (_thumb.Proximal == null)
                _thumb.Proximal = _robotHandRoot.Find("Thumb_01_L") ?? _robotHandRoot.Find("Thumb_01_R");
            if (_thumb.Distal == null && _thumb.Proximal != null)
                _thumb.Distal = _thumb.Proximal.Find("Thumb_02_L") ?? _thumb.Proximal.Find("Thumb_02_R");
        }

        private void ResolveFingerIfMissing(ref FingerRig rig, string prefix)
        {
            if (rig.Proximal == null)
                rig.Proximal = _robotHandRoot.Find($"{prefix}_01_L") ?? _robotHandRoot.Find($"{prefix}_01_R");
            if (rig.Intermediate == null && rig.Proximal != null)
                rig.Intermediate = rig.Proximal.Find($"{prefix}_02_L") ?? rig.Proximal.Find($"{prefix}_02_R");
            if (rig.Distal == null && rig.Intermediate != null)
                rig.Distal = rig.Intermediate.Find($"{prefix}_03_L") ?? rig.Intermediate.Find($"{prefix}_03_R");
        }
    }
}
