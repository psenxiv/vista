using System.Numerics;
using Vista.Core.Choreography;

namespace Storybook.Stories;

/// <summary>One performer's part, written in order by when each thing is to be done; refuses one that begins before the last is over.</summary>
internal sealed class Part(string name, Vector2 home, Func<string, EmoteLength, EmoteAction> emote)
{
    /// <summary>The turn speed of a performer who turns to face a way.</summary>
    public const float TurnSharply = 20f;

    // The most a turn on the spot takes, kept free before an emote or after a move.
    private const double Turns = 0.17;

    // Faster than this a part runs; the show breaks into a run sooner, at Show.RunsAbove.
    private const float Jogs = 3.4f;
    private const double Slack = 0.02;

    private readonly List<ActorAction> actions = [];
    private Vector2 place = home;
    private double free;

    /// <summary>What they do.</summary>
    public ActorAction[] Actions => [.. actions];

    /// <summary>Where they are after what's written so far, as X and Z.</summary>
    public Vector2 Place => place;

    /// <summary>Goes somewhere between two times, walking when it's slow enough, then faces a way.</summary>
    public Part Go(double start, Vector2 to, double until, float? facing = null, Gait? gait = null)
    {
        var seconds = until - start - (facing is null ? 0.0 : Turns);
        Follow(start, until, seconds);
        var speed = Vector2.Distance(place, to) / (float)seconds;
        if (speed is < ActionEditing.MinSpeed or > ActionEditing.MaxSpeed)
            throw new InvalidOperationException($"{name} goes at {speed} yalms a second at {start}");
        var mark = new Vector3(to.X, Stage.HeightAt(to), to.Y);
        actions.Add(
            new MoveAction(start, mark, gait ?? (speed > Jogs ? Gait.Run : Gait.Walk), facing)
            {
                Speed = speed,
                TurnSpeed = facing is null ? null : TurnSharply,
            }
        );
        place = to;
        return this;
    }

    /// <summary>Does an emote between two times, facing a way, with up to <paramref name="turns"/> seconds to turn to it.</summary>
    public Part Do(string what, double start, double until, float? facing = null, double turns = Turns)
    {
        var seconds = until - start - (facing is null ? 0.0 : turns);
        Follow(start, until, seconds);
        var done = emote(what, new EmoteLength.Seconds(seconds));
        actions.Add(done with { Start = start, Rotation = facing, TurnSpeed = facing is null ? null : TurnSharply });
        return this;
    }

    /// <summary>Emotes facing one way after another, for the same time each.</summary>
    public Part DoAround(string what, double start, double until, params float[] facings)
    {
        var each = (until - start) / facings.Length;
        for (var i = 0; i < facings.Length; i++)
            Do(what, start + (i * each), start + ((i + 1) * each), facings[i]);
        return this;
    }

    private void Follow(double start, double until, double seconds)
    {
        if (start < free - Slack || seconds < ActionEditing.MinSeconds)
            throw new InvalidOperationException($"{name} isn't free at {start}, until {free}, or has only {seconds}");
        free = until;
    }
}
