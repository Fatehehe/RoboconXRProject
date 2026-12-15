using System;
using UnityEngine;

namespace RoboconXR.WristUI
{
    /// <summary>
    /// Data definition for a single radial menu option.
    /// </summary>
    [Serializable]
    public sealed class WristOptionData
    {
        [Tooltip("Strongly-typed option enum identifier.")]
        public WristMenuOptionId OptionId = WristMenuOptionId.Option1;

        [Tooltip("String key emitted in analytics/UI bindings.")]
        public string Key = "option_1";

        [Tooltip("Short display label shown inside the radial wedge.")]
        public string Label = "OPTION 1";

        [Tooltip("Accent color applied when this wedge is highlighted.")]
        public Color AccentColor = new Color(0.12f, 0.52f, 0.90f, 1f);
    }

    /// <summary>
    /// Event payload published when the wrist interaction transitions between states.
    /// </summary>
    public readonly struct WristStateChangedEvent
    {
        public readonly WristInteractionState PreviousState;
        public readonly WristInteractionState CurrentState;

        public WristStateChangedEvent(WristInteractionState previousState, WristInteractionState currentState)
        {
            PreviousState = previousState;
            CurrentState = currentState;
        }
    }

    /// <summary>
    /// Event payload published when wrist rotation changes the highlighted option.
    /// </summary>
    public readonly struct WristOptionHighlightedEvent
    {
        public readonly WristMenuOptionId OptionId;
        public readonly int OptionIndex;
        public readonly WristOptionData Option;

        public WristOptionHighlightedEvent(WristMenuOptionId optionId, int optionIndex, WristOptionData option)
        {
            OptionId = optionId;
            OptionIndex = optionIndex;
            Option = option;
        }
    }

    /// <summary>
    /// Event payload published when the user confirms an option via open hand or pinch.
    /// </summary>
    public readonly struct WristOptionConfirmedEvent
    {
        public readonly WristMenuOptionId OptionId;
        public readonly int OptionIndex;
        public readonly WristOptionData Option;
        public readonly WristConfirmTrigger Trigger;

        public WristOptionConfirmedEvent(
            WristMenuOptionId optionId,
            int optionIndex,
            WristOptionData option,
            WristConfirmTrigger trigger)
        {
            OptionId = optionId;
            OptionIndex = optionIndex;
            Option = option;
            Trigger = trigger;
        }
    }
}
