using System.Globalization;
using System.Numerics;
using Vista.Core.Camera;

namespace Vista.Core.Tracks.Playback;

/// <summary>Finds the snaps in <paramref name="duration"/> seconds of a shot from its <paramref name="frame"/> at any moment, passing through the frames <paramref name="shown"/>, in time order, when it has been played.</summary>
/// <remarks>Frames alone can't tell a snap from a fast turn at any frame rate, so <paramref name="frame"/> fills in between them; a shown frame that isn't where the shot has it is a snap itself.</remarks>
public sealed class SnapFinder(
    Func<double, CameraState> frame,
    double duration,
    IReadOnlyList<(double Time, CameraState Frame)>? shown = null
)
{
    /// <summary>How many times as far as the view itself turns the picture may turn to keep level near straight up: 10, above the 9 of a half turn planned over a vertical passage (half a turn over 30° of view, peaking at 1.5 times that average as it eases).</summary>
    public const float SpinPerTurn = 10f;

    /// <summary>The longest a change is first measured over when looking for steps, in seconds.</summary>
    private const double StepWindow = 0.01;

    /// <summary>Halvings of a window that changes more than its floor, each keeping the half that changes more.</summary>
    private const int StepHalvings = 8;

    /// <summary>The facing's step floor, 0.3°, as the distance between unit directions, 2·sin(θ/2), which is θ to within 1e-7 here.</summary>
    private const float FacingStepFloor = 0.3f * Angles.Degree;

    /// <summary>The position's step floor, in yalms.</summary>
    private const float PositionStepFloor = 0.05f;

    /// <summary>The field of view's step floor, 0.1° in radians.</summary>
    private const float FovStepFloor = 0.1f * Angles.Degree;

    /// <summary>The smallest change in the picture's up, as the distance between unit ups, looked at for a step: 0.1°.</summary>
    private const float UpStepFloor = 0.1f * Angles.Degree;

    /// <summary>Every step in the facing, as the distance between unit directions.</summary>
    public IReadOnlyList<MotionStep> FacingSteps() => Steps(Turn, FacingStepFloor);

    /// <summary>Every step in the position, in yalms.</summary>
    private List<MotionStep> PositionSteps() =>
        Steps((a, b) => Vector3.Distance(a.Position, b.Position), PositionStepFloor);

    /// <summary>Every step in the field of view, in radians.</summary>
    private List<MotionStep> FovSteps() => Steps((a, b) => MathF.Abs(a.Fov - b.Fov), FovStepFloor);

    /// <summary>Every step in the picture's up, as the distance between unit ups, however far the facing turns with it.</summary>
    public IReadOnlyList<MotionStep> UpSteps() => Steps((a, b) => Vector3.Distance(a.Up, b.Up), UpStepFloor);

    /// <summary>Every step in the picture's up, leaving out any where the facing turns at least a tenth as far (<see cref="SpinPerTurn"/>) in the same moment: keeping level as the view whips round, as it does where a path doubles back.</summary>
    public IReadOnlyList<MotionStep> PictureSteps() =>
        [.. UpSteps().Where(step => !(step.Size <= step.Turn * SpinPerTurn))];

    /// <summary>Every snap in the facing, position, field of view and picture, described with its size and time.</summary>
    public IReadOnlyList<string> Snaps() =>
        [
            .. FacingSteps().Select(s => Invariant($"facing turns {Degrees(s.Size):0.###}° at {s.Time:0.####} s")),
            .. PositionSteps().Select(s => Invariant($"position jumps {s.Size:0.###} yalms at {s.Time:0.####} s")),
            .. FovSteps()
                .Select(s => Invariant($"field of view pops {Angles.Degrees(s.Size):0.###}° at {s.Time:0.####} s")),
            .. PictureSteps().Select(s => Invariant($"picture turns {Degrees(s.Size):0.###}° at {s.Time:0.####} s")),
        ];

    /// <summary>Every step in what <paramref name="distance"/> measures, steps within 10 ms of each other counting once at the larger size.</summary>
    private List<MotionStep> Steps(Func<CameraState, CameraState, float> distance, float floor)
    {
        var steps = new List<MotionStep>();
        var (from, start) = (0.0, frame(0.0));
        foreach (var (time, given) in shown ?? [])
        {
            AddSteps(steps, distance, floor, (from, start), (time, given));
            (from, start) = (time, given);
        }

        if (from < duration)
            AddSteps(steps, distance, floor, (from, start), (duration, frame(duration)));
        return steps;
    }

    /// <summary>Adds the steps from one known frame to the next, looked for a window at a time.</summary>
    private void AddSteps(
        List<MotionStep> steps,
        Func<CameraState, CameraState, float> distance,
        float floor,
        (double Time, CameraState Frame) from,
        (double Time, CameraState Frame) to
    )
    {
        // A smooth change shrinks with the interval it's measured over; a step doesn't. Wherever the channel changes more
        // than its floor in a window, halve the interval 8 times, keeping the half that changes more: a smooth change falls
        // to about 1/256 of what it was, a step stays whole.
        var start = from.Frame;
        for (var i = 0; i == 0 || from.Time + (i * StepWindow) < to.Time; i++)
        {
            var (a, b) = (from.Time + (i * StepWindow), Math.Min(from.Time + ((i + 1) * StepWindow), to.Time));
            var end = b < to.Time ? frame(b) : to.Frame;
            var change = distance(start, end);
            if (!(change < floor))
            {
                var (fa, fb) = (start, end);
                for (var h = 0; h < StepHalvings; h++)
                {
                    var m = (a + b) / 2;
                    var fm = frame(m);
                    (a, b, fa, fb) = distance(fa, fm) >= distance(fm, fb) ? (a, m, fa, fm) : (m, b, fm, fb);
                }

                var left = distance(fa, fb);
                if (StandsOut(distance, (a, fa), (b, fb), left))
                {
                    if (steps.Count > 0 && a - steps[^1].Time <= StepWindow)
                        steps[^1] = steps[^1] with { Size = MathF.Max(steps[^1].Size, left) };
                    else
                        steps.Add(new MotionStep(a, left, Turn(fa, fb)));
                }
            }

            start = end;
        }
    }

    /// <summary>True when the change of <paramref name="left"/> from <paramref name="a"/> to <paramref name="b"/> is over a quarter of the change over the window centred on it, or isn't a number.</summary>
    /// <remarks>Centred on the change, not the window it was found in: a fast turn moves in small steps from rounding, and a window holding only its first or last few would take one for a snap. The change on either side counts when it's more than the whole window's, as where a turn comes straight back.</remarks>
    private bool StandsOut(
        Func<CameraState, CameraState, float> distance,
        (double Time, CameraState Frame) a,
        (double Time, CameraState Frame) b,
        float left
    )
    {
        var middle = (a.Time + b.Time) / 2;
        var first = frame(Math.Max(middle - (StepWindow / 2), 0.0));
        var last = frame(Math.Min(middle + (StepWindow / 2), duration));
        var eitherSide = MathF.Max(distance(first, a.Frame), distance(b.Frame, last));
        return !(left <= MathF.Max(distance(first, last), eitherSide) / 4);
    }

    private static float Turn(CameraState a, CameraState b) => Vector3.Distance(a.Forward, b.Forward);

    /// <summary>The angle, in degrees, between unit directions <paramref name="distance"/> apart.</summary>
    private static float Degrees(float distance) => Angles.Degrees(2f * MathF.Asin(MathF.Min(distance / 2f, 1f)));

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
