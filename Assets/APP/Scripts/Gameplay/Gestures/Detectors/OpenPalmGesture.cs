using RoboconXR.Core;
using RoboconXR.Enums;
using RoboconXR.Interfaces;

namespace RoboconXR.Gameplay
{
    /// <summary>
    /// Detects an open palm (extended fingers below curl thresholds).
    /// </summary>
    public sealed class OpenPalmGesture : IHandGesture
    {
        public HandGestureType GestureType => HandGestureType.OpenPalm;

        public bool Evaluate(in HandFrameData frame, GameConfigData config)
        {
            return frame.IsTracked &&
                   frame.FourFingerCurlAvg01 <= config.OpenPalmMaxAverageCurl &&
                   frame.CountFingersAtMost(config.OpenPalmMaxFingerCurl) >= config.OpenPalmMinExtendedFingers;
        }
    }
}
