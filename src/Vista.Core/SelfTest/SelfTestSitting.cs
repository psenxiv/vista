#if DEBUG
using System.Numerics;
using Vista.Core.Choreography;
using static System.FormattableString;

namespace Vista.Core.SelfTest;

/// <summary>Whether <paramref name="actor"/>, while they sit, is in the game's <paramref name="seatedMode"/> for the seat with their body drawn where it puts them, past the first frames.</summary>
public sealed class SelfTestSitting(string actor, byte seatedMode)
{
    // The game's mode parameters for the two seats, stated here so the check isn't judged by the numbers Vista seats with.
    private const byte ChairParam = 2;
    private const byte GroundParam = 1;

    private readonly SelfTestFrames frames = new(SelfTestChecks.Sitting, [actor]);
    private readonly SelfTestWorst body = new("y");
    private int read;
    private int? satOn;

    /// <summary>The largest error past the first frames, and the first frame that was right, for the log.</summary>
    public string Facts =>
        $"{SelfTestChecks.Sitting}: largest {body}; first right on frame {(satOn is { } frame ? Invariant($"{frame}") : "none")} of {read}; {frames.Failed} of {frames.Judged} failed";

    /// <summary>Judges a frame at <paramref name="time"/> seconds in which the actor is to sit as <paramref name="seat"/> has it; a null reading is one the game couldn't give.</summary>
    public void Check(double time, ActorSitting seat, ActorRead? reading)
    {
        read++;
        var off = reading is { } now ? Vector3.Distance(Body(now, seat), now.ModelPosition) : 0f;
        var wrong = Wrong(seat, reading, off);
        if (wrong is null)
            satOn ??= read;
        if (read <= SelfTestTimelineRules.Changeover)
            return;
        if (reading is not null)
            body.See(actor, time, off);
        frames.Judge(actor, time, wrong);
    }

    /// <summary>The check's result.</summary>
    public SelfTestResult Result() =>
        frames.Result(Invariant($"in the seated mode, body within {body.Off:0.000} y of its place"));

    private string? Wrong(ActorSitting seat, ActorRead? reading, float off)
    {
        if (reading is not { } now)
            return "not read";
        if (seat.Kind is not { } kind)
            return "no seat to judge by";
        var param = kind == SeatKind.Chair ? ChairParam : GroundParam;
        if (now.Mode != seatedMode || now.ModeParam != param)
            return $"mode {now.Mode} {now.ModeParam}, expected {seatedMode} {param}";
        return off <= SeenPlace.Held
            ? null
            : Invariant($"body {off:0.000} y off its place, expected within {SeenPlace.Held:0.##} y");
    }

    /// <summary>Where the body is to be drawn: on a chair, up from the actor by the seat's height and back by its depth, and on the ground, on them.</summary>
    private static Vector3 Body(ActorRead now, ActorSitting seat) =>
        SelfTestStageRules.ModelOn(
            now with
            {
                DrawOffset = seat.Kind == SeatKind.Chair ? new Vector3(0f, seat.Height, -seat.Depth) : Vector3.Zero,
            }
        );
}
#endif
