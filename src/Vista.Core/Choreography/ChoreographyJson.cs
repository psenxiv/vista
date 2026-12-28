using System.Text.Json.Serialization;
using static Vista.Core.Scenes.FileJson;

namespace Vista.Core.Choreography;

/// <summary>Maps a scene's choreographies, their actors and their actions to and from what a scene file holds.</summary>
public static class ChoreographyJson
{
    /// <summary>The largest id an actor can have, which leaves plenty to give out above it.</summary>
    private const int MaxId = 1_000_000;

    /// <summary>The kinds of action, as a file names them.</summary>
    internal enum ActionKind
    {
        [JsonStringEnumMemberName("walk")]
        Walk,

        [JsonStringEnumMemberName("run")]
        Run,

        [JsonStringEnumMemberName("emote")]
        Emote,
    }

    /// <summary>The kinds of target, as a file names them.</summary>
    internal enum TargetKind
    {
        [JsonStringEnumMemberName("none")]
        None,

        [JsonStringEnumMemberName("actor")]
        Actor,

        [JsonStringEnumMemberName("character")]
        Character,

        [JsonStringEnumMemberName("camera")]
        Camera,
    }

    /// <summary>The kinds of length, as a file names them.</summary>
    internal enum LengthKind
    {
        [JsonStringEnumMemberName("times")]
        Times,

        [JsonStringEnumMemberName("seconds")]
        Seconds,

        [JsonStringEnumMemberName("open")]
        Open,
    }

    /// <summary>The choreographies as they are written in a file.</summary>
    internal static List<ChoreographyDto> ToDtos(IReadOnlyList<SceneChoreography> choreographies) =>
        choreographies
            .Select(c => new ChoreographyDto(c.Id, c.Name, c.PlaylistId, c.Actors.Select(FromEntry).ToList()))
            .ToList();

    /// <summary>The choreographies in <paramref name="dtos"/>, and <paramref name="selected"/> or the first's id when none has it; throws InvalidDataException when there are none, two share an id, or an actor is out of range.</summary>
    internal static (List<SceneChoreography> Choreographies, Guid Selected) Read(
        IReadOnlyList<ChoreographyDto?> dtos,
        Guid selected
    )
    {
        var choreographies = Each(dtos, c => new SceneChoreography(c.Id, c.Name, c.Playlist, ReadActors(c.Actors)));
        if (choreographies.Count == 0)
            throw new InvalidDataException("A scene needs a timeline.");
        if (choreographies.Select(c => c.Id).Distinct().Count() != choreographies.Count)
            throw new InvalidDataException("Two timelines share an id.");
        return (choreographies, choreographies.Any(c => c.Id == selected) ? selected : choreographies[0].Id);
    }

    /// <summary>The actors in <paramref name="dtos"/>; throws InvalidDataException when one is out of range or two share an id.</summary>
    private static List<ActorEntry> ReadActors(IReadOnlyList<ActorDto?> dtos)
    {
        var entries = Each(dtos, actor => Checked(ToEntry(actor)));
        return entries.DistinctBy(entry => entry.Id).Count() == entries.Count
            ? entries
            : throw new InvalidDataException("Two actors share an id.");
    }

    private static ActorDto FromEntry(ActorEntry entry) =>
        new(
            entry.Id,
            entry.Who.Name,
            entry.Who.World,
            entry.Who.Kind,
            entry.Who.Race,
            entry.Who.Index,
            FromVector(entry.Actor.Position),
            entry.Actor.Rotation,
            entry.Actor.Actions.Select(FromAction).ToList(),
            entry.Placed,
            entry.Actor.Floats,
            entry.Actor.Targets.Count == 0 ? null : entry.Actor.Targets.Points.Select(FromTarget).ToList(),
            entry.Actor.Expressions.Count == 0
                ? null
                : entry
                    .Actor.Expressions.Points.Select(flag => new ExpressionDto(flag.Time, flag.Value.Emote))
                    .ToList(),
            entry.Actor.Sitting.Count == 0
                ? null
                : entry
                    .Actor.Sitting.Points.Select(flag => new SittingDto(
                        flag.Time,
                        flag.Value.Kind,
                        flag.Value.Pose,
                        flag.Value.Height,
                        flag.Value.Depth
                    ))
                    .ToList(),
            entry.Actor.Label
        );

    private static ActorEntry ToEntry(ActorDto actor) =>
        new(
            actor.Id,
            new ActorCharacter(actor.Name, actor.World, actor.Kind, actor.Race, actor.Index),
            new Actor(ToVector(actor.Position), actor.Rotation, Each(actor.Actions, ToAction))
            {
                Floats = actor.Floats,
                Targets = ToTargets(actor.Targets),
                Expressions = ToExpressions(actor.Expressions),
                Sitting = ToSitting(actor.Sitting),
                Label = ActorLabels.Of(actor.Label),
            }
        )
        {
            Placed = actor.Placed,
        };

    private static ActionDto FromAction(ActorAction action) =>
        action switch
        {
            MoveAction move => new ActionDto(
                move.Gait == Gait.Walk ? ActionKind.Walk : ActionKind.Run,
                move.Start,
                move.Rotation,
                move.TurnSpeed,
                Mark: FromVector(move.Mark),
                Speed: move.Speed,
                SetOffSpeed: move.SetOffSpeed,
                Floats: move.Floats
            ),
            EmoteAction emote => new ActionDto(
                ActionKind.Emote,
                emote.Start,
                emote.Rotation,
                emote.TurnSpeed,
                Emote: emote.Emote,
                Length: FromLength(emote.Length),
                Skip: emote.Skip == 0.0 ? null : emote.Skip
            ),
            _ => throw new ArgumentException("There's no such action.", nameof(action)),
        };

    private static ActorAction ToAction(ActionDto action) =>
        action switch
        {
            { Kind: ActionKind.Walk or ActionKind.Run, Mark: { } mark } => new MoveAction(
                action.Start,
                ToVector(mark),
                action.Kind == ActionKind.Walk ? Gait.Walk : Gait.Run,
                action.Rotation
            )
            {
                Speed = action.Speed,
                TurnSpeed = action.TurnSpeed,
                SetOffSpeed = action.SetOffSpeed,
                Floats = action.Floats,
            },
            { Kind: ActionKind.Emote, Emote: { } emote, Length: { } length } => new EmoteAction(
                action.Start,
                emote,
                ToLength(length),
                action.Rotation
            )
            {
                TurnSpeed = action.TurnSpeed,
                Skip = action.Skip ?? 0.0,
            },
            _ => throw new InvalidDataException("An action is missing what its kind needs."),
        };

    private static TargetDto FromTarget(ChangePoint<ActorTarget> flag) =>
        flag.Value switch
        {
            TargetRow row => new TargetDto(flag.Time, TargetKind.Actor, Row: row.Row),
            TargetCharacter character => new TargetDto(
                flag.Time,
                TargetKind.Character,
                Name: character.Who.Name,
                World: character.Who.World,
                Character: character.Who.Kind
            ),
            TargetCamera => new TargetDto(flag.Time, TargetKind.Camera),
            _ => new TargetDto(flag.Time, TargetKind.None),
        };

    /// <summary>The flags in <paramref name="dtos"/>; throws InvalidDataException when one has a time or value out of range or is missing what its kind needs.</summary>
    private static ChangePoints<ActorTarget> ToTargets(IReadOnlyList<TargetDto?>? dtos) =>
        dtos is null
            ? ChangePoints<ActorTarget>.None
            : new ChangePoints<ActorTarget>(
                Each(dtos, flag => new ChangePoint<ActorTarget>(flag.Time, ToTarget(flag)))
            );

    private static ActorTarget ToTarget(TargetDto flag)
    {
        if (!InRange(flag.Time))
            throw new InvalidDataException("A target has a time out of range.");
        return flag switch
        {
            { Kind: TargetKind.None } => ActorTarget.Nobody,
            { Kind: TargetKind.Camera } => ActorTarget.Camera,
            { Kind: TargetKind.Actor, Row: { } row } => row is < 1 or > MaxId
                ? throw new InvalidDataException("A target has a row out of range.")
                : new TargetRow(row),
            { Kind: TargetKind.Character, Name: { } name, World: { } world, Character: { } kind } => Enum.IsDefined(
                kind
            )
                ? new TargetCharacter(new ActorCharacter(name, world, kind, 0, 0))
                : throw new InvalidDataException("A target has a character kind out of range."),
            _ => throw new InvalidDataException("A target is missing what its kind needs."),
        };
    }

    /// <summary>The flags in <paramref name="dtos"/>; throws InvalidDataException when one has a time out of range.</summary>
    private static ChangePoints<ActorExpression> ToExpressions(IReadOnlyList<ExpressionDto?>? dtos) =>
        dtos is null
            ? ChangePoints<ActorExpression>.None
            : new ChangePoints<ActorExpression>(
                Each(
                    dtos,
                    flag =>
                        InRange(flag.Time)
                            ? new ChangePoint<ActorExpression>(flag.Time, new ActorExpression(flag.Emote))
                            : throw new InvalidDataException("An expression has a time out of range.")
                )
            );

    /// <summary>The flags in <paramref name="dtos"/>; throws InvalidDataException when one has a time, kind, pose, height or depth out of range.</summary>
    private static ChangePoints<ActorSitting> ToSitting(IReadOnlyList<SittingDto?>? dtos) =>
        dtos is null
            ? ChangePoints<ActorSitting>.None
            : new ChangePoints<ActorSitting>(
                Each(
                    dtos,
                    flag =>
                        InRange(flag.Time)
                        && (flag.Kind is not { } kind || Enum.IsDefined(kind))
                        && flag.Pose >= 0
                        && InSeatRange(flag.Height, SeatPlace.MinHeight, SeatPlace.MaxHeight)
                        && InSeatRange(flag.Depth, SeatPlace.MinDepth, SeatPlace.MaxDepth)
                            ? new ChangePoint<ActorSitting>(
                                flag.Time,
                                new ActorSitting(flag.Kind, flag.Pose, flag.Height, flag.Depth)
                            )
                            : throw new InvalidDataException("A sitting has a value out of range.")
                )
            );

    private static bool InSeatRange(float value, float min, float max) =>
        float.IsFinite(value) && value >= min && value <= max;

    /// <summary>True when a flag's time is one a flag can have.</summary>
    private static bool InRange(double time) => double.IsFinite(time) && time is >= 0.0 and <= ActionEditing.MaxStart;

    private static LengthDto FromLength(EmoteLength length) =>
        length switch
        {
            EmoteLength.Times times => new LengthDto(LengthKind.Times, Count: times.Count),
            EmoteLength.Seconds seconds => new LengthDto(LengthKind.Seconds, Seconds: seconds.Value),
            _ => new LengthDto(LengthKind.Open),
        };

    private static EmoteLength ToLength(LengthDto length) =>
        length switch
        {
            { Kind: LengthKind.Times, Count: { } count } => new EmoteLength.Times(count),
            { Kind: LengthKind.Seconds, Seconds: { } seconds } => new EmoteLength.Seconds(seconds),
            { Kind: LengthKind.Open } => new EmoteLength.Open(),
            _ => throw new InvalidDataException("A length is missing what its kind needs."),
        };

    /// <summary>The entry when every value is within its limits and its actions can be laid out; throws InvalidDataException otherwise.</summary>
    private static ActorEntry Checked(ActorEntry entry)
    {
        var (position, rotation, actions) = entry.Actor;
        if (entry.Id is < 1 or > MaxId || entry.Who.Race < 0 || !Enum.IsDefined(entry.Who.Kind))
            throw new InvalidDataException("An actor has a value out of range.");
        if (!ActionEditing.InReach(position) || !float.IsFinite(rotation) || !actions.All(ActionEditing.InLimits))
            throw new InvalidDataException("An actor's start or one of their actions is out of range.");
        if (
            (
                actions.Count == 0
                && !entry.Placed
                && entry.Actor.Targets.Count == 0
                && entry.Actor.Expressions.Count == 0
                && entry.Actor.Sitting.Count == 0
            ) || !ActionEditing.StartsAllowed(actions)
        )
            throw new InvalidDataException(
                "An actor has no actions, targets, expressions or sitting and wasn't placed, or one is missing a start of its own."
            );
        return entry;
    }

    /// <summary>A choreography as a file holds it.</summary>
    internal sealed record ChoreographyDto(Guid Id, string Name, Guid? Playlist, IReadOnlyList<ActorDto?> Actors);

    /// <summary>An actor as a file holds it.</summary>
    internal sealed record ActorDto(
        int Id,
        string Name,
        ushort World,
        CharacterKind Kind,
        int Race,
        int Index,
        VectorDto Position,
        float Rotation,
        IReadOnlyList<ActionDto?> Actions,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Placed = false,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Floats = false,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            IReadOnlyList<TargetDto?>? Targets = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            IReadOnlyList<ExpressionDto?>? Expressions = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
            IReadOnlyList<SittingDto?>? Sitting = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Label = null
    );

    /// <summary>A flag where an actor's target changes, as a file holds it.</summary>
    internal sealed record TargetDto(
        double Time,
        TargetKind Kind,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Row = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ushort? World = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CharacterKind? Character = null
    );

    /// <summary>A flag where an actor's expression changes, as a file holds it, by its Emote row id.</summary>
    internal sealed record ExpressionDto(double Time, uint Emote);

    /// <summary>A flag where an actor's sitting changes, as a file holds it; no kind is standing.</summary>
    internal sealed record SittingDto(
        double Time,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SeatKind? Kind = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int Pose = 0,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] float Height = 0f,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] float Depth = 0f
    );

    internal sealed record ActionDto(
        ActionKind Kind,
        double? Start,
        float? Rotation,
        float? TurnSpeed,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] VectorDto? Mark = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? Speed = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? SetOffSpeed = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] uint? Emote = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] LengthDto? Length = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Skip = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Floats = false
    );

    internal sealed record LengthDto(
        LengthKind Kind,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Count = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Seconds = null
    );
}
