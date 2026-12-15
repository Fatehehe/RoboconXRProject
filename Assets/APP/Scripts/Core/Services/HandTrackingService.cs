using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Hands.Gestures;
using UnityEngine.XR.Management;
using VContainer.Unity;

namespace RoboconXR.Core
{
    /// <summary>
    /// Root VContainer service polling Unity's <see cref="XRHandSubsystem"/> once per frame
    /// and exposing tracked hand poses, world-space joint queries, and finger curl shapes.
    /// </summary>
    public sealed class HandTrackingService : IInitializable, ITickable, IDisposable
    {
        private static readonly List<XRHandSubsystem> s_Subsystems = new List<XRHandSubsystem>();

        private readonly XRRigService _rigService;
        private XRHandSubsystem _handSubsystem;

        public bool IsSubsystemRunning => _handSubsystem != null && _handSubsystem.running;
        public bool IsLeftHandTracked { get; private set; }
        public bool IsRightHandTracked { get; private set; }

        public event Action<Handedness> HandTrackingAcquired;
        public event Action<Handedness> HandTrackingLost;

        public HandTrackingService(XRRigService rigService)
        {
            _rigService = rigService;
        }

        public void Initialize()
        {
            TryResolveSubsystem();
        }

        public void Tick()
        {
            if (!TryEnsureRunningSubsystem())
            {
                SetTrackedState(Handedness.Left, false);
                SetTrackedState(Handedness.Right, false);
                return;
            }

            SetTrackedState(Handedness.Left, _handSubsystem.leftHand.isTracked);
            SetTrackedState(Handedness.Right, _handSubsystem.rightHand.isTracked);
        }

        public void Dispose()
        {
            IsLeftHandTracked = false;
            IsRightHandTracked = false;
            _handSubsystem = null;
        }

        public bool IsHandTracked(Handedness handedness) => handedness switch
        {
            Handedness.Left => IsLeftHandTracked,
            Handedness.Right => IsRightHandTracked,
            _ => false
        };

        public bool TryGetXRHand(Handedness handedness, out XRHand hand)
        {
            if (!TryEnsureRunningSubsystem() || handedness == Handedness.Invalid)
            {
                hand = default;
                return false;
            }

            hand = handedness == Handedness.Left ? _handSubsystem.leftHand : _handSubsystem.rightHand;
            return hand.isTracked;
        }

        public bool TryGetJointPose(Handedness handedness, XRHandJointID jointId, out Pose localPose)
        {
            if (TryGetXRHand(handedness, out XRHand hand) && hand.GetJoint(jointId).TryGetPose(out localPose))
                return true;

            localPose = Pose.identity;
            return false;
        }

        public bool TryGetJointWorldPose(Handedness handedness, XRHandJointID jointId, out Pose worldPose)
        {
            if (!TryGetJointPose(handedness, jointId, out Pose localPose))
            {
                worldPose = Pose.identity;
                return false;
            }

            worldPose = _rigService != null
                ? _rigService.TransformTrackingPoseToWorld(localPose)
                : localPose;
            return true;
        }

        public bool TryGetFingerCurl(Handedness handedness, XRHandFingerID fingerId, out float fullCurl, out float baseCurl, out float pinch)
        {
            fullCurl = 0f;
            baseCurl = 0f;
            pinch = 0f;

            if (!TryGetXRHand(handedness, out XRHand hand))
                return false;

            XRFingerShapeTypes types = fingerId == XRHandFingerID.Index
                ? XRFingerShapeTypes.FullCurl | XRFingerShapeTypes.BaseCurl | XRFingerShapeTypes.Pinch
                : XRFingerShapeTypes.FullCurl | XRFingerShapeTypes.BaseCurl;

            XRFingerShape shape = XRFingerShapeMath.CalculateFingerShape(hand, fingerId, types);
            fullCurl = shape.TryGetFullCurl(out float fc) ? fc : 0f;
            baseCurl = shape.TryGetBaseCurl(out float bc) ? bc : fullCurl;
            pinch = shape.TryGetPinch(out float p) ? p : 0f;
            return true;
        }

        private bool TryEnsureRunningSubsystem()
        {
            if (_handSubsystem != null && _handSubsystem.running)
                return true;

            TryResolveSubsystem();
            return _handSubsystem != null && _handSubsystem.running;
        }

        private void TryResolveSubsystem()
        {
            var loader = XRGeneralSettings.Instance?.Manager?.activeLoader;
            if (loader != null)
            {
                var loaded = loader.GetLoadedSubsystem<XRHandSubsystem>();
                if (loaded != null && loaded.running)
                {
                    _handSubsystem = loaded;
                    return;
                }
            }

            s_Subsystems.Clear();
            SubsystemManager.GetSubsystems(s_Subsystems);
            for (int i = 0; i < s_Subsystems.Count; i++)
            {
                if (s_Subsystems[i] != null && s_Subsystems[i].running)
                {
                    _handSubsystem = s_Subsystems[i];
                    return;
                }
            }

            _handSubsystem = null;
        }

        private void SetTrackedState(Handedness handedness, bool tracked)
        {
            bool wasTracked = IsHandTracked(handedness);
            if (handedness == Handedness.Left)
                IsLeftHandTracked = tracked;
            else if (handedness == Handedness.Right)
                IsRightHandTracked = tracked;

            if (tracked == wasTracked)
                return;

            if (tracked)
                HandTrackingAcquired?.Invoke(handedness);
            else
                HandTrackingLost?.Invoke(handedness);
        }
    }
}
