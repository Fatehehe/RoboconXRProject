using RoboconXR.Core;
using RoboconXR.Enums;
using RoboconXR.Interfaces;

namespace RoboconXR.Gameplay
{
    /// <summary>
    /// Detects a curled fist hand pose.
    /// </summary>
    public sealed class CurlFistGesture : IHandGesture
    {
        public HandGestureType GestureType => HandGestureType.CurlFist;

        public bool Evaluate(in HandFrameData frame, GameConfigData config)
        {
            return frame.IsTracked &&
                   frame.FourFingerCurlAvg01 >= config.CurlFistMinAverageCurl &&
                   frame.CountFingersAtLeast(config.CurlFistMinFingerCurl) >= config.CurlFistMinCurledFingers;
        }
    }
}
