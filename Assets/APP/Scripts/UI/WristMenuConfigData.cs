using System;
using System.Collections.Generic;
using RoboconXR.Enums;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace RoboconXR.UI
{
    [Serializable]
    public sealed class WristGestureSettings
    {
        public Handedness Handedness = Handedness.Right;
        public bool UseFallbackWhenSubsystemUnavailable = true;

        [Range(10f, 80f)]
        public float GazeExitMaxAngleDeg = 55f;

        [Min(0.2f)]
        public float MaxHandDistance = 1.05f;

        public float MinHandHeightFromHead = -0.58f;
    }

    [Serializable]
    public sealed class WristSelectionSettings
    {
        [Min(0.2f)]
        public float DwellDurationSeconds = 0.9f;

        [Min(0f)]
        public float ArmBreakGraceSeconds = 0.22f;

        [Min(0f)]
        public float ConfirmArmDelaySeconds = 0.28f;

        [Min(0f)]
        public float ConfirmHoldSeconds = 0.07f;

        [Min(0.05f)]
        public float DismissGraceSeconds = 0.28f;

        [Min(0.1f)]
        public float ConfirmDisplaySeconds = 0.55f;

        [Range(10f, 75f)]
        public float SwitchRollAngleDeg = 22f;

        [Range(2f, 20f)]
        public float SwitchHysteresisDeg = 6f;

        [Range(25f, 90f)]
        public float MaxVisualRollDeg = 42f;

        public WristMenuOptionId InitialOption = WristMenuOptionId.Option2;
        public bool UpdateBeforeRender = true;
    }

    /// <summary>
    /// Feature ScriptableObject holding wrist dial settings and the 3 configurable option wedges.
    /// </summary>
    [CreateAssetMenu(fileName = "WristMenuConfig", menuName = "RoboconXR/Config/Wrist Menu Config Data")]
    public sealed class WristMenuConfigData : ScriptableObject
    {
        [Header("Wrist Tracking & Dismissal Bounds")]
        [SerializeField] private WristGestureSettings _gesture = new WristGestureSettings();

        [Header("Dwell, Roll & Confirmation")]
        [SerializeField] private WristSelectionSettings _selection = new WristSelectionSettings();

        [Header("Radial Options (3)")]
        [SerializeField] private List<WristOptionData> _options = new List<WristOptionData>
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

        public WristGestureSettings Gesture => _gesture;
        public WristSelectionSettings Selection => _selection;
        public IReadOnlyList<WristOptionData> Options => _options;

        public static WristMenuConfigData CreateRuntimeDefault()
        {
            return CreateInstance<WristMenuConfigData>();
        }
    }
}
