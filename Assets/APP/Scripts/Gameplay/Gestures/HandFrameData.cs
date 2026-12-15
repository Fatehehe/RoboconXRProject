using RoboconXR.Enums;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace RoboconXR.Gameplay
{
    /// <summary>
    /// Immutable per-frame snapshot of a tracked hand's poses, finger curls,
    /// wrist velocity, and player head/gaze alignment.
    /// </summary>
    public readonly struct HandFrameData
    {
        public readonly bool IsTracked;
        public readonly HandTrackingSource Source;
        public readonly Handedness Handedness;
        public readonly Vector3 WristWorldPos;
        public readonly Quaternion WristWorldRot;
        public readonly Vector3 PalmWorldPos;
        public readonly Vector3 PalmNormalWorld;
        public readonly Vector3 FingersForwardWorld;
        public readonly float IndexCurl01;
        public readonly float MiddleCurl01;
        public readonly float RingCurl01;
        public readonly float LittleCurl01;
        public readonly float FourFingerCurlAvg01;
        public readonly float IndexPinch01;
        public readonly float WristSpeedMetersPerSec;
        public readonly Vector3 HeadWorldPos;
        public readonly Vector3 HeadForward;
        public readonly Vector3 HeadUp;
        public readonly float GazeAngleDeg;
        public readonly float HeadDistance;

        public HandFrameData(
            bool isTracked,
            HandTrackingSource source,
            Handedness handedness,
            Vector3 wristWorldPos,
            Quaternion wristWorldRot,
            Vector3 palmWorldPos,
            Vector3 palmNormalWorld,
            Vector3 fingersForwardWorld,
            float indexCurl01,
            float middleCurl01,
            float ringCurl01,
            float littleCurl01,
            float indexPinch01,
            float wristSpeedMetersPerSec,
            Vector3 headWorldPos,
            Vector3 headForward,
            Vector3 headUp,
            float gazeAngleDeg,
            float headDistance)
        {
            IsTracked = isTracked;
            Source = source;
            Handedness = handedness;
            WristWorldPos = wristWorldPos;
            WristWorldRot = wristWorldRot;
            PalmWorldPos = palmWorldPos;
            PalmNormalWorld = palmNormalWorld;
            FingersForwardWorld = fingersForwardWorld;
            IndexCurl01 = indexCurl01;
            MiddleCurl01 = middleCurl01;
            RingCurl01 = ringCurl01;
            LittleCurl01 = littleCurl01;
            FourFingerCurlAvg01 = (indexCurl01 + middleCurl01 + ringCurl01 + littleCurl01) * 0.25f;
            IndexPinch01 = indexPinch01;
            WristSpeedMetersPerSec = wristSpeedMetersPerSec;
            HeadWorldPos = headWorldPos;
            HeadForward = headForward;
            HeadUp = headUp;
            GazeAngleDeg = gazeAngleDeg;
            HeadDistance = headDistance;
        }

        public int CountFingersAtLeast(float minCurl)
        {
            return (IndexCurl01 >= minCurl ? 1 : 0) +
                   (MiddleCurl01 >= minCurl ? 1 : 0) +
                   (RingCurl01 >= minCurl ? 1 : 0) +
                   (LittleCurl01 >= minCurl ? 1 : 0);
        }

        public int CountFingersAtMost(float maxCurl)
        {
            return (IndexCurl01 <= maxCurl ? 1 : 0) +
                   (MiddleCurl01 <= maxCurl ? 1 : 0) +
                   (RingCurl01 <= maxCurl ? 1 : 0) +
                   (LittleCurl01 <= maxCurl ? 1 : 0);
        }
    }
}
