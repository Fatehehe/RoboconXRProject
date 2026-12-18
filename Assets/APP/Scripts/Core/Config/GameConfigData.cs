using UnityEngine;

namespace RoboconXR.Core
{
    /// <summary>
    /// Centralized authoring configuration matching the Restoria GameConfigData pattern.
    /// Holds hand-tracking, gesture detection, gaze-zone, and two-step sequence gate tuning.
    /// </summary>
    [CreateAssetMenu(fileName = "GlobalGameConfig", menuName = "RoboconXR/Config/Game Config Data")]
    public sealed class GameConfigData : ScriptableObject
    {
        [Header("Open Palm Detection")]
        [Range(0.05f, 0.6f)]
        [Tooltip("Maximum average 4-finger curl allowed for an open palm pose.")]
        public float OpenPalmMaxAverageCurl = 0.30f;

        [Range(0.05f, 0.7f)]
        [Tooltip("Maximum individual curl for each extended finger.")]
        public float OpenPalmMaxFingerCurl = 0.38f;

        [Range(1, 4)]
        [Tooltip("Minimum number of non-thumb fingers extended for OpenPalm.")]
        public int OpenPalmMinExtendedFingers = 3;

        [Header("Curl Fist Detection")]
        [Range(0.25f, 0.95f)]
        [Tooltip("Minimum average 4-finger curl required for a curled fist pose.")]
        public float CurlFistMinAverageCurl = 0.54f;

        [Range(0.15f, 0.90f)]
        [Tooltip("Minimum individual curl for each counted curled finger.")]
        public float CurlFistMinFingerCurl = 0.38f;

        [Range(1, 4)]
        [Tooltip("Minimum number of non-thumb fingers curled for CurlFist.")]
        public int CurlFistMinCurledFingers = 3;

        [Header("Pinch & Open Confirm")]
        [Range(0.4f, 0.99f)]
        [Tooltip("Minimum normalized index-to-thumb pinch strength (0..1).")]
        public float PinchMinStrength = 0.82f;

        [Range(0.05f, 0.5f)]
        [Tooltip("Maximum average curl tolerated when opening hand to confirm a selection.")]
        public float OpenConfirmMaxAverageCurl = 0.28f;

        [Header("Palm Orientation & Gaze Zone")]
        [Range(-0.5f, 0.95f)]
        [Tooltip("Minimum dot product between palm normal and forward for OpenPalmForward.")]
        public float PalmForwardMinDot = 0.35f;

        [Range(-0.5f, 0.95f)]
        [Tooltip("Relaxed dot product while already curling fist into CurlFistForward.")]
        public float PalmForwardRelaxedMinDot = 0.25f;

        [Range(5f, 65f)]
        [Tooltip("Maximum gaze angle (degrees) for priming wrist gesture.")]
        public float GazeMaxAngleDeg = 28f;

        [Range(5f, 70f)]
        [Tooltip("Slightly relaxed gaze angle while curling fist.")]
        public float GazeRelaxedMaxAngleDeg = 34f;

        [Min(0.05f)]
        [Tooltip("Minimum distance (meters) from eyes to hand.")]
        public float HandMinDistance = 0.16f;

        [Min(0.2f)]
        [Tooltip("Maximum distance (meters) from eyes to hand for priming.")]
        public float HandMaxDistance = 0.65f;

        [Min(0.2f)]
        [Tooltip("Relaxed maximum distance (meters) while curling fist.")]
        public float HandRelaxedMaxDistance = 0.72f;

        [Tooltip("Minimum Y offset relative to head position (filters resting hands below chest).")]
        public float HandMinHeightFromHead = -0.52f;

        [Min(0.02f)]
        [Tooltip("Maximum linear wrist speed (m/s) considered steady during priming.")]
        public float HandSteadyMaxSpeed = 0.25f;

        [Header("Wrist Sequence Gate (OpenPalm -> CurlFist)")]
        [Min(0f)]
        [Tooltip("Time the open-palm primer must be held before entering Primed state.")]
        public float SequencePrimerHoldSeconds = 0.15f;

        [Min(0.2f)]
        [Tooltip("Time window after leaving open palm to curl fist and activate gate.")]
        public float SequenceTransitionWindowSeconds = 1.40f;

        [Min(0f)]
        [Tooltip("Brief grace period during active fist hold for minor tracking jitter.")]
        public float SequenceActiveBreakGraceSeconds = 0.22f;

        [Min(0f)]
        [Tooltip("Cooldown after confirming or dismissing before sequence can re-prime.")]
        public float SequenceCooldownSeconds = 0.65f;

        [Header("Robot Head-Lean Locomotion")]
        [Tooltip("Initial locomotion mode on startup (toggled at runtime via Left Hand Wrist UI).")]
        public RoboconXR.Enums.LocomotionMode DefaultLocomotionMode = RoboconXR.Enums.LocomotionMode.Idle;

        [Min(0f)]
        [Tooltip("Horizontal head offset radius (meters) from cockpit origin before robot starts moving.")]
        public float RobotMoveDeadzoneMeters = 0.05f;

        [Min(0.08f)]
        [Tooltip("Horizontal head lean distance (meters) that produces maximum robot movement speed.")]
        public float RobotMaxLeanMeters = 0.28f;

        [Min(0.1f)]
        [Tooltip("Maximum horizontal robot movement speed in meters per second.")]
        public float RobotMaxMoveSpeed = 4.0f;

        [Min(0.5f)]
        [Tooltip("Speed ramp-up rate (m/s^2) when leaning away from cockpit origin.")]
        public float RobotAcceleration = 10f;

        [Min(0.5f)]
        [Tooltip("Stopping deceleration rate (m/s^2) when returning head to cockpit origin.")]
        public float RobotDeceleration = 14f;

        [Min(0f)]
        [Tooltip("Rotational follow speed for turning cockpit & robot arms toward live gaze yaw while in Moving mode.")]
        public float RobotFacingFollowSpeed = 5.5f;

        [Range(0f, 30f)]
        [Tooltip("Head yaw deadzone (degrees) before cockpit facing starts rotating toward gaze direction.")]
        public float RobotFacingDeadzoneDeg = 6f;

        public static GameConfigData CreateRuntimeDefault()
        {
            return CreateInstance<GameConfigData>();
        }
    }
}
