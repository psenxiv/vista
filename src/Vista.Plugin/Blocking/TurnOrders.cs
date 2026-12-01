#if DEBUG
using System.Numerics;
using Vista.Core.Blocking;
using Vista.Core.Camera;

namespace Vista.Plugin.Blocking;

/// <summary>A routine of turns: on the spot by growing angles to either side, between emotes, and after walking and running.</summary>
internal static class TurnOrders
{
    private const double Pause = 0.75;

    /// <summary>The actor of <paramref name="schedule"/> with the turns in the place of their orders, less the bows when there's no <paramref name="bow"/>.</summary>
    public static Actor For(ActorSchedule schedule, GameEmote? bow)
    {
        var (position, rotation, _) = schedule.Actor;
        var orders = new List<Order>();
        double After(double pause) =>
            orders.Count == 0 ? pause : schedule.With(new Actor(position, rotation, orders)).End + pause;
        float Facing(float degrees) => Angles.Wrap(rotation + Angles.Radians(degrees));

        // On the spot: out to the left and back to the right, wider each time, then half round twice. A positive angle is to the left.
        foreach (var degrees in new[] { 45f, 0f, 90f, 0f, 135f, 0f, 180f, 0f, -45f, 0f, -90f, 0f, -135f, 0f })
            orders.Add(new MoveOrder(After(Pause), position, Gait.Walk, Facing(degrees)));

        // Between emotes, straight from one into the next.
        foreach (var degrees in new[] { 90f, -90f, 180f, 0f })
        {
            if (bow is not null)
                orders.Add(new EmoteOrder(null, bow.Id, new EmoteLength.Times(1), Facing(degrees)));
        }

        // After a walk and after a run, there and back.
        var ahead = Vector3.Transform(Vector3.UnitZ, Quaternion.CreateFromAxisAngle(Vector3.UnitY, rotation));
        orders.Add(new MoveOrder(After(Pause), position + (4f * ahead), Gait.Walk, Facing(90f)));
        orders.Add(new MoveOrder(After(Pause), position, Gait.Walk, Facing(0f)));
        orders.Add(new MoveOrder(After(Pause), position + (8f * ahead), Gait.Run, Facing(-90f)));
        orders.Add(new MoveOrder(After(Pause), position, Gait.Run, Facing(0f)));
        return new Actor(position, rotation, [.. orders]);
    }
}
#endif
