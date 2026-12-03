using System.Buffers.Binary;
using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Tracks.Timing;

namespace Vista.Core.Tracks.Effects;

/// <summary>The Handheld and Shake amounts at a moment, and the sway they add to a camera frame.</summary>
public static class EffectMotion
{
    /// <summary>Seconds after the camera arrives at a point that its effects take to ease in.</summary>
    public const double EffectBlend = 0.5;

    /// <summary>Handheld's largest yaw and pitch at full amount, in degrees.</summary>
    private const float HandheldTurn = 1.5f;

    /// <summary>Handheld's largest roll at full amount, in degrees.</summary>
    private const float HandheldRoll = 1f;

    /// <summary>Handheld's largest move along each of the camera's axes at full amount, in yalms.</summary>
    private const float HandheldShift = 0.04f;

    /// <summary>Shake's largest yaw and pitch at full amount, in degrees.</summary>
    private const float ShakeTurn = 2.5f;

    /// <summary>Shake's largest roll at full amount, in degrees.</summary>
    private const float ShakeRoll = 1.5f;

    /// <summary>Shake's largest move along each of the camera's axes at full amount, in yalms.</summary>
    private const float ShakeShift = 0.12f;

    /// <summary>Sines summed in each channel.</summary>
    private const int Sines = 3;

    /// <summary>Channels each effect sways: yaw, pitch, roll, then right, up and forward.</summary>
    private const int Channels = 6;

    /// <summary>Each sine's share of a channel, slowest first; they sum to 1, so a channel stays within ±1.</summary>
    private static readonly double[] Weights = [0.5, 0.3, 0.2];

    /// <summary>Handheld's frequencies in hertz, per channel in <see cref="Channels"/>' order, all within 0.15 to 0.6 Hz.</summary>
    private static readonly double[][] HandheldHz =
    [
        [0.17, 0.31, 0.53],
        [0.19, 0.37, 0.59],
        [0.15, 0.29, 0.47],
        [0.23, 0.41, 0.57],
        [0.16, 0.33, 0.51],
        [0.18, 0.39, 0.55],
    ];

    /// <summary>Shake's frequencies in hertz, per channel in <see cref="Channels"/>' order, all within 6 to 14 Hz.</summary>
    private static readonly double[][] ShakeHz =
    [
        [6.3, 9.1, 13.7],
        [7.1, 10.3, 12.9],
        [6.7, 8.9, 13.3],
        [7.7, 11.3, 13.9],
        [6.1, 9.7, 12.3],
        [8.3, 10.9, 13.1],
    ];

    /// <summary>Handheld's sway at full amount.</summary>
    private static readonly Sway Handheld = new(HandheldTurn, HandheldRoll, HandheldShift, HandheldHz, 0);

    /// <summary>Shake's sway at full amount, its phases after Handheld's.</summary>
    private static readonly Sway Shake = new(ShakeTurn, ShakeRoll, ShakeShift, ShakeHz, Channels);

    /// <summary>The effects at <paramref name="shotTime"/>: the last point reached's, eased in from the point before's over <see cref="EffectBlend"/> or until the next point arrives.</summary>
    public static CameraEffects AmountsAt(Track track, TrackEvaluator evaluator, double shotTime)
    {
        var count = track.Points.Count;
        if (count == 0)
            return CameraEffects.None;

        var time = (float)shotTime;
        var point = 0;
        while (point + 1 < count && evaluator.PointSeconds(point + 1) <= time)
            point++;
        var after = track.Timing[point].Effects;
        if (point == 0)
            return after;
        var before = track.Timing[point - 1].Effects;
        if (before == after)
            return after;

        var arrive = evaluator.PointSeconds(point);
        var blend = (float)EffectBlend;
        if (point + 1 < count)
            blend = MathF.Min(blend, evaluator.PointSeconds(point + 1) - arrive);
        var share = Hermite.Smoothstep(Fraction.Between(time, arrive, arrive + blend, 1f));
        if (share >= 1f)
            return after;
        return new CameraEffects(
            float.Lerp(before.Handheld, after.Handheld, share),
            float.Lerp(before.Shake, after.Shake, share)
        );
    }

    /// <summary><paramref name="frame"/> swayed by the effects at <paramref name="shotTime"/>, the sway following <paramref name="clock"/>; the frame itself when there are none.</summary>
    public static CameraState Apply(
        CameraState frame,
        Track track,
        TrackEvaluator evaluator,
        double shotTime,
        double clock
    )
    {
        var amounts = AmountsAt(track, evaluator, shotTime);
        if (!amounts.Any)
            return frame;

        var seed = Seed(track.Id);
        var (handTurn, handShift) = Handheld.At(amounts.Handheld, seed, clock);
        var (shakeTurn, shakeShift) = Shake.At(amounts.Shake, seed, clock);
        var turn = handTurn + shakeTurn;
        var shift = handShift + shakeShift;

        var rotation = CameraRotation.FromBasis(frame.LookAt - frame.Position, frame.Up);
        var forward = CameraRotation.Forward(rotation);
        var up = CameraRotation.Up(rotation);
        var right = Vector3.Cross(forward, up);
        var position = frame.Position + (right * shift.X) + (up * shift.Y) + (forward * shift.Z);
        var swayed = Quaternion.Concatenate(CameraRotation.FromAngles(turn.X, turn.Y, turn.Z), rotation);
        return CameraState.FromRotation(position, swayed, frame.Fov);
    }

    /// <summary>The noise's seed from a track's id, the same on every run.</summary>
    private static ulong Seed(Guid id)
    {
        Span<byte> bytes = stackalloc byte[16];
        id.TryWriteBytes(bytes);
        return Mix(BinaryPrimitives.ReadUInt64LittleEndian(bytes))
            ^ BinaryPrimitives.ReadUInt64LittleEndian(bytes[8..]);
    }

    /// <summary>Sine <paramref name="index"/>'s phase in radians, spread evenly over a turn by the seed.</summary>
    private static double Phase(ulong seed, int index) =>
        (Mix(seed + ((ulong)(index + 1) * Golden)) >> 11) * (Math.Tau / (1UL << 53));

    /// <summary>The SplitMix64 step's odd increment: 2^64 over the golden ratio.</summary>
    private const ulong Golden = 0x9E3779B97F4A7C15;

    /// <summary>SplitMix64's finaliser: scrambles every bit of <paramref name="z"/> into every bit of the result.</summary>
    private static ulong Mix(ulong z)
    {
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
        return z ^ (z >> 31);
    }

    /// <summary>One effect's sway at full amount: its largest turn and roll in degrees, its largest move in yalms, its frequencies, and its first channel among the seeded phases.</summary>
    private sealed record Sway(float Turn, float Roll, float Shift, double[][] Hz, int FirstChannel)
    {
        /// <summary>The yaw, pitch and roll in radians and the move along right, up and forward at <paramref name="amount"/> and <paramref name="clock"/>.</summary>
        public (Vector3 Turn, Vector3 Shift) At(float amount, ulong seed, double clock)
        {
            var turn = Angles.Radians(Turn) * amount;
            var roll = Angles.Radians(Roll) * amount;
            var shift = Shift * amount;
            return (
                new Vector3(
                    Channel(0, seed, clock) * turn,
                    Channel(1, seed, clock) * turn,
                    Channel(2, seed, clock) * roll
                ),
                new Vector3(Channel(3, seed, clock), Channel(4, seed, clock), Channel(5, seed, clock)) * shift
            );
        }

        /// <summary>Channel <paramref name="channel"/>'s noise at <paramref name="clock"/>, within ±1.</summary>
        private float Channel(int channel, ulong seed, double clock)
        {
            var hz = Hz[channel];
            var first = (FirstChannel + channel) * Sines;
            var sum = 0.0;
            for (var i = 0; i < Sines; i++)
                sum += Weights[i] * Math.Sin((Math.Tau * hz[i] * clock) + Phase(seed, first + i));
            return (float)sum;
        }
    }
}
