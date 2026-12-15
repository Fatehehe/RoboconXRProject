using UnityEngine;

namespace RoboconXR.Gestures.Rules
{
    /// <summary>
    /// Evaluates true when the palm normal faces the configured anatomical or world direction.
    /// </summary>
    [CreateAssetMenu(fileName = "PalmDirectionRule", menuName = "RoboconXR/Gestures/Palm Direction")]
    public sealed class PalmDirectionRuleSO : HandGestureRuleSO
    {
        [Header("Palm Orientation")]
        [SerializeField]
        private PalmFacingDirection _direction = PalmFacingDirection.Forward;

        [SerializeField, Range(-0.5f, 0.95f)]
        [Tooltip("Minimum dot product between palm normal and the reference direction.")]
        private float _minDot = 0.35f;

        public override bool Evaluate(in HandFrameData frame)
        {
            if (!frame.IsTracked)
                return false;

            float dot = _direction switch
            {
                PalmFacingDirection.Forward => Mathf.Max(
                    Vector3.Dot(frame.PalmNormalWorld, frame.HeadForward),
                    Vector3.Dot(frame.PalmNormalWorld, GetHeadToHandDir(in frame))),
                PalmFacingDirection.TowardViewer => Vector3.Dot(frame.PalmNormalWorld, -GetHeadToHandDir(in frame)),
                PalmFacingDirection.Up => Vector3.Dot(frame.PalmNormalWorld, Vector3.up),
                PalmFacingDirection.Down => Vector3.Dot(frame.PalmNormalWorld, Vector3.down),
                _ => 0f
            };

            return dot >= _minDot;
        }

        private static Vector3 GetHeadToHandDir(in HandFrameData frame)
        {
            Vector3 delta = frame.PalmWorldPos - frame.HeadWorldPos;
            return delta.sqrMagnitude > 1e-6f ? delta.normalized : frame.HeadForward;
        }
    }
}
