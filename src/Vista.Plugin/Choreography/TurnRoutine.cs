#if DEBUG
using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.Camera;

namespace Vista.Plugin.Choreography;

/// <summary>A routine of turns: on the spot by growing angles to either side, between emotes, and after walking and running.</summary>
internal static class TurnRoutine
{
    private const double Pause = 0.75;

    /// <summary>The actor of <paramref name="schedule"/> with the turns in the place of their actions, less the bows when there's no <paramref name="bow"/>.</summary>
    public static Actor For(ActorSchedule schedule, GameEmote? bow)
    {
        var (position, rotation, _) = schedule.Actor;
        var actions = new List<ActorAction>();
        double After(double pause) =>
            actions.Count == 0 ? pause : schedule.With(new Actor(position, rotation, actions)).End + pause;
        float Facing(float degrees) => Angles.Wrap(rotation + Angles.Radians(degrees));

        // On the spot: out to the left and back to the right, wider each time, then half round twice. A positive angle is to the left.
        foreach (var degrees in new[] { 45f, 0f, 90f, 0f, 135f, 0f, 180f, 0f, -45f, 0f, -90f, 0f, -135f, 0f })
            actions.Add(new MoveAction(After(Pause), position, Gait.Walk, Facing(degrees)));

        // Between emotes, straight from one into the next.
        foreach (var degrees in new[] { 90f, -90f, 180f, 0f })
        {
            if (bow is not null)
                actions.Add(new EmoteAction(null, bow.Id, new EmoteLength.Times(1), Facing(degrees)));
        }

        // After a walk and after a run, there and back.
        var ahead = Vector3.Transform(Vector3.UnitZ, Quaternion.CreateFromAxisAngle(Vector3.UnitY, rotation));
        actions.Add(new MoveAction(After(Pause), position + (4f * ahead), Gait.Walk, Facing(90f)));
        actions.Add(new MoveAction(After(Pause), position, Gait.Walk, Facing(0f)));
        actions.Add(new MoveAction(After(Pause), position + (8f * ahead), Gait.Run, Facing(-90f)));
        actions.Add(new MoveAction(After(Pause), position, Gait.Run, Facing(0f)));
        return new Actor(position, rotation, [.. actions]);
    }
}
#endif
