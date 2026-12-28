#if DEBUG
using System.Globalization;
using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Choreography;
using static System.FormattableString;

namespace Vista.Core.SelfTest;

/// <summary>Whether each game-side check in GPose passed; a null reading is one the game couldn't give, and fails.</summary>
public static class SelfTestStageRules
{
    /// <summary>How far the ground may be from the lead's feet, in yalms.</summary>
    public const float GroundUnderLead = 0.05f;

    /// <summary>How far the ground at a start or mark may be from the lead's height, in yalms: well inside <see cref="Footing.Reach"/>, so feet follow a gentle slope to it, but not up a wall or into a pit.</summary>
    public const float GroundAtPlace = 1f;

    /// <summary>How far an actor may be from where they should be, in yalms.</summary>
    public const float PlaceDistance = 0.01f;

    /// <summary>How far an actor may face from the way they should, in radians.</summary>
    public const float PlaceRadians = 0.01f;

    private const string NotRead = "not read";

    /// <summary>Passes when the ground is under the lead's feet and near their height at every one of <paramref name="places"/>; a null height is no ground found.</summary>
    public static SelfTestResult Ground(
        float? leadY,
        float? underLead,
        IReadOnlyList<(string Place, float? Height)> places
    )
    {
        const string check = SelfTestChecks.Ground;
        if (leadY is not { } feet)
            return SelfTestResult.Fail(check, $"the lead's height {NotRead}");
        if (underLead is not { } ground)
            return SelfTestResult.Fail(check, "no ground found under the lead");
        if (!(MathF.Abs(ground - feet) <= GroundUnderLead))
            return SelfTestResult.Fail(
                check,
                Invariant($"{Drop(feet, ground, "0.000")} the lead, expected within {GroundUnderLead:0.##} y")
            );
        if (places.Count == 0)
            return SelfTestResult.Fail(check, $"starts and marks {NotRead}");
        foreach (var (place, height) in places)
        {
            if (height is not { } found)
                return SelfTestResult.Fail(check, $"no ground found at {place}");
            if (!(MathF.Abs(found - feet) <= GroundAtPlace))
                return SelfTestResult.Fail(
                    check,
                    Invariant(
                        $"{Drop(feet, found, "0.000")} the lead at {place}, expected within {GroundAtPlace:0.##} y"
                    )
                );
        }

        return SelfTestResult.Pass(check, $"{Drop(feet, ground, "0.00")} the lead");
    }

    /// <summary>Passes when each actor read is where and how they were asked to stand, with their model on them less its draw offset.</summary>
    public static SelfTestResult Placing(IReadOnlyList<(Vector3 Asked, float AskedRotation, ActorRead? Read)> placed)
    {
        const string check = SelfTestChecks.Placing;
        if (placed.Count == 0)
            return SelfTestResult.Fail(check, NotRead);
        var (furthest, mostTurned, furthestModel) = (0f, 0f, 0f);
        for (var i = 0; i < placed.Count; i++)
        {
            var (asked, askedRotation, reading) = placed[i];
            var place = $"place {i + 1}";
            if (reading is not { } read)
                return SelfTestResult.Fail(check, $"{place}: {NotRead}");
            var off = Vector3.Distance(asked, read.Position);
            var turned = MathF.Abs(Angles.Delta(askedRotation, read.Rotation));
            var model = Vector3.Distance(ModelOn(read), read.ModelPosition);
            var wrong =
                TooFar("actor", off, PlaceDistance)
                ?? TooTurned("actor", turned, PlaceRadians)
                ?? TooFar("model", model, SeenPlace.Held);
            if (wrong is not null)
                return SelfTestResult.Fail(check, $"{place}: {wrong}");
            furthest = MathF.Max(furthest, off);
            mostTurned = MathF.Max(mostTurned, turned);
            furthestModel = MathF.Max(furthestModel, model);
        }

        return SelfTestResult.Pass(
            check,
            Invariant(
                $"{placed.Count} of {placed.Count} places; actor within {furthest:0.000} y and {mostTurned:0.000} rad, model within {furthestModel:0.000} y"
            )
        );
    }

    /// <summary>Passes when each move took the model away from where it's expected, and it was later read back there; <c>Moved</c> is the model read straight after the move.</summary>
    public static SelfTestResult ModelPutBack(IReadOnlyList<(Vector3? Moved, Vector3 Expected, Vector3? Read)> moves)
    {
        const string check = SelfTestChecks.ModelPutBack;
        if (moves.Count == 0)
            return SelfTestResult.Fail(check, NotRead);
        var furthest = 0f;
        for (var i = 0; i < moves.Count; i++)
        {
            var move = $"move {i + 1}";
            if (moves[i].Moved is not { } moved || moves[i].Read is not { } read)
                return SelfTestResult.Fail(check, $"{move}: {NotRead}");
            if (!SeenPlace.Apart(moved, moves[i].Expected))
                return SelfTestResult.Fail(check, $"{move}: the model didn't move");
            var left = Vector3.Distance(moves[i].Expected, read);
            if (TooFar("model", left, SeenPlace.Held) is { } wrong)
                return SelfTestResult.Fail(check, $"{move}: {wrong}");
            furthest = MathF.Max(furthest, left);
        }

        return SelfTestResult.Pass(
            check,
            Invariant($"{moves.Count} of {moves.Count} moves put back, within {furthest:0.000} y")
        );
    }

    /// <summary>Passes when the camera's character lookup saw the model at each place it was put.</summary>
    public static SelfTestResult ModelSeen(IReadOnlyList<(Vector3 Model, Vector3? Seen)> moves)
    {
        const string check = SelfTestChecks.ModelSeen;
        if (moves.Count == 0)
            return SelfTestResult.Fail(check, NotRead);
        var furthest = 0f;
        for (var i = 0; i < moves.Count; i++)
        {
            var move = $"move {i + 1}";
            var model = moves[i].Model;
            if (moves[i].Seen is not { } seen)
                return SelfTestResult.Fail(check, $"{move}: {NotRead}");
            var off = Vector3.Distance(model, seen);
            if (!(off <= SeenPlace.Held))
                return SelfTestResult.Fail(
                    check,
                    Invariant(
                        $"{move}: seen at {Show(seen)}, {off:0.000} y from the model at {Show(model)}, expected within {SeenPlace.Held:0.##} y"
                    )
                );
            furthest = MathF.Max(furthest, off);
        }

        return SelfTestResult.Pass(
            check,
            Invariant($"{moves.Count} of {moves.Count} moves seen, within {furthest:0.000} y")
        );
    }

    /// <summary>Passes when the lead is as they were before Vista took hold, naming the first thing that differs.</summary>
    public static SelfTestResult LettingGo(ActorRead? before, ActorRead? after)
    {
        const string check = SelfTestChecks.LettingGo;
        if (before is not { } was)
            return SelfTestResult.Fail(check, $"{NotRead} before taking hold");
        if (after is not { } now)
            return SelfTestResult.Fail(check, $"{NotRead} after letting go");
        var wrong =
            TooFar("actor", Vector3.Distance(was.Position, now.Position), PlaceDistance)
            ?? TooTurned("actor", MathF.Abs(Angles.Delta(was.Rotation, now.Rotation)), PlaceRadians)
            ?? TooFar("model", Vector3.Distance(was.ModelPosition, now.ModelPosition), SeenPlace.Held)
            ?? TooTurned("model", MathF.Abs(Angles.Delta(was.ModelFacing, now.ModelFacing)), PlaceRadians)
            ?? TooFar("draw offset", Vector3.Distance(was.DrawOffset, now.DrawOffset), PlaceDistance)
            ?? (was.Mode == now.Mode ? null : $"mode {now.Mode}, was {was.Mode}")
            ?? (
                was.ModeParam == now.ModeParam
                    ? null
                    : $"mode {now.Mode}'s parameter {now.ModeParam}, was {was.ModeParam}"
            )
            ?? (was.Timeline == now.Timeline ? null : $"animation {now.Timeline}, was {was.Timeline}");
        return wrong is null
            ? SelfTestResult.Pass(check, "place, facing, model, draw offset, mode and animation as they were")
            : SelfTestResult.Fail(check, wrong);
    }

    /// <summary>Where <paramref name="read"/>'s model belongs: on the actor, less its draw offset.</summary>
    public static Vector3 ModelOn(ActorRead read) => read.Position + Turned(read.DrawOffset, read.Rotation);

    /// <summary>How far the ground is below or above the lead's feet.</summary>
    private static string Drop(float feet, float ground, string format) =>
        $"{MathF.Abs(feet - ground).ToString(format, CultureInfo.InvariantCulture)} y {(ground > feet ? "above" : "under")}";

    // Written as "not within", so a reading that isn't a number is too far.
    private static string? TooFar(string part, float off, float limit) =>
        off <= limit ? null : Invariant($"{part} {off:0.000} y off, expected within {limit:0.##} y");

    private static string? TooTurned(string part, float off, float limit) =>
        off <= limit ? null : Invariant($"{part} turned {off:0.000} rad off, expected within {limit:0.##} rad");

    /// <summary>A draw offset turned with an actor about the vertical, worked out here so placing isn't judged by the helper that places the model.</summary>
    private static Vector3 Turned(Vector3 offset, float rotation)
    {
        var (sin, cos) = MathF.SinCos(rotation);
        return new Vector3((offset.X * cos) + (offset.Z * sin), offset.Y, (offset.Z * cos) - (offset.X * sin));
    }

    private static string Show(Vector3 v) => Invariant($"({v.X:0.00}, {v.Y:0.00}, {v.Z:0.00})");
}
#endif
