namespace RoboconXR.Enums
{
    /// <summary>
    /// Built-in reusable hand gesture types evaluated by <see cref="RoboconXR.Gameplay.HandGestureService"/>.
    /// </summary>
    public enum HandGestureType
    {
        None = 0,
        OpenPalm = 1,
        CurlFist = 2,
        Pinch = 3,
        OpenPalmForward = 4,
        CurlFistForward = 5
    }

    /// <summary>
    /// Runtime state of the two-step wrist activation sequence gate (Primer -> Target).
    /// </summary>
    public enum GestureSequenceState
    {
        Idle = 0,
        Priming = 1,
        Primed = 2,
        Active = 3
    }
}
