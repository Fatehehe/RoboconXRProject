using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Management;
using VContainer.Unity;

public sealed class HandService : IHandService, IInitializable, ITickable, IDisposable
{
    private readonly Dictionary<XRHandJointID, Pose> _leftJoints = new();
    private readonly Dictionary<XRHandJointID, Pose> _rightJoints = new();

    private XRHandSubsystem _handSubsystem;

    public bool IsLeftHandTracked { get; private set; }
    public bool IsRightHandTracked { get; private set; }
    public IReadOnlyDictionary<XRHandJointID, Pose> LeftHandJoints => _leftJoints;
    public IReadOnlyDictionary<XRHandJointID, Pose> RightHandJoints => _rightJoints;

    public void Initialize()
    {
        TryResolveSubsystem();
    }

    public void Tick()
    {
        if (_handSubsystem == null || !_handSubsystem.running)
        {
            TryResolveSubsystem();
            if (_handSubsystem == null || !_handSubsystem.running)
            {
                IsLeftHandTracked = false;
                IsRightHandTracked = false;
                return;
            }
        }

        UpdateHand(_handSubsystem.leftHand, _leftJoints, out bool leftTracked);
        UpdateHand(_handSubsystem.rightHand, _rightJoints, out bool rightTracked);

        IsLeftHandTracked = leftTracked;
        IsRightHandTracked = rightTracked;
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

    private void TryResolveSubsystem()
    {
        var loader = XRGeneralSettings.Instance?.Manager?.activeLoader;
        if (loader != null)
        {
            _handSubsystem = loader.GetLoadedSubsystem<XRHandSubsystem>();
        }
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
            {
                targetMap[jointId] = pose;
            }
        }
    }

    public void Dispose()
    {
        _leftJoints.Clear();
        _rightJoints.Clear();
        _handSubsystem = null;
    }
}