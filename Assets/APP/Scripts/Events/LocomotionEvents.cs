using System;
using RoboconXR.Enums;
using UnityEngine;

namespace RoboconXR.Events
{
    /// <summary>
    /// Static event bus for locomotion mode, robot movement state, velocity, and origin calibration.
    /// </summary>
    public static class LocomotionEvents
    {
        public static event Action<LocomotionMode> OnLocomotionModeChanged;
        public static event Action<RobotMovementState> OnMovementStateChanged;
        public static event Action<Vector3, float> OnVelocityChanged;
        public static event Action OnOriginRecalibrated;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Init()
        {
            OnLocomotionModeChanged = null;
            OnMovementStateChanged = null;
            OnVelocityChanged = null;
            OnOriginRecalibrated = null;
        }

        public static void TriggerLocomotionModeChanged(LocomotionMode mode) =>
            OnLocomotionModeChanged?.Invoke(mode);

        public static void TriggerMovementStateChanged(RobotMovementState state) =>
            OnMovementStateChanged?.Invoke(state);

        public static void TriggerVelocityChanged(Vector3 worldVelocity, float speed) =>
            OnVelocityChanged?.Invoke(worldVelocity, speed);

        public static void TriggerOriginRecalibrated() =>
            OnOriginRecalibrated?.Invoke();
    }
}
