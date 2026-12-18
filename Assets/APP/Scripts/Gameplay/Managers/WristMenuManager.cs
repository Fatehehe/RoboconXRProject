using System;
using System.Collections.Generic;
using RoboconXR.Core;
using RoboconXR.Enums;
using RoboconXR.Events;
using RoboconXR.UI;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace RoboconXR.Gameplay
{
    /// <summary>
    /// Coordinates the sequence-gated wrist circular UI lifecycle for one hand (2-option or 3-option),
    /// wrist-roll option selection, before-render wrist sync, and per-hand <see cref="WristMenuEvents"/>.
    /// </summary>
    public sealed class WristMenuManager : IDisposable
    {
        private const float ThreeOptionWedgeSpanDeg = 120f;
        private const float TwoOptionWedgeSpanDeg = 90f;
        private const float TwoOptionMaxVisualNorm = 1.35f;

        private readonly HandGestureService _gestureService;
        private readonly WristSequenceGate _sequenceGate;
        private readonly GameConfigData _gameConfig;
        private readonly WristRadialUIView _view;
        private readonly WristGestureSettings _gestureSettings;
        private readonly WristSelectionSettings _selectionSettings;
        private readonly IReadOnlyList<WristOptionData> _options;

        private WristInteractionState _state = WristInteractionState.Hidden;
        private int _selectedIndex = 1;
        private WristMenuOptionId _lastConfirmedOption = WristMenuOptionId.None;
        private int _lastProcessedFrame = -1;

        private float _dwellTimer;
        private float _armBreakTimer;
        private float _openElapsed;
        private float _openConfirmTimer;
        private float _pinchConfirmTimer;
        private float _dismissTimer;
        private float _confirmDisplayTimer;

        private float _prevRawRollDeg;
        private float _accumulatedRollDeg;
        private bool _pinchArmed;
        private bool _showingPrimedHint;
        private bool _initialized;

        public Handedness MonitoredHand => _gestureSettings.Handedness;
        public WristMenuOptionId PreferredInitialOptionOverride { get; set; } = WristMenuOptionId.None;
        public WristInteractionState CurrentState => _state;
        public WristMenuOptionId SelectedOption => GetOptionIdAt(_selectedIndex);
        public WristMenuOptionId LastConfirmedOption => _lastConfirmedOption;
        public int SelectedOptionIndex => _selectedIndex;
        public float DwellProgress => _selectionSettings.DwellDurationSeconds > 0f
            ? Mathf.Clamp01(_dwellTimer / _selectionSettings.DwellDurationSeconds)
            : 0f;
        public float CurrentTwistDegrees => _accumulatedRollDeg;
        public IReadOnlyList<WristOptionData> Options => _options;

        public WristMenuManager(
            HandGestureService gestureService,
            WristSequenceGate sequenceGate,
            GameConfigData gameConfig,
            WristMenuConfigData menuConfig,
            WristRadialUIView view)
        {
            _gestureService = gestureService;
            _sequenceGate = sequenceGate;
            _gameConfig = gameConfig != null ? gameConfig : GameConfigData.CreateRuntimeDefault();
            _view = view;

            WristMenuConfigData effectiveConfig = menuConfig != null ? menuConfig : WristMenuConfigData.CreateRuntimeDefault();
            _gestureSettings = effectiveConfig.Gesture;
            _selectionSettings = effectiveConfig.Selection;
            _options = effectiveConfig.Options;
        }

        public void Initialize()
        {
            _initialized = true;
            ResetToHidden(immediate: true, notify: false, startGateCooldown: false);

            if (_selectionSettings.UpdateBeforeRender)
                Application.onBeforeRender += HandleBeforeRender;
        }

        public void Tick()
        {
            if (!_initialized)
                return;

            Step(Time.deltaTime, isBeforeRender: false);
        }

        public void Dispose()
        {
            Application.onBeforeRender -= HandleBeforeRender;
            _initialized = false;
            ResetToHidden(immediate: true, notify: false, startGateCooldown: false);
        }

        public void Dismiss()
        {
            if (_state == WristInteractionState.Hidden && !_showingPrimedHint)
                return;

            bool wasOpen = _state == WristInteractionState.Open;
            ResetToHidden(immediate: false, notify: true, startGateCooldown: true);
            if (wasOpen)
                WristMenuEvents.TriggerMenuDismissed(_gestureSettings.Handedness);
        }

        [BeforeRenderOrder(550)]
        private void HandleBeforeRender()
        {
            if (!_initialized || !_selectionSettings.UpdateBeforeRender)
                return;

            Step(Time.deltaTime, isBeforeRender: true);
        }

        private void Step(float deltaTime, bool isBeforeRender)
        {
            if (_gestureService == null || _sequenceGate == null || _view == null || _options.Count == 0)
                return;

            bool advanceState = !isBeforeRender || _lastProcessedFrame != Time.frameCount;
            if (advanceState)
                _lastProcessedFrame = Time.frameCount;

            bool allowGateProgress = advanceState && (_state == WristInteractionState.Hidden || _state == WristInteractionState.Arming);
            HandFrameData frame = _gestureService.RefreshFrame(
                _gestureSettings.Handedness,
                deltaTime,
                updateVelocity: allowGateProgress,
                allowFallback: _gestureSettings.UseFallbackWhenSubsystemUnavailable);

            if (allowGateProgress)
            {
                bool primerHeld = _gestureService.EvaluateGestureImmediate(in frame, HandGestureType.OpenPalmForward);
                bool targetHeld = _gestureService.EvaluateGestureImmediate(in frame, HandGestureType.CurlFistForward);
                _sequenceGate.Tick(_gestureSettings.Handedness, frame.IsTracked, primerHeld, targetHeld, deltaTime);
            }

            if (advanceState)
                AdvanceStateMachine(in frame, Mathf.Max(0f, deltaTime));

            bool shouldRenderPlacement = (_state != WristInteractionState.Hidden || _showingPrimedHint) && frame.IsTracked;
            if (shouldRenderPlacement)
                _view.UpdatePlacement(in frame, deltaTime, allowSmoothing: advanceState);
        }

        private void AdvanceStateMachine(in HandFrameData frame, float dt)
        {
            switch (_state)
            {
                case WristInteractionState.Hidden:
                    UpdateHiddenState(in frame, dt);
                    break;

                case WristInteractionState.Arming:
                    UpdateArmingState(in frame, dt);
                    break;

                case WristInteractionState.Open:
                    UpdateOpenState(in frame, dt);
                    break;

                case WristInteractionState.ConfirmedCooldown:
                    _confirmDisplayTimer += dt;
                    if (_confirmDisplayTimer >= _selectionSettings.ConfirmDisplaySeconds)
                        ResetToHidden(immediate: false, notify: true, startGateCooldown: false);
                    break;
            }
        }

        private void UpdateHiddenState(in HandFrameData frame, float dt)
        {
            if (_sequenceGate.IsActive)
            {
                _showingPrimedHint = false;
                SetState(WristInteractionState.Arming);
                _dwellTimer = 0f;
                _armBreakTimer = 0f;
                _view.UpdatePlacement(in frame, dt, allowSmoothing: false);
                _view.ShowArmingProgress(0f);
                return;
            }

            if (_sequenceGate.IsPrimed)
            {
                if (!_showingPrimedHint)
                {
                    _showingPrimedHint = true;
                    _view.UpdatePlacement(in frame, dt, allowSmoothing: false);
                    _view.ShowPrimedHint();
                }
            }
            else if (_showingPrimedHint)
            {
                _showingPrimedHint = false;
                _view.ShowHidden();
            }
        }

        private void UpdateArmingState(in HandFrameData frame, float dt)
        {
            if (_sequenceGate.IsActive)
            {
                _armBreakTimer = 0f;
                _dwellTimer += dt;
            }
            else
            {
                _armBreakTimer += dt;
                _dwellTimer = Mathf.Max(0f, _dwellTimer - dt * 2.5f);
            }

            if (_armBreakTimer > _selectionSettings.ArmBreakGraceSeconds || (_dwellTimer <= 0f && !_sequenceGate.IsActive))
            {
                ResetToHidden(immediate: false, notify: true, startGateCooldown: false);
                return;
            }

            float dwell = _selectionSettings.DwellDurationSeconds;
            float progress = dwell > 0f ? Mathf.Clamp01(_dwellTimer / dwell) : 1f;
            _view.ShowArmingProgress(progress);

            if (progress >= 1f)
                EnterOpenState(in frame);
        }

        private void EnterOpenState(in HandFrameData frame)
        {
            SetState(WristInteractionState.Open);

            WristMenuOptionId initialId = PreferredInitialOptionOverride != WristMenuOptionId.None
                ? PreferredInitialOptionOverride
                : _selectionSettings.InitialOption;
            _selectedIndex = ResolveOptionIndex(initialId);

            _openElapsed = 0f;
            _openConfirmTimer = 0f;
            _pinchConfirmTimer = 0f;
            _dismissTimer = 0f;

            _prevRawRollDeg = HandGestureMath.ComputeSignedWristRollDegrees(in frame);
            _accumulatedRollDeg = MapOptionIndexToBaselineRoll(_selectedIndex);
            _pinchArmed = !IsPinchConfirming(in frame);

            float needleDeg = MapRollToNeedleDegrees(_accumulatedRollDeg);
            _view.UpdatePlacement(in frame, 0f, allowSmoothing: false);
            _view.ShowOpen(_options, _selectedIndex, needleDeg);

            WristMenuEvents.TriggerMenuOpened(_gestureSettings.Handedness);
            WristMenuEvents.TriggerOptionHighlighted(_gestureSettings.Handedness, _options[_selectedIndex].OptionId);
        }

        private void UpdateOpenState(in HandFrameData frame, float dt)
        {
            _openElapsed += dt;

            bool shouldDismiss =
                !frame.IsTracked ||
                frame.GazeAngleDeg > _gestureSettings.GazeExitMaxAngleDeg ||
                frame.WristWorldPos.y < frame.HeadWorldPos.y + _gestureSettings.MinHandHeightFromHead ||
                frame.HeadDistance > _gestureSettings.MaxHandDistance;

            if (shouldDismiss)
            {
                _dismissTimer += dt;
                if (_dismissTimer >= _selectionSettings.DismissGraceSeconds)
                {
                    ResetToHidden(immediate: false, notify: true, startGateCooldown: true);
                    WristMenuEvents.TriggerMenuDismissed(_gestureSettings.Handedness);
                    return;
                }
            }
            else
            {
                _dismissTimer = 0f;
            }

            if (frame.IsTracked)
            {
                float rawRoll = HandGestureMath.ComputeSignedWristRollDegrees(in frame);
                float deltaRoll = Mathf.DeltaAngle(_prevRawRollDeg, rawRoll);
                _prevRawRollDeg = rawRoll;
                _accumulatedRollDeg = Mathf.Clamp(
                    _accumulatedRollDeg + deltaRoll,
                    -_selectionSettings.MaxVisualRollDeg,
                    _selectionSettings.MaxVisualRollDeg);

                int nextIndex = EvaluateOptionFromRoll(_accumulatedRollDeg, _selectedIndex);
                if (nextIndex != _selectedIndex)
                {
                    _selectedIndex = nextIndex;
                    WristMenuEvents.TriggerOptionHighlighted(_gestureSettings.Handedness, _options[_selectedIndex].OptionId);
                }

                float needleDeg = MapRollToNeedleDegrees(_accumulatedRollDeg);
                _view.UpdateOpenSelection(_options, _selectedIndex, needleDeg, dt);
            }

            if (_openElapsed < _selectionSettings.ConfirmArmDelaySeconds || shouldDismiss)
                return;

            bool isPinching = IsPinchConfirming(in frame);
            bool isOpenHand = IsOpenHandConfirming(in frame);

            if (!isPinching)
                _pinchArmed = true;

            _openConfirmTimer = isOpenHand ? _openConfirmTimer + dt : 0f;
            _pinchConfirmTimer = (_pinchArmed && isPinching) ? _pinchConfirmTimer + dt : 0f;

            if (_openConfirmTimer >= _selectionSettings.ConfirmHoldSeconds)
                ConfirmCurrentOption(in frame, WristConfirmTrigger.OpenHand);
            else if (_pinchConfirmTimer >= _selectionSettings.ConfirmHoldSeconds)
                ConfirmCurrentOption(in frame, WristConfirmTrigger.Pinch);
        }

        private void ConfirmCurrentOption(in HandFrameData frame, WristConfirmTrigger trigger)
        {
            SetState(WristInteractionState.ConfirmedCooldown);
            _confirmDisplayTimer = 0f;

            WristOptionData chosen = _options[_selectedIndex];
            _lastConfirmedOption = chosen.OptionId;
            _view.PlayConfirmFeedback(_options, _selectedIndex);

            bool requirePrimerRelease = IsOpenHandConfirming(in frame);
            _sequenceGate.Reset(_gestureSettings.Handedness, startCooldown: true, requirePrimerRelease);

            WristMenuEvents.TriggerOptionConfirmed(_gestureSettings.Handedness, chosen, trigger);
        }

        private bool IsOpenHandConfirming(in HandFrameData frame) =>
            frame.IsTracked && frame.FourFingerCurlAvg01 <= _gameConfig.OpenConfirmMaxAverageCurl;

        private bool IsPinchConfirming(in HandFrameData frame) =>
            frame.IsTracked && frame.IndexPinch01 >= _gameConfig.PinchMinStrength;

        private bool IsTwoOptionLayout => _options.Count == 2;

        private int EvaluateOptionFromRoll(float rollDeg, int currentIndex)
        {
            if (_options.Count <= 1)
                return 0;

            if (IsTwoOptionLayout)
            {
                float crossThreshold = Mathf.Max(3f, _selectionSettings.SwitchHysteresisDeg);
                if (currentIndex <= 0)
                    return rollDeg >= crossThreshold ? 1 : 0;

                return rollDeg <= -crossThreshold ? 0 : 1;
            }

            float enterThreshold = _selectionSettings.SwitchRollAngleDeg;
            float exitThreshold = Mathf.Max(2f, enterThreshold - _selectionSettings.SwitchHysteresisDeg);

            if (currentIndex == 1)
            {
                if (rollDeg <= -enterThreshold) return 0;
                if (rollDeg >= enterThreshold) return 2;
                return 1;
            }

            if (currentIndex == 0)
            {
                if (rollDeg >= enterThreshold) return 2;
                if (rollDeg >= -exitThreshold) return 1;
                return 0;
            }

            if (rollDeg <= -enterThreshold) return 0;
            if (rollDeg <= exitThreshold) return 1;
            return 2;
        }

        private float MapOptionIndexToBaselineRoll(int optionIndex)
        {
            if (IsTwoOptionLayout)
            {
                float twoWayBaseline = Mathf.Max(6f, _selectionSettings.SwitchRollAngleDeg);
                return optionIndex <= 0 ? -twoWayBaseline : twoWayBaseline;
            }

            float offset = _selectionSettings.SwitchRollAngleDeg + _selectionSettings.SwitchHysteresisDeg;
            return optionIndex switch
            {
                0 => -offset,
                2 => offset,
                _ => 0f
            };
        }

        private float MapRollToNeedleDegrees(float rollDeg)
        {
            if (IsTwoOptionLayout)
            {
                float refRoll = Mathf.Max(6f, _selectionSettings.SwitchRollAngleDeg);
                float normTwo = Mathf.Clamp(rollDeg / refRoll, -TwoOptionMaxVisualNorm, TwoOptionMaxVisualNorm);
                return normTwo * TwoOptionWedgeSpanDeg;
            }

            float maxRoll = _selectionSettings.MaxVisualRollDeg;
            float norm = maxRoll > 1e-3f ? Mathf.Clamp(rollDeg / maxRoll, -1f, 1f) : 0f;
            return norm * ThreeOptionWedgeSpanDeg;
        }

        private int ResolveOptionIndex(WristMenuOptionId optionId)
        {
            for (int i = 0; i < _options.Count; i++)
            {
                if (_options[i].OptionId == optionId)
                    return i;
            }

            if (_options.Count == 0)
                return 0;

            return IsTwoOptionLayout ? 0 : Mathf.Clamp(1, 0, _options.Count - 1);
        }

        private WristMenuOptionId GetOptionIdAt(int index)
        {
            return index >= 0 && index < _options.Count ? _options[index].OptionId : WristMenuOptionId.None;
        }

        private void SetState(WristInteractionState nextState)
        {
            if (_state == nextState)
                return;

            _state = nextState;
            WristMenuEvents.TriggerStateChanged(_gestureSettings.Handedness, nextState);
        }

        private void ResetToHidden(bool immediate, bool notify, bool startGateCooldown)
        {
            _showingPrimedHint = false;
            _dwellTimer = 0f;
            _armBreakTimer = 0f;
            _openElapsed = 0f;
            _openConfirmTimer = 0f;
            _pinchConfirmTimer = 0f;
            _dismissTimer = 0f;
            _confirmDisplayTimer = 0f;
            _accumulatedRollDeg = 0f;

            if (startGateCooldown && _sequenceGate != null)
            {
                bool requirePrimerRelease = _gestureService != null &&
                                            _gestureService.TryGetFrame(_gestureSettings.Handedness, out HandFrameData latest) &&
                                            IsOpenHandConfirming(in latest);
                _sequenceGate.Reset(_gestureSettings.Handedness, startCooldown: true, requirePrimerRelease);
            }

            if (notify)
                SetState(WristInteractionState.Hidden);
            else
                _state = WristInteractionState.Hidden;

            if (_view == null)
                return;

            if (immediate)
                _view.HideImmediate();
            else
                _view.ShowHidden();
        }
    }
}
