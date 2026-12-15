using RoboconXR.Gestures.Rules;
using RoboconXR.Interfaces;
using UnityEngine;

namespace RoboconXR.Gestures
{
    /// <summary>
    /// Pure C# state machine executing a two-step sequence gate (<see cref="Primer"/> -> <see cref="Target"/>).
    /// Prevents accidental activation when the target pose (such as a fist) occurs on its own.
    /// </summary>
    public sealed class GestureSequenceTracker : IStatefulHandGesture
    {
        private readonly IHandGesture _primerRule;
        private readonly IHandGesture _targetRule;
        private readonly float _primerHoldSeconds;
        private readonly float _transitionWindowSeconds;
        private readonly float _activeBreakGraceSeconds;
        private readonly float _cooldownSeconds;

        private GestureSequenceState _state = GestureSequenceState.Idle;
        private float _primerTimer;
        private float _transitionTimer;
        private float _activeGraceTimer;
        private float _cooldownTimer;
        private bool _requirePrimerRelease;

        public HandGestureId GestureId { get; }
        public string GestureName { get; }

        public bool IsActive => _state == GestureSequenceState.Active;

        public GestureSequenceSnapshot CurrentSnapshot => new GestureSequenceSnapshot(
            _state,
            _primerHoldSeconds > 0f ? Mathf.Clamp01(_primerTimer / _primerHoldSeconds) : (_state >= GestureSequenceState.Primed ? 1f : 0f),
            _transitionWindowSeconds > 0f ? Mathf.Clamp01(_transitionTimer / _transitionWindowSeconds) : 0f);

        public GestureSequenceTracker(GestureSequenceRuleSO rule)
        {
            GestureId = rule != null ? rule.SequenceId : HandGestureId.OpenToFistWristSequence;
            GestureName = rule != null ? rule.SequenceName : "GestureSequence";
            _primerRule = rule != null ? rule.PrimerRule : null;
            _targetRule = rule != null ? rule.TargetRule : null;
            _primerHoldSeconds = rule != null ? rule.PrimerHoldSeconds : 0.15f;
            _transitionWindowSeconds = rule != null ? rule.TransitionWindowSeconds : 1.40f;
            _activeBreakGraceSeconds = rule != null ? rule.ActiveBreakGraceSeconds : 0.22f;
            _cooldownSeconds = rule != null ? rule.CooldownSeconds : 0.65f;
        }

        public GestureSequenceTracker(
            HandGestureId gestureId,
            string gestureName,
            IHandGesture primerRule,
            IHandGesture targetRule,
            float primerHoldSeconds = 0.15f,
            float transitionWindowSeconds = 1.40f,
            float activeBreakGraceSeconds = 0.22f,
            float cooldownSeconds = 0.65f)
        {
            GestureId = gestureId;
            GestureName = gestureName;
            _primerRule = primerRule;
            _targetRule = targetRule;
            _primerHoldSeconds = Mathf.Max(0f, primerHoldSeconds);
            _transitionWindowSeconds = Mathf.Max(0.1f, transitionWindowSeconds);
            _activeBreakGraceSeconds = Mathf.Max(0f, activeBreakGraceSeconds);
            _cooldownSeconds = Mathf.Max(0f, cooldownSeconds);
        }

        public void Tick(in HandFrameData frame, float deltaTime)
        {
            float dt = Mathf.Max(0f, deltaTime);

            if (!frame.IsTracked || _primerRule == null || _targetRule == null)
            {
                ResetInternal(startCooldown: false, requirePrimerRelease: false);
                return;
            }

            bool primerHeld = _primerRule.Evaluate(in frame);
            bool targetHeld = _targetRule.Evaluate(in frame);

            if (_cooldownTimer > 0f)
                _cooldownTimer = Mathf.Max(0f, _cooldownTimer - dt);

            if (_requirePrimerRelease && !primerHeld)
                _requirePrimerRelease = false;

            if (_cooldownTimer > 0f || _requirePrimerRelease)
            {
                _state = GestureSequenceState.Idle;
                _primerTimer = 0f;
                _transitionTimer = 0f;
                _activeGraceTimer = 0f;
                return;
            }

            switch (_state)
            {
                case GestureSequenceState.Idle:
                    if (primerHeld)
                    {
                        _state = GestureSequenceState.Priming;
                        _primerTimer = 0f;
                        if (_primerHoldSeconds <= 0f)
                            EnterPrimed();
                    }
                    break;

                case GestureSequenceState.Priming:
                    if (!primerHeld)
                    {
                        _state = GestureSequenceState.Idle;
                        _primerTimer = 0f;
                        break;
                    }

                    _primerTimer += dt;
                    if (_primerTimer >= _primerHoldSeconds)
                        EnterPrimed();
                    break;

                case GestureSequenceState.Primed:
                    if (targetHeld)
                    {
                        _state = GestureSequenceState.Active;
                        _activeGraceTimer = 0f;
                        break;
                    }

                    if (primerHeld)
                    {
                        _transitionTimer = _transitionWindowSeconds;
                        break;
                    }

                    _transitionTimer -= dt;
                    if (_transitionTimer <= 0f)
                    {
                        _state = GestureSequenceState.Idle;
                        _primerTimer = 0f;
                        _transitionTimer = 0f;
                    }
                    break;

                case GestureSequenceState.Active:
                    if (targetHeld)
                    {
                        _activeGraceTimer = 0f;
                    }
                    else
                    {
                        _activeGraceTimer += dt;
                        if (_activeGraceTimer > _activeBreakGraceSeconds)
                        {
                            _state = GestureSequenceState.Idle;
                            _primerTimer = 0f;
                            _transitionTimer = 0f;
                            _activeGraceTimer = 0f;
                        }
                    }
                    break;
            }
        }

        public void Reset() => ResetInternal(startCooldown: false, requirePrimerRelease: false);

        public void Reset(bool startCooldown, bool requirePrimerRelease = false) =>
            ResetInternal(startCooldown, requirePrimerRelease);

        private void EnterPrimed()
        {
            _state = GestureSequenceState.Primed;
            _transitionTimer = _transitionWindowSeconds;
        }

        private void ResetInternal(bool startCooldown, bool requirePrimerRelease)
        {
            _state = GestureSequenceState.Idle;
            _primerTimer = 0f;
            _transitionTimer = 0f;
            _activeGraceTimer = 0f;
            _cooldownTimer = startCooldown ? _cooldownSeconds : 0f;
            _requirePrimerRelease = requirePrimerRelease;
        }
    }
}
