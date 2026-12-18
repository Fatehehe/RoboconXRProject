using System;
using RoboconXR.Enums;
using RoboconXR.UI;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace RoboconXR.Events
{
    /// <summary>
    /// Static event bus for wrist radial UI lifecycle and selection changes across both hands.
    /// </summary>
    public static class WristMenuEvents
    {
        // Global/right-hand backward-compatible events
        public static event Action<WristInteractionState> OnStateChanged;
        public static event Action OnMenuOpened;
        public static event Action OnMenuDismissed;
        public static event Action<WristMenuOptionId> OnOptionHighlighted;
        public static event Action<WristMenuOptionId, WristConfirmTrigger> OnOptionConfirmed;

        // Per-hand events supporting simultaneous Left (2-option) and Right (3-option) wrist dials
        public static event Action<Handedness, WristInteractionState> OnHandStateChanged;
        public static event Action<Handedness> OnHandMenuOpened;
        public static event Action<Handedness> OnHandMenuDismissed;
        public static event Action<Handedness, WristMenuOptionId> OnHandOptionHighlighted;
        public static event Action<Handedness, WristOptionData, WristConfirmTrigger> OnHandOptionConfirmed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Init()
        {
            OnStateChanged = null;
            OnMenuOpened = null;
            OnMenuDismissed = null;
            OnOptionHighlighted = null;
            OnOptionConfirmed = null;

            OnHandStateChanged = null;
            OnHandMenuOpened = null;
            OnHandMenuDismissed = null;
            OnHandOptionHighlighted = null;
            OnHandOptionConfirmed = null;
        }

        public static void TriggerStateChanged(Handedness handedness, WristInteractionState state)
        {
            OnHandStateChanged?.Invoke(handedness, state);
            if (handedness == Handedness.Right)
                OnStateChanged?.Invoke(state);
        }

        public static void TriggerMenuOpened(Handedness handedness)
        {
            OnHandMenuOpened?.Invoke(handedness);
            if (handedness == Handedness.Right)
                OnMenuOpened?.Invoke();
        }

        public static void TriggerMenuDismissed(Handedness handedness)
        {
            OnHandMenuDismissed?.Invoke(handedness);
            if (handedness == Handedness.Right)
                OnMenuDismissed?.Invoke();
        }

        public static void TriggerOptionHighlighted(Handedness handedness, WristMenuOptionId optionId)
        {
            OnHandOptionHighlighted?.Invoke(handedness, optionId);
            if (handedness == Handedness.Right)
                OnOptionHighlighted?.Invoke(optionId);
        }

        public static void TriggerOptionConfirmed(Handedness handedness, WristOptionData option, WristConfirmTrigger trigger)
        {
            OnHandOptionConfirmed?.Invoke(handedness, option, trigger);
            if (handedness == Handedness.Right && option != null)
                OnOptionConfirmed?.Invoke(option.OptionId, trigger);
        }
    }
}
