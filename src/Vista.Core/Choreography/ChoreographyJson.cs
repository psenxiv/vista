using System.Text.Json.Serialization;
using Vista.Core.Camera;
using Vista.Core.Scenes;
using static Vista.Core.Scenes.FileJson;

namespace Vista.Core.Choreography;

/// <summary>Reads and writes the file the actors and their actions are kept in.</summary>
public static class ChoreographyJson
{
    /// <summary>The file format this version writes and the only one it reads.</summary>
    public const int Format = 1;

    /// <summary>The kinds of action, as a file names them.</summary>
    private enum ActionKind
    {
        [JsonStringEnumMemberName("walk")]
        Walk,

        [JsonStringEnumMemberName("run")]
        Run,

        [JsonStringEnumMemberName("emote")]
        Emote,
    }

    /// <summary>The kinds of length, as a file names them.</summary>
    private enum LengthKind
    {
        [JsonStringEnumMemberName("times")]
        Times,

        [JsonStringEnumMemberName("seconds")]
        Seconds,

        [JsonStringEnumMemberName("open")]
        Open,
    }

    /// <summary>The entries as indented JSON.</summary>
    public static string Write(IReadOnlyList<ActorEntry> entries) =>
        FileJson.Write(new ChoreographyFile(Format, entries.Select(FromEntry).ToList()));

    /// <summary>The entries in <paramref name="json"/>; throws InvalidDataException when it's malformed or another format.</summary>
    public static IReadOnlyList<ActorEntry> Read(string json)
    {
        var entries = Each(Parse<ChoreographyFile>(json, Format).Actors, p => Checked(ToEntry(p)));
        return entries.DistinctBy(p => p.Id).Count() == entries.Count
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
            entry.Who.Territory,
            FromVector(entry.Actor.Position),
            entry.Actor.Rotation,
            entry.Actor.Actions.Select(FromAction).ToList()
        );

    private static ActorEntry ToEntry(ActorDto p) =>
        new(
            p.Id,
            new ActorCharacter(p.Name, p.World, p.Kind, p.Race, p.Index, p.Territory),
            new Actor(ToVector(p.Position), p.Rotation, Each(p.Actions, ToAction))
        );

    private static ActionDto FromAction(ActorAction action) =>
        action switch
        {
            MoveAction move => new ActionDto(
                move.Gait == Gait.Walk ? ActionKind.Walk : ActionKind.Run,
                move.Start,
                move.Rotation,
                move.TurnSpeed,
                Mark: FromVector(move.Mark),
                Speed: move.Speed
            ),
            EmoteAction emote => new ActionDto(
                ActionKind.Emote,
                emote.Start,
                emote.Rotation,
                emote.TurnSpeed,
                Emote: emote.Emote,
                Length: FromLength(emote.Length)
            ),
            _ => throw new ArgumentException("There's no such action.", nameof(action)),
        };

    private static ActorAction ToAction(ActionDto o) =>
        o switch
        {
            { Kind: ActionKind.Walk or ActionKind.Run, Mark: { } mark } => new MoveAction(
                o.Start,
                ToVector(mark),
                o.Kind == ActionKind.Walk ? Gait.Walk : Gait.Run,
                o.Rotation
            )
            {
                Speed = o.Speed,
                TurnSpeed = o.TurnSpeed,
            },
            { Kind: ActionKind.Emote, Emote: { } emote, Length: { } length } => new EmoteAction(
                o.Start,
                emote,
                ToLength(length),
                o.Rotation
            )
            {
                TurnSpeed = o.TurnSpeed,
            },
            _ => throw new InvalidDataException("An action is missing what its kind needs."),
        };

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
        if (entry.Id < 1 || entry.Who.Race < 0 || !Enum.IsDefined(entry.Who.Kind))
            throw new InvalidDataException("An actor has a value out of range.");
        if (!Vectors.IsFinite(position) || !float.IsFinite(rotation) || !actions.All(ActionEditing.InLimits))
            throw new InvalidDataException("An actor's start or one of their actions is out of range.");
        if (actions.Count == 0 || !ActionEditing.StartsAllowed(actions))
            throw new InvalidDataException("An actor has no actions, or one is missing a start of its own.");
        return entry;
    }

    private sealed record ChoreographyFile(int Format, IReadOnlyList<ActorDto?> Actors);

    private sealed record ActorDto(
        int Id,
        string Name,
        ushort World,
        CharacterKind Kind,
        int Race,
        int Index,
        uint Territory,
        VectorDto Position,
        float Rotation,
        IReadOnlyList<ActionDto?> Actions
    );

    private sealed record ActionDto(
        ActionKind Kind,
        double? Start,
        float? Rotation,
        float? TurnSpeed,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] VectorDto? Mark = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? Speed = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] uint? Emote = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] LengthDto? Length = null
    );

    private sealed record LengthDto(
        LengthKind Kind,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Count = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Seconds = null
    );
}
