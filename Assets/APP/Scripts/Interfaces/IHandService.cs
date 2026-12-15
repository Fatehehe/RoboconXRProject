using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

public interface IHandService
{
    bool IsLeftHandTracked { get; }
    bool IsRightHandTracked { get; }
    IReadOnlyDictionary<XRHandJointID, Pose> LeftHandJoints { get; }
    IReadOnlyDictionary<XRHandJointID, Pose> RightHandJoints { get; }

    bool TryGetJointPose(Handedness handedness, XRHandJointID jointId, out Pose pose);
}

public interface IHandInteractable
{
    void OnTipEnter(Handedness handedness, XRHandJointID jointId);
    void OnTipExit(Handedness handedness, XRHandJointID jointId);
}