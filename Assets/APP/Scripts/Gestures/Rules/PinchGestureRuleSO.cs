using UnityEngine;

namespace RoboconXR.Gestures.Rules
{
    /// <summary>
    /// Evaluates true when index and thumb tips are pinching together.
    /// </summary>
    [CreateAssetMenu(fileName = "PinchGesture", menuName = "RoboconXR/Gestures/Pinch")]
    public sealed class PinchGestureRuleSO : HandGestureRuleSO
    {
        [Header("Pinch Threshold")]
        [SerializeField, Range(0.4f, 0.99f)]
        [Tooltip("Minimum normalized index-to-thumb pinch strength (0..1).")]
        private float _minPinchStrength = 0.82f;

        public override bool Evaluate(in HandFrameData frame)
        {
            return frame.IsTracked && frame.IndexPinch01 >= _minPinchStrength;
        }
    }
}
