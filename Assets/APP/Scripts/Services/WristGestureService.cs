using RoboconXR.Gestures;
using RoboconXR.Interfaces;
using RoboconXR.WristUI;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace RoboconXR.Services
{
    /// <summary>
    /// Adapts reusable atomic gesture rules and a two-step <see cref="GestureSequenceTracker"/>
    /// (Open Palm Facing Forward -> Curl Fist Facing Forward) for the wrist radial menu.
    /// </summary>
    public sealed class WristGestureService : IWristGestureService
    {
        private readonly GestureService _gestureService;
        private readonly WristGestureSettings _settings;
        private readonly GestureSequenceTracker _sequenceTracker;
        private readonly IHandGesture _openConfirmRule;
        private readonly IHandGesture _pinchConfirmRule;

        private HandFrameData _latestFrame;

        public Handedness MonitoredHand => _settings.Handedness;
        public GestureSequenceSnapshot SequenceSnapshot => _sequenceTracker.CurrentSnapshot;
        public bool IsPrimed => _sequenceTracker.CurrentSnapshot.State == GestureSequenceState.Primed;
        public bool IsArmingGateSatisfied => _sequenceTracker.IsActive;
        public bool IsOpenHandConfirming => _latestFrame.IsTracked && EvaluateOpenConfirm(in _latestFrame);
        public bool IsPinchConfirming => _latestFrame.IsTracked && EvaluatePinchConfirm(in _latestFrame);

        public WristGestureService(GestureService gestureService, WristMenuConfigSO config)
        {
            _gestureService = gestureService;

            WristMenuConfigSO effectiveConfig = config != null ? config : WristMenuConfigSO.CreateRuntimeDefault();
            _settings = effectiveConfig.Gesture;
            _openConfirmRule = effectiveConfig.OpenConfirmRule;
            _pinchConfirmRule = effectiveConfig.PinchConfirmRule;

            if (_openConfirmRule != null)
                _gestureService.RegisterRule(_openConfirmRule);
            if (_pinchConfirmRule != null)
                _gestureService.RegisterRule(_pinchConfirmRule);

            if (effectiveConfig.ActivationSequence != null)
            {
                if (effectiveConfig.ActivationSequence.PrimerRule != null)
                    _gestureService.RegisterRule(effectiveConfig.ActivationSequence.PrimerRule);
                if (effectiveConfig.ActivationSequence.TargetRule != null)
                    _gestureService.RegisterRule(effectiveConfig.ActivationSequence.TargetRule);

                _sequenceTracker = new GestureSequenceTracker(effectiveConfig.ActivationSequence);
            }
            else
            {
                _sequenceTracker = CreateFallbackSequenceTracker();
            }
        }

        public HandFrameData SampleAndTick(float deltaTime, bool allowGateProgress)
        {
            _latestFrame = _gestureService.RefreshFrame(_settings.Handedness, deltaTime, updateVelocity: allowGateProgress);

            if (allowGateProgress)
                _sequenceTracker.Tick(in _latestFrame, deltaTime);

            return _latestFrame;
        }

        public float ComputeSignedWristRollDegrees(in HandFrameData frame) =>
            _gestureService.ComputeSignedWristRollDegrees(in frame);

        public void ResetGate(bool startCooldown = false)
        {
            bool requirePrimerRelease = startCooldown && IsOpenHandConfirming;
            _sequenceTracker.Reset(startCooldown, requirePrimerRelease);
        }

        private bool EvaluateOpenConfirm(in HandFrameData frame) =>
            _openConfirmRule != null
                ? _openConfirmRule.Evaluate(in frame)
                : frame.FourFingerCurlAvg01 <= 0.28f;

        private bool EvaluatePinchConfirm(in HandFrameData frame) =>
            _pinchConfirmRule != null
                ? _pinchConfirmRule.Evaluate(in frame)
                : frame.IndexPinch01 >= 0.82f;

        private static GestureSequenceTracker CreateFallbackSequenceTracker()
        {
            var primer = new InlineGestureRule(
                HandGestureId.OpenPalmForward,
                "OpenPalmForward",
                static (in HandFrameData f) =>
                    f.IsTracked &&
                    f.FourFingerCurlAvg01 <= 0.30f &&
                    f.CountFingersAtMost(0.38f) >= 3 &&
                    IsFacingForwardAndGazed(in f, 0.35f, 28f, 0.65f));

            var target = new InlineGestureRule(
                HandGestureId.CurlFistForward,
                "CurlFistForward",
                static (in HandFrameData f) =>
                    f.IsTracked &&
                    f.FourFingerCurlAvg01 >= 0.54f &&
                    f.CountFingersAtLeast(0.38f) >= 3 &&
                    IsFacingForwardAndGazed(in f, 0.25f, 34f, 0.72f));

            return new GestureSequenceTracker(
                HandGestureId.OpenToFistWristSequence,
                "OpenPalmToCurlFist",
                primer,
                target);
        }

        private static bool IsFacingForwardAndGazed(in HandFrameData f, float minPalmDot, float maxGazeDeg, float maxDist)
        {
            Vector3 headToPalm = f.PalmWorldPos - f.HeadWorldPos;
            Vector3 headToPalmDir = headToPalm.sqrMagnitude > 1e-6f ? headToPalm.normalized : f.HeadForward;
            float palmDot = Mathf.Max(Vector3.Dot(f.PalmNormalWorld, f.HeadForward), Vector3.Dot(f.PalmNormalWorld, headToPalmDir));

            return palmDot >= minPalmDot &&
                   f.GazeAngleDeg <= maxGazeDeg &&
                   f.HeadDistance >= 0.14f &&
                   f.HeadDistance <= maxDist &&
                   f.WristWorldPos.y >= f.HeadWorldPos.y - 0.55f;
        }

        private sealed class InlineGestureRule : IHandGesture
        {
            public delegate bool Predicate(in HandFrameData frame);
            private readonly Predicate _predicate;

            public HandGestureId GestureId { get; }
            public string GestureName { get; }

            public InlineGestureRule(HandGestureId id, string name, Predicate predicate)
            {
                GestureId = id;
                GestureName = name;
                _predicate = predicate;
            }

            public bool Evaluate(in HandFrameData frame) => _predicate(in frame);
        }
    }
}
