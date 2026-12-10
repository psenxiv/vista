namespace Vista.Core.Choreography;

/// <summary>Whether an actor is seated from a point in time and how: on what, in which pose (0 is the sit's own loop, 1 and up its alternates), and how far up and back from the seat in yalms.</summary>
public sealed record ActorSitting(SeatKind? Kind, int Pose = 0, float Height = 0f, float Depth = 0f)
{
    /// <summary>Not seated.</summary>
    public static readonly ActorSitting Standing = new((SeatKind?)null);

    /// <summary>True when the actor is on a seat.</summary>
    public bool Seated => Kind is not null;
}
