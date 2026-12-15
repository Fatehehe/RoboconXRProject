using UnityEngine;
using UnityEngine.XR.Hands;

namespace RoboconXR.Interfaces
{
    /// <summary>
    /// Snapshot sampled from scene fallback hand transforms when no live XRHandSubsystem is active.
    /// </summary>
    public readonly struct FallbackHandPoseSample
    {
        public readonly bool IsAvailable;
        public readonly Vector3 WristWorldPos;
        public readonly Quaternion WristWorldRot;
        public readonly Vector3 PalmWorldPos;
        public readonly Vector3 PalmNormalWorld;
        public readonly Vector3 FingersForwardWorld;
        public readonly float IndexCurl;
        public readonly float MiddleCurl;
        public readonly float RingCurl;
        public readonly float LittleCurl;
        public readonly float IndexPinch;

        public FallbackHandPoseSample(
            bool isAvailable,
            Vector3 wristWorldPos,
            Quaternion wristWorldRot,
            Vector3 palmWorldPos,
            Vector3 palmNormalWorld,
            Vector3 fingersForwardWorld,
            float indexCurl,
            float middleCurl,
            float ringCurl,
            float littleCurl,
            float indexPinch)
        {
            IsAvailable = isAvailable;
            WristWorldPos = wristWorldPos;
            WristWorldRot = wristWorldRot;
            PalmWorldPos = palmWorldPos;
            PalmNormalWorld = palmNormalWorld;
            FingersForwardWorld = fingersForwardWorld;
            IndexCurl = indexCurl;
            MiddleCurl = middleCurl;
            RingCurl = ringCurl;
            LittleCurl = littleCurl;
            IndexPinch = indexPinch;
        }
    }

    /// <summary>
    /// Provides Editor/simulation fallback hand joint poses from scene Transforms.
    /// </summary>
    public interface IHandFallbackProvider
    {
        bool TrySampleHand(Handedness handedness, out FallbackHandPoseSample sample);
    }
}
