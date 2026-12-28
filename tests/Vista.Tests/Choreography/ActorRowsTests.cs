using System.Numerics;
using Vista.Core.Choreography;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;

namespace Vista.Tests.Choreography;

public class ActorRowsTests
{
    private static ActorSchedule Empty() => Schedule([]);

    private static ActorSchedule Two() => Schedule([Emote(start: 0.0), Emote()]);

    private static void SelectedIs(ActorRows rows, int? id, int? action = null)
    {
        Assert.Equal(id, rows.Selected?.Id);
        Assert.Equal(action, rows.SelectedAction);
    }

    [Fact]
    public void ARowAddedIsKeptInOrderAndNotSelected()
    {
        var rows = new ActorRows();
        var schedule = Two();

        var first = rows.Add(Someone, Empty());
        var second = rows.Add(Someone, schedule);

        Assert.Equal([first, second], rows.Rows.Select(r => r.Id));
        Assert.Same(schedule.Actor, rows.Find(second)!.Schedule.Actor);
        Assert.Null(rows.Find(second + 1));
        SelectedIs(rows, null);
        Assert.Equal([false, true], rows.Rows.Select(r => r.Listed));
    }

    [Fact]
    public void AnIdIsNeverUsedAgain()
    {
        var rows = new ActorRows();
        var first = rows.Add(Someone, Two());
        rows.Remove(first);

        // Ids are given out one after another, so the next is one above the removed one.
        Assert.Equal(first + 1, rows.Add(Someone, Two()));
    }

    [Fact]
    public void SelectingARowClearsTheSelectedAction()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));

        rows.SelectAction(first, 1);
        SelectedIs(rows, first, 1);
        rows.Select(first);
        SelectedIs(rows, first);
        rows.SelectAction(second, 0);
        SelectedIs(rows, second, 0);
        rows.Select(null);
        SelectedIs(rows, null);
    }

    // Listed rows a, b and c, with an unlisted row u between b and c.
    private static (ActorRows Rows, int A, int B, int U, int C) FourRows()
    {
        var rows = new ActorRows();
        var (a, b) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        var u = rows.Add(Someone, Empty());
        var c = rows.Add(Someone, Two());
        return (rows, a, b, u, c);
    }

    [Fact]
    public void ARowDroppedOnOneBelowGoesAfterIt()
    {
        var (rows, a, b, u, c) = FourRows();
        var version = rows.Version;

        // Listed a, b, c: a dropped on c, which is below it, goes after c, giving b, c, a in the listed slots.
        Assert.True(rows.Move(a, c));

        Assert.Equal([b, c, u, a], rows.Rows.Select(r => r.Id));
        Assert.Equal(version + 1, rows.Version);
    }

    [Fact]
    public void ARowDroppedOnOneAboveGoesBeforeIt()
    {
        var (rows, a, b, u, c) = FourRows();

        // c dropped on a, which is above it, goes before a: c, a, b in the listed slots, and u keeps its third place.
        Assert.True(rows.Move(c, a));

        Assert.Equal([c, a, u, b], rows.Rows.Select(r => r.Id));
    }

    [Fact]
    public void DroppingOnItselfAnUnlistedOrAMissingRowMovesNothing()
    {
        var (rows, a, b, u, c) = FourRows();
        var version = rows.Version;

        Assert.False(rows.Move(a, a));
        Assert.False(rows.Move(a, u));
        Assert.False(rows.Move(u, a));
        Assert.False(rows.Move(a, c + 1));

        Assert.Equal([a, b, u, c], rows.Rows.Select(r => r.Id));
        Assert.Equal(version, rows.Version);
    }

    [Fact]
    public void AMovedOrderIsKeptThroughASnapshot()
    {
        var (rows, a, b, _, c) = FourRows();
        rows.Move(a, c);
        var snapshot = rows.Snapshot();
        rows.Move(c, b);

        rows.Restore(snapshot, RunsOf);

        // The snapshot holds the listed rows only, in the moved order b, c, a.
        Assert.Equal([b, c, a], rows.Rows.Select(r => r.Id));
    }

    private static Actor Flagged(int flags) =>
        new(Vector3.Zero, 0f, [])
        {
            Targets = new ChangePoints<ActorTarget>(
                Enumerable.Range(0, flags).Select(i => new ChangePoint<ActorTarget>(i + 1.0, new TargetRow(i + 1)))
            ),
        };

    private static Actor Smiling() =>
        new(Vector3.Zero, 0f, [])
        {
            Expressions = new ChangePoints<ActorExpression>([new ChangePoint<ActorExpression>(1.0, Smile)]),
        };

    [Fact]
    public void AnActorWithOnlySittingFlagsIsListed()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Empty());

        rows.Set(
            id,
            new Actor(Vector3.Zero, 0f, [])
            {
                Sitting = new ChangePoints<ActorSitting>([new ChangePoint<ActorSitting>(1.0, OnChair)]),
            }
        );

        Assert.True(rows.Find(id)!.Listed);
    }

    [Fact]
    public void AnActorWithOnlyExpressionsIsListed()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Empty());

        rows.Set(id, Smiling());

        Assert.True(rows.Find(id)!.Listed);
    }

    [Fact]
    public void SelectingAnExpressionFlagSelectsItsLane()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Empty());
        rows.Set(id, Smiling());

        rows.SelectFlag(id, new FlagAt(FlagLane.Expression, 0));
        Assert.Equal(new FlagAt(FlagLane.Expression, 0), rows.SelectedFlag);

        // The row has no targets, so target flag 0 isn't there.
        rows.SelectFlag(id, new FlagAt(FlagLane.Target, 0));
        Assert.Null(rows.SelectedFlag);
    }

    [Fact]
    public void RestoringKeepsTheSelectedFlagsLane()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Empty());
        rows.Set(id, Flagged(1) with { Expressions = Smiling().Expressions });
        rows.SelectFlag(id, new FlagAt(FlagLane.Expression, 0));
        var before = rows.Snapshot();

        rows.Restore(before, RunsOf);

        Assert.Equal(new FlagAt(FlagLane.Expression, 0), rows.SelectedFlag);
    }

    [Fact]
    public void ARowWithOnlyFlagsIsListed()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Empty());
        Assert.False(rows.Find(id)!.Listed);

        rows.Set(id, Flagged(1));

        Assert.True(rows.Find(id)!.Listed);
    }

    [Fact]
    public void SelectingAFlagClearsTheAction()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Two());
        rows.Set(id, Two().Actor with { Targets = Flagged(2).Targets });
        rows.SelectAction(id, 1);

        rows.SelectFlag(id, new FlagAt(FlagLane.Target, 1));

        SelectedIs(rows, id);
        Assert.Equal(new FlagAt(FlagLane.Target, 1), rows.SelectedFlag);
    }

    [Fact]
    public void SelectingAnActionClearsTheFlag()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Two());
        rows.Set(id, Two().Actor with { Targets = Flagged(2).Targets });
        rows.SelectFlag(id, new FlagAt(FlagLane.Target, 1));

        rows.SelectAction(id, 0);

        SelectedIs(rows, id, 0);
        Assert.Null(rows.SelectedFlag);
    }

    [Fact]
    public void SelectingARowOrAFlagThatIsNotThereSelectsNoFlag()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Empty());
        rows.Set(id, Flagged(1));
        rows.SelectFlag(id, new FlagAt(FlagLane.Target, 0));

        rows.SelectFlag(id, new FlagAt(FlagLane.Target, 1));
        Assert.Null(rows.SelectedFlag);

        rows.SelectFlag(id, new FlagAt(FlagLane.Target, 0));
        rows.Select(id);
        Assert.Null(rows.SelectedFlag);
    }

    [Fact]
    public void SettingTheActorWithAFlagSelectsIt()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Empty());

        rows.Set(id, Flagged(2), flag: new FlagAt(FlagLane.Target, 1));

        Assert.Equal(new FlagAt(FlagLane.Target, 1), rows.SelectedFlag);
    }

    [Fact]
    public void SettingTheActorDeselectsAFlagItNoLongerHas()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Empty());
        rows.Set(id, Flagged(2), flag: new FlagAt(FlagLane.Target, 1));

        rows.Set(id, Flagged(1));

        Assert.Null(rows.SelectedFlag);
        Assert.Equal(id, rows.Selected?.Id);
    }

    [Fact]
    public void RestoringDeselectsAFlagThatsGone()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Empty());
        rows.Set(id, Flagged(1));
        var before = rows.Snapshot() with { Row = id };
        rows.Set(id, Flagged(2), flag: new FlagAt(FlagLane.Target, 1));

        rows.Restore(before, RunsOf);

        Assert.Null(rows.SelectedFlag);
        Assert.Equal(id, rows.Selected?.Id);
    }

    [Fact]
    public void RestoringKeepsAFlagTheRowStillHas()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Empty());
        rows.Set(id, Flagged(2), flag: new FlagAt(FlagLane.Target, 0));
        var before = rows.Snapshot();

        rows.Restore(before, RunsOf);

        Assert.Equal(new FlagAt(FlagLane.Target, 0), rows.SelectedFlag);
    }

    [Fact]
    public void EntriesThatOnlyDifferInFlagsAreNotTheSame()
    {
        var one = new ActorEntry(1, Someone, Flagged(1));
        var two = one with { Actor = Flagged(2) };

        Assert.True(one.SameActions(one with { }));
        Assert.False(one.SameActions(two));
    }

    [Fact]
    public void EntriesThatOnlyDifferInExpressionsAreNotTheSame()
    {
        var plain = new ActorEntry(1, Someone, Smiling() with { Expressions = ChangePoints<ActorExpression>.None });

        Assert.False(plain.SameActions(plain with { Actor = Smiling() }));
    }

    [Fact]
    public void SelectingARowThatIsNotThereSelectsNone()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Two());
        rows.SelectAction(id, 1);

        rows.Select(id + 1);

        SelectedIs(rows, null);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void SelectingAnActionThatIsNotThereSelectsOnlyTheRow(int action)
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Two());

        rows.SelectAction(id, action);

        SelectedIs(rows, id);
    }

    [Fact]
    public void ARowLeftWithNoActionsGoesWhenTheSelectionDoes()
    {
        var rows = new ActorRows();
        var (empty, listed, other) = (rows.Add(Someone, Empty()), rows.Add(Someone, Two()), rows.Add(Someone, Empty()));

        rows.Select(empty);
        rows.Select(empty);
        Assert.NotNull(rows.Find(empty));
        rows.SelectAction(listed, 0);

        // The other empty one was never selected, so never left.
        Assert.Equal([listed, other], rows.Rows.Select(r => r.Id));
        rows.Select(other);
        rows.Select(null);
        Assert.Equal([listed], rows.Rows.Select(r => r.Id));
    }

    [Fact]
    public void SettingARowsActorKeepsItsPlaceAndTheSelectedAction()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        rows.SelectAction(first, 1);
        var actor = new Actor(Vector3.One, 1f, [Emote(start: 1.0), Emote()]);

        rows.Set(first, actor);

        Assert.Equal([first, second], rows.Rows.Select(r => r.Id));
        Assert.Same(actor, rows.Find(first)!.Schedule.Actor);
        BlockIs(rows.Find(first)!.Schedule, 1, 4.0, 7.0);
        SelectedIs(rows, first, 1);
    }

    [Fact]
    public void SettingTheSameActorKeepsItsSchedule()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Two());
        var schedule = rows.Find(id)!.Schedule;

        rows.Set(id, schedule.Actor, 1);

        Assert.Same(schedule, rows.Find(id)!.Schedule);
        SelectedIs(rows, id, 1);
    }

    [Fact]
    public void SettingAnotherRowsActorLeavesTheSelectionAlone()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        rows.SelectAction(first, 1);

        rows.Set(second, new Actor(Vector3.Zero, 0f, [Emote(start: 1.0)]));

        SelectedIs(rows, first, 1);
    }

    [Theory]
    // Only one action is left.
    [InlineData(null, null)]
    [InlineData(0, 0)]
    [InlineData(1, null)]
    [InlineData(-1, null)]
    public void SettingAnActorSelectsTheActionGivenIfThereIsOne(int? action, int? expected)
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Two());
        rows.SelectAction(id, 1);

        rows.Set(id, new Actor(Vector3.Zero, 0f, [Emote(start: 0.0)]), action);

        SelectedIs(rows, id, expected);
    }

    [Fact]
    public void ARowsFirstActionKeepsIt()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Empty());
        rows.Select(id);

        rows.Set(id, new Actor(Vector3.Zero, 0f, [Emote(start: 0.0)]), 0);
        rows.Select(null);

        Assert.NotNull(rows.Find(id));
    }

    [Fact]
    public void ARowWhoseLastActionGoesStaysListedAndSelected()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        rows.SelectAction(first, 1);

        rows.Set(second, new Actor(Vector3.Zero, 0f, []));
        SelectedIs(rows, first, 1);
        rows.Set(first, new Actor(Vector3.Zero, 0f, []));

        Assert.Equal([true, true], rows.Rows.Select(r => r.Listed));
        SelectedIs(rows, first);
    }

    [Fact]
    public void APlacedRowIsListedWithNoActionsAndStaysWhenDeselected()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Empty());
        rows.Select(id);

        rows.Place(id, new Actor(Vector3.One, 1f, []));
        rows.Select(null);

        var row = rows.Find(id)!;
        Assert.True(row.Listed);
        Assert.Equal(Vector3.One, row.Schedule.Actor.Position);
    }

    [Fact]
    public void APlacedRowWhoseLastActionGoesStays()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Empty());
        rows.Place(id, new Actor(Vector3.One, 0f, []));
        rows.Set(id, new Actor(Vector3.One, 0f, [Emote(start: 0.0)]));

        rows.Set(id, new Actor(Vector3.One, 0f, []));

        Assert.True(rows.Find(id)!.Listed);
    }

    [Fact]
    public void RestoringPutsBackWhetherARowWasPlaced()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Empty());
        rows.Place(id, new Actor(Vector3.One, 0f, []));
        var placed = rows.Snapshot();
        Assert.True(placed.Actors[0].Placed);

        rows.Restore(new ChoreographySnapshot([placed.Actors[0] with { Placed = false }], null, null), Unasked);
        Assert.False(rows.Find(id)!.Placed);
        rows.Restore(placed, Unasked);
        Assert.True(rows.Find(id)!.Placed);
    }

    [Fact]
    public void UndoingAPlacingTakesTheRowAwayAndDeselectsIt()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Empty());
        rows.Select(id);
        var before = rows.Snapshot();
        rows.Place(id, new Actor(Vector3.One, 0f, []));

        rows.Restore(before, Unasked);

        Assert.Null(rows.Find(id));
        SelectedIs(rows, null);
    }

    [Fact]
    public void ARowThatHasYetToHaveActionsCanBeSetWithNone()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Empty());
        rows.Select(id);

        rows.Set(id, new Actor(Vector3.One, 0f, []));

        Assert.Equal(Vector3.One, rows.Find(id)!.Schedule.Actor.Position);
        SelectedIs(rows, id);
    }

    [Fact]
    public void RelayingLaysTheSameActorOutWithOtherLengths()
    {
        var rows = new ActorRows();
        var schedule = Schedule([Waves(2, start: 0.0), Walk(0f, 0f, 4f)]);
        var id = rows.Add(Someone, schedule);
        rows.SelectAction(id, 1);

        rows.Relay(id, _ => new EmoteRun(1.0, 2.0));

        // An opening of 1 s and two runs of 2 s, then 4 yalms at the same 2 a second.
        Assert.Same(schedule.Actor, rows.Find(id)!.Schedule.Actor);
        BlockIs(rows.Find(id)!.Schedule, 0, 0.0, 5.0);
        BlockIs(rows.Find(id)!.Schedule, 1, 5.0, 7.0);
        SelectedIs(rows, id, 1);
    }

    [Fact]
    public void RemovingARowDeselectsOnlyIt()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        rows.SelectAction(first, 1);

        rows.Remove(second);
        SelectedIs(rows, first, 1);
        rows.Remove(first);

        Assert.Empty(rows.Rows);
        SelectedIs(rows, null);
    }

    [Fact]
    public void NothingIsDoneToARowThatIsNotThere()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Two());
        rows.SelectAction(id, 1);

        rows.SelectAction(id + 1, 0);
        rows.Set(id + 1, new Actor(Vector3.Zero, 0f, []), 0);
        rows.Relay(id + 1, Runs);
        rows.Remove(id + 1);

        Assert.Equal([id], rows.Rows.Select(r => r.Id));
        SelectedIs(rows, id, 1);
    }

    [Fact]
    public void OnlyListedRowsHaveEnds()
    {
        var rows = new ActorRows();
        rows.Add(Someone, Two());
        rows.Add(Someone, Empty());
        rows.Add(Someone, Schedule([Open(start: 4.0)]));

        // Two emotes of 3 s, and one endless from 4 whose first run is 1.5 s.
        Assert.Equal([(6.0, false), (5.5, true)], rows.Ends);
    }

    [Fact]
    public void ARowEndsRoomForItsLastFlagsNameWhenThatIsLater()
    {
        var rows = new ActorRows();
        rows.Add(Someone, Two());
        var flagged = Schedule([Emote(start: 0.0)]);
        rows.Add(Someone, flagged.With(Sitting(flagged.Actor, (5.0, OnChair))));

        // The first ends at its 6 s with no flags. The second's one emote is 3 s, but its flag at 5 s and the 2 s for its name make 7.
        Assert.Equal([(6.0, false), (7.0, false)], rows.Ends);
    }

    [Fact]
    public void ARowEndsAtItsActionsWhenALastFlagIsEarlier()
    {
        var rows = new ActorRows();
        var flagged = Two();
        rows.Add(Someone, flagged.With(Sitting(flagged.Actor, (1.0, OnChair))));

        // Two emotes of 3 s end at 6 s; the flag at 1 s with its 2 s is 3 s.
        Assert.Equal([(6.0, false)], rows.Ends);
    }

    [Fact]
    public void EndsAreFilledAfreshEachTimeTheyreRead()
    {
        var rows = new ActorRows();
        rows.Add(Someone, Two());
        _ = rows.Ends;

        // Two emotes of 3 s, once, though read twice.
        Assert.Equal([(6.0, false)], rows.Ends);
    }

    /// <summary>The runs a row is laid out with when it's brought back, which no test of a kept row may ask for.</summary>
    private static Func<EmoteVersion, EmoteRun> Unasked(ActorEntry entry) =>
        throw new InvalidOperationException($"asked for the runs of {entry.Id}");

    [Fact]
    public void ARowHasWhoItWasAddedWithUntilTheyAreSet()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        var schedule = rows.Find(first)!.Schedule;
        rows.SelectAction(first, 1);
        var other = Someone with { Index = 240 };

        rows.SetWho(first, other);
        rows.SetWho(second + 1, other);

        Assert.Equal([other, Someone], rows.Rows.Select(r => r.Who));
        Assert.Same(schedule, rows.Find(first)!.Schedule);
        SelectedIs(rows, first, 1);
    }

    [Fact]
    public void ASnapshotHasTheListedRowsAndWhatIsSelected()
    {
        var rows = new ActorRows();
        var (first, empty, second) = (
            rows.Add(Someone, Two()),
            rows.Add(Someone, Empty()),
            rows.Add(Someone with { Name = "Guard" }, Two())
        );
        rows.SelectAction(second, 1);

        var snapshot = rows.Snapshot();

        Assert.Equal(
            [
                new ActorEntry(first, Someone, rows.Find(first)!.Schedule.Actor),
                new ActorEntry(second, Someone with { Name = "Guard" }, rows.Find(second)!.Schedule.Actor),
            ],
            snapshot.Actors
        );
        Assert.Equal((second, 1), (snapshot.Row, snapshot.ActionIndex));
        rows.Select(empty);
        Assert.Equal((empty, null), (rows.Snapshot().Row, rows.Snapshot().ActionIndex));
        rows.Select(null);
        Assert.Null(rows.Snapshot().Row);
    }

    [Fact]
    public void ASnapshotDoesNotChangeWithTheRows()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Two());
        var snapshot = rows.Snapshot();

        rows.Remove(id);

        Assert.Equal([id], snapshot.Actors.Select(p => p.Id));
    }

    [Fact]
    public void RestoringKeepsTheSchedulesOfRowsWhoseActorIsTheSame()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        var snapshot = rows.Snapshot();
        rows.Set(second, new Actor(Vector3.One, 0f, [Emote(start: 1.0)]));
        var (kept, changed) = (rows.Find(first)!.Schedule, rows.Find(second)!.Schedule);

        rows.Restore(snapshot, Unasked);

        Assert.Same(kept, rows.Find(first)!.Schedule);
        Assert.NotSame(changed, rows.Find(second)!.Schedule);
        Assert.Same(snapshot.Actors[1].Actor, rows.Find(second)!.Schedule.Actor);
    }

    [Fact]
    public void RestoringARowLaysItOutWithTheLengthsItHas()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Schedule([Waves(2, start: 0.0)]));
        var snapshot = rows.Snapshot();
        rows.Set(id, new Actor(Vector3.Zero, 0f, [Waves(3, start: 0.0)]));
        rows.Relay(id, _ => new EmoteRun(1.0, 2.0));

        rows.Restore(snapshot, Unasked);

        // An opening of 1 s and two runs of 2 s.
        BlockIs(rows.Find(id)!.Schedule, 0, 0.0, 5.0);
    }

    [Fact]
    public void RestoringARowThatIsGoneLaysItOutWithTheRunsGiven()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Schedule([Waves(2, start: 0.0)])), rows.Add(Someone, Two()));
        var snapshot = rows.Snapshot();
        rows.Remove(first);

        rows.Restore(snapshot, entry => entry.Id == first ? _ => new EmoteRun(1.0, 4.0) : Unasked(entry));

        // An opening of 1 s and two runs of 4 s.
        Assert.Equal([first, second], rows.Rows.Select(r => r.Id));
        Assert.Same(Someone, rows.Find(first)!.Who);
        BlockIs(rows.Find(first)!.Schedule, 0, 0.0, 9.0);
    }

    [Fact]
    public void RestoringPutsTheRowsInTheEntriesOrderAndTakesAwayTheRest()
    {
        var rows = new ActorRows();
        var ids = new[] { rows.Add(Someone, Two()), rows.Add(Someone, Two()), rows.Add(Someone, Two()) };
        var entries = rows.Snapshot().Actors;

        rows.Restore(new ChoreographySnapshot([entries[2], entries[0]], null, null), Unasked);

        Assert.Equal([ids[2], ids[0]], rows.Rows.Select(r => r.Id));
    }

    [Fact]
    public void ReassigningGivesTheActionsToAnotherCharacterWithTheirLengths()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Schedule([Waves(2, start: 1.0)]));
        var other = Someone with { Name = "Other" };
        rows.SelectAction(id, 0);

        rows.Reassign(id, other, _ => new EmoteRun(0.0, 4.0));
        rows.Reassign(id + 1, Someone, _ => default);

        // Two runs of 4 s from 1.
        Assert.Equal(other, rows.Find(id)!.Who);
        BlockIs(rows.Find(id)!.Schedule, 0, 1.0, 9.0);
        SelectedIs(rows, id, 0);
        Assert.Single(rows.Rows);
    }

    [Fact]
    public void RestoringPutsBackWhoeverHadTheActionsWithTheirLengths()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Schedule([Waves(2, start: 1.0)]));
        var snapshot = rows.Snapshot();
        rows.Reassign(id, Someone with { Name = "Other" }, _ => new EmoteRun(0.0, 4.0));
        var reassigned = rows.Snapshot();

        rows.Restore(snapshot, RunsOf);

        // Two runs of 1.5 s from 1.
        Assert.Same(Someone, rows.Find(id)!.Who);
        Assert.Equal(0, rows.Find(id)!.Casting);
        BlockIs(rows.Find(id)!.Schedule, 0, 1.0, 4.0);

        rows.Restore(reassigned, _ => _ => new EmoteRun(0.0, 4.0));

        Assert.Equal("Other", rows.Find(id)!.Who.Name);
        Assert.Equal(reassigned.Actors[0].Casting, rows.Find(id)!.Casting);
        Assert.NotEqual(0, rows.Find(id)!.Casting);
        BlockIs(rows.Find(id)!.Schedule, 0, 1.0, 9.0);
    }

    [Fact]
    public void WhetherTheSelectedStartOrMarkFloatsIsAsTheActorOrMoveHasIt()
    {
        var rows = new ActorRows();
        // The start floats, the first move's mark doesn't, the second's does, and the third action is an emote.
        var floating = rows.Add(
            Someone,
            new ActorSchedule(
                new Actor(
                    Vector3.UnitY,
                    0f,
                    [Walk(4f, 0f, 0f, start: 0.0), Walk(8f, 1f, 0f) with { Floats = true }, Emote()]
                )
                {
                    Floats = true,
                },
                Runs
            )
        );
        var grounded = rows.Add(Someone, Two());
        var empty = rows.Add(Someone, Empty());

        Assert.Null(rows.SelectedFloats);
        rows.Select(floating);
        Assert.True(rows.SelectedFloats);
        rows.SelectAction(floating, 0);
        Assert.False(rows.SelectedFloats);
        rows.SelectAction(floating, 1);
        Assert.True(rows.SelectedFloats);
        // An emote has no mark.
        rows.SelectAction(floating, 2);
        Assert.Null(rows.SelectedFloats);
        rows.Select(grounded);
        Assert.False(rows.SelectedFloats);
        // One not on the timeline yet has no start.
        rows.Select(empty);
        Assert.Null(rows.SelectedFloats);
    }

    [Fact]
    public void AListedRowsActionsCanBeGivenToAnyoneWithNoRow()
    {
        var rows = new ActorRows();
        var (listed, other, empty) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()), rows.Add(Someone, Empty()));

        Assert.True(rows.CanReassign(listed, taker: null));
        Assert.False(rows.CanReassign(listed, taker: other));
        Assert.False(rows.CanReassign(listed, taker: empty));
        Assert.False(rows.CanReassign(listed, taker: listed));
        // One with nothing to give, and a row there isn't.
        Assert.False(rows.CanReassign(empty, taker: null));
        Assert.False(rows.CanReassign(empty + 1, taker: null));
    }

    [Fact]
    public void EachReassigningIsToldApartEvenOnceOneIsUndone()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Two());
        var snapshot = rows.Snapshot();
        rows.Reassign(id, Someone, Runs);
        var first = rows.Find(id)!.Casting;
        rows.Restore(snapshot, RunsOf);

        rows.Reassign(id, Someone, Runs);

        Assert.Distinct([0, first, rows.Find(id)!.Casting]);
    }

    [Fact]
    public void RestoringARowSelectedWithNoActionSelectsNone()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Two());
        rows.Select(id);
        var snapshot = rows.Snapshot();
        rows.SelectAction(id, 0);

        rows.Restore(snapshot, Unasked);

        Assert.Equal(id, rows.Selected!.Id);
        Assert.Null(rows.SelectedAction);
    }

    [Fact]
    public void RestoringKeepsWhoARowIsNow()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Two());
        var snapshot = rows.Snapshot();
        rows.SetWho(id, Someone with { Index = 240 });

        rows.Restore(snapshot, Unasked);

        Assert.Equal(240, rows.Find(id)!.Who.Index);
    }

    [Fact]
    public void RestoringPutsBackWhatWasSelected()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        rows.SelectAction(first, 1);
        var selected = rows.Snapshot();
        rows.Select(null);
        var none = rows.Snapshot();
        rows.SelectAction(second, 0);

        rows.Restore(selected, Unasked);
        SelectedIs(rows, first, 1);
        rows.Restore(none, Unasked);
        SelectedIs(rows, null);
        rows.Restore(selected with { ActionIndex = 2 }, Unasked);
        SelectedIs(rows, first);
        rows.Restore(selected with { Row = second + 1 }, Unasked);
        SelectedIs(rows, null);
    }

    [Fact]
    public void IdsGivenOutAfterRestoringAreAboveAnyRestored()
    {
        var rows = new ActorRows();
        rows.Restore(
            new ChoreographySnapshot(
                [new ActorEntry(7, Someone, Two().Actor), new ActorEntry(3, Someone, Two().Actor)],
                null,
                null
            ),
            RunsOf
        );
        Assert.Equal(8, rows.Add(Someone, Two()));

        // Those given out before aren't used again either.
        rows.Restore(new ChoreographySnapshot([new ActorEntry(2, Someone, Two().Actor)], null, null), RunsOf);
        Assert.Equal(9, rows.Add(Someone, Two()));
    }

    [Fact]
    public void RestoringDropsARowWithNoActionsUnlessItIsTheOneSelectedThen()
    {
        var rows = new ActorRows();
        var listed = rows.Add(Someone, Two());
        rows.SelectAction(listed, 1);
        var snapshot = rows.Snapshot();
        var empty = rows.Add(Someone, Empty());
        rows.Select(empty);

        rows.Restore(snapshot, Unasked);

        Assert.Equal([listed], rows.Rows.Select(r => r.Id));
        SelectedIs(rows, listed, 1);
    }

    [Fact]
    public void RestoringTakesAwayTheActionsOfTheRowThatWasSelectedBeforeItHadAny()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Empty());
        rows.Select(id);
        var snapshot = rows.Snapshot();
        rows.Set(id, new Actor(Vector3.One, 1f, [Emote(start: 0.0)]), 0);

        rows.Restore(snapshot, Unasked);

        Assert.False(rows.Find(id)!.Listed);
        Assert.Equal(Vector3.One, rows.Find(id)!.Schedule.Actor.Position);
        SelectedIs(rows, id);
    }

    [Fact]
    public void CtrlPickingAddsActionsAcrossRowsAndTheLastIsSelected()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        rows.SelectAction(first, 0);

        rows.Pick(second, 1);
        rows.Pick(first, 1);

        Assert.Equal([(first, 0), (second, 1), (first, 1)], rows.Picked);
        SelectedIs(rows, first, 1);
    }

    [Fact]
    public void PickedActionsAreListedFromTheTopRowDownAndInTimeOrder()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        // The second row goes to the top, so its id is no guide to where it is.
        rows.Move(first, second);
        rows.SelectAction(first, 1);

        rows.Pick(second, 1);
        rows.Pick(first, 0);

        Assert.Equal([(second, 1), (first, 0), (first, 1)], rows.PickedInOrder);
    }

    [Fact]
    public void PickingOneAgainTakesItOut()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        rows.SelectAction(first, 0);
        rows.Pick(second, 1);
        rows.Pick(first, 1);

        // An added one goes; the selected one goes and the last added before it is selected.
        rows.Pick(second, 1);
        Assert.Equal([(first, 0), (first, 1)], rows.Picked);
        rows.Pick(first, 1);
        Assert.Equal([(first, 0)], rows.Picked);
        SelectedIs(rows, first, 0);
        rows.Pick(first, 0);
        Assert.Empty(rows.Picked);
        SelectedIs(rows, first);
    }

    [Fact]
    public void PickingWithNothingSelectedSelectsIt()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Two());

        rows.Pick(id, 1);

        Assert.Equal([(id, 1)], rows.Picked);
        SelectedIs(rows, id, 1);
    }

    [Fact]
    public void ClickingOrChangingActionsLeavesOnlyTheSelectedOnePicked()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        rows.SelectAction(first, 0);
        rows.Pick(second, 0);

        rows.SelectAction(first, 1);
        Assert.Equal([(first, 1)], rows.Picked);

        rows.Pick(second, 0);
        rows.Set(first, new Actor(Vector3.Zero, 0f, [Emote(start: 0.0)]));
        Assert.Equal([(second, 0)], rows.Picked);
    }

    /// <summary>Two rows, each on a chair from 1 s and standing from 8 s.</summary>
    private static (ActorRows Rows, int First, int Second) TwoSeated()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Empty()), rows.Add(Someone with { Name = "Other" }, Empty()));
        foreach (var id in new[] { first, second })
            rows.Set(
                id,
                Sitting(new Actor(Vector3.Zero, 0f, []), (1.0, new(SeatKind.Chair, 1)), (8.0, ActorSitting.Standing))
            );
        return (rows, first, second);
    }

    private static ActorSitting Raised(ActorSitting now) => now with { Height = 0.3f };

    [Fact]
    public void SeatingOnceAnotherRowIsSelectedChangesOnlyTheNamedRowAndNothingSelected()
    {
        var (rows, first, second) = TwoSeated();
        rows.Select(first);
        var typed = rows.Selection;
        rows.SelectFlag(second, new FlagAt(FlagLane.Sitting, 1));
        var other = rows.Find(second)!.Schedule;

        Assert.Equal(SeatOutcome.Seated, rows.SeatFrom(first, 5.0, Raised, typed));

        // At 5 s the chair's flag from 1 s holds, so the new flag is that seat in pose 1, raised by 0.3, between the two there.
        Assert.Equal(
            [
                new ChangePoint<ActorSitting>(1.0, new(SeatKind.Chair, 1)),
                new ChangePoint<ActorSitting>(5.0, new(SeatKind.Chair, 1, 0.3f)),
                new ChangePoint<ActorSitting>(8.0, ActorSitting.Standing),
            ],
            rows.Find(first)!.Schedule.Actor.Sitting.Points
        );
        Assert.Same(other, rows.Find(second)!.Schedule);
        SelectedIs(rows, second);
        Assert.Equal(new FlagAt(FlagLane.Sitting, 1), rows.SelectedFlag);
    }

    [Theory]
    // The new flag at 5 s goes between those at 1 s and 8 s, so only the later one's index moves on.
    [InlineData(FlagLane.Sitting, 0, 0)]
    [InlineData(FlagLane.Sitting, 1, 2)]
    // Another lane's flags stay where they are.
    [InlineData(FlagLane.Target, 1, 1)]
    public void SeatingOnceAFlagOfTheRowIsSelectedKeepsThatFlagSelected(FlagLane lane, int index, int expected)
    {
        var (rows, first, _) = TwoSeated();
        rows.Set(first, rows.Find(first)!.Schedule.Actor with { Targets = Flagged(2).Targets });
        rows.Select(first);
        var typed = rows.Selection;
        rows.SelectFlag(first, new FlagAt(lane, index));

        rows.SeatFrom(first, 5.0, Raised, typed);

        Assert.Equal(new FlagAt(lane, expected), rows.SelectedFlag);
    }

    [Fact]
    public void SeatingWithTheSelectionUnchangedSelectsTheFlagAdded()
    {
        var (rows, first, _) = TwoSeated();
        rows.Select(first);

        Assert.Equal(SeatOutcome.Selected, rows.SeatFrom(first, 5.0, Raised, rows.Selection));

        // The new flag goes after the one at 1 s.
        SelectedIs(rows, first);
        Assert.Equal(new FlagAt(FlagLane.Sitting, 1), rows.SelectedFlag);
    }

    [Fact]
    public void SeatingFromAFlagsOwnTimeChangesThatFlag()
    {
        var (rows, first, _) = TwoSeated();
        rows.Select(first);
        var typed = rows.Selection;
        rows.SelectFlag(first, new FlagAt(FlagLane.Sitting, 1));

        Assert.Equal(SeatOutcome.Seated, rows.SeatFrom(first, 1.0, Raised, typed));

        // The flag at 1 s is changed where it is, so there are still two and the second stays selected.
        var points = rows.Find(first)!.Schedule.Actor.Sitting.Points;
        Assert.Equal(2, points.Count);
        Assert.Equal(new ActorSitting(SeatKind.Chair, 1, 0.3f), points[0].Value);
        Assert.Equal(new FlagAt(FlagLane.Sitting, 1), rows.SelectedFlag);
    }

    [Fact]
    public void SeatingARowThatIsGoneOrStandingChangesNothing()
    {
        var (rows, first, second) = TwoSeated();
        rows.Remove(second);
        rows.Select(first);
        var (version, schedule) = (rows.Version, rows.Find(first)!.Schedule);

        Assert.Equal(SeatOutcome.Unchanged, rows.SeatFrom(second, 5.0, Raised, rows.Selection));
        // Standing before the first flag at 1 s, and again from 8 s.
        Assert.Equal(SeatOutcome.Unchanged, rows.SeatFrom(first, 0.5, Raised, rows.Selection));
        Assert.Equal(SeatOutcome.Unchanged, rows.SeatFrom(first, 9.0, Raised, rows.Selection));

        Assert.Equal(version, rows.Version);
        Assert.Same(schedule, rows.Find(first)!.Schedule);
        SelectedIs(rows, first);
    }

    [Fact]
    public void ChangingANamedFlagsSeatChangesOnlyItAndNothingSelected()
    {
        var (rows, first, second) = TwoSeated();
        rows.SelectFlag(second, new FlagAt(FlagLane.Sitting, 1));
        var other = rows.Find(second)!.Schedule;

        rows.SetSeat(first, 1.0, Raised, rows.Selection);

        Assert.Equal(
            [
                new ChangePoint<ActorSitting>(1.0, new(SeatKind.Chair, 1, 0.3f)),
                new ChangePoint<ActorSitting>(8.0, ActorSitting.Standing),
            ],
            rows.Find(first)!.Schedule.Actor.Sitting.Points
        );
        Assert.Same(other, rows.Find(second)!.Schedule);
        SelectedIs(rows, second);
        Assert.Equal(new FlagAt(FlagLane.Sitting, 1), rows.SelectedFlag);
    }

    [Fact]
    public void ChangingTheSeatOfAFlagOrRowThatIsGoneChangesNothing()
    {
        var (rows, first, second) = TwoSeated();
        // The first row's chair is now at 0.5 s and 3 s, neither of them the flag that was at 1 s.
        rows.Set(first, Sitting(new Actor(Vector3.Zero, 0f, []), (0.5, OnChair), (3.0, OnGround)));
        rows.Remove(second);
        var (version, schedule) = (rows.Version, rows.Find(first)!.Schedule);

        rows.SetSeat(first, 1.0, Raised, rows.Selection);
        rows.SetSeat(first, 0.0, Raised, rows.Selection);
        rows.SetSeat(second, 1.0, Raised, rows.Selection);

        Assert.Equal(version, rows.Version);
        Assert.Same(schedule, rows.Find(first)!.Schedule);
    }

    [Fact]
    public void GivingAFlagTheSeatItHasChangesNothing()
    {
        var (rows, first, _) = TwoSeated();
        var (version, row) = (rows.Version, rows.Find(first));

        rows.SetSeat(first, 1.0, now => now, rows.Selection);

        Assert.Equal(version, rows.Version);
        Assert.Same(row, rows.Find(first));
    }

    [Fact]
    public void ClearingLeavesNoRowsAndNothingSelected()
    {
        var rows = new ActorRows();
        rows.Add(Someone, Empty());
        var second = rows.Add(Someone, Two());
        rows.SelectAction(second, 1);

        rows.Clear();

        Assert.Empty(rows.Rows);
        SelectedIs(rows, null);
        Assert.Empty(rows.Picked);
    }

    [Fact]
    public void NothingTypedInOneChoreographyLandsOnARowOfAnother()
    {
        var (rows, first, _) = TwoSeated();
        rows.Select(first);
        var typed = rows.Selection;
        // A duplicate's rows have the same ids and actors as the ones typed in.
        var copy = rows.Snapshot();
        rows.Clear();
        rows.Restore(copy, RunsOf);
        var (version, schedule) = (rows.Version, rows.Find(first)!.Schedule);

        Assert.Equal(SeatOutcome.Unchanged, rows.SeatFrom(first, 5.0, Raised, typed));
        rows.SetSeat(first, 1.0, Raised, typed);
        rows.Revise(first, new Actor(Vector3.Zero, 0f, []), typed);

        Assert.Equal(version, rows.Version);
        Assert.Same(schedule, rows.Find(first)!.Schedule);
        SelectedIs(rows, first);
        Assert.Null(rows.SelectedFlag);
    }

    [Fact]
    public void WhatWasTypedStillLandsOnceTheSameChoreographyIsRestored()
    {
        var (rows, first, _) = TwoSeated();
        rows.Select(first);
        var typed = rows.Selection;

        rows.Restore(rows.Snapshot(), RunsOf);

        Assert.Equal(SeatOutcome.Selected, rows.SeatFrom(first, 5.0, Raised, typed));
    }

    [Fact]
    public void RevisingARowOnceAnotherActionIsPickedKeepsEveryPick()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        rows.SelectAction(first, 0);
        var typed = rows.Selection;
        rows.Pick(second, 1);
        var actor = new Actor(Vector3.Zero, 0f, [Emote(start: 2.0), Emote()]);

        rows.Revise(first, actor, typed);

        Assert.Same(actor, rows.Find(first)!.Schedule.Actor);
        Assert.Equal([(first, 0), (second, 1)], rows.Picked);
        SelectedIs(rows, second, 1);
    }

    [Fact]
    public void RevisingARowWithTheSelectionUnchangedLeavesOnlyTheSelectedActionPicked()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        rows.SelectAction(first, 0);
        rows.Pick(second, 1);
        var actor = new Actor(Vector3.Zero, 0f, [Emote(start: 2.0), Emote()]);

        rows.Revise(second, actor, rows.Selection);

        Assert.Same(actor, rows.Find(second)!.Schedule.Actor);
        Assert.Equal([(second, 1)], rows.Picked);
    }

    [Fact]
    public void TakingOutAPickChangesTheSelection()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        rows.SelectAction(first, 0);
        rows.Pick(second, 1);
        var before = rows.Selection;
        Assert.Equal(before, rows.Selection);

        rows.Pick(first, 0);

        // The selected action is still the second row's, but the first row's is no longer picked with it.
        SelectedIs(rows, second, 1);
        Assert.NotEqual(before, rows.Selection);
    }

    [Fact]
    public void RestoringWithNothingSelectedLeavesNothingPicked()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        var none = rows.Snapshot();
        rows.SelectAction(first, 0);
        rows.Pick(second, 1);

        rows.Restore(none, Unasked);

        Assert.Empty(rows.Picked);
    }

    [Fact]
    public void RemovingARowTakesItsPicksAway()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        rows.SelectAction(first, 0);
        rows.Pick(second, 1);
        rows.Pick(first, 1);

        rows.Remove(second);

        Assert.Equal([(first, 0), (first, 1)], rows.Picked);
    }

    [Fact]
    public void DeletingThePickedDeletesThemOnEveryRowAndKeepsTheSelectedRow()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        rows.SelectAction(first, 0);
        rows.Pick(second, 1);
        rows.Pick(second, 0);

        rows.DeletePicked();

        Assert.Single(rows.Find(first)!.Schedule.Actor.Actions);
        Assert.Empty(rows.Find(second)!.Schedule.Actor.Actions);
        SelectedIs(rows, second);
    }

    [Fact]
    public void VersionMovesOnActorChangesOnly()
    {
        var rows = new ActorRows();
        var row = rows.Add(Someone, Two());
        var spare = rows.Add(Someone, Empty());
        rows.SelectAction(row, 0);
        rows.Set(row, rows.Find(row)!.Schedule.Actor, action: 1);
        rows.Relay(row, _ => new EmoteRun(1.0, 2.0));
        // Selecting the row with no actions, then another, lets it go.
        rows.Select(spare);
        rows.Select(row);
        Assert.Null(rows.Find(spare));
        Assert.Equal(0, rows.Version);

        rows.Set(row, rows.Find(row)!.Schedule.Actor with { Rotation = 1f });
        Assert.Equal(1, rows.Version);
        rows.Place(row, rows.Find(row)!.Schedule.Actor);
        Assert.Equal(2, rows.Version);
        rows.SetWho(row, Someone with { Index = 240 });
        Assert.Equal(3, rows.Version);
        rows.Reassign(row, Someone, Runs);
        Assert.Equal(4, rows.Version);
        rows.Restore(rows.Snapshot(), Unasked);
        Assert.Equal(5, rows.Version);
        rows.SelectAction(row, 0);
        rows.DeletePicked();
        Assert.Equal(6, rows.Version);
        rows.Remove(row);
        Assert.Equal(7, rows.Version);
    }

    [Fact]
    public void SayingWhoAnActorIsAgainLeavesTheVersion()
    {
        var rows = new ActorRows();
        var row = rows.Add(Someone, Two());

        rows.SetWho(row, Someone);
        Assert.Equal(0, rows.Version);
        rows.SetWho(row, Someone with { Index = 240 });
        Assert.Equal(1, rows.Version);
        rows.SetWho(row, Someone with { Index = 240 });
        Assert.Equal(1, rows.Version);
    }

    /// <summary>Two rows: the first at the origin facing +Z, aiming one run of Wave at the second from 0; the second at (3, 0, 3) with no actions.</summary>
    private static (ActorRows Rows, int First, int Second) Aiming()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Empty()), rows.Add(Someone, Empty()));
        rows.Place(second, new Actor(new Vector3(3f, 0f, 3f), 0f, []));
        rows.Set(first, Targeting(new Actor(Vector3.Zero, 0f, [Once()]), (0.0, new TargetRow(second))));
        return (rows, first, second);
    }

    /// <summary>Thancred's row at the origin facing +Z, aiming one run of Wave at Wol, who isn't on the timeline, from 0.</summary>
    private static (ActorRows Rows, int Row) AimingAtWol()
    {
        var rows = new ActorRows();
        var row = rows.Add(Someone with { Name = "Thancred" }, Empty());
        var wol = Someone with { Race = 0, Index = 0 };
        rows.Set(row, Targeting(new Actor(Vector3.Zero, 0f, [Once()]), (0.0, new TargetCharacter(wol))));
        return (rows, row);
    }

    [Fact]
    public void ActorsTargetingEachOtherLayOut()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Empty()), rows.Add(Someone, Empty()));

        rows.Set(first, Targeting(new Actor(Vector3.Zero, 0f, [Once()]), (0.0, new TargetRow(second))));
        rows.Set(second, Targeting(new Actor(new Vector3(3f, 0f, 3f), 0f, [Once()]), (0.0, new TargetRow(first))));

        // The first faces (3, 0, 3) from the origin: atan2(3, 3) = π/4, a 1/3 s turn at 0.75π rad/s, then an aimed run of 2 s.
        var one = rows.Find(first)!.Schedule;
        Assert.Equal(MathF.PI / 4f, one.Turned(0).Rotation, 1e-5f);
        Assert.Equal(2.3333, one.End, 1e-4);

        // The second faces the origin from (3, 0, 3): atan2(-3, -3) = -3π/4, a (3π/4) / (0.75π) = 1 s turn, then 2 s.
        var two = rows.Find(second)!.Schedule;
        Assert.Equal(-3f * MathF.PI / 4f, two.Turned(0).Rotation, 1e-5f);
        Assert.Equal(3.0, two.End, 1e-4);
    }

    [Fact]
    public void ReassignedTargetStillAims()
    {
        var (rows, first, second) = Aiming();

        rows.Reassign(second, Someone with { Name = "Other" }, Runs);

        // Still facing (3, 0, 3): π/4, after a 1/3 s turn.
        var schedule = rows.Find(first)!.Schedule;
        Assert.Equal(new TargetRow(second), schedule.AimOf(0));
        Assert.Equal(MathF.PI / 4f, schedule.Turned(0).Rotation, 1e-5f);
        Assert.Equal(1.0 / 3.0, schedule.Blocks[0].Acts, 1e-4);
    }

    [Fact]
    public void EditingTheTargetLaysOutTheOneAimingAtIt()
    {
        var (rows, first, second) = Aiming();
        var version = rows.Version;

        rows.Place(second, new Actor(new Vector3(-3f, 0f, 3f), 0f, []));

        // Facing (-3, 0, 3) is atan2(-3, 3) = -π/4, still a 1/3 s turn; placing moves the version once, the relay doesn't.
        var schedule = rows.Find(first)!.Schedule;
        Assert.Equal(-MathF.PI / 4f, schedule.Turned(0).Rotation, 1e-5f);
        Assert.Equal(1.0 / 3.0, schedule.Blocks[0].Acts, 1e-4);
        Assert.Equal(version + 1, rows.Version);
    }

    [Fact]
    public void RemovingTheTargetStopsTheAim()
    {
        var (rows, first, second) = Aiming();

        rows.Remove(second);

        // No turn, one unaimed run of 1.5 s.
        Assert.Null(rows.Find(first)!.Schedule.AimOf(0));
        Assert.Equal(1.5, rows.Find(first)!.Schedule.End, 1e-4);
    }

    [Fact]
    public void RestoringLaysOutTheOneAimingAtARowThatChanged()
    {
        var (rows, first, second) = Aiming();
        var snapshot = rows.Snapshot();
        rows.Place(second, new Actor(new Vector3(-3f, 0f, 3f), 0f, []));

        rows.Restore(snapshot, RunsOf);

        // Facing (3, 0, 3) again: π/4.
        Assert.Equal(MathF.PI / 4f, rows.Find(first)!.Schedule.Turned(0).Rotation, 1e-5f);
    }

    [Fact]
    public void RestoringARemovedTargetAimsAtItAgain()
    {
        var (rows, first, second) = Aiming();
        var snapshot = rows.Snapshot();
        rows.Remove(second);

        rows.Restore(snapshot, RunsOf);

        // Facing (3, 0, 3) again: π/4 at 0.75π rad/s is a 1/3 s turn, then one aimed 2 s run, ending at 2.3333.
        var schedule = rows.Find(first)!.Schedule;
        Assert.Equal(new TargetRow(second), schedule.AimOf(0));
        Assert.Equal(MathF.PI / 4f, schedule.Turned(0).Rotation, 1e-5f);
        Assert.Equal(1.0 / 3.0 + 2.0, schedule.End, 1e-4);
    }

    [Fact]
    public void UnseenCharacterDoesntAim()
    {
        var (rows, row) = AimingAtWol();

        // No turn, one unaimed run of 1.5 s.
        Assert.Null(rows.Find(row)!.Schedule.AimOf(0));
        Assert.Equal(1.5, rows.Find(row)!.Schedule.End, 1e-4);
    }

    [Fact]
    public void CharacterSeenIsAimedAt()
    {
        var (rows, row) = AimingAtWol();
        var version = rows.Version;

        rows.Seen([(Someone, new Vector3(3f, 0f, 3f))]);

        // Facing (3, 0, 3): π/4 after a 1/3 s turn, then an aimed run of 2 s; the version stays.
        var schedule = rows.Find(row)!.Schedule;
        Assert.Equal(MathF.PI / 4f, schedule.Turned(0).Rotation, 1e-5f);
        Assert.Equal(2.3333, schedule.End, 1e-4);
        Assert.Equal(version, rows.Version);
    }

    [Fact]
    public void CharacterMovedALittleKeepsTheLayout()
    {
        var (rows, row) = AimingAtWol();
        rows.Seen([(Someone, new Vector3(0f, 0f, 0.3f))]);
        var schedule = rows.Find(row)!.Schedule;

        rows.Seen([(Someone, new Vector3(0.2f, 0f, 0.3f))]);

        // 0.2 yalms is within the 0.25 tolerance.
        Assert.Same(schedule, rows.Find(row)!.Schedule);
    }

    [Fact]
    public void CharacterMovedFurtherLaysOutAgain()
    {
        var (rows, row) = AimingAtWol();
        rows.Seen([(Someone, new Vector3(0f, 0f, 0.3f))]);
        var schedule = rows.Find(row)!.Schedule;

        rows.Seen([(Someone, new Vector3(0.3f, 0f, 0.3f))]);

        // 0.3 yalms is past the 0.25 tolerance. Facing (0.3, 0, 0.3) is atan2(0.3, 0.3) = π/4, a 1/3 s turn, where (0, 0, 0.3) needed none.
        Assert.Equal(0.0, schedule.Blocks[0].Acts, 1e-4);
        var moved = rows.Find(row)!.Schedule;
        Assert.NotSame(schedule, moved);
        Assert.Equal(MathF.PI / 4f, moved.Turned(0).Rotation, 1e-5f);
        Assert.Equal(1.0 / 3.0, moved.Blocks[0].Acts, 1e-4);
    }

    [Fact]
    public void CharacterGoneStopsTheAim()
    {
        var (rows, row) = AimingAtWol();
        rows.Seen([(Someone, new Vector3(3f, 0f, 3f))]);

        rows.Seen([]);

        // No turn, one unaimed run of 1.5 s.
        Assert.Null(rows.Find(row)!.Schedule.AimOf(0));
        Assert.Equal(1.5, rows.Find(row)!.Schedule.End, 1e-4);
    }

    [Fact]
    public void SeesCharactersOnlyWhileARowTargetsOne()
    {
        var (rows, row) = AimingAtWol();
        Assert.True(rows.SeesCharacters);

        rows.Set(row, rows.Find(row)!.Schedule.Actor with { Targets = ChangePoints<ActorTarget>.None });
        Assert.False(rows.SeesCharacters);

        var (aiming, _, _) = Aiming();
        Assert.False(aiming.SeesCharacters);
    }

    [Fact]
    public void ACharacterNeverSeenStaysUnaimedAt()
    {
        var (rows, row) = AimingAtWol();
        var schedule = rows.Find(row)!.Schedule;

        rows.Seen([]);

        // Wol wasn't seen before and isn't now, so nothing is laid out again.
        Assert.Same(schedule, rows.Find(row)!.Schedule);
        Assert.Null(schedule.AimOf(0));
    }

    [Fact]
    public void ACharacterSeenAfterAnotherIsAimedAt()
    {
        var (rows, row) = AimingAtWol();

        rows.Seen([(Someone with { Name = "Other" }, new Vector3(-3f, 0f, 3f)), (Someone, new Vector3(3f, 0f, 3f))]);

        // Wol is second in the list, at (3, 0, 3): atan2(3, 3) = π/4.
        Assert.Equal(MathF.PI / 4f, rows.Find(row)!.Schedule.Turned(0).Rotation, 1e-5f);
    }

    [Fact]
    public void ACharacterWhoIsARowIsAimedAtWhereTheRowHasThem()
    {
        var (rows, row) = AimingAtWol();
        rows.Seen([(Someone, new Vector3(3f, 0f, 3f))]);

        // Wol becomes the second row's actor, starting at (-3, 0, 3) and walking 6 yalms on to (-3, 0, 9).
        var wol = rows.Add(Someone, Empty());
        rows.Set(wol, new Actor(new Vector3(-3f, 0f, 3f), 0f, [Walk(-3f, 0f, 9f, start: 0.0)]));
        var schedule = rows.Find(row)!.Schedule;
        rows.Seen([(Someone, new Vector3(30f, 0f, 0f))]);

        // The emote starts at 0, with Wol at his row's start (-3, 0, 3): atan2(-3, 3) = -π/4. Where the game has him is his row's business, so it changes nothing.
        Assert.Same(schedule, rows.Find(row)!.Schedule);
        Assert.Equal(-MathF.PI / 4f, schedule.Turned(0).Rotation, 1e-5f);
        Assert.False(rows.SeesCharacters);
    }

    [Fact]
    public void ACharacterResolvesToTheirRowOnceItsListed()
    {
        var (rows, row) = AimingAtWol();
        var aimed = Assert.IsType<TargetCharacter>(rows.Find(row)!.Schedule.Actor.Targets.Points[0].Value).Who;
        // Only Thancred has a row.
        Assert.Null(rows.RowOf(aimed));

        var wol = rows.Add(Someone, Empty());
        // Wol's row has no actions or flags yet, so it isn't listed.
        Assert.Null(rows.RowOf(aimed));

        rows.Set(wol, new Actor(Vector3.Zero, 0f, [Emote(start: 0.0)]));

        Assert.Equal(wol, rows.RowOf(aimed)?.Id);
        // Another player called Wol, from world 75 rather than 74, is someone else.
        Assert.Null(rows.RowOf(aimed with { World = 75 }));
    }

    [Fact]
    public void RestoringFlagsAimedAtAGoneRowGivesTheNextRowAnIdPastIt()
    {
        var rows = new ActorRows();
        var aiming = Targeting(new Actor(Vector3.Zero, 0f, []), (1.0, new TargetRow(5)));

        rows.Restore(new ChoreographySnapshot([new ActorEntry(1, Someone, aiming)], null, null), RunsOf);

        // Row 1 aims at row 5, which isn't there; the highest id in use is 5, so the next row is 6.
        Assert.Equal(6, rows.Add(Someone, Empty()));
    }

    [Fact]
    public void RestoringWhatIsThereKeepsTheOneAimingAtARow()
    {
        var (rows, first, _) = Aiming();
        var schedule = rows.Find(first)!.Schedule;

        rows.Restore(rows.Snapshot(), Unasked);

        // Neither row changed, so the one aiming isn't laid out again.
        Assert.Same(schedule, rows.Find(first)!.Schedule);
    }

    [Fact]
    public void RestoringAnotherRowSelectsNoFlag()
    {
        var rows = new ActorRows();
        var (first, second) = (rows.Add(Someone, Empty()), rows.Add(Someone, Empty()));
        rows.Set(first, Flagged(1));
        rows.Set(second, Flagged(1));
        rows.SelectFlag(first, new FlagAt(FlagLane.Target, 0));

        rows.Restore(rows.Snapshot() with { Row = second, ActionIndex = null }, RunsOf);

        SelectedIs(rows, second);
        Assert.Null(rows.SelectedFlag);
    }

    [Fact]
    public void RestoringLaysOutTheOneAimingAtACharacterWhoseRowChanged()
    {
        var (rows, row) = AimingAtWol();
        var wol = rows.Add(Someone, Empty());
        rows.Place(wol, new Actor(new Vector3(-3f, 0f, 3f), 0f, []));
        var snapshot = rows.Snapshot();
        rows.Place(wol, new Actor(new Vector3(3f, 0f, 3f), 0f, []));

        rows.Restore(snapshot, RunsOf);

        // Facing Wol's row at (-3, 0, 3) again: atan2(-3, 3) = -π/4.
        Assert.Equal(-MathF.PI / 4f, rows.Find(row)!.Schedule.Turned(0).Rotation, 1e-5f);
    }

    /// <summary>Wave in a chair from 0, laid out with no emotes to know it by.</summary>
    private static ActorSchedule ChairWave() =>
        new(Sitting(new Actor(Vector3.Zero, 0f, [Waves(1)]), (0.0, OnChair)), SeatedRuns);

    [Fact]
    public void RelayingAndReassigningTakeTheEmotes()
    {
        var rows = new ActorRows();
        var relaid = rows.Add(Someone, ChairWave());
        var reassigned = rows.Add(Someone, ChairWave());

        rows.Relay(relaid, SeatedRuns, SeatedEmotes);
        rows.Reassign(reassigned, Someone with { Name = "Other" }, SeatedRuns, SeatedEmotes);

        // Known now, Wave plays its 2.5 s chair version, not its 1.5 s standing one.
        BlockIs(rows.Find(relaid)!.Schedule, 0, 0.0, 2.5);
        BlockIs(rows.Find(reassigned)!.Schedule, 0, 0.0, 2.5);
    }

    [Fact]
    public void ARowRestoredAfreshTakesTheEmotes()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, ChairWave());
        var snapshot = rows.Snapshot();
        rows.Remove(id);

        rows.Restore(snapshot, _ => SeatedRuns, SeatedEmotes);

        // Wave's 2.5 s chair version.
        BlockIs(rows.Find(id)!.Schedule, 0, 0.0, 2.5);
    }
}
