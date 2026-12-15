using RoboconXR.Core;
using RoboconXR.Enums;
using RoboconXR.Interfaces;

namespace RoboconXR.Gameplay
{
    /// <summary>
    /// Detects step 1 (primer) of the wrist menu sequence: steady open palm facing forward while looked at.
    /// </summary>
    public sealed class OpenPalmForwardGesture : IHandGesture
    {
        private readonly OpenPalmGesture _openPalm = new OpenPalmGesture();

        public HandGestureType GestureType => HandGestureType.OpenPalmForward;

        public bool Evaluate(in HandFrameData frame, GameConfigData config)
        {
            return _openPalm.Evaluate(in frame, config) &&
                   HandGestureMath.IsPalmFacingForward(in frame, config.PalmForwardMinDot) &&
                   HandGestureMath.IsLookingAtHand(in frame, config, config.GazeMaxAngleDeg, config.HandMaxDistance) &&
                   HandGestureMath.IsHandSteady(in frame, config.HandSteadyMaxSpeed);
        }
    }
}
