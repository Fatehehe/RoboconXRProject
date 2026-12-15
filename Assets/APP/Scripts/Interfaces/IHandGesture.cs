using RoboconXR.Core;
using RoboconXR.Enums;
using RoboconXR.Gameplay;

namespace RoboconXR.Interfaces
{
    /// <summary>
    /// Contract for reusable pure-C# hand gesture detectors registered in VContainer.
    /// </summary>
    public interface IHandGesture
    {
        HandGestureType GestureType { get; }
        bool Evaluate(in HandFrameData frame, GameConfigData config);
    }
}
