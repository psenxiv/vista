using System.Text.Json.Serialization;
using Vista.Core.Scenes;
using static Vista.Core.Scenes.FileJson;

namespace Vista.Core.Choreography;

/// <summary>Reads and writes the file the actors and their actions are kept in.</summary>
public static class ChoreographyJson
{
    /// <summary>The file format this version writes and the only one it reads.</summary>
    public const int Format = 1;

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

    /// <summary>The entries as indented JSON.</summary>
    public static string Write(IReadOnlyList<ActorEntry> entries) =>
        FileJson.Write(new ChoreographyFile(Format, ToDtos(entries)));

    /// <summary>The entries in <paramref name="json"/>; throws InvalidDataException when it's malformed or another format.</summary>
    public static IReadOnlyList<ActorEntry> Read(string json) => ReadDtos(Parse<ChoreographyFile>(json, Format).Actors);

    /// <summary>The actors as they are written in a file.</summary>
    internal static List<ActorDto> ToDtos(IReadOnlyList<ActorEntry> entries) => entries.Select(FromEntry).ToList();

    /// <summary>The actors in <paramref name="dtos"/>; throws InvalidDataException when one is out of range or two share an id.</summary>
    internal static List<ActorEntry> ReadDtos(IReadOnlyList<ActorDto?> dtos)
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
            entry.Who.Territory,
            FromVector(entry.Actor.Position),
            entry.Actor.Rotation,
            entry.Actor.Actions.Select(FromAction).ToList(),
            entry.Placed,
            entry.Actor.Floats
        );

    private static ActorEntry ToEntry(ActorDto actor) =>
        new(
            actor.Id,
            new ActorCharacter(actor.Name, actor.World, actor.Kind, actor.Race, actor.Index, actor.Territory),
            new Actor(ToVector(actor.Position), actor.Rotation, Each(actor.Actions, ToAction)) { Floats = actor.Floats }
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
        if ((actions.Count == 0 && !entry.Placed) || !ActionEditing.StartsAllowed(actions))
            throw new InvalidDataException(
                "An actor has no actions and wasn't placed, or one is missing a start of its own."
            );
        return entry;
    }

    private sealed record ChoreographyFile(int Format, IReadOnlyList<ActorDto?> Actors);

    /// <summary>An actor as a file holds it.</summary>
    internal sealed record ActorDto(
        int Id,
        string Name,
        ushort World,
        CharacterKind Kind,
        int Race,
        int Index,
        uint Territory,
        VectorDto Position,
        float Rotation,
        IReadOnlyList<ActionDto?> Actions,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Placed = false,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Floats = false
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
