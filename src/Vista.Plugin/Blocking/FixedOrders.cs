#if DEBUG
using System.Numerics;
using Vista.Core.Blocking;

namespace Vista.Plugin.Blocking;

/// <summary>The orders every actor is given, laid out from where they stand and which way they face.</summary>
internal static class FixedOrders
{
    private const float QuarterTurn = MathF.PI / 2f;
    private const double EmoteSeconds = 3.0;
    private const double LoopedSeconds = 6.0;
    private const double CutSeconds = 1.0;
    private const double DanceAfter = 1.0;

    /// <summary>The schedule of the fixed orders, less any emote that wasn't found.</summary>
    public static ActorSchedule Schedule(
        Vector3 position,
        float rotation,
        FixedEmotes emotes,
        GaitSpeeds speeds,
        double turn,
        bool loopWave,
        bool cutWave
    )
    {
        var ahead = Facing(rotation);
        var right = Facing(rotation - QuarterTurn);
        var corner = position + (5f * ahead);
        var across = corner + (4f * right);
        var far = across + (8f * right);
        // Walking back they face the starting left, so their own left is behind where they started, and their right from there is the starting left.
        var left = rotation + MathF.PI;
        var rightAgain = left - QuarterTurn;

        var orders = new List<Order>
        {
            new MoveOrder(0.0, corner, Gait.Walk),
            new MoveOrder(null, across, Gait.Walk),
            new MoveOrder(null, far, Gait.Run),
            new MoveOrder(null, far - (3f * right), Gait.Walk, left),
        };
        if (emotes.Wave is { } wave)
        {
            var length = loopWave ? LoopedSeconds : EmoteSeconds;
            orders.Add(new EmoteOrder(null, wave.Id, loopWave, cutWave ? CutSeconds : length));
        }

        if (emotes.Bow is { } bow)
        {
            orders.Add(new EmoteOrder(null, bow.Id, Loop: false, EmoteSeconds, rightAgain));
            orders.Add(new EmoteOrder(null, bow.Id, Loop: false, EmoteSeconds));
        }

        var schedule = new ActorSchedule(new Actor(position, rotation, orders), speeds, turn);
        if (emotes.Dance is not { } dance)
            return schedule;
        orders.Add(new EmoteOrder(schedule.End + DanceAfter, dance.Id, Loop: true, Seconds: null));
        return new ActorSchedule(new Actor(position, rotation, orders), speeds, turn);
    }

    /// <summary>The level direction a character at <paramref name="rotation"/> faces.</summary>
    private static Vector3 Facing(float rotation) =>
        Vector3.Transform(Vector3.UnitZ, Quaternion.CreateFromAxisAngle(Vector3.UnitY, rotation));
}
#endif
