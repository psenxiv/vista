using System.Text.Json.Serialization;
using Vista.Core.Camera;
using Vista.Core.Scenes;
using static Vista.Core.Scenes.FileJson;

namespace Vista.Core.Blocking;

/// <summary>Reads and writes the file the actors and their orders are kept in.</summary>
public static class BlockingJson
{
    /// <summary>The file format this version writes and the only one it reads.</summary>
    public const int Format = 1;

    /// <summary>The kinds of order, as a file names them.</summary>
    private enum OrderKind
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

    /// <summary>The parts as indented JSON.</summary>
    public static string Write(IReadOnlyList<BlockingPart> parts) =>
        FileJson.Write(new BlockingFile(Format, parts.Select(FromPart).ToList()));

    /// <summary>The parts in <paramref name="json"/>; throws InvalidDataException when it's malformed or another format.</summary>
    public static IReadOnlyList<BlockingPart> Read(string json)
    {
        var parts = Each(Parse<BlockingFile>(json, Format).Parts, p => Checked(ToPart(p)));
        return parts.DistinctBy(p => p.Id).Count() == parts.Count
            ? parts
            : throw new InvalidDataException("Two actors share an id.");
    }

    private static PartDto FromPart(BlockingPart part) =>
        new(
            part.Id,
            part.Who.Name,
            part.Who.World,
            part.Who.Kind,
            part.Who.Race,
            part.Who.Index,
            part.Who.Territory,
            FromVector(part.Actor.Position),
            part.Actor.Rotation,
            part.Actor.Orders.Select(FromOrder).ToList()
        );

    private static BlockingPart ToPart(PartDto p) =>
        new(
            p.Id,
            new CastMember(p.Name, p.World, p.Kind, p.Race, p.Index, p.Territory),
            new Actor(ToVector(p.Position), p.Rotation, Each(p.Orders, ToOrder))
        );

    private static OrderDto FromOrder(Order order) =>
        order switch
        {
            MoveOrder move => new OrderDto(
                move.Gait == Gait.Walk ? OrderKind.Walk : OrderKind.Run,
                move.Start,
                move.Rotation,
                move.TurnSpeed,
                Mark: FromVector(move.Mark),
                Speed: move.Speed
            ),
            EmoteOrder emote => new OrderDto(
                OrderKind.Emote,
                emote.Start,
                emote.Rotation,
                emote.TurnSpeed,
                Emote: emote.Emote,
                Length: FromLength(emote.Length)
            ),
            _ => throw new ArgumentException("There's no such order.", nameof(order)),
        };

    private static Order ToOrder(OrderDto o) =>
        o switch
        {
            { Kind: OrderKind.Walk or OrderKind.Run, Mark: { } mark } => new MoveOrder(
                o.Start,
                ToVector(mark),
                o.Kind == OrderKind.Walk ? Gait.Walk : Gait.Run,
                o.Rotation
            )
            {
                Speed = o.Speed,
                TurnSpeed = o.TurnSpeed,
            },
            { Kind: OrderKind.Emote, Emote: { } emote, Length: { } length } => new EmoteOrder(
                o.Start,
                emote,
                ToLength(length),
                o.Rotation
            )
            {
                TurnSpeed = o.TurnSpeed,
            },
            _ => throw new InvalidDataException("An order is missing what its kind needs."),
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

    /// <summary>The part when every value is within its limits and its orders can be laid out; throws InvalidDataException otherwise.</summary>
    private static BlockingPart Checked(BlockingPart part)
    {
        var (position, rotation, orders) = part.Actor;
        if (part.Id < 1 || part.Who.Race < 0 || !Enum.IsDefined(part.Who.Kind))
            throw new InvalidDataException("An actor has a value out of range.");
        if (!Vectors.IsFinite(position) || !float.IsFinite(rotation) || !orders.All(OrderEditing.InLimits))
            throw new InvalidDataException("An actor's start or one of their orders is out of range.");
        if (orders.Count == 0 || !OrderEditing.StartsAllowed(orders))
            throw new InvalidDataException("An actor has no orders, or one is missing a start of its own.");
        return part;
    }

    private sealed record BlockingFile(int Format, IReadOnlyList<PartDto?> Parts);

    private sealed record PartDto(
        int Id,
        string Name,
        ushort World,
        ActorKind Kind,
        int Race,
        int Index,
        uint Territory,
        VectorDto Position,
        float Rotation,
        IReadOnlyList<OrderDto?> Orders
    );

    private sealed record OrderDto(
        OrderKind Kind,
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
