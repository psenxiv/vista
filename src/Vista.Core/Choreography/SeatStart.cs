namespace Vista.Core.Choreography;

/// <summary>How a character is put as an emote starts.</summary>
public enum SeatStart
{
    /// <summary>Standing, for an emote played standing.</summary>
    Stand,

    /// <summary>Holding the seat's pose where they already sit.</summary>
    Pose,

    /// <summary>Sat down first, the emote waiting until they're seated.</summary>
    SitDown,

    /// <summary>Holding the seat's pose as they are, after sitting down didn't seat them.</summary>
    PoseUnseated,

    /// <summary>Stood and the sit started again whole, which the game shows seated with no sit-down.</summary>
    Resit,
}
