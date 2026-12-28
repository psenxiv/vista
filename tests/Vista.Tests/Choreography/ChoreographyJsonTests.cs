using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using CsCheck;
using Vista.Core.Choreography;
using Vista.Core.Scenes;
using Vista.Core.Tracks;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Choreography;

public class ChoreographyJsonTests
{
    /// <summary>The actors of a choreography: one with every kind of action and length, floating, one with none of the optional values, and one placed with no actions.</summary>
    private const string ActorsJson = """
        {
          "actors": [
            {
              "id": 4,
              "name": "Wol",
              "world": 74,
              "kind": "Player",
              "race": 101,
              "index": 201,
              "position": { "x": 1.5, "y": -2, "z": 3.25 },
              "rotation": 0.5,
              "actions": [
                {
                  "kind": "walk",
                  "start": 2.5,
                  "rotation": -1.5,
                  "turnSpeed": 4,
                  "mark": { "x": 4, "y": 5, "z": 6 },
                  "speed": 1.25,
                  "setOffSpeed": 3,
                  "floats": true
                },
                { "kind": "emote", "start": null, "rotation": 1, "turnSpeed": 2, "emote": 16, "length": { "kind": "times", "count": 3 }, "skip": 0.25 },
                { "kind": "emote", "start": null, "rotation": null, "turnSpeed": null, "emote": 50, "length": { "kind": "seconds", "seconds": 7.5 } },
                { "kind": "emote", "start": 40, "rotation": null, "turnSpeed": null, "emote": 50, "length": { "kind": "open" } },
                { "kind": "run", "start": 60, "rotation": null, "turnSpeed": null, "mark": { "x": 0, "y": 0, "z": 9 } }
              ],
              "floats": true
            },
            {
              "id": 2,
              "name": "",
              "world": 0,
              "kind": "EventNpc",
              "race": 0,
              "index": 203,
              "position": { "x": 0, "y": 0, "z": 0 },
              "rotation": 0,
              "actions": [
                { "kind": "emote", "start": 0, "rotation": null, "turnSpeed": null, "emote": 16, "length": { "kind": "open" } }
              ]
            },
            {
              "id": 7,
              "name": "Placed",
              "world": 74,
              "kind": "Player",
              "race": 101,
              "index": 205,
              "position": { "x": 2, "y": 0, "z": -1 },
              "rotation": 1,
              "actions": [],
              "placed": true
            }
          ]
        }
        """;

    private static readonly IReadOnlyList<ActorEntry> Actors =
    [
        new(
            4,
            new ActorCharacter("Wol", 74, CharacterKind.Player, 101, 201),
            new Actor(
                new Vector3(1.5f, -2f, 3.25f),
                0.5f,
                [
                    new MoveAction(2.5, new Vector3(4f, 5f, 6f), Gait.Walk, -1.5f)
                    {
                        Speed = 1.25f,
                        TurnSpeed = 4f,
                        SetOffSpeed = 3f,
                        Floats = true,
                    },
                    new EmoteAction(null, 16, new EmoteLength.Times(3), 1f) { TurnSpeed = 2f, Skip = 0.25 },
                    new EmoteAction(null, 50, new EmoteLength.Seconds(7.5)),
                    new EmoteAction(40.0, 50, new EmoteLength.Open()),
                    new MoveAction(60.0, new Vector3(0f, 0f, 9f), Gait.Run),
                ]
            )
            {
                Floats = true,
            }
        ),
        new(
            2,
            new ActorCharacter("", 0, CharacterKind.EventNpc, 0, 203),
            new Actor(Vector3.Zero, 0f, [new EmoteAction(0.0, 16, new EmoteLength.Open())])
        ),
        new(
            7,
            new ActorCharacter("Placed", 74, CharacterKind.Player, 101, 205),
            new Actor(new Vector3(2f, 0f, -1f), 1f, [])
        )
        {
            Placed = true,
        },
    ];

    // Record equality compares lists by reference, so the actions are compared by element and then swapped in.
    private static void SameActors(IReadOnlyList<ActorEntry> expected, IReadOnlyList<ActorEntry> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        foreach (var (want, got) in expected.Zip(actual))
        {
            Assert.Equal(want.Actor.Actions, got.Actor.Actions);
            Assert.Equal(want, got with { Actor = got.Actor with { Actions = want.Actor.Actions } });
        }
    }

    [Fact]
    public void ActorsAreReadBack() => SameActors(Actors, Read(File));

    [Fact]
    public void ActorsAreWrittenAsTheyAreRead() =>
        Assert.True(
            JsonNode.DeepEquals(
                JsonNode.Parse(File)!["choreographies"]![0]!["actors"],
                JsonNode.Parse(SceneJson.Write(SceneWith(Actors)))!["choreographies"]![0]!["actors"]
            )
        );

    [Fact]
    public void AnOlderFilesTerritoryIsReadPastAndNotWritten()
    {
        // Older files gave each actor the territory it was made in; it's an unknown field now, so the actors read as they would without it.
        var actors = JsonNode.Parse(ActorsJson)!["actors"]!.AsArray();
        foreach (var actor in actors)
            actor!["territory"] = 132;
        var read = Read(FileWithActors(actors));

        SameActors(Actors, read);
        Assert.DoesNotContain("territory", SceneJson.Write(SceneWith(read)), StringComparison.Ordinal);
    }

    private static Actor WithFlags(params ChangePoint<ActorTarget>[] flags) =>
        new(Vector3.Zero, 0f, [Emote(start: 0.0)]) { Targets = new ChangePoints<ActorTarget>(flags) };

    [Fact]
    public void TargetsRoundTrip()
    {
        var actor = WithFlags(
            new ChangePoint<ActorTarget>(0.0, ActorTarget.Nobody),
            new ChangePoint<ActorTarget>(1.5, new TargetRow(2)),
            new ChangePoint<ActorTarget>(
                3.0,
                new TargetCharacter(new ActorCharacter("Aster Vale", 74, CharacterKind.Player, 0, 0))
            ),
            new ChangePoint<ActorTarget>(4.25, ActorTarget.Camera)
        );
        var entries = new[] { new ActorEntry(1, Someone, actor) };

        var read = Read(SceneJson.Write(SceneWith(entries)));

        Assert.Equal(actor.Targets, read[0].Actor.Targets);
    }

    [Fact]
    public void NoTargetsWritesNoField()
    {
        var written = JsonNode.Parse(SceneJson.Write(SceneWith(Actors)))!["choreographies"]![0]!["actors"]!.AsArray();

        Assert.All(written, actor => Assert.False(actor!.AsObject().ContainsKey("targets")));
    }

    [Fact]
    public void AnOlderFileFormatThreeReadsNoTargets() =>
        Assert.All(Read(File), entry => Assert.Equal(0, entry.Actor.Targets.Count));

    [Theory]
    [InlineData("""{ "time": -1, "kind": "camera" }""")]
    [InlineData("""{ "time": 1, "kind": "actor", "row": 0 }""")]
    [InlineData("""{ "time": 1, "kind": "actor" }""")]
    [InlineData("""{ "time": 1, "kind": "character", "world": 74, "character": "Player" }""")]
    // A row past the highest id, 1,000,000.
    [InlineData("""{ "time": 1, "kind": "actor", "row": 1000001 }""")]
    // Two kinds at once, which read together as 1 | 2 = 3, past the last.
    [InlineData(
        """{ "time": 1, "kind": "character", "name": "Wol", "world": 74, "character": "BattleNpc, EventNpc" }"""
    )]
    public void ATargetOutOfRangeOrMissingWhatItNeedsIsRefused(string flag) => Refused(WithFlag(flag));

    [Theory]
    // The latest a flag can be, a day: 86,400 s.
    [InlineData("""{ "time": 86400, "kind": "camera" }""", 86400.0)]
    // The lowest and highest row ids, 1 and 1,000,000.
    [InlineData("""{ "time": 1, "kind": "actor", "row": 1 }""", 1.0)]
    [InlineData("""{ "time": 1, "kind": "actor", "row": 1000000 }""", 1.0)]
    public void ATargetAtItsLimitsIsRead(string flag, double time) =>
        Assert.Equal(time, Read(WithFlag(flag))[0].Actor.Targets.Points[0].Time, 1e-9);

    /// <summary><see cref="File"/> with its first actor given the one flag <paramref name="flag"/>.</summary>
    private static string WithFlag(string flag)
    {
        var root = JsonNode.Parse(File)!;
        root["choreographies"]![0]!["actors"]![0]!["targets"] = new JsonArray(JsonNode.Parse(flag));
        return root.ToJsonString();
    }

    [Fact]
    public void AnActorWithOnlyFlagsAndNotPlacedIsRead()
    {
        var root = JsonNode.Parse(File)!;
        var actor = root["choreographies"]![0]!["actors"]![0]!;
        actor["actions"] = new JsonArray();
        actor["targets"] = new JsonArray(JsonNode.Parse("""{ "time": 1, "kind": "camera" }"""));

        Assert.Equal(1, Read(root.ToJsonString())[0].Actor.Targets.Count);
    }

    [Fact]
    public void ExpressionsRoundTrip()
    {
        var actor = WithFlags() with
        {
            Expressions = new ChangePoints<ActorExpression>([
                new ChangePoint<ActorExpression>(1.5, Smile),
                new ChangePoint<ActorExpression>(4.0, ActorExpression.None),
            ]),
        };

        var read = Read(SceneJson.Write(SceneWith([new ActorEntry(1, Someone, actor)])));

        Assert.Equal(actor.Expressions, read[0].Actor.Expressions);
    }

    [Fact]
    public void AnUnknownExpressionIsKept()
    {
        var read = Read(WithExpression("""{ "time": 1, "emote": 999999 }"""));

        var written = Read(SceneJson.Write(SceneWith(read)));

        Assert.Equal(new ActorExpression(999999), written[0].Actor.Expressions.Points[0].Value);
    }

    [Fact]
    public void AFileWithoutExpressionsLoadsWithNone()
    {
        var read = Read(File);

        Assert.All(read, entry => Assert.Equal(0, entry.Actor.Expressions.Count));
        Assert.DoesNotContain("\"expressions\"", SceneJson.Write(SceneWith(read)), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AnActorWithOnlyExpressionsLoads()
    {
        var root = JsonNode.Parse(File)!;
        var actor = root["choreographies"]![0]!["actors"]![0]!;
        actor["actions"] = new JsonArray();
        actor["expressions"] = new JsonArray(JsonNode.Parse("""{ "time": 1, "emote": 69 }"""));

        Assert.Equal(1, Read(root.ToJsonString())[0].Actor.Expressions.Count);
    }

    [Fact]
    public void ALabelIsReadBack()
    {
        var labelled = WithFlags() with { Label = "Lead" };
        var entries = new[] { new ActorEntry(1, Someone, labelled), new ActorEntry(2, Someone, WithFlags()) };

        var read = Read(SceneJson.Write(SceneWith(entries)));

        Assert.Equal(["Lead", null], read.Select(entry => entry.Actor.Label));
    }

    [Fact]
    public void AFilesBlankLabelIsNone()
    {
        var root = JsonNode.Parse(File)!;
        root["choreographies"]![0]!["actors"]![0]!["label"] = "  ";

        Assert.Null(Read(root.ToJsonString())[0].Actor.Label);
    }

    [Fact]
    public void AnActorWithNoLabelIsWrittenAsBeforeLabels()
    {
        // As a file from before labels has it, to the letter.
        const string Before = """
                  "actors": [
                    {
                      "id": 7,
                      "name": "Placed",
                      "world": 74,
                      "kind": "Player",
                      "race": 101,
                      "index": 205,
                      "position": {
                        "x": 2,
                        "y": 0,
                        "z": -1
                      },
                      "rotation": 1,
                      "actions": [],
                      "placed": true
                    }
                  ]
            """;

        Assert.Contains(
            Before.ReplaceLineEndings("\n"),
            SceneJson.Write(SceneWith([Actors[2]])).ReplaceLineEndings("\n"),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void SittingRoundTrips()
    {
        var actor = WithFlags() with
        {
            Sitting = new ChangePoints<ActorSitting>([
                new ChangePoint<ActorSitting>(1.5, new ActorSitting(SeatKind.Chair, 2, 0.25f, -0.125f)),
                new ChangePoint<ActorSitting>(3.0, ActorSitting.Standing),
                new ChangePoint<ActorSitting>(4.0, OnGround),
            ]),
        };

        var read = Read(SceneJson.Write(SceneWith([new ActorEntry(1, Someone, actor)])));

        Assert.Equal(actor.Sitting, read[0].Actor.Sitting);
    }

    [Fact]
    public void AFileWithoutSittingLoadsWithNone()
    {
        var read = Read(File);

        Assert.All(read, entry => Assert.Equal(ChangePoints<ActorSitting>.None, entry.Actor.Sitting));
        Assert.DoesNotContain("\"sitting\"", SceneJson.Write(SceneWith(read)), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AnActorWithOnlySittingFlagsLoads()
    {
        var root = JsonNode.Parse(File)!;
        var actor = root["choreographies"]![0]!["actors"]![0]!;
        actor["actions"] = new JsonArray();
        actor["sitting"] = new JsonArray(
            JsonNode.Parse("""{ "time": 1, "kind": "Chair", "pose": 0, "height": 0, "depth": 0 }""")
        );

        Assert.Equal(1, Read(root.ToJsonString())[0].Actor.Sitting.Count);
    }

    [Theory]
    [InlineData("""{ "time": 1, "kind": "Chair", "pose": 0, "height": 1.6, "depth": 0 }""")]
    [InlineData("""{ "time": 1, "kind": "Chair", "pose": 0, "height": -0.6, "depth": 0 }""")]
    [InlineData("""{ "time": 1, "kind": "Ground", "pose": 0, "height": 0, "depth": 1.1 }""")]
    [InlineData("""{ "time": 1, "kind": "Ground", "pose": 0, "height": 0, "depth": -0.6 }""")]
    [InlineData("""{ "time": 1, "kind": "Chair", "pose": -1, "height": 0, "depth": 0 }""")]
    [InlineData("""{ "time": -1, "kind": "Chair", "pose": 0, "height": 0, "depth": 0 }""")]
    public void ASittingOutOfRangeIsRefused(string flag)
    {
        var refused = Assert.Throws<InvalidDataException>(() => SceneJson.Read(WithSitting(flag)));

        Assert.Equal("A sitting has a value out of range.", refused.Message);
    }

    [Theory]
    [InlineData("""{ "time": 1, "kind": "Chair", "pose": 0, "height": "NaN", "depth": 0 }""")]
    [InlineData("""{ "time": 1, "kind": "Sofa", "pose": 0, "height": 0, "depth": 0 }""")]
    public void ASittingThatIsntANumberOrAKindIsRefused(string flag) => Refused(WithSitting(flag));

    /// <summary><see cref="File"/> with its first actor's sitting the one flag <paramref name="flag"/>.</summary>
    private static string WithSitting(string flag)
    {
        var root = JsonNode.Parse(File)!;
        root["choreographies"]![0]!["actors"]![0]!["sitting"] = new JsonArray(JsonNode.Parse(flag));
        return root.ToJsonString();
    }

    [Fact]
    public void ASittingAtTheLimitsLoads()
    {
        var root = JsonNode.Parse(File)!;
        root["choreographies"]![0]!["actors"]![0]!["sitting"] = new JsonArray(
            JsonNode.Parse("""{ "time": 1, "kind": "Chair", "pose": 3, "height": 1.5, "depth": -0.5 }"""),
            JsonNode.Parse("""{ "time": 2, "kind": "Ground", "pose": 0, "height": -0.5, "depth": 1.0 }""")
        );

        var points = Read(root.ToJsonString())[0].Actor.Sitting.Points;

        Assert.Equal(new ActorSitting(SeatKind.Chair, 3, 1.5f, -0.5f), points[0].Value);
        Assert.Equal(new ActorSitting(SeatKind.Ground, 0, -0.5f, 1.0f), points[1].Value);
    }

    [Fact]
    public void AnExpressionTimeOutOfRangeIsRefused() => Refused(WithExpression("""{ "time": -1, "emote": 69 }"""));

    /// <summary><see cref="File"/> with its first actor given the one expression flag <paramref name="flag"/>.</summary>
    private static string WithExpression(string flag)
    {
        var root = JsonNode.Parse(File)!;
        root["choreographies"]![0]!["actors"]![0]!["expressions"] = new JsonArray(JsonNode.Parse(flag));
        return root.ToJsonString();
    }

    [Fact]
    public void AChoreographyOfNobodyIsReadBack() => Assert.Empty(Read(SceneJson.Write(SceneWith([]))));

    /// <summary>A new scene whose one choreography has <paramref name="actors"/>.</summary>
    private static Scene SceneWith(IReadOnlyList<ActorEntry> actors) => WithLocalActors(SceneEditing.New(), actors);

    private static IReadOnlyList<ActorEntry> Read(string json) => SceneJson.Read(json).Choreographies[0].Actors;

    /// <summary>A format 3 scene file whose one choreography has the actors of <see cref="ActorsJson"/>.</summary>
    private static readonly string File = FileWithActors(JsonNode.Parse(ActorsJson)!["actors"]!);

    private static string FileWithActors(JsonNode actors)
    {
        var root = JsonNode.Parse(SceneJson.Write(SceneWith([])))!;
        root["choreographies"]![0]!["actors"] = actors.DeepClone();
        return root.ToJsonString();
    }

    private static readonly Gen<(ActorCharacter Who, Actor Actor, bool Placed)[]> AnyCast = Gen.Select(
        AnyWho,
        AnyActor,
        Gen.Bool
    ).Array[0, 4];

    private static string PrintCast((ActorCharacter Who, Actor Actor, bool Placed)[] cast) =>
        string.Join(
            "\n",
            cast.Select(c =>
                $"{c.Who} placed {c.Placed}\n{c.Actor.Position} {c.Actor.Rotation}\n{string.Join("\n", c.Actor.Actions)}"
            )
        );

    [Fact]
    [Trait("Category", "Property")]
    public void WhateverActorsDoIsReadBackAsItWasWritten() =>
        AnyCast.Sample(
            cast =>
            {
                var entries = cast.Select((c, i) => new ActorEntry(i + 1, c.Who, c.Actor) { Placed = c.Placed })
                    .ToList();
                SameActors(entries, Read(SceneJson.Write(SceneWith(entries))));
            },
            iter: 1000,
            print: Kept<(ActorCharacter Who, Actor Actor, bool Placed)[]>(PrintCast)
        );

    [Fact]
    [Trait("Category", "Property")]
    public void ActorsWrittenAgainstAPlacedTurnedAnchorAreReadBackWhereTheyWere() =>
        Gen.Select(AnyAnchor, AnyCast)
            .Sample(
                t =>
                {
                    var state = EmptyPlaylistSession();
                    state.Edit();
                    Assert.Null(state.AddToEnd(Point(0f)));
                    state.Selection.SelectSceneAnchor();
                    state.BeginLiveEdit();
                    Assert.Null(state.PreviewAnchor(t.Item1, carry: false));
                    state.EndLiveEdit();
                    var world = t
                        .Item2.Select((c, i) => new ActorEntry(i + 1, c.Who, c.Actor) { Placed = c.Placed })
                        .ToList();
                    Assert.Null(state.SetChoreographyActors(world));

                    var read = ChoreographyPlaces.Entries(SceneJson.Read(SceneJson.Write(state.Scene)));

                    Assert.Equal(world.Count, read.Count);
                    foreach (var (want, got) in world.Zip(read))
                    {
                        Assert.Equal(want, got with { Actor = want.Actor });
                        SameEntry(want, got, 1e-3f);
                    }
                },
                iter: 1000,
                print: Kept<(Anchor, (ActorCharacter Who, Actor Actor, bool Placed)[])>(t =>
                    $"{t.Item1}\n{PrintCast(t.Item2)}"
                )
            );

    [Theory]
    [InlineData("actions/1/length/count", "1")]
    [InlineData("actions/1/length/count", "99")]
    [InlineData("actions/2/length/seconds", "0.1")]
    [InlineData("actions/2/length/seconds", "600")]
    [InlineData("actions/1/skip", "0", true)] // No skip, which a file leaves out.
    [InlineData("actions/1/skip", "600")]
    [InlineData("actions/0/speed", "0.1")]
    [InlineData("actions/0/speed", "20")]
    // 10 and 1440 degrees in radians.
    [InlineData("actions/0/turnSpeed", "0.17453293")]
    [InlineData("actions/0/turnSpeed", "25.132742")]
    [InlineData("actions/0/setOffSpeed", "0.17453293")]
    [InlineData("actions/0/setOffSpeed", "25.132742")]
    [InlineData("actions/0/start", "0")]
    [InlineData("race", "0")]
    [InlineData("id", "1")]
    [InlineData("id", "1000000")]
    [InlineData("position/z", "-100000")]
    [InlineData("actions/0/mark/x", "100000")]
    [InlineData("actions/0/start", "86400")]
    public void AValueAtTheEdgeOfItsRangeIsRead(string path, string value, bool omitted = false)
    {
        var written = JsonNode.Parse(SceneJson.Write(SceneJson.Read(With(path, value))))!;
        var node = path.Split('/')
            .Aggregate(written["choreographies"]![0]!["actors"]![0], (n, step) => n is null ? null : Child(n, step));
        // A float is written as the shortest text that reads back as it, so the values compare as floats.
        Assert.Equal(omitted ? null : Number(value), Number(node?.ToJsonString()));
    }

    private static float? Number(string? text) => text is null ? null : float.Parse(text, CultureInfo.InvariantCulture);

    [Theory]
    // Out of range.
    [InlineData("actions/1/length/count", "0")]
    [InlineData("actions/1/length/count", "100")]
    [InlineData("actions/1/length/count", "1.5")]
    [InlineData("actions/2/length/seconds", "0.09")]
    [InlineData("actions/2/length/seconds", "600.1")]
    [InlineData("actions/1/skip", "-0.1")]
    [InlineData("actions/1/skip", "600.1")]
    [InlineData("actions/0/speed", "0.09")]
    [InlineData("actions/0/speed", "20.1")]
    [InlineData("actions/0/turnSpeed", "0.1744")]
    [InlineData("actions/0/turnSpeed", "25.14")]
    [InlineData("actions/0/setOffSpeed", "25.14")]
    [InlineData("actions/1/turnSpeed", "0")]
    [InlineData("actions/0/start", "-0.1")]
    [InlineData("actions/3/start", "-1")]
    [InlineData("race", "-1")]
    [InlineData("id", "0")]
    [InlineData("id", "1000001")]
    [InlineData("position/z", "-100001")]
    [InlineData("actions/0/mark/x", "100001")]
    [InlineData("actions/0/mark/y", "1e20")]
    [InlineData("actions/0/start", "86401")]
    [InlineData("world", "65536")]
    // Too large for its type, so not finite once read.
    [InlineData("position/x", "1e39")]
    [InlineData("position/y", "1e39")]
    [InlineData("position/z", "-1e39")]
    [InlineData("rotation", "1e39")]
    [InlineData("actions/0/mark/x", "1e39")]
    [InlineData("actions/0/mark/y", "-1e39")]
    [InlineData("actions/0/mark/z", "1e39")]
    [InlineData("actions/0/rotation", "1e39")]
    [InlineData("actions/0/start", "1e309")]
    [InlineData("actions/3/start", "1e309")]
    [InlineData("actions/0/speed", "1e39")]
    [InlineData("actions/0/turnSpeed", "1e39")]
    [InlineData("actions/0/setOffSpeed", "1e39")]
    [InlineData("actions/2/length/seconds", "1e309")]
    [InlineData("rotation", "\"NaN\"")]
    // Not one of the kinds there are.
    [InlineData("kind", "\"Companion\"")]
    [InlineData("kind", "1")]
    [InlineData("kind", "\"BattleNpc, EventNpc\"")]
    [InlineData("actions/0/kind", "\"fly\"")]
    [InlineData("actions/0/kind", "0")]
    [InlineData("actions/1/length/kind", "\"twice\"")]
    // Two kinds at once, which read together as one past the last.
    [InlineData("actions/0/kind", "\"run, emote\"")]
    [InlineData("actions/1/length/kind", "\"seconds, open\"")]
    // Null where there must be a value.
    [InlineData("name", "null")]
    [InlineData("kind", "null")]
    [InlineData("position", "null")]
    [InlineData("actions", "null")]
    [InlineData("actions/0", "null")]
    [InlineData("actions/0/mark", "null")]
    [InlineData("actions/1/emote", "null")]
    [InlineData("actions/1/length", "null")]
    [InlineData("actions/1/length/count", "null")]
    [InlineData("actions/2/length/seconds", "null")]
    // A first action with no start of its own, and one joined after an open emote.
    [InlineData("actions/0/start", "null")]
    [InlineData("actions/4/start", "null")]
    // An entry with no actions that wasn't placed, and two entries of one id.
    [InlineData("actions", "[]")]
    [InlineData("id", "2")]
    public void AMalformedValueIsRefused(string path, string value) => Refused(With(path, value));

    [Fact]
    public void AnActorWithNothingThatWasntPlacedIsRefusedSayingSo()
    {
        var refused = Assert.Throws<InvalidDataException>(() => SceneJson.Read(With("actions", "[]")));

        Assert.Equal(
            "An actor has no actions, targets, expressions or sitting and wasn't placed, or one is missing a start of its own.",
            refused.Message
        );
    }

    [Theory]
    [InlineData("id")]
    [InlineData("name")]
    [InlineData("world")]
    [InlineData("kind")]
    [InlineData("race")]
    [InlineData("index")]
    [InlineData("position")]
    [InlineData("position/z")]
    [InlineData("rotation")]
    [InlineData("actions")]
    [InlineData("actions/0/kind")]
    [InlineData("actions/0/start")]
    [InlineData("actions/0/rotation")]
    [InlineData("actions/0/turnSpeed")]
    [InlineData("actions/0/mark")]
    [InlineData("actions/1/emote")]
    [InlineData("actions/1/length")]
    [InlineData("actions/1/length/kind")]
    [InlineData("actions/1/length/count")]
    [InlineData("actions/2/length/seconds")]
    public void AMissingValueIsRefused(string path) => Refused(With(path, null));

    [Fact]
    public void ActorsThatAreNullAreRefused()
    {
        var root = JsonNode.Parse(File)!;
        root["choreographies"]![0]!["actors"] = null;

        Refused(root.ToJsonString());
    }

    [Fact]
    public void AnActorThatIsNullIsRefused()
    {
        var root = JsonNode.Parse(File)!;
        root["choreographies"]![0]!["actors"] = new JsonArray((JsonNode?)null);

        Refused(root.ToJsonString());
    }

    private static void Refused(string json) => Assert.Throws<InvalidDataException>(() => SceneJson.Read(json));

    /// <summary><see cref="File"/> with a value of its first actor replaced by <paramref name="json"/>, or taken away when that's null.</summary>
    private static string With(string path, string? json)
    {
        // Numbers are put in as text, since one too large can't be held as a number.
        const string Placeholder = "put in below";
        var root = JsonNode.Parse(File)!;
        var steps = path.Split('/');
        var parent = steps[..^1]
            .Aggregate(root["choreographies"]![0]!["actors"]![0]!, (node, step) => Child(node, step)!);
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
