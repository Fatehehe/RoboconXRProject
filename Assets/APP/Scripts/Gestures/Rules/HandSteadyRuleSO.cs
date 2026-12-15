using UnityEngine;

namespace RoboconXR.Gestures.Rules
{
    /// <summary>
    /// Evaluates true when the wrist is held steady below a linear velocity threshold,
    /// filtering out fast punches or arm swings.
    /// </summary>
    [CreateAssetMenu(fileName = "HandSteadyRule", menuName = "RoboconXR/Gestures/Hand Steady")]
    public sealed class HandSteadyRuleSO : HandGestureRuleSO
    {
        [Header("Stability")]
        [SerializeField, Min(0.02f)]
        [Tooltip("Maximum wrist speed (m/s) considered steady.")]
        private float _maxSpeedMetersPerSec = 0.25f;

        public override bool Evaluate(in HandFrameData frame)
        {
            return frame.IsTracked && frame.WristSpeedMetersPerSec <= _maxSpeedMetersPerSec;
        }
    }
}
