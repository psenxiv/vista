using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using CsCheck;
using Vista.Core.Blocking;
using Xunit;
using static Vista.Tests.Blocking.BlockingFixtures;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Blocking;

public class BlockingJsonTests
{
    /// <summary>One actor with every kind of order and length, and one with none of the optional values.</summary>
    private const string File = """
        {
          "format": 1,
          "parts": [
            {
              "id": 4,
              "name": "Wol",
              "world": 74,
              "kind": "Player",
              "race": 101,
              "index": 201,
              "territory": 132,
              "position": { "x": 1.5, "y": -2, "z": 3.25 },
              "rotation": 0.5,
              "orders": [
                {
                  "kind": "walk",
                  "start": 2.5,
                  "rotation": -1.5,
                  "turnSpeed": 4,
                  "mark": { "x": 4, "y": 5, "z": 6 },
                  "speed": 1.25
                },
                { "kind": "emote", "start": null, "rotation": 1, "turnSpeed": 2, "emote": 16, "length": { "kind": "times", "count": 3 } },
                { "kind": "emote", "start": null, "rotation": null, "turnSpeed": null, "emote": 50, "length": { "kind": "seconds", "seconds": 7.5 } },
                { "kind": "emote", "start": 40, "rotation": null, "turnSpeed": null, "emote": 50, "length": { "kind": "open" } },
                { "kind": "run", "start": 60, "rotation": null, "turnSpeed": null, "mark": { "x": 0, "y": 0, "z": 9 } }
              ]
            },
            {
              "id": 2,
              "name": "",
              "world": 0,
              "kind": "EventNpc",
              "race": 0,
              "index": 203,
              "territory": 0,
              "position": { "x": 0, "y": 0, "z": 0 },
              "rotation": 0,
              "orders": [
                { "kind": "emote", "start": 0, "rotation": null, "turnSpeed": null, "emote": 16, "length": { "kind": "open" } }
              ]
            }
          ]
        }
        """;

    private static readonly IReadOnlyList<BlockingPart> Parts =
    [
        new(
            4,
            new CastMember("Wol", 74, ActorKind.Player, 101, 201, 132),
            new Actor(
                new Vector3(1.5f, -2f, 3.25f),
                0.5f,
                [
                    new MoveOrder(2.5, new Vector3(4f, 5f, 6f), Gait.Walk, -1.5f) { Speed = 1.25f, TurnSpeed = 4f },
                    new EmoteOrder(null, 16, new EmoteLength.Times(3), 1f) { TurnSpeed = 2f },
                    new EmoteOrder(null, 50, new EmoteLength.Seconds(7.5)),
                    new EmoteOrder(40.0, 50, new EmoteLength.Open()),
                    new MoveOrder(60.0, new Vector3(0f, 0f, 9f), Gait.Run),
                ]
            )
        ),
        new(
            2,
            new CastMember("", 0, ActorKind.EventNpc, 0, 203, 0),
            new Actor(Vector3.Zero, 0f, [new EmoteOrder(0.0, 16, new EmoteLength.Open())])
        ),
    ];

    // Record equality compares lists by reference, so the orders are compared by element and then swapped in.
    private static void SameParts(IReadOnlyList<BlockingPart> expected, IReadOnlyList<BlockingPart> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        foreach (var (want, got) in expected.Zip(actual))
        {
            Assert.Equal(want.Actor.Orders, got.Actor.Orders);
            Assert.Equal(want, got with { Actor = got.Actor with { Orders = want.Actor.Orders } });
        }
    }

    [Fact]
    public void AFileIsReadBack() => SameParts(Parts, BlockingJson.Read(File));

    [Fact]
    public void AFileIsWrittenAsItIsRead() =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(File), JsonNode.Parse(BlockingJson.Write(Parts))));

    [Fact]
    public void AFileOfNobodyIsReadBack() => Assert.Empty(BlockingJson.Read(BlockingJson.Write([])));

    private static readonly Gen<(CastMember Who, Actor Actor)[]> AnyCast = Gen.Select(AnyWho, AnyActor).Array[0, 4];

    [Fact]
    [Trait("Category", "Property")]
    public void WhateverActorsDoIsReadBackAsItWasWritten() =>
        AnyCast.Sample(
            cast =>
            {
                var parts = cast.Select((c, i) => new BlockingPart(i + 1, c.Who, c.Actor)).ToList();
                SameParts(parts, BlockingJson.Read(BlockingJson.Write(parts)));
            },
            iter: 1000,
            print: Kept<(CastMember Who, Actor Actor)[]>(cast =>
                string.Join(
                    "\n",
                    cast.Select(c =>
                        $"{c.Who}\n{c.Actor.Position} {c.Actor.Rotation}\n{string.Join("\n", c.Actor.Orders)}"
                    )
                )
            )
        );

    [Theory]
    [InlineData("orders/1/length/count", "1")]
    [InlineData("orders/1/length/count", "99")]
    [InlineData("orders/2/length/seconds", "0.1")]
    [InlineData("orders/2/length/seconds", "600")]
    [InlineData("orders/0/speed", "0.1")]
    [InlineData("orders/0/speed", "20")]
    // 10 and 1440 degrees in radians.
    [InlineData("orders/0/turnSpeed", "0.17453293")]
    [InlineData("orders/0/turnSpeed", "25.132742")]
    [InlineData("orders/0/start", "0")]
    [InlineData("race", "0")]
    [InlineData("id", "1")]
    public void AValueAtTheEdgeOfItsRangeIsRead(string path, string value) =>
        Assert.Equal(2, BlockingJson.Read(With(path, value)).Count);

    [Theory]
    // Out of range.
    [InlineData("orders/1/length/count", "0")]
    [InlineData("orders/1/length/count", "100")]
    [InlineData("orders/1/length/count", "1.5")]
    [InlineData("orders/2/length/seconds", "0.09")]
    [InlineData("orders/2/length/seconds", "600.1")]
    [InlineData("orders/0/speed", "0.09")]
    [InlineData("orders/0/speed", "20.1")]
    [InlineData("orders/0/turnSpeed", "0.1744")]
    [InlineData("orders/0/turnSpeed", "25.14")]
    [InlineData("orders/1/turnSpeed", "0")]
    [InlineData("orders/0/start", "-0.1")]
    [InlineData("orders/3/start", "-1")]
    [InlineData("race", "-1")]
    [InlineData("id", "0")]
    [InlineData("world", "65536")]
    // Too large for its type, so not finite once read.
    [InlineData("position/x", "1e39")]
    [InlineData("position/y", "1e39")]
    [InlineData("position/z", "-1e39")]
    [InlineData("rotation", "1e39")]
    [InlineData("orders/0/mark/x", "1e39")]
    [InlineData("orders/0/mark/y", "-1e39")]
    [InlineData("orders/0/mark/z", "1e39")]
    [InlineData("orders/0/rotation", "1e39")]
    [InlineData("orders/0/start", "1e309")]
    [InlineData("orders/3/start", "1e309")]
    [InlineData("orders/0/speed", "1e39")]
    [InlineData("orders/0/turnSpeed", "1e39")]
    [InlineData("orders/2/length/seconds", "1e309")]
    [InlineData("rotation", "\"NaN\"")]
    // Not one of the kinds there are.
    [InlineData("kind", "\"Companion\"")]
    [InlineData("kind", "1")]
    [InlineData("kind", "\"BattleNpc, EventNpc\"")]
    [InlineData("orders/0/kind", "\"fly\"")]
    [InlineData("orders/0/kind", "0")]
    [InlineData("orders/1/length/kind", "\"twice\"")]
    // Two kinds at once, which read together as one past the last.
    [InlineData("orders/0/kind", "\"run, emote\"")]
    [InlineData("orders/1/length/kind", "\"seconds, open\"")]
    // Null where there must be a value.
    [InlineData("name", "null")]
    [InlineData("kind", "null")]
    [InlineData("position", "null")]
    [InlineData("orders", "null")]
    [InlineData("orders/0", "null")]
    [InlineData("orders/0/mark", "null")]
    [InlineData("orders/1/emote", "null")]
    [InlineData("orders/1/length", "null")]
    [InlineData("orders/1/length/count", "null")]
    [InlineData("orders/2/length/seconds", "null")]
    // A first order with no start of its own, and one joined after an open emote.
    [InlineData("orders/0/start", "null")]
    [InlineData("orders/4/start", "null")]
    // A part with no orders, and two parts of one id.
    [InlineData("orders", "[]")]
    [InlineData("id", "2")]
    public void AMalformedValueIsRefused(string path, string value) => Refused(With(path, value));

    [Theory]
    [InlineData("id")]
    [InlineData("name")]
    [InlineData("world")]
    [InlineData("kind")]
    [InlineData("race")]
    [InlineData("index")]
    [InlineData("territory")]
    [InlineData("position")]
    [InlineData("position/z")]
    [InlineData("rotation")]
    [InlineData("orders")]
    [InlineData("orders/0/kind")]
    [InlineData("orders/0/start")]
    [InlineData("orders/0/rotation")]
    [InlineData("orders/0/turnSpeed")]
    [InlineData("orders/0/mark")]
    [InlineData("orders/1/emote")]
    [InlineData("orders/1/length")]
    [InlineData("orders/1/length/kind")]
    [InlineData("orders/1/length/count")]
    [InlineData("orders/2/length/seconds")]
    public void AMissingValueIsRefused(string path) => Refused(With(path, null));

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("""{ "parts": [] }""")]
    [InlineData("""{ "format": 0, "parts": [] }""")]
    [InlineData("""{ "format": 2, "parts": [] }""")]
    [InlineData("""{ "format": "1", "parts": [] }""")]
    [InlineData("""{ "format": 1 }""")]
    [InlineData("""{ "format": 1, "parts": null }""")]
    [InlineData("""{ "format": 1, "parts": [null] }""")]
    public void AnythingElseIsRefused(string json) => Refused(json);

    private static void Refused(string json) => Assert.Throws<InvalidDataException>(() => BlockingJson.Read(json));

    /// <summary><see cref="File"/> with a value of its first part replaced by <paramref name="json"/>, or taken away when that's null.</summary>
    private static string With(string path, string? json)
    {
        // Numbers are put in as text, since one too large can't be held as a number.
        const string Placeholder = "put in below";
        var root = JsonNode.Parse(File)!;
        var steps = path.Split('/');
        var parent = steps[..^1].Aggregate(root["parts"]![0]!, (node, step) => Child(node, step)!);
        Assert.True(parent is JsonArray || parent.AsObject().ContainsKey(steps[^1]), path);
        if (json is null)
            parent.AsObject().Remove(steps[^1]);
        else if (parent is JsonArray items)
            items[Index(steps[^1])] = Placeholder;
        else
            parent[steps[^1]] = Placeholder;
        return root.ToJsonString().Replace($"\"{Placeholder}\"", json);
    }

    private static JsonNode? Child(JsonNode node, string step) => node is JsonArray ? node[Index(step)] : node[step];

    private static int Index(string step) => int.Parse(step, CultureInfo.InvariantCulture);
}
