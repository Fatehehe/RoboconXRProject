using System;
using System.Collections.Generic;
using RoboconXR.Interfaces;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Hands.Gestures;
using UnityEngine.XR.Management;
using VContainer.Unity;

public sealed class HandService : IHandService, IInitializable, ITickable, IDisposable
{
    private static readonly List<XRHandSubsystem> s_Subsystems = new List<XRHandSubsystem>();

    private readonly IXRRigService _rigService;
    private readonly Dictionary<XRHandJointID, Pose> _leftJoints = new();
    private readonly Dictionary<XRHandJointID, Pose> _rightJoints = new();

    private XRHandSubsystem _handSubsystem;

    public bool IsSubsystemRunning => _handSubsystem != null && _handSubsystem.running;
    public bool IsLeftHandTracked { get; private set; }
    public bool IsRightHandTracked { get; private set; }
    public IReadOnlyDictionary<XRHandJointID, Pose> LeftHandJoints => _leftJoints;
    public IReadOnlyDictionary<XRHandJointID, Pose> RightHandJoints => _rightJoints;

    public event Action<Handedness> HandTrackingAcquired;
    public event Action<Handedness> HandTrackingLost;

    public HandService(IXRRigService rigService = null)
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
            _leftJoints.Clear();
            _rightJoints.Clear();
            return;
        }

        UpdateHand(_handSubsystem.leftHand, _leftJoints, out bool leftTracked);
        UpdateHand(_handSubsystem.rightHand, _rightJoints, out bool rightTracked);

        SetTrackedState(Handedness.Left, leftTracked);
        SetTrackedState(Handedness.Right, rightTracked);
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

    public bool TryGetJointPose(Handedness handedness, XRHandJointID jointId, out Pose pose)
    {
        pose = Pose.identity;

        return handedness switch
        {
            Handedness.Left => IsLeftHandTracked && _leftJoints.TryGetValue(jointId, out pose),
            Handedness.Right => IsRightHandTracked && _rightJoints.TryGetValue(jointId, out pose),
            _ => false
        };
    }

    public bool TryGetJointWorldPose(Handedness handedness, XRHandJointID jointId, out Pose worldPose)
    {
        if (!TryGetJointPose(handedness, jointId, out Pose localPose))
        {
            if (!TryGetXRHand(handedness, out XRHand hand) || !hand.GetJoint(jointId).TryGetPose(out localPose))
            {
                worldPose = Pose.identity;
                return false;
            }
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
        bool previous = handedness == Handedness.Left ? IsLeftHandTracked : IsRightHandTracked;
        if (previous == tracked)
            return;

        if (handedness == Handedness.Left)
            IsLeftHandTracked = tracked;
        else
            IsRightHandTracked = tracked;

        if (tracked)
            HandTrackingAcquired?.Invoke(handedness);
        else
            HandTrackingLost?.Invoke(handedness);
    }

    private static void UpdateHand(XRHand hand, Dictionary<XRHandJointID, Pose> targetMap, out bool isTracked)
    {
        isTracked = hand.isTracked;
        if (!isTracked)
        {
            targetMap.Clear();
            return;
        }

        int begin = XRHandJointID.BeginMarker.ToIndex();
        int end = XRHandJointID.EndMarker.ToIndex();

        for (int i = begin; i < end; i++)
        {
            var jointId = XRHandJointIDUtility.FromIndex(i);
            var joint = hand.GetJoint(jointId);

            if (joint.TryGetPose(out Pose pose))
                targetMap[jointId] = pose;
        }
    }

    public void Dispose()
    {
        _leftJoints.Clear();
        _rightJoints.Clear();
        _handSubsystem = null;
        IsLeftHandTracked = false;
        IsRightHandTracked = false;
    }
}
