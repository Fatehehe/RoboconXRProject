using UnityEngine;

namespace RoboconXR.Gestures.Rules
{
    /// <summary>
    /// Evaluates true when the tracked hand's fingers are curled into a fist.
    /// </summary>
    [CreateAssetMenu(fileName = "CurlFistGesture", menuName = "RoboconXR/Gestures/Curl Fist")]
    public sealed class CurlFistGestureRuleSO : HandGestureRuleSO
    {
        [Header("Curl Fist Thresholds")]
        [SerializeField, Range(0.25f, 0.95f)]
        [Tooltip("Minimum average 4-finger curl (0..1) required for a curled fist.")]
        private float _minAverageCurl = 0.54f;

        [SerializeField, Range(0.15f, 0.90f)]
        [Tooltip("Minimum per-finger curl required for each counted curled finger.")]
        private float _minPerFingerCurl = 0.38f;

        [SerializeField, Range(1, 4)]
        [Tooltip("Minimum number of non-thumb fingers that must meet MinPerFingerCurl.")]
        private int _minCurledFingers = 3;

        public override bool Evaluate(in HandFrameData frame)
        {
            return frame.IsTracked &&
                   frame.FourFingerCurlAvg01 >= _minAverageCurl &&
                   frame.CountFingersAtLeast(_minPerFingerCurl) >= _minCurledFingers;
        }
    }
}
