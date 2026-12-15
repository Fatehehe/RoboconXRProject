using RoboconXR.Core;
using RoboconXR.Enums;
using RoboconXR.Interfaces;

namespace RoboconXR.Gameplay
{
    /// <summary>
    /// Detects step 2 (target) of the wrist menu sequence: curled fist facing forward while looked at.
    /// </summary>
    public sealed class CurlFistForwardGesture : IHandGesture
    {
        private readonly CurlFistGesture _curlFist = new CurlFistGesture();

        public HandGestureType GestureType => HandGestureType.CurlFistForward;

        public bool Evaluate(in HandFrameData frame, GameConfigData config)
        {
            return _curlFist.Evaluate(in frame, config) &&
                   HandGestureMath.IsPalmFacingForward(in frame, config.PalmForwardRelaxedMinDot) &&
                   HandGestureMath.IsLookingAtHand(in frame, config, config.GazeRelaxedMaxAngleDeg, config.HandRelaxedMaxDistance);
        }
    }
}
