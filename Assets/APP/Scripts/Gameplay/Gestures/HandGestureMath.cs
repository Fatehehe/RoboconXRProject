using RoboconXR.Core;
using UnityEngine;

namespace RoboconXR.Gameplay
{
    /// <summary>
    /// Shared geometric helpers reused by hand gesture detectors and the wrist dial.
    /// </summary>
    public static class HandGestureMath
    {
        public static bool IsPalmFacingForward(in HandFrameData frame, float minDot)
        {
            if (!frame.IsTracked)
                return false;

            Vector3 delta = frame.PalmWorldPos - frame.HeadWorldPos;
            Vector3 headToHand = delta.sqrMagnitude > 1e-6f ? delta.normalized : frame.HeadForward;
            float dot = Mathf.Max(
                Vector3.Dot(frame.PalmNormalWorld, frame.HeadForward),
                Vector3.Dot(frame.PalmNormalWorld, headToHand));

            return dot >= minDot;
        }

        public static bool IsLookingAtHand(in HandFrameData frame, GameConfigData config, float maxAngleDeg, float maxDistance)
        {
            return frame.IsTracked &&
                   frame.GazeAngleDeg <= maxAngleDeg &&
                   frame.HeadDistance >= config.HandMinDistance &&
                   frame.HeadDistance <= maxDistance &&
                   frame.WristWorldPos.y >= frame.HeadWorldPos.y + config.HandMinHeightFromHead;
        }

        public static bool IsHandSteady(in HandFrameData frame, float maxSpeedMetersPerSec)
        {
            return frame.IsTracked && frame.WristSpeedMetersPerSec <= maxSpeedMetersPerSec;
        }

        public static float ComputeSignedWristRollDegrees(in HandFrameData frame)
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
    }
}
