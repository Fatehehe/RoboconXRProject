using System;
using RoboconXR.Gestures;
using UnityEngine.XR.Hands;

namespace RoboconXR.Interfaces
{
    /// <summary>
    /// Central VContainer service sampling tracked hand frames once per tick and evaluating
    /// registered reusable gestures and gesture sequences for both hands.
    /// </summary>
    public interface IGestureService
    {
        event Action<HandGestureChangedEvent> GestureChanged;

        void RegisterRule(IHandGesture rule);
        void UnregisterRule(IHandGesture rule);

        bool TryGetFrame(Handedness handedness, out HandFrameData frame);
        bool IsGestureActive(Handedness handedness, HandGestureId gestureId);
        bool IsGestureActive(Handedness handedness, IHandGesture rule);
        float ComputeSignedWristRollDegrees(in HandFrameData frame);
    }
}
