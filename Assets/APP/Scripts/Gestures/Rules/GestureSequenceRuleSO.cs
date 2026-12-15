using UnityEngine;

namespace RoboconXR.Gestures.Rules
{
    /// <summary>
    /// Defines a two-step sequence gate: holding <see cref="PrimerRule"/> primes the gate,
    /// and transitioning into <see cref="TargetRule"/> within the transition window unlocks it.
    /// </summary>
    [CreateAssetMenu(fileName = "GestureSequenceRule", menuName = "RoboconXR/Gestures/Sequence Gate")]
    public sealed class GestureSequenceRuleSO : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private HandGestureId _sequenceId = HandGestureId.OpenToFistWristSequence;
        [SerializeField] private string _sequenceName = "OpenPalmToCurlFist";

        [Header("Sequence Steps")]
        [SerializeField]
        [Tooltip("Initial pose that primes the sequence (e.g. Open Palm Facing Forward + Gaze).")]
        private HandGestureRuleSO _primerRule;

        [SerializeField]
        [Tooltip("Target pose transitioned into after priming (e.g. Curl Fist Facing Forward + Gaze).")]
        private HandGestureRuleSO _targetRule;

        [Header("Timing")]
        [SerializeField, Min(0f)]
        [Tooltip("Minimum time the primer pose must be held before the gate primes.")]
        private float _primerHoldSeconds = 0.15f;

        [SerializeField, Min(0.2f)]
        [Tooltip("Time window (seconds) after leaving primer pose to enter the target pose.")]
        private float _transitionWindowSeconds = 1.40f;

        [SerializeField, Min(0f)]
        [Tooltip("Grace period while active target pose experiences brief tracking jitter.")]
        private float _activeBreakGraceSeconds = 0.22f;

        [SerializeField, Min(0f)]
        [Tooltip("Cooldown after resetting before the sequence can begin priming again.")]
        private float _cooldownSeconds = 0.65f;

        public HandGestureId SequenceId => _sequenceId;
        public string SequenceName => string.IsNullOrWhiteSpace(_sequenceName) ? name : _sequenceName;
        public HandGestureRuleSO PrimerRule => _primerRule;
        public HandGestureRuleSO TargetRule => _targetRule;
        public float PrimerHoldSeconds => _primerHoldSeconds;
        public float TransitionWindowSeconds => _transitionWindowSeconds;
        public float ActiveBreakGraceSeconds => _activeBreakGraceSeconds;
        public float CooldownSeconds => _cooldownSeconds;
    }
}
