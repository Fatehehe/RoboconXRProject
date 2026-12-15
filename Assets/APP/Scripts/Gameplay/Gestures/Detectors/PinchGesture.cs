using RoboconXR.Core;
using RoboconXR.Enums;
using RoboconXR.Interfaces;

namespace RoboconXR.Gameplay
{
    /// <summary>
    /// Detects an index-to-thumb pinch gesture.
    /// </summary>
    public sealed class PinchGesture : IHandGesture
    {
        public HandGestureType GestureType => HandGestureType.Pinch;

        public bool Evaluate(in HandFrameData frame, GameConfigData config)
        {
            return frame.IsTracked && frame.IndexPinch01 >= config.PinchMinStrength;
        }
    }
}
