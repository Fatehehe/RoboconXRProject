namespace RoboconXR.Gestures
{
    /// <summary>
    /// Identifies built-in reusable hand gestures and composite/sequence triggers.
    /// </summary>
    public enum HandGestureId
    {
        None = 0,
        OpenPalm = 1,
        CurlFist = 2,
        Pinch = 3,
        PalmFacingForward = 4,
        LookingAtHand = 5,
        HandSteady = 6,
        OpenPalmForward = 7,
        CurlFistForward = 8,
        OpenToFistWristSequence = 9,
        Custom = 100
    }

    /// <summary>
    /// Target anatomical direction for palm orientation checks.
    /// </summary>
    public enum PalmFacingDirection
    {
        Forward = 0,
        TowardViewer = 1,
        Up = 2,
        Down = 3
    }

    /// <summary>
    /// How multiple child gesture rules combine inside a composite rule.
    /// </summary>
    public enum GestureMatchMode
    {
        All = 0,
        Any = 1
    }

    /// <summary>
    /// Runtime state of a two-step gesture sequence gate (Primer -> Transition -> Target).
    /// </summary>
    public enum GestureSequenceState
    {
        Idle = 0,
        Priming = 1,
        Primed = 2,
        Active = 3
    }
}
