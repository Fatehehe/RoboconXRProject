using RoboconXR.Core;
using RoboconXR.Enums;
using RoboconXR.Events;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace RoboconXR.Gameplay
{
    /// <summary>
    /// Simple pure-C# state machine enforcing the two-step wrist activation sequence:
    /// hold OpenPalmForward -> curl into CurlFistForward within transition window.
    /// </summary>
    public sealed class WristSequenceGate
    {
        private readonly GameConfigData _config;

        private GestureSequenceState _state = GestureSequenceState.Idle;
        private float _primerTimer;
        private float _transitionTimer;
        private float _activeGraceTimer;
        private float _cooldownTimer;
        private bool _requirePrimerRelease;

        public GestureSequenceState State => _state;
        public bool IsPrimed => _state == GestureSequenceState.Primed;
        public bool IsActive => _state == GestureSequenceState.Active;

        public WristSequenceGate(GameConfigData config)
        {
            _config = config;
        }

        public void Tick(Handedness handedness, bool isTracked, bool primerHeld, bool targetHeld, float deltaTime)
        {
            float dt = Mathf.Max(0f, deltaTime);

            if (!isTracked)
            {
                ResetInternal(handedness, startCooldown: false, requirePrimerRelease: false);
                return;
            }

            if (_cooldownTimer > 0f)
                _cooldownTimer = Mathf.Max(0f, _cooldownTimer - dt);

            if (_requirePrimerRelease && !primerHeld)
                _requirePrimerRelease = false;

            if (_cooldownTimer > 0f || _requirePrimerRelease)
            {
                SetState(handedness, GestureSequenceState.Idle);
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
                        _primerTimer = 0f;
                        if (_config.SequencePrimerHoldSeconds <= 0f)
                            EnterPrimed(handedness);
                        else
                            SetState(handedness, GestureSequenceState.Priming);
                    }
                    break;

                case GestureSequenceState.Priming:
                    if (!primerHeld)
                    {
                        SetState(handedness, GestureSequenceState.Idle);
                        _primerTimer = 0f;
                        break;
                    }

                    _primerTimer += dt;
                    if (_primerTimer >= _config.SequencePrimerHoldSeconds)
                        EnterPrimed(handedness);
                    break;

                case GestureSequenceState.Primed:
                    if (targetHeld)
                    {
                        _activeGraceTimer = 0f;
                        SetState(handedness, GestureSequenceState.Active);
                        break;
                    }

                    if (primerHeld)
                    {
                        _transitionTimer = _config.SequenceTransitionWindowSeconds;
                        break;
                    }

                    _transitionTimer -= dt;
                    if (_transitionTimer <= 0f)
                    {
                        SetState(handedness, GestureSequenceState.Idle);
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
                        if (_activeGraceTimer > _config.SequenceActiveBreakGraceSeconds)
                        {
                            SetState(handedness, GestureSequenceState.Idle);
                            _primerTimer = 0f;
                            _transitionTimer = 0f;
                            _activeGraceTimer = 0f;
                        }
                    }
                    break;
            }
        }

        public void Reset(Handedness handedness, bool startCooldown = false, bool requirePrimerRelease = false)
        {
            ResetInternal(handedness, startCooldown, requirePrimerRelease);
        }

        private void EnterPrimed(Handedness handedness)
        {
            _transitionTimer = _config.SequenceTransitionWindowSeconds;
            SetState(handedness, GestureSequenceState.Primed);
        }

        private void ResetInternal(Handedness handedness, bool startCooldown, bool requirePrimerRelease)
        {
            SetState(handedness, GestureSequenceState.Idle);
            _primerTimer = 0f;
            _transitionTimer = 0f;
            _activeGraceTimer = 0f;
            _cooldownTimer = startCooldown ? _config.SequenceCooldownSeconds : 0f;
            _requirePrimerRelease = requirePrimerRelease;
        }

        private void SetState(Handedness handedness, GestureSequenceState nextState)
        {
            if (_state == nextState)
                return;

            _state = nextState;
            GestureEvents.TriggerSequenceStateChanged(handedness, nextState);
        }
    }
}
