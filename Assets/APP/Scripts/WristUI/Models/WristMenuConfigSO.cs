using System;
using System.Collections.Generic;
using RoboconXR.Gestures.Rules;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace RoboconXR.WristUI
{
    /// <summary>
    /// Dismissal bounds and fallback settings for the wrist radial menu.
    /// </summary>
    [Serializable]
    public sealed class WristGestureSettings
    {
        [Tooltip("Which tracked hand triggers and controls the wrist radial menu.")]
        public Handedness Handedness = Handedness.Right;

        [Tooltip("Allow Transform fallback when no live XRHandSubsystem is running.")]
        public bool UseFallbackWhenSubsystemUnavailable = true;

        [Range(10f, 80f)]
        [Tooltip("Maximum gaze angle (degrees) tolerated while the radial menu is already open.")]
        public float GazeExitMaxAngleDeg = 55f;

        [Min(0.2f)]
        [Tooltip("Maximum distance (meters) from eyes to wrist while menu is open.")]
        public float MaxHandDistance = 0.90f;

        [Tooltip("Minimum vertical offset relative to head position before treating hand as lowered.")]
        public float MinHandHeightFromHead = -0.58f;
    }

    /// <summary>
    /// Timing and wrist-roll hysteresis configuration for the wrist radial menu.
    /// </summary>
    [Serializable]
    public sealed class WristSelectionSettings
    {
        [Min(0.2f)]
        [Tooltip("Seconds holding the curled fist after priming before opening the circular menu.")]
        public float DwellDurationSeconds = 1.0f;

        [Min(0f)]
        [Tooltip("Brief grace period while arming so momentary tracking jitter does not reset dwell.")]
        public float ArmBreakGraceSeconds = 0.22f;

        [Min(0f)]
        [Tooltip("Delay after menu opens before open-hand or pinch confirmation can fire.")]
        public float ConfirmArmDelaySeconds = 0.28f;

        [Min(0f)]
        [Tooltip("Hold duration for open-hand or pinch confirmation to avoid single-frame false positives.")]
        public float ConfirmHoldSeconds = 0.07f;

        [Min(0.05f)]
        [Tooltip("Grace duration when looking away or lowering hand before dismissing the open menu.")]
        public float DismissGraceSeconds = 0.28f;

        [Min(0.1f)]
        [Tooltip("Duration the confirmation pulse remains visible before closing.")]
        public float ConfirmDisplaySeconds = 0.55f;

        [Range(10f, 75f)]
        [Tooltip("Wrist roll threshold (degrees from neutral) to switch between center and left/right options.")]
        public float SwitchRollAngleDeg = 22f;

        [Range(2f, 20f)]
        [Tooltip("Hysteresis band (degrees) preventing flicker near an option boundary.")]
        public float SwitchHysteresisDeg = 6f;

        [Range(25f, 90f)]
        [Tooltip("Wrist roll angle (degrees) mapped to full needle deflection onto the side options.")]
        public float MaxVisualRollDeg = 42f;

        [Tooltip("Default highlighted option when the circular menu opens.")]
        public WristMenuOptionId InitialOption = WristMenuOptionId.Option2;

        [Tooltip("Update wrist menu placement during Application.onBeforeRender for visionOS hand sync.")]
        public bool UpdateBeforeRender = true;
    }

    /// <summary>
    /// Reusable ScriptableObject configuration linking composable gesture rules to the wrist radial menu.
    /// </summary>
    [CreateAssetMenu(fileName = "WristMenuConfig", menuName = "RoboconXR/Wrist UI/Menu Config")]
    public sealed class WristMenuConfigSO : ScriptableObject
    {
        [Header("Composable Gesture Rules")]
        [SerializeField]
        [Tooltip("Two-step sequence gate asset (e.g. Open Palm Forward -> Curl Fist Forward).")]
        private GestureSequenceRuleSO _activationSequence;

        [SerializeField]
        [Tooltip("Reusable gesture rule used to confirm selection by opening the hand.")]
        private HandGestureRuleSO _openConfirmRule;

        [SerializeField]
        [Tooltip("Reusable gesture rule used to confirm selection by pinching.")]
        private HandGestureRuleSO _pinchConfirmRule;

        [Header("Settings & Options")]
        [SerializeField] private WristGestureSettings _gesture = new WristGestureSettings();
        [SerializeField] private WristSelectionSettings _selection = new WristSelectionSettings();
        [SerializeField] private List<WristOptionData> _options = CreateDefaultOptions();

        public GestureSequenceRuleSO ActivationSequence => _activationSequence;
        public HandGestureRuleSO OpenConfirmRule => _openConfirmRule;
        public HandGestureRuleSO PinchConfirmRule => _pinchConfirmRule;
        public WristGestureSettings Gesture => _gesture;
        public WristSelectionSettings Selection => _selection;
        public IReadOnlyList<WristOptionData> Options => _options;

        private void OnValidate()
        {
            if (_options == null || _options.Count < 3)
                _options = CreateDefaultOptions();
        }

        public static WristMenuConfigSO CreateRuntimeDefault()
        {
            WristMenuConfigSO cfg = CreateInstance<WristMenuConfigSO>();
            cfg.hideFlags = HideFlags.HideAndDontSave;
            return cfg;
        }

        private static List<WristOptionData> CreateDefaultOptions() => new List<WristOptionData>
        {
            new WristOptionData
            {
                OptionId = WristMenuOptionId.Option1,
                Key = "option_1",
                Label = "OPTION 1",
                AccentColor = new Color(0.12f, 0.52f, 0.90f, 1f)
            },
            new WristOptionData
            {
                OptionId = WristMenuOptionId.Option2,
                Key = "option_2",
                Label = "OPTION 2",
                AccentColor = new Color(0.05f, 0.58f, 0.65f, 1f)
            },
            new WristOptionData
            {
                OptionId = WristMenuOptionId.Option3,
                Key = "option_3",
                Label = "OPTION 3",
                AccentColor = new Color(0.84f, 0.48f, 0.05f, 1f)
            }
        };
    }
}
