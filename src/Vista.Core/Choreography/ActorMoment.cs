using System.Numerics;

namespace Vista.Core.Choreography;

/// <summary>An actor at one time: where, which way (within (−π, π]), doing what, the emote while emoting, when the animation showing began, the index of the action under way, null between actions, the seconds into the animation at its own speed, how many times its own speed it plays at, and whether they stand on the ground under them.</summary>
public readonly record struct ActorMoment(
    Vector3 Position,
    float Rotation,
    Activity Activity,
    EmoteAction? Emote,
    double Began,
    int? ActionIndex,
    double Into,
    float Pace,
    bool Grounded = true
)
{
    /// <summary>The moment as a single play of the run of its emote under way, for an emote played again by playing it afresh each run.</summary>
    public ActorMoment InItsRun(EmoteRun run)
    {
        if (Activity != Activity.Emoting || Emote is not { Repeats: true } action)
            return this;
        var shift = run.RunAt(Into) * run.Seconds;
        return this with
        {
            Emote = action with { Length = new EmoteLength.Times(1) },
            Began = Began + shift,
            Into = Into - shift,
        };
    }
}
