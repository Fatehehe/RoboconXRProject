using System;
using System.Collections.Generic;
using RoboconXR.Core;
using RoboconXR.Enums;
using RoboconXR.Events;
using RoboconXR.Interfaces;
using UnityEngine;
using UnityEngine.XR.Hands;
using VContainer.Unity;

namespace RoboconXR.Gameplay
{
    /// <summary>
    /// Scene EntryPoint that builds one <see cref="HandFrameData"/> snapshot per hand per frame,
    /// runs all registered <see cref="IHandGesture"/> detectors, and publishes <see cref="GestureEvents"/>.
    /// </summary>
    public sealed class HandGestureService : IInitializable, ITickable, IDisposable
    {
        private sealed class HandBuffer
        {
            public HandFrameData LatestFrame;
            public bool HasPreviousPos;
            public Vector3 PreviousWristPos;
            public float SmoothedSpeed;
            public int LastSampledFrame = -1;
            public readonly Dictionary<HandGestureType, bool> ActiveGestures = new Dictionary<HandGestureType, bool>();
        }

        private readonly HandTrackingService _handTracking;
        private readonly XRRigService _rigService;
        private readonly GameConfigData _config;
        private readonly IReadOnlyList<IHandGesture> _detectors;
        private readonly FallbackHandJointSource _fallbackSource;

        private readonly HandBuffer _leftBuffer = new HandBuffer();
        private readonly HandBuffer _rightBuffer = new HandBuffer();

        public HandGestureService(
            HandTrackingService handTracking,
            XRRigService rigService,
            GameConfigData config,
            IReadOnlyList<IHandGesture> detectors,
            FallbackHandJointSource fallbackSource = null)
        {
            _handTracking = handTracking;
            _rigService = rigService;
            _config = config;
            _detectors = detectors;
            _fallbackSource = fallbackSource;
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
            _leftBuffer.ActiveGestures.Clear();
            _rightBuffer.ActiveGestures.Clear();
        }

        public bool TryGetFrame(Handedness handedness, out HandFrameData frame)
        {
            HandBuffer buffer = GetBuffer(handedness);
            if (buffer == null)
            {
                frame = default;
                return false;
            }

            frame = buffer.LatestFrame;
            return frame.IsTracked;
        }

        public bool IsGestureActive(Handedness handedness, HandGestureType gestureType)
        {
            HandBuffer buffer = GetBuffer(handedness);
            return buffer != null &&
                   buffer.ActiveGestures.TryGetValue(gestureType, out bool isActive) &&
                   isActive;
        }

        public bool EvaluateGestureImmediate(in HandFrameData frame, HandGestureType gestureType)
        {
            if (!frame.IsTracked || _detectors == null)
                return false;

            for (int i = 0; i < _detectors.Count; i++)
            {
                if (_detectors[i].GestureType == gestureType && _detectors[i].Evaluate(in frame, _config))
                    return true;
            }

            return false;
        }

        public HandFrameData RefreshFrame(Handedness handedness, float deltaTime, bool updateVelocity, bool allowFallback = true)
        {
            HandBuffer buffer = GetBuffer(handedness);
            if (buffer == null)
                return default;

            if (buffer.LastSampledFrame != Time.frameCount || !updateVelocity)
            {
                buffer.LatestFrame = SampleFrameInternal(handedness, buffer, deltaTime, updateVelocity, allowFallback);
                if (updateVelocity)
                    buffer.LastSampledFrame = Time.frameCount;
            }

            return buffer.LatestFrame;
        }

        private void EvaluateHand(Handedness handedness, HandBuffer buffer, float dt)
        {
            if (buffer.LastSampledFrame != Time.frameCount)
            {
                buffer.LatestFrame = SampleFrameInternal(handedness, buffer, dt, updateVelocity: true, allowFallback: true);
                buffer.LastSampledFrame = Time.frameCount;
            }

            HandFrameData frame = buffer.LatestFrame;
            if (_detectors == null)
                return;

            for (int i = 0; i < _detectors.Count; i++)
            {
                IHandGesture detector = _detectors[i];
                HandGestureType type = detector.GestureType;
                if (type == HandGestureType.None)
                    continue;

                bool isActive = frame.IsTracked && detector.Evaluate(in frame, _config);
                buffer.ActiveGestures.TryGetValue(type, out bool wasActive);
                buffer.ActiveGestures[type] = isActive;

                if (isActive == wasActive)
                    continue;

                if (isActive)
                    GestureEvents.TriggerGestureStarted(handedness, type);
                else
                    GestureEvents.TriggerGestureEnded(handedness, type);
            }
        }

        private HandFrameData SampleFrameInternal(
            Handedness handedness,
            HandBuffer buffer,
            float dt,
            bool updateVelocity,
            bool allowFallback)
        {
            Vector3 headPos = _rigService.HeadPosition;
            Vector3 headFwd = _rigService.HeadForward;
            Vector3 headUp = _rigService.HeadUp;

            if (!TrySampleRawHand(
                handedness,
                allowFallback,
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
            bool allowFallback,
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
            if (_handTracking != null && _handTracking.IsSubsystemRunning)
            {
                if (_handTracking.TryGetXRHand(handId, out XRHand hand) &&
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

            if (allowFallback &&
                _fallbackSource != null &&
                _fallbackSource.TrySampleHand(handId, out FallbackHandPoseSample fallback) &&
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
            if (_handTracking.TryGetFingerCurl(handId, fingerId, out float fullCurl, out float baseCurl, out pinch01))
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

        private HandBuffer GetBuffer(Handedness handedness) => handedness switch
        {
            Handedness.Left => _leftBuffer,
            Handedness.Right => _rightBuffer,
            _ => null
        };
    }
}
