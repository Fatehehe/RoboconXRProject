namespace RoboconXR.WristUI
{
    /// <summary>
    /// Lifecycle states for the wrist-mounted circular radial UI.
    /// </summary>
    public enum WristInteractionState
    {
        Hidden = 0,
        Arming = 1,
        Open = 2,
        ConfirmedCooldown = 3
    }

    /// <summary>
    /// Strongly-typed identifiers for the radial menu options.
    /// </summary>
    public enum WristMenuOptionId
    {
        None = -1,
        Option1 = 0,
        Option2 = 1,
        Option3 = 2
    }

    /// <summary>
    /// Gesture action that confirmed an option on the wrist menu.
    /// </summary>
    public enum WristConfirmTrigger
    {
        None = 0,
        OpenHand = 1,
        Pinch = 2
    }

    /// <summary>
    /// Active pose data source used to read hand joints.
    /// </summary>
    public enum HandTrackingSource
    {
        None = 0,
        XRSubsystem = 1,
        TransformFallback = 2
    }

    /// <summary>
    /// Anchor mode used by a robot arm shoulder.
    /// </summary>
    public enum RobotArmFollowMode
    {
        CockpitMount = 0,
        PlayerHeadYaw = 1
    }
}
