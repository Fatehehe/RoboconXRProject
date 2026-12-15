using System;
using System.Collections.Generic;
using RoboconXR.Gestures;
using RoboconXR.Gestures.Rules;
using RoboconXR.Interfaces;
using RoboconXR.WristUI;
using UnityEngine;
using UnityEngine.XR.Hands;
using VContainer.Unity;

namespace RoboconXR.Services
{
    /// <summary>
    /// Centralized VContainer gesture registry and frame sampler. Samples each hand once per tick,
    /// tracks wrist linear velocity, evaluates all registered <see cref="IHandGesture"/> rules,
    /// and emits <see cref="GestureChanged"/> events.
    /// </summary>
    public sealed class GestureService : IGestureService, IInitializable, ITickable, IDisposable
    {
        private sealed class HandRuntimeBuffer
        {
            public HandFrameData LatestFrame;
            public bool HasPreviousPos;
            public Vector3 PreviousWristPos;
            public float SmoothedSpeed;
            public int LastSampledFrame = -1;
            public readonly Dictionary<IHandGesture, bool> ActiveStates = new Dictionary<IHandGesture, bool>();
            public readonly Dictionary<HandGestureId, bool> ActiveById = new Dictionary<HandGestureId, bool>();
        }

        private readonly IHandService _handService;
        private readonly IXRRigService _rigService;
        private readonly IHandFallbackProvider _fallbackProvider;
        private readonly List<IHandGesture> _registeredRules = new List<IHandGesture>();
        private readonly HandRuntimeBuffer _leftBuffer = new HandRuntimeBuffer();
        private readonly HandRuntimeBuffer _rightBuffer = new HandRuntimeBuffer();

        public event Action<HandGestureChangedEvent> GestureChanged;

        public GestureService(
            IHandService handService,
            IXRRigService rigService,
            IHandFallbackProvider fallbackProvider = null,
            IEnumerable<HandGestureRuleSO> initialRules = null)
        {
            _handService = handService;
            _rigService = rigService;
            _fallbackProvider = fallbackProvider;

            if (initialRules != null)
            {
                foreach (HandGestureRuleSO rule in initialRules)
                    RegisterRule(rule);
            }
        }

        public void Initialize() { }

        public void Tick()
        {
            float dt = Time.deltaTime;
            EvaluateHand(Handedness.Left, _leftBuffer, dt);
            EvaluateHand(Handedness.Right, _rightBuffer, dt);
        }

        public void Dispose()
        {
            _registeredRules.Clear();
            _leftBuffer.ActiveStates.Clear();
            _leftBuffer.ActiveById.Clear();
            _rightBuffer.ActiveStates.Clear();
            _rightBuffer.ActiveById.Clear();
        }

        public void RegisterRule(IHandGesture rule)
        {
            if (rule == null || _registeredRules.Contains(rule))
                return;

            _registeredRules.Add(rule);
        }

        public void UnregisterRule(IHandGesture rule)
        {
            if (rule == null)
                return;

            _registeredRules.Remove(rule);
            _leftBuffer.ActiveStates.Remove(rule);
            _rightBuffer.ActiveStates.Remove(rule);
        }

        public bool TryGetFrame(Handedness handedness, out HandFrameData frame)
        {
            if (handedness == Handedness.Left)
            {
                frame = _leftBuffer.LatestFrame;
                return frame.IsTracked;
            }

            if (handedness == Handedness.Right)
            {
                frame = _rightBuffer.LatestFrame;
                return frame.IsTracked;
            }

            frame = default;
            return false;
        }

        public bool IsGestureActive(Handedness handedness, HandGestureId gestureId)
        {
            HandRuntimeBuffer buffer = GetBuffer(handedness);
            return buffer != null && buffer.ActiveById.TryGetValue(gestureId, out bool active) && active;
        }

        public bool IsGestureActive(Handedness handedness, IHandGesture rule)
        {
            if (rule == null)
                return false;

            HandRuntimeBuffer buffer = GetBuffer(handedness);
            if (buffer == null)
                return false;

            if (buffer.ActiveStates.TryGetValue(rule, out bool active))
                return active;

            return buffer.LatestFrame.IsTracked && rule.Evaluate(in buffer.LatestFrame);
        }

        /// <summary>
        /// Refreshes a fresh frame snapshot immediately (used by before-render callers).
        /// </summary>
        public HandFrameData RefreshFrame(Handedness handedness, float deltaTime, bool updateVelocity)
        {
            HandRuntimeBuffer buffer = GetBuffer(handedness);
            if (buffer == null)
                return default;

            if (buffer.LastSampledFrame != Time.frameCount || !updateVelocity)
            {
                buffer.LatestFrame = SampleFrameInternal(handedness, buffer, deltaTime, updateVelocity);
                if (updateVelocity)
                    buffer.LastSampledFrame = Time.frameCount;
            }

            return buffer.LatestFrame;
        }

        public float ComputeSignedWristRollDegrees(in HandFrameData frame)
        {
            if (!frame.IsTracked)
                return 0f;

            Vector3 twistAxis = (frame.WristWorldRot * Vector3.forward).normalized;
            Vector3 toViewerProj = Vector3.ProjectOnPlane(frame.HeadWorldPos - frame.WristWorldPos, twistAxis);
            if (toViewerProj.sqrMagnitude < 1e-4f)
                toViewerProj = Vector3.ProjectOnPlane(-frame.HeadForward, twistAxis);
            if (toViewerProj.sqrMagnitude < 1e-4f)
                toViewerProj = Vector3.ProjectOnPlane(Vector3.up, twistAxis);

            Vector3 dorsalProj = Vector3.ProjectOnPlane(frame.WristWorldRot * Vector3.up, twistAxis);
            if (toViewerProj.sqrMagnitude < 1e-6f || dorsalProj.sqrMagnitude < 1e-6f)
                return 0f;

            return Vector3.SignedAngle(toViewerProj.normalized, dorsalProj.normalized, -twistAxis);
        }

        private void EvaluateHand(Handedness handedness, HandRuntimeBuffer buffer, float dt)
        {
            if (buffer.LastSampledFrame != Time.frameCount)
            {
                buffer.LatestFrame = SampleFrameInternal(handedness, buffer, dt, updateVelocity: true);
                buffer.LastSampledFrame = Time.frameCount;
            }

            HandFrameData frame = buffer.LatestFrame;
            buffer.ActiveById.Clear();

            for (int i = 0; i < _registeredRules.Count; i++)
            {
                IHandGesture rule = _registeredRules[i];
                bool isActive = frame.IsTracked && rule.Evaluate(in frame);
                buffer.ActiveStates.TryGetValue(rule, out bool wasActive);
                buffer.ActiveStates[rule] = isActive;

                if (rule.GestureId != HandGestureId.None && rule.GestureId != HandGestureId.Custom)
                {
                    buffer.ActiveById.TryGetValue(rule.GestureId, out bool prevById);
                    buffer.ActiveById[rule.GestureId] = prevById || isActive;
                }

                if (isActive != wasActive)
                    GestureChanged?.Invoke(new HandGestureChangedEvent(handedness, rule.GestureId, rule.GestureName, isActive));
            }
        }

        private HandFrameData SampleFrameInternal(Handedness handedness, HandRuntimeBuffer buffer, float dt, bool updateVelocity)
        {
            Vector3 headPos = _rigService.HeadPosition;
            Vector3 headFwd = _rigService.HeadForward;
            Vector3 headUp = _rigService.HeadUp;

            if (!TrySampleRawHand(
                handedness,
                out HandTrackingSource source,
                out Vector3 wristPos,
                out Quaternion wristRot,
                out Vector3 palmPos,
                out Vector3 palmNormal,
                out Vector3 fingersForward,
                out float indexCurl,
                out float middleCurl,
                out float ringCurl,
                out float littleCurl,
                out float pinch01))
            {
                buffer.HasPreviousPos = false;
                buffer.SmoothedSpeed = 0f;
                return new HandFrameData(
                    isTracked: false,
                    HandTrackingSource.None,
                    handedness,
                    wristPos, wristRot, palmPos, Vector3.forward, Vector3.up,
                    0f, 0f, 0f, 0f, 0f, 0f,
                    headPos, headFwd, headUp, 180f, 0f);
            }

            if (updateVelocity)
            {
                if (buffer.HasPreviousPos && dt > 1e-4f)
                {
                    float instantSpeed = Vector3.Distance(wristPos, buffer.PreviousWristPos) / dt;
                    float alpha = 1f - Mathf.Exp(-14f * dt);
                    buffer.SmoothedSpeed = Mathf.Lerp(buffer.SmoothedSpeed, instantSpeed, alpha);
                }
                else
                {
                    buffer.SmoothedSpeed = 0f;
                }

                buffer.PreviousWristPos = wristPos;
                buffer.HasPreviousPos = true;
            }

            Vector3 headToPalm = palmPos - headPos;
            float distance = headToPalm.magnitude;

            Vector3 toWristDir = (wristPos - headPos).sqrMagnitude > 1e-5f
                ? (wristPos - headPos).normalized
                : headFwd;
            float gazeAngleDeg = Vector3.Angle(headFwd, toWristDir);

            return new HandFrameData(
                isTracked: true,
                source,
                handedness,
                wristPos,
                wristRot,
                palmPos,
                palmNormal,
                fingersForward,
                indexCurl,
                middleCurl,
                ringCurl,
                littleCurl,
                pinch01,
                buffer.SmoothedSpeed,
                headPos,
                headFwd,
                headUp,
                gazeAngleDeg,
                distance);
        }

        private bool TrySampleRawHand(
            Handedness handId,
            out HandTrackingSource source,
            out Vector3 wristWorldPos,
            out Quaternion wristWorldRot,
            out Vector3 palmWorldPos,
            out Vector3 palmNormalWorld,
            out Vector3 fingersForwardWorld,
            out float indexCurl,
            out float middleCurl,
            out float ringCurl,
            out float littleCurl,
            out float pinch01)
        {
            if (_handService != null && _handService.IsSubsystemRunning)
            {
                if (_handService.TryGetXRHand(handId, out XRHand hand) &&
                    hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out Pose wristLocalPose))
                {
                    source = HandTrackingSource.XRSubsystem;
                    _rigService.TransformTrackingPoseToWorld(wristLocalPose, out wristWorldPos, out wristWorldRot);

                    // visionOS marks XRHandJointID.Palm as WillNeverBeValid; reconstruct anatomically when absent.
                    if (hand.GetJoint(XRHandJointID.Palm).TryGetPose(out Pose palmLocalPose))
                    {
                        _rigService.TransformTrackingPoseToWorld(palmLocalPose, out palmWorldPos, out Quaternion palmWorldRot);
                        palmNormalWorld = -(palmWorldRot * Vector3.up).normalized;
                        fingersForwardWorld = (palmWorldRot * Vector3.forward).normalized;
                    }
                    else
                    {
                        if (hand.GetJoint(XRHandJointID.MiddleMetacarpal).TryGetPose(out Pose midMetaPose))
                            _rigService.TransformTrackingPoseToWorld(midMetaPose, out palmWorldPos, out _);
                        else
                            palmWorldPos = wristWorldPos;

                        fingersForwardWorld = (wristWorldRot * Vector3.forward).normalized;
                        palmNormalWorld = ComputeAnatomicalPalmNormal(in hand, handId, wristWorldPos, wristWorldRot);
                    }

                    indexCurl = SampleBlendedCurl(handId, XRHandFingerID.Index, out pinch01);
                    middleCurl = SampleBlendedCurl(handId, XRHandFingerID.Middle, out _);
                    ringCurl = SampleBlendedCurl(handId, XRHandFingerID.Ring, out _);
                    littleCurl = SampleBlendedCurl(handId, XRHandFingerID.Little, out _);
                    return true;
                }

                source = HandTrackingSource.None;
                wristWorldPos = default;
                wristWorldRot = Quaternion.identity;
                palmWorldPos = default;
                palmNormalWorld = Vector3.forward;
                fingersForwardWorld = Vector3.up;
                indexCurl = middleCurl = ringCurl = littleCurl = pinch01 = 0f;
                return false;
            }

            if (_fallbackProvider != null &&
                _fallbackProvider.TrySampleHand(handId, out FallbackHandPoseSample fallback) &&
                fallback.IsAvailable)
            {
                source = HandTrackingSource.TransformFallback;
                wristWorldPos = fallback.WristWorldPos;
                wristWorldRot = fallback.WristWorldRot;
                palmWorldPos = fallback.PalmWorldPos;
                palmNormalWorld = fallback.PalmNormalWorld;
                fingersForwardWorld = fallback.FingersForwardWorld;
                indexCurl = fallback.IndexCurl;
                middleCurl = fallback.MiddleCurl;
                ringCurl = fallback.RingCurl;
                littleCurl = fallback.LittleCurl;
                pinch01 = fallback.IndexPinch;
                return true;
            }

            source = HandTrackingSource.None;
            wristWorldPos = default;
            wristWorldRot = Quaternion.identity;
            palmWorldPos = default;
            palmNormalWorld = Vector3.forward;
            fingersForwardWorld = Vector3.up;
            indexCurl = middleCurl = ringCurl = littleCurl = pinch01 = 0f;
            return false;
        }

        private float SampleBlendedCurl(Handedness handId, XRHandFingerID fingerId, out float pinch01)
        {
            if (_handService.TryGetFingerCurl(handId, fingerId, out float fullCurl, out float baseCurl, out pinch01))
                return Mathf.Lerp(fullCurl, baseCurl, 0.35f);

            pinch01 = 0f;
            return 0f;
        }

        private Vector3 ComputeAnatomicalPalmNormal(in XRHand hand, Handedness handId, Vector3 wristWorldPos, Quaternion wristWorldRot)
        {
            if (hand.GetJoint(XRHandJointID.IndexProximal).TryGetPose(out Pose idxPose) &&
                hand.GetJoint(XRHandJointID.LittleProximal).TryGetPose(out Pose litPose))
            {
                _rigService.TransformTrackingPoseToWorld(idxPose, out Vector3 idxWorldPos, out _);
                _rigService.TransformTrackingPoseToWorld(litPose, out Vector3 litWorldPos, out _);

                Vector3 vIdx = idxWorldPos - wristWorldPos;
                Vector3 vLit = litWorldPos - wristWorldPos;
                Vector3 cross = handId == Handedness.Left
                    ? Vector3.Cross(vIdx, vLit)
                    : Vector3.Cross(vLit, vIdx);

                if (cross.sqrMagnitude > 1e-6f)
                    return cross.normalized;
            }

            return -(wristWorldRot * Vector3.up).normalized;
        }

        private HandRuntimeBuffer GetBuffer(Handedness handedness) => handedness switch
        {
            Handedness.Left => _leftBuffer,
            Handedness.Right => _rightBuffer,
            _ => null
        };
    }
}
