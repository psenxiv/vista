namespace Vista.Core.Choreography;

/// <summary>Whether an actor is seated from a point in time and how: on what, in which pose (0 is the sit's own loop, 1 and up its alternates), and how far up and back from the seat in yalms.</summary>
public sealed record ActorSitting(SeatKind? Kind, int Pose = 0, float Height = 0f, float Depth = 0f)
{
    /// <summary>Not seated.</summary>
    public static readonly ActorSitting Standing = new((SeatKind?)null);

    /// <summary>True when the actor is on a seat.</summary>
    public bool Seated => Kind is not null;

    /// <summary>This with the height and depth only a chair has: none for the ground or standing.</summary>
    public ActorSitting Fitted() =>
        Kind == SeatKind.Chair || (Height == 0f && Depth == 0f) ? this : this with { Height = 0f, Depth = 0f };
}
