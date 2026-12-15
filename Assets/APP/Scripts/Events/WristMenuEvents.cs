using System;
using RoboconXR.Enums;
using UnityEngine;

namespace RoboconXR.Events
{
    /// <summary>
    /// Static event bus for wrist radial UI lifecycle and selection changes.
    /// </summary>
    public static class WristMenuEvents
    {
        public static event Action<WristInteractionState> OnStateChanged;
        public static event Action OnMenuOpened;
        public static event Action OnMenuDismissed;
        public static event Action<WristMenuOptionId> OnOptionHighlighted;
        public static event Action<WristMenuOptionId, WristConfirmTrigger> OnOptionConfirmed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Init()
        {
            OnStateChanged = null;
            OnMenuOpened = null;
            OnMenuDismissed = null;
            OnOptionHighlighted = null;
            OnOptionConfirmed = null;
        }

        public static void TriggerStateChanged(WristInteractionState state) => OnStateChanged?.Invoke(state);
        public static void TriggerMenuOpened() => OnMenuOpened?.Invoke();
        public static void TriggerMenuDismissed() => OnMenuDismissed?.Invoke();
        public static void TriggerOptionHighlighted(WristMenuOptionId optionId) => OnOptionHighlighted?.Invoke(optionId);
        public static void TriggerOptionConfirmed(WristMenuOptionId optionId, WristConfirmTrigger trigger) =>
            OnOptionConfirmed?.Invoke(optionId, trigger);
    }
}
