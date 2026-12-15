using System;
using RoboconXR.Enums;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace RoboconXR.Events
{
    /// <summary>
    /// Static gesture event bus matching the Restoria event pattern with automatic Domain Reload safety.
    /// </summary>
    public static class GestureEvents
    {
        public static event Action<Handedness, HandGestureType> OnGestureStarted;
        public static event Action<Handedness, HandGestureType> OnGestureEnded;
        public static event Action<Handedness, GestureSequenceState> OnSequenceStateChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Init()
        {
            OnGestureStarted = null;
            OnGestureEnded = null;
            OnSequenceStateChanged = null;
        }

        public static void TriggerGestureStarted(Handedness handedness, HandGestureType gesture) =>
            OnGestureStarted?.Invoke(handedness, gesture);

        public static void TriggerGestureEnded(Handedness handedness, HandGestureType gesture) =>
            OnGestureEnded?.Invoke(handedness, gesture);

        public static void TriggerSequenceStateChanged(Handedness handedness, GestureSequenceState state) =>
            OnSequenceStateChanged?.Invoke(handedness, state);
    }
}
