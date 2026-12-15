using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

public interface IHandService
{
    bool IsSubsystemRunning { get; }
    bool IsLeftHandTracked { get; }
    bool IsRightHandTracked { get; }
    IReadOnlyDictionary<XRHandJointID, Pose> LeftHandJoints { get; }
    IReadOnlyDictionary<XRHandJointID, Pose> RightHandJoints { get; }

    event Action<Handedness> HandTrackingAcquired;
    event Action<Handedness> HandTrackingLost;

    bool IsHandTracked(Handedness handedness);
    bool TryGetXRHand(Handedness handedness, out XRHand hand);
    bool TryGetJointPose(Handedness handedness, XRHandJointID jointId, out Pose pose);
    bool TryGetJointWorldPose(Handedness handedness, XRHandJointID jointId, out Pose worldPose);
    bool TryGetFingerCurl(Handedness handedness, XRHandFingerID fingerId, out float fullCurl, out float baseCurl, out float pinch);
}

public interface IHandInteractable
{
    void OnTipEnter();
    // void OnTipEnter(Handedness handedness, XRHandJointID jointId);
    void OnTipExit();
    // void OnTipExit(Handedness handedness, XRHandJointID jointId);
}