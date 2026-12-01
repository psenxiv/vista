using System.Numerics;
using Vista.Core.Blocking;
using Xunit;
using static Vista.Tests.Blocking.BlockingFixtures;

namespace Vista.Tests.Blocking;

public class BlockingRowsTests
{
    private static ActorSchedule Empty() => Schedule([]);

    private static ActorSchedule Two() => Schedule([Emote(start: 0.0), Emote()]);

    private static void SelectedIs(BlockingRows rows, int? id, int? order = null)
    {
        Assert.Equal(id, rows.Selected?.Id);
        Assert.Equal(order, rows.SelectedOrder);
    }

    [Fact]
    public void ARowAddedIsKeptInOrderAndNotSelected()
    {
        var rows = new BlockingRows();
        var schedule = Two();

        var first = rows.Add(Someone, Empty());
        var second = rows.Add(Someone, schedule);

        Assert.Equal([first, second], rows.Rows.Select(r => r.Id));
        Assert.Same(schedule, rows.Find(second)!.Schedule);
        Assert.Null(rows.Find(second + 1));
        SelectedIs(rows, null);
        Assert.Equal([false, true], rows.Rows.Select(r => r.Listed));
    }

    [Fact]
    public void AnIdIsNeverUsedAgain()
    {
        var rows = new BlockingRows();
        var first = rows.Add(Someone, Two());
        rows.Remove(first);

        Assert.NotEqual(first, rows.Add(Someone, Two()));
    }

    [Fact]
    public void SelectingARowClearsTheSelectedOrder()
    {
        var rows = new BlockingRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));

        rows.SelectOrder(first, 1);
        SelectedIs(rows, first, 1);
        rows.Select(first);
        SelectedIs(rows, first);
        rows.SelectOrder(second, 0);
        SelectedIs(rows, second, 0);
        rows.Select(null);
        SelectedIs(rows, null);
    }

    [Fact]
    public void SelectingARowThatIsNotThereSelectsNone()
    {
        var rows = new BlockingRows();
        var id = rows.Add(Someone, Two());
        rows.SelectOrder(id, 1);

        rows.Select(id + 1);

        SelectedIs(rows, null);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void SelectingAnOrderThatIsNotThereSelectsOnlyTheRow(int order)
    {
        var rows = new BlockingRows();
        var id = rows.Add(Someone, Two());

        rows.SelectOrder(id, order);

        SelectedIs(rows, id);
    }

    [Fact]
    public void ARowLeftWithNoOrdersGoesWhenTheSelectionDoes()
    {
        var rows = new BlockingRows();
        var (empty, listed, other) = (rows.Add(Someone, Empty()), rows.Add(Someone, Two()), rows.Add(Someone, Empty()));

        rows.Select(empty);
        rows.Select(empty);
        Assert.NotNull(rows.Find(empty));
        rows.SelectOrder(listed, 0);

        // The other empty one was never selected, so never left.
        Assert.Equal([listed, other], rows.Rows.Select(r => r.Id));
        rows.Select(other);
        rows.Select(null);
        Assert.Equal([listed], rows.Rows.Select(r => r.Id));
    }

    [Fact]
    public void SettingARowsActorKeepsItsPlaceAndTheSelectedOrder()
    {
        var rows = new BlockingRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        rows.SelectOrder(first, 1);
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
        var rows = new BlockingRows();
        var schedule = Two();
        var id = rows.Add(Someone, schedule);

        rows.Set(id, schedule.Actor, 1);

        Assert.Same(schedule, rows.Find(id)!.Schedule);
        SelectedIs(rows, id, 1);
    }

    [Fact]
    public void SettingAnotherRowsActorLeavesTheSelectionAlone()
    {
        var rows = new BlockingRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        rows.SelectOrder(first, 1);

        rows.Set(second, new Actor(Vector3.Zero, 0f, [Emote(start: 1.0)]));

        SelectedIs(rows, first, 1);
    }

    [Theory]
    // Only one order is left.
    [InlineData(null, null)]
    [InlineData(0, 0)]
    [InlineData(1, null)]
    [InlineData(-1, null)]
    public void SettingAnActorSelectsTheOrderGivenIfThereIsOne(int? order, int? expected)
    {
        var rows = new BlockingRows();
        var id = rows.Add(Someone, Two());
        rows.SelectOrder(id, 1);

        rows.Set(id, new Actor(Vector3.Zero, 0f, [Emote(start: 0.0)]), order);

        SelectedIs(rows, id, expected);
    }

    [Fact]
    public void ARowsFirstOrderKeepsIt()
    {
        var rows = new BlockingRows();
        var id = rows.Add(Someone, Empty());
        rows.Select(id);

        rows.Set(id, new Actor(Vector3.Zero, 0f, [Emote(start: 0.0)]), 0);
        rows.Select(null);

        Assert.NotNull(rows.Find(id));
    }

    [Fact]
    public void ARowWhoseLastOrderGoesIsRemovedAndDeselected()
    {
        var rows = new BlockingRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        rows.SelectOrder(first, 1);

        rows.Set(second, new Actor(Vector3.Zero, 0f, []));
        SelectedIs(rows, first, 1);
        rows.Set(first, new Actor(Vector3.Zero, 0f, []));

        Assert.Empty(rows.Rows);
        SelectedIs(rows, null);
    }

    [Fact]
    public void ARowThatHasYetToHaveOrdersCanBeSetWithNone()
    {
        var rows = new BlockingRows();
        var id = rows.Add(Someone, Empty());
        rows.Select(id);

        rows.Set(id, new Actor(Vector3.One, 0f, []));

        Assert.Equal(Vector3.One, rows.Find(id)!.Schedule.Actor.Position);
        SelectedIs(rows, id);
    }

    [Fact]
    public void RelayingLaysTheSameActorOutWithOtherLengths()
    {
        var rows = new BlockingRows();
        var schedule = Schedule([Waves(2, start: 0.0), Walk(0f, 0f, 4f)]);
        var id = rows.Add(Someone, schedule);
        rows.SelectOrder(id, 1);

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
        var rows = new BlockingRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        rows.SelectOrder(first, 1);

        rows.Remove(second);
        SelectedIs(rows, first, 1);
        rows.Remove(first);

        Assert.Empty(rows.Rows);
        SelectedIs(rows, null);
    }

    [Fact]
    public void NothingIsDoneToARowThatIsNotThere()
    {
        var rows = new BlockingRows();
        var id = rows.Add(Someone, Two());
        rows.SelectOrder(id, 1);

        rows.SelectOrder(id + 1, 0);
        rows.Set(id + 1, new Actor(Vector3.Zero, 0f, []), 0);
        rows.Relay(id + 1, Runs);
        rows.Remove(id + 1);

        Assert.Equal([id], rows.Rows.Select(r => r.Id));
        SelectedIs(rows, id, 1);
    }

    [Fact]
    public void OnlyListedRowsHaveEnds()
    {
        var rows = new BlockingRows();
        rows.Add(Someone, Two());
        rows.Add(Someone, Empty());
        rows.Add(Someone, Schedule([Open(start: 4.0)]));

        // Two emotes of 3 s, and one endless from 4.
        Assert.Equal([(6.0, false), (4.0, true)], rows.Ends);
    }

    /// <summary>The runs a row is laid out with when it's brought back, which no test of a kept row may ask for.</summary>
    private static Func<uint, EmoteRun> Unasked(BlockingPart part) =>
        throw new InvalidOperationException($"asked for the runs of {part.Id}");

    [Fact]
    public void ARowHasWhoItWasAddedWithUntilTheyAreSet()
    {
        var rows = new BlockingRows();
        var schedule = Two();
        var (first, second) = (rows.Add(Someone, schedule), rows.Add(Someone, Two()));
        rows.SelectOrder(first, 1);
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
        var rows = new BlockingRows();
        var (first, empty, second) = (
            rows.Add(Someone, Two()),
            rows.Add(Someone, Empty()),
            rows.Add(Someone with { Name = "Guard" }, Two())
        );
        rows.SelectOrder(second, 1);

        var snapshot = rows.Snapshot();

        Assert.Equal(
            [
                new BlockingPart(first, Someone, rows.Find(first)!.Schedule.Actor),
                new BlockingPart(second, Someone with { Name = "Guard" }, rows.Find(second)!.Schedule.Actor),
            ],
            snapshot.Parts
        );
        Assert.Equal((second, 1), (snapshot.Row, snapshot.Order));
        rows.Select(empty);
        Assert.Equal((empty, null), (rows.Snapshot().Row, rows.Snapshot().Order));
        rows.Select(null);
        Assert.Null(rows.Snapshot().Row);
    }

    [Fact]
    public void ASnapshotDoesNotChangeWithTheRows()
    {
        var rows = new BlockingRows();
        var id = rows.Add(Someone, Two());
        var snapshot = rows.Snapshot();

        rows.Remove(id);

        Assert.Equal([id], snapshot.Parts.Select(p => p.Id));
    }

    [Fact]
    public void RestoringKeepsTheSchedulesOfRowsWhoseActorIsTheSame()
    {
        var rows = new BlockingRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        var snapshot = rows.Snapshot();
        rows.Set(second, new Actor(Vector3.One, 0f, [Emote(start: 1.0)]));
        var (kept, changed) = (rows.Find(first)!.Schedule, rows.Find(second)!.Schedule);

        rows.Restore(snapshot, Unasked);

        Assert.Same(kept, rows.Find(first)!.Schedule);
        Assert.NotSame(changed, rows.Find(second)!.Schedule);
        Assert.Same(snapshot.Parts[1].Actor, rows.Find(second)!.Schedule.Actor);
    }

    [Fact]
    public void RestoringARowLaysItOutWithTheLengthsItHas()
    {
        var rows = new BlockingRows();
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
        var rows = new BlockingRows();
        var (first, second) = (rows.Add(Someone, Schedule([Waves(2, start: 0.0)])), rows.Add(Someone, Two()));
        var snapshot = rows.Snapshot();
        rows.Remove(first);

        rows.Restore(snapshot, part => part.Id == first ? _ => new EmoteRun(1.0, 4.0) : Unasked(part));

        // An opening of 1 s and two runs of 4 s.
        Assert.Equal([first, second], rows.Rows.Select(r => r.Id));
        Assert.Same(Someone, rows.Find(first)!.Who);
        BlockIs(rows.Find(first)!.Schedule, 0, 0.0, 9.0);
    }

    [Fact]
    public void RestoringPutsTheRowsInThePartsOrderAndTakesAwayTheRest()
    {
        var rows = new BlockingRows();
        var ids = new[] { rows.Add(Someone, Two()), rows.Add(Someone, Two()), rows.Add(Someone, Two()) };
        var parts = rows.Snapshot().Parts;

        rows.Restore(new BlockingSnapshot([parts[2], parts[0]], null, null), Unasked);

        Assert.Equal([ids[2], ids[0]], rows.Rows.Select(r => r.Id));
    }

    [Fact]
    public void RestoringKeepsWhoARowIsNow()
    {
        var rows = new BlockingRows();
        var id = rows.Add(Someone, Two());
        var snapshot = rows.Snapshot();
        rows.SetWho(id, Someone with { Index = 240 });

        rows.Restore(snapshot, Unasked);

        Assert.Equal(240, rows.Find(id)!.Who.Index);
    }

    [Fact]
    public void RestoringPutsBackWhatWasSelected()
    {
        var rows = new BlockingRows();
        var (first, second) = (rows.Add(Someone, Two()), rows.Add(Someone, Two()));
        rows.SelectOrder(first, 1);
        var selected = rows.Snapshot();
        rows.Select(null);
        var none = rows.Snapshot();
        rows.SelectOrder(second, 0);

        rows.Restore(selected, Unasked);
        SelectedIs(rows, first, 1);
        rows.Restore(none, Unasked);
        SelectedIs(rows, null);
        rows.Restore(selected with { Order = 2 }, Unasked);
        SelectedIs(rows, first);
        rows.Restore(selected with { Row = second + 1 }, Unasked);
        SelectedIs(rows, null);
    }

    [Fact]
    public void IdsGivenOutAfterRestoringAreAboveAnyRestored()
    {
        var rows = new BlockingRows();
        rows.Restore(
            new BlockingSnapshot(
                [new BlockingPart(7, Someone, Two().Actor), new BlockingPart(3, Someone, Two().Actor)],
                null,
                null
            ),
            _ => Runs
        );
        Assert.Equal(8, rows.Add(Someone, Two()));

        // Those given out before aren't used again either.
        rows.Restore(new BlockingSnapshot([new BlockingPart(2, Someone, Two().Actor)], null, null), _ => Runs);
        Assert.Equal(9, rows.Add(Someone, Two()));
    }

    [Fact]
    public void RestoringKeepsASelectedRowThatHasNoOrdersYet()
    {
        var rows = new BlockingRows();
        var listed = rows.Add(Someone, Two());
        rows.SelectOrder(listed, 1);
        var snapshot = rows.Snapshot();
        var empty = rows.Add(Someone, Empty());
        rows.Select(empty);
        var (emptySelected, schedule) = (rows.Snapshot(), rows.Find(empty)!.Schedule);

        rows.Restore(snapshot, Unasked);
        Assert.Equal([listed, empty], rows.Rows.Select(r => r.Id));
        Assert.Same(schedule, rows.Find(empty)!.Schedule);
        SelectedIs(rows, listed, 1);

        // So that what was selected can be put back the other way too.
        rows.Restore(emptySelected, Unasked);
        SelectedIs(rows, empty);
    }

    [Fact]
    public void RestoringTakesAwayTheOrdersOfTheRowThatWasSelectedBeforeItHadAny()
    {
        var rows = new BlockingRows();
        var id = rows.Add(Someone, Empty());
        rows.Select(id);
        var snapshot = rows.Snapshot();
        rows.Set(id, new Actor(Vector3.One, 1f, [Emote(start: 0.0)]), 0);

        rows.Restore(snapshot, Unasked);

        Assert.False(rows.Find(id)!.Listed);
        Assert.Equal(Vector3.One, rows.Find(id)!.Schedule.Actor.Position);
        SelectedIs(rows, id);
    }
}
