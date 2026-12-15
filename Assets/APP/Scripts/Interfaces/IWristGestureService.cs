using RoboconXR.Gestures;
using UnityEngine.XR.Hands;

namespace RoboconXR.Interfaces
{
    /// <summary>
    /// Evaluates the wrist UI's sequence-gated activation, confirmation triggers, gaze state, and signed wrist roll.
    /// </summary>
    public interface IWristGestureService
    {
        Handedness MonitoredHand { get; }
        GestureSequenceSnapshot SequenceSnapshot { get; }
        bool IsPrimed { get; }
        bool IsArmingGateSatisfied { get; }
        bool IsOpenHandConfirming { get; }
        bool IsPinchConfirming { get; }

        HandFrameData SampleAndTick(float deltaTime, bool allowGateProgress);
        float ComputeSignedWristRollDegrees(in HandFrameData frame);
        void ResetGate(bool startCooldown = false);
    }
}
