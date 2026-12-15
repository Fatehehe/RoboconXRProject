using System;
using System.Collections.Generic;
using RoboconXR.Gestures;
using RoboconXR.Interfaces;
using RoboconXR.WristUI;
using UnityEngine;
using VContainer.Unity;

namespace RoboconXR.Services
{
    /// <summary>
    /// Pure C# VContainer manager orchestrating the sequence-gated wrist circular UI lifecycle,
    /// wrist-roll option switching, before-render wrist sync, and decoupled selection events.
    /// </summary>
    public sealed class WristRadialMenuManager : IWristMenuService, IInitializable, ITickable, IDisposable
    {
        private const int ExpectedOptionCount = 3;
        private const float WedgeAngleSpanDeg = 120f;

        private readonly IWristGestureService _gestureService;
        private readonly IWristMenuView _view;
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

        public WristInteractionState CurrentState => _state;
        public WristMenuOptionId SelectedOption => GetOptionIdAt(_selectedIndex);
        public WristMenuOptionId LastConfirmedOption => _lastConfirmedOption;
        public int SelectedOptionIndex => _selectedIndex;
        public float DwellProgress => _selectionSettings.DwellDurationSeconds > 0f
            ? Mathf.Clamp01(_dwellTimer / _selectionSettings.DwellDurationSeconds)
            : 0f;
        public float CurrentTwistDegrees => _accumulatedRollDeg;
        public IReadOnlyList<WristOptionData> Options => _options;

        public event Action<WristStateChangedEvent> StateChanged;
        public event Action MenuOpened;
        public event Action MenuDismissed;
        public event Action<WristOptionHighlightedEvent> OptionHighlighted;
        public event Action<WristOptionConfirmedEvent> OptionConfirmed;

        public WristRadialMenuManager(
            IWristGestureService gestureService,
            IWristMenuView view,
            WristMenuConfigSO config)
        {
            _gestureService = gestureService;
            _view = view;

            WristMenuConfigSO effectiveConfig = config != null ? config : WristMenuConfigSO.CreateRuntimeDefault();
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

        public bool TryGetOption(WristMenuOptionId optionId, out WristOptionData option)
        {
            for (int i = 0; i < _options.Count; i++)
            {
                if (_options[i].OptionId == optionId)
                {
                    option = _options[i];
                    return true;
                }
            }

            option = null;
            return false;
        }

        public void Dismiss()
        {
            if (_state == WristInteractionState.Hidden && !_showingPrimedHint)
                return;

            bool wasOpen = _state == WristInteractionState.Open;
            ResetToHidden(immediate: false, notify: true, startGateCooldown: true);
            if (wasOpen)
                MenuDismissed?.Invoke();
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
            if (_gestureService == null || _view == null || _options.Count == 0)
                return;

            bool advanceState = !isBeforeRender || _lastProcessedFrame != Time.frameCount;
            if (advanceState)
                _lastProcessedFrame = Time.frameCount;

            bool allowGateProgress = advanceState && (_state == WristInteractionState.Hidden || _state == WristInteractionState.Arming);
            HandFrameData frame = _gestureService.SampleAndTick(deltaTime, allowGateProgress);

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
            if (_gestureService.IsArmingGateSatisfied)
            {
                _showingPrimedHint = false;
                SetState(WristInteractionState.Arming);
                _dwellTimer = 0f;
                _armBreakTimer = 0f;
                _view.UpdatePlacement(in frame, dt, allowSmoothing: false);
                _view.ShowArmingProgress(0f);
                return;
            }

            if (_gestureService.IsPrimed)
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
            if (_gestureService.IsArmingGateSatisfied)
            {
                _armBreakTimer = 0f;
                _dwellTimer += dt;
            }
            else
            {
                _armBreakTimer += dt;
                _dwellTimer = Mathf.Max(0f, _dwellTimer - dt * 2.5f);
            }

            if (_armBreakTimer > _selectionSettings.ArmBreakGraceSeconds || (_dwellTimer <= 0f && !_gestureService.IsArmingGateSatisfied))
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
            _selectedIndex = ResolveOptionIndex(_selectionSettings.InitialOption);
            _openElapsed = 0f;
            _openConfirmTimer = 0f;
            _pinchConfirmTimer = 0f;
            _dismissTimer = 0f;

            _prevRawRollDeg = _gestureService.ComputeSignedWristRollDegrees(in frame);
            _accumulatedRollDeg = MapOptionIndexToBaselineRoll(_selectedIndex);
            _pinchArmed = !_gestureService.IsPinchConfirming;

            float needleDeg = MapRollToNeedleDegrees(_accumulatedRollDeg);
            _view.UpdatePlacement(in frame, 0f, allowSmoothing: false);
            _view.ShowOpen(_options, _selectedIndex, needleDeg);

            MenuOpened?.Invoke();
            NotifyHighlighted(_selectedIndex);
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
                    MenuDismissed?.Invoke();
                    return;
                }
            }
            else
            {
                _dismissTimer = 0f;
            }

            if (frame.IsTracked)
            {
                float rawRoll = _gestureService.ComputeSignedWristRollDegrees(in frame);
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
                    NotifyHighlighted(_selectedIndex);
                }

                float needleDeg = MapRollToNeedleDegrees(_accumulatedRollDeg);
                _view.UpdateOpenSelection(_options, _selectedIndex, needleDeg, dt);
            }

            if (_openElapsed < _selectionSettings.ConfirmArmDelaySeconds || shouldDismiss)
                return;

            bool isPinching = _gestureService.IsPinchConfirming;
            bool isOpenHand = _gestureService.IsOpenHandConfirming;

            if (!isPinching)
                _pinchArmed = true;

            _openConfirmTimer = isOpenHand ? _openConfirmTimer + dt : 0f;
            _pinchConfirmTimer = (_pinchArmed && isPinching) ? _pinchConfirmTimer + dt : 0f;

            if (_openConfirmTimer >= _selectionSettings.ConfirmHoldSeconds)
                ConfirmCurrentOption(WristConfirmTrigger.OpenHand);
            else if (_pinchConfirmTimer >= _selectionSettings.ConfirmHoldSeconds)
                ConfirmCurrentOption(WristConfirmTrigger.Pinch);
        }

        private void ConfirmCurrentOption(WristConfirmTrigger trigger)
        {
            SetState(WristInteractionState.ConfirmedCooldown);
            _confirmDisplayTimer = 0f;

            WristOptionData chosen = _options[_selectedIndex];
            _lastConfirmedOption = chosen.OptionId;
            _view.PlayConfirmFeedback(_options, _selectedIndex);
            _gestureService?.ResetGate(startCooldown: true);

            OptionConfirmed?.Invoke(new WristOptionConfirmedEvent(chosen.OptionId, _selectedIndex, chosen, trigger));
        }

        private int EvaluateOptionFromRoll(float rollDeg, int currentIndex)
        {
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
            float maxRoll = _selectionSettings.MaxVisualRollDeg;
            float norm = maxRoll > 1e-3f ? Mathf.Clamp(rollDeg / maxRoll, -1f, 1f) : 0f;
            return norm * WedgeAngleSpanDeg;
        }

        private int ResolveOptionIndex(WristMenuOptionId optionId)
        {
            for (int i = 0; i < _options.Count; i++)
            {
                if (_options[i].OptionId == optionId)
                    return i;
            }

            return Mathf.Clamp(1, 0, Mathf.Min(ExpectedOptionCount, _options.Count) - 1);
        }

        private WristMenuOptionId GetOptionIdAt(int index)
        {
            return index >= 0 && index < _options.Count ? _options[index].OptionId : WristMenuOptionId.None;
        }

        private void NotifyHighlighted(int index)
        {
            WristOptionData option = _options[index];
            OptionHighlighted?.Invoke(new WristOptionHighlightedEvent(option.OptionId, index, option));
        }

        private void SetState(WristInteractionState nextState)
        {
            if (_state == nextState)
                return;

            WristInteractionState prev = _state;
            _state = nextState;
            StateChanged?.Invoke(new WristStateChangedEvent(prev, nextState));
        }

        private void ResetToHidden(bool immediate, bool notify, bool startGateCooldown)
        {
            _dwellTimer = 0f;
            _armBreakTimer = 0f;
            _openElapsed = 0f;
            _openConfirmTimer = 0f;
            _pinchConfirmTimer = 0f;
            _dismissTimer = 0f;
            _confirmDisplayTimer = 0f;
            _accumulatedRollDeg = 0f;
            _lastProcessedFrame = -1;
            _showingPrimedHint = false;

            if (startGateCooldown)
                _gestureService?.ResetGate(startCooldown: true);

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
