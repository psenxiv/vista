using System.Numerics;

namespace Vista.Core.Choreography;

/// <summary>Where a seat is and how far the body is drawn from the mark, from a sitting flag's kind, height and depth.</summary>
public static class SeatPlace
{
    /// <summary>The lowest seat height a flag can have, in yalms.</summary>
    public const float MinHeight = -0.5f;

    /// <summary>The highest seat height a flag can have, in yalms.</summary>
    public const float MaxHeight = 1.5f;

    /// <summary>The least seat depth a flag can have, in yalms; negative is forward.</summary>
    public const float MinDepth = -0.5f;

    /// <summary>The most seat depth a flag can have, in yalms.</summary>
    public const float MaxDepth = 1.0f;

    /// <summary>How far above the mark a chair's seat is, in yalms, as measured on a sofa.</summary>
    public const float ChairUp = 0.5f;

    /// <summary>How far behind the mark a chair's seat is, in yalms, as measured on a sofa.</summary>
    public const float ChairBack = 0.42f;

    /// <summary>The seat's point in the world for an actor whose mark is <paramref name="mark"/>, facing <paramref name="rotation"/>.</summary>
    public static Vector3 Point(Vector3 mark, float rotation, ActorSitting seat) =>
        mark + Turning.DrawOffset(Base(seat.Kind) + BodyOffset(seat), rotation);

    /// <summary>The draw offset Vista gives a seated body, before the game turns it with the character: up by the height and back by the depth for a chair, none for the ground.</summary>
    public static Vector3 BodyOffset(ActorSitting seat) =>
        seat.Kind == SeatKind.Chair ? new Vector3(0f, seat.Height, -seat.Depth) : Vector3.Zero;

    /// <summary>The height and depth that put a seat of <paramref name="kind"/> at <paramref name="dragged"/>, the inverse of <see cref="Point"/>.</summary>
    public static (float Height, float Depth) FromPoint(Vector3 mark, float rotation, SeatKind kind, Vector3 dragged)
    {
        var local = Turning.DrawOffset(dragged - mark, -rotation) - Base(kind);
        return (local.Y, -local.Z);
    }

    /// <summary>Where a seat of <paramref name="kind"/> is from the mark with no height or depth, before turning.</summary>
    private static Vector3 Base(SeatKind? kind) =>
        kind == SeatKind.Chair ? new Vector3(0f, ChairUp, -ChairBack) : Vector3.Zero;
}
