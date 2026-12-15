using UnityEngine;

namespace RoboconXR.Gestures.Rules
{
    /// <summary>
    /// Evaluates true when the tracked hand is open (fingers extended below curl thresholds).
    /// </summary>
    [CreateAssetMenu(fileName = "OpenPalmGesture", menuName = "RoboconXR/Gestures/Open Palm")]
    public sealed class OpenPalmGestureRuleSO : HandGestureRuleSO
    {
        [Header("Open Palm Thresholds")]
        [SerializeField, Range(0.05f, 0.6f)]
        [Tooltip("Maximum average 4-finger curl (0..1) allowed for an open palm.")]
        private float _maxAverageCurl = 0.30f;

        [SerializeField, Range(0.05f, 0.7f)]
        [Tooltip("Maximum per-finger curl for extended fingers.")]
        private float _maxPerFingerCurl = 0.38f;

        [SerializeField, Range(1, 4)]
        [Tooltip("Minimum number of non-thumb fingers that must be extended.")]
        private int _minExtendedFingers = 3;

        public override bool Evaluate(in HandFrameData frame)
        {
            return frame.IsTracked &&
                   frame.FourFingerCurlAvg01 <= _maxAverageCurl &&
                   frame.CountFingersAtMost(_maxPerFingerCurl) >= _minExtendedFingers;
        }
    }
}
