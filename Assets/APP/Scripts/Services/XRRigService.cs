using RoboconXR.Interfaces;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace RoboconXR.Services
{
    /// <summary>
    /// Centralized provider for the player's XR Origin, camera head transform, and tracking space conversions.
    /// </summary>
    public sealed class XRRigService : IXRRigService
    {
        private XROrigin _origin;
        private Transform _headTransform;
        private Transform _trackingSpace;

        public XRRigService(XROrigin origin = null)
        {
            _origin = origin;
            ResolveIfNeeded();
        }

        public XROrigin Origin
        {
            get
            {
                ResolveIfNeeded();
                return _origin;
            }
        }

        public Transform HeadTransform
        {
            get
            {
                ResolveIfNeeded();
                return _headTransform;
            }
        }

        public Transform TrackingSpace
        {
            get
            {
                ResolveIfNeeded();
                return _trackingSpace;
            }
        }

        public Vector3 HeadPosition => HeadTransform != null ? HeadTransform.position : Vector3.zero;
        public Vector3 HeadForward => HeadTransform != null ? HeadTransform.forward : Vector3.forward;
        public Vector3 HeadUp => HeadTransform != null ? HeadTransform.up : Vector3.up;

        public Pose TransformTrackingPoseToWorld(Pose trackingSpacePose)
        {
            TransformTrackingPoseToWorld(trackingSpacePose, out Vector3 pos, out Quaternion rot);
            return new Pose(pos, rot);
        }

        public void TransformTrackingPoseToWorld(Pose trackingSpacePose, out Vector3 worldPos, out Quaternion worldRot)
        {
            Transform space = TrackingSpace;
            if (space != null)
            {
                worldPos = space.TransformPoint(trackingSpacePose.position);
                worldRot = space.rotation * trackingSpacePose.rotation;
            }
            else
            {
                worldPos = trackingSpacePose.position;
                worldRot = trackingSpacePose.rotation;
            }
        }

        private void ResolveIfNeeded()
        {
            if (_origin == null)
                _origin = Object.FindFirstObjectByType<XROrigin>();

            if (_headTransform == null)
            {
                if (_origin != null && _origin.Camera != null)
                    _headTransform = _origin.Camera.transform;
                else if (Camera.main != null)
                    _headTransform = Camera.main.transform;
            }

            if (_trackingSpace == null && _origin != null && _origin.CameraFloorOffsetObject != null)
                _trackingSpace = _origin.CameraFloorOffsetObject.transform;
        }
    }
}
