using System.Numerics;
using CsCheck;
using Vista.Core.Choreography;
using Vista.Core.Display;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Choreography;

public class ActionEditingTests
{
    /// <summary>One edit, with what it is for a counterexample.</summary>
    private sealed record Edit(string Text, Func<ActorSchedule, Actor> Make);

    /// <summary>An edit of one of the actions there are, or nothing when there are none.</summary>
    private static Edit On(int pick, string text, Func<ActorSchedule, int, Actor> make) =>
        new($"{text} on {pick}", s => s.Actor.Actions.Count == 0 ? s.Actor : make(s, pick % s.Actor.Actions.Count));

    private static readonly Gen<int> AnyPick = Gen.Int[0, 11];

    /// <summary>Any distance, or a multiple of half a second, so that some edits land exactly on an edge.</summary>
    private static readonly Gen<double> AnyDistance = Gen.OneOf(
        Gen.Double[-20.0, 20.0],
        Gen.Int[-40, 40].Select(halves => halves * 0.5)
    );

    private static readonly Gen<Edit> AnyAdd = Gen.Select(
        AnyAction,
        AnyDistance,
        (action, at) => new Edit($"Add {action} at {at + 20.0}", s => ActionEditing.Add(s, action, at + 20.0).Actor)
    );

    private static readonly Gen<(double By, bool Ctrl, double Snap)> AnyDrag = Gen.Select(
        AnyDistance,
        Gen.Bool,
        Gen.OneOfConst(0.0, 0.25, 2.0)
    );

    /// <summary>A drag that asserts nothing before the block moved, and nor did what's after its chain unless everything was taken along.</summary>
    private static Actor Drag(ActorSchedule s, int action, (double By, bool Ctrl, double Snap) drag)
    {
        var dragged = ActionEditing.Drag(s, action, drag.By, drag.Ctrl, drag.Snap);
        var after = s.With(dragged);
        for (var i = 0; i < action; i++)
            Assert.Equal(s.Blocks[i].Start, after.Blocks[i].Start, 1e-6);
        var chain = action;
        while (chain + 1 < s.Blocks.Count && s.Actor.Actions[chain + 1].Start is null)
            chain++;
        // A pushed one goes back once there's room, and one joined to it follows.
        for (var i = chain + 1; !drag.Ctrl && i < s.Blocks.Count && s.Blocks[i].Start <= s.Actor.Actions[i].Start; i++)
            Assert.Equal(s.Blocks[i].Start, after.Blocks[i].Start, 0.002);
        return dragged;
    }

    /// <summary>A reorder that asserts the action carried is where it's said to be, and the rest in the order they were.</summary>
    private static Actor Reorder(ActorSchedule s, int action, int other, bool after)
    {
        var target = other % s.Actor.Actions.Count;
        var (actor, index) = ActionEditing.Reorder(s, action, new TimelineSlot(target, after));
        var was = s.Actor.Actions.Select(a => a with { Start = null }).ToList();
        var now = actor.Actions.Select(a => a with { Start = null }).ToList();
        Assert.Equal(was[action], now[index]);
        was.RemoveAt(action);
        now.RemoveAt(index);
        Assert.Equal(was, now);

        // No open emote is left with less than its first run, or than it had.
        var laid = s.With(actor);
        var indexes = Enumerable.Range(0, s.Blocks.Count).ToList();
        indexes.RemoveAt(action);
        indexes.Insert(index, action);
        for (var i = 0; i + 1 < indexes.Count; i++)
        {
            if (actor.Actions[i] is not EmoteAction { Length: EmoteLength.Open } emote)
                continue;
            var (before, ending) = (s.Blocks[indexes[i]], laid.Blocks[i]);
            var least = Math.Min(laid.RunOf(emote).EndOf(1.0), before.End - before.Acts);
            Assert.True(ending.End - ending.Acts >= least - 0.002, $"open emote {i} is {ending}, and was {before}");
        }

        return actor;
    }

    private static readonly Gen<Edit> AnyEdit = Gen.Frequency(
        (4, AnyAdd),
        (4, Gen.Select(AnyPick, AnyDrag, (pick, drag) => On(pick, $"Drag {drag}", (s, i) => Drag(s, i, drag)))),
        (
            3,
            Gen.Select(
                AnyPick,
                AnyDistance,
                Gen.Bool,
                (pick, end, whole) =>
                    On(pick, $"Resize {end + 20.0} {whole}", (s, i) => ActionEditing.Resize(s, i, end + 20.0, whole))
            )
        ),
        (1, AnyPick.Select(pick => On(pick, "Delete", ActionEditing.Delete))),
        (
            3,
            Gen.Select(
                AnyPick,
                AnyPick,
                Gen.Bool,
                (pick, other, after) => On(pick, $"Reorder to {other} {after}", (s, i) => Reorder(s, i, other, after))
            )
        ),
        (
            2,
            Gen.Select(
                AnyPick,
                AnyLength,
                (pick, length) => On(pick, $"SetLength {length}", (s, i) => ActionEditing.SetLength(s, i, length))
            )
        ),
        (
            1,
            Gen.Select(
                AnyPick,
                AnyMark,
                (pick, mark) => On(pick, $"SetMark {mark}", (s, i) => ActionEditing.SetMark(s, i, mark))
            )
        ),
        (
            1,
            Gen.Select(
                AnyPick,
                AnyRotation,
                (pick, to) => On(pick, $"SetRotation {to}", (s, i) => ActionEditing.SetRotation(s, i, to))
            )
        ),
        (
            1,
            Gen.Select(
                AnyPick,
                AnySpeed,
                (pick, speed) => On(pick, $"SetSpeed {speed}", (s, i) => ActionEditing.SetSpeed(s, i, speed))
            )
        ),
        (
            1,
            Gen.Select(
                AnyPick,
                AnyTurnSpeed,
                (pick, speed) => On(pick, $"SetTurnSpeed {speed}", (s, i) => ActionEditing.SetTurnSpeed(s, i, speed))
            )
        ),
        (
            1,
            Gen.Select(
                AnyPick,
                Gen.OneOfConst(Gait.Walk, Gait.Run),
                (pick, gait) => On(pick, $"SetGait {gait}", (s, i) => ActionEditing.SetGait(s, i, gait))
            )
        ),
        (
            1,
            Gen.Select(
                AnyMark,
                Gen.Float[-MathF.PI, MathF.PI],
                (at, to) => new Edit($"MoveStart {at} {to}", s => ActionEditing.MoveStart(s, at, to))
            )
        )
    );

    [Fact]
    [Trait("Category", "Property")]
    public void HoweverAnActorIsEditedTheirActionsCanBeLaidOutAndNeverOverlap()
    {
        Gen.Select(AnyEdit.Array[1, 12], AnySpeeds)
            .Sample(
                (edits, speeds) =>
                {
                    var schedule = new ActorSchedule(new Actor(Vector3.Zero, 0f, []), Runs, speeds);
                    foreach (var edit in edits)
                    {
                        schedule = schedule.With(edit.Make(schedule));
                        var actions = schedule.Actor.Actions;

                        // The first action has its own start, and so has any after an open emote.
                        for (var i = 0; i < actions.Count; i++)
                            if (i == 0 || actions[i - 1] is EmoteAction { Length: EmoteLength.Open })
                                Assert.True(actions[i].Start is >= 0.0, $"{edit.Text}: action {i} is {actions[i]}");

                        var end = 0.0;
                        foreach (var block in schedule.Blocks)
                        {
                            Assert.True(
                                end <= block.Start && block.Start <= block.Acts && block.Acts <= block.End,
                                $"{edit.Text}: {block} after {end}"
                            );
                            end = block.End;
                        }
                    }
                },
                iter: 1000,
                print: Kept<(Edit[] Edits, GaitSpeeds Speeds)>(x =>
                    $"{x.Speeds}\n{string.Join("\n", x.Edits.Select(e => e.Text))}"
                )
            );
    }
}
