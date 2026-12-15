using Unity.XR.CoreUtils;
using UnityEngine;

namespace RoboconXR.Interfaces
{
    /// <summary>
    /// Provides centralized access to the active XR rig, head transform, and tracking space conversions.
    /// </summary>
    public interface IXRRigService
    {
        XROrigin Origin { get; }
        Transform HeadTransform { get; }
        Transform TrackingSpace { get; }
        Vector3 HeadPosition { get; }
        Vector3 HeadForward { get; }
        Vector3 HeadUp { get; }

        Pose TransformTrackingPoseToWorld(Pose trackingSpacePose);
        void TransformTrackingPoseToWorld(Pose trackingSpacePose, out Vector3 worldPos, out Quaternion worldRot);
    }
}
