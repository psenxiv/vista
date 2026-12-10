namespace Vista.Core.Choreography;

/// <summary>Choosing how a character is put as an emote starts, seated or standing.</summary>
public static class SeatStarting
{
    /// <summary>How many times a start sits the character down for an emote played seated before it plays it as they are.</summary>
    public const int SitDowns = 2;

    /// <summary>How the character is put as <paramref name="direction"/>'s emote starts, when they're <paramref name="sitting"/> in its seat already, having been sat down <paramref name="satDown"/> times for it.</summary>
    public static SeatStart Of(ActorDirection direction, bool sitting, int satDown)
    {
        if (direction is not { Seated.Kind: not null, Hold: { } hold })
            return SeatStart.Stand;
        if (direction.Emote?.Id == hold.Sit.Id)
            return SeatStart.Resit;
        if (sitting)
            return SeatStart.Pose;
        return satDown >= SitDowns ? SeatStart.PoseUnseated : SeatStart.SitDown;
    }
}
