using UnityEngine;

namespace RoboconXR.Gestures.Rules
{
    /// <summary>
    /// Evaluates true when the player is looking toward the tracked hand inside a personal inspection zone.
    /// </summary>
    [CreateAssetMenu(fileName = "GazeAtHandRule", menuName = "RoboconXR/Gestures/Gaze At Hand")]
    public sealed class GazeAtHandRuleSO : HandGestureRuleSO
    {
        [Header("Gaze & Inspection Zone")]
        [SerializeField, Range(5f, 65f)]
        [Tooltip("Maximum angle (degrees) between head forward and wrist direction.")]
        private float _maxGazeAngleDeg = 28f;

        [SerializeField, Min(0.05f)]
        [Tooltip("Minimum distance (meters) from eyes to hand.")]
        private float _minDistance = 0.16f;

        [SerializeField, Min(0.2f)]
        [Tooltip("Maximum distance (meters) from eyes to hand.")]
        private float _maxDistance = 0.65f;

        [SerializeField]
        [Tooltip("Minimum Y offset relative to head position (filters resting hands below chest).")]
        private float _minHeightFromHead = -0.52f;

        public float MaxGazeAngleDeg => _maxGazeAngleDeg;
        public float MaxDistance => _maxDistance;
        public float MinHeightFromHead => _minHeightFromHead;

        public override bool Evaluate(in HandFrameData frame)
        {
            return frame.IsTracked &&
                   frame.GazeAngleDeg <= _maxGazeAngleDeg &&
                   frame.HeadDistance >= _minDistance &&
                   frame.HeadDistance <= _maxDistance &&
                   frame.WristWorldPos.y >= frame.HeadWorldPos.y + _minHeightFromHead;
        }
    }
}
