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

        var first = rows.Add(Empty());
        var second = rows.Add(schedule);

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
        var first = rows.Add(Two());
        rows.Remove(first);

        Assert.NotEqual(first, rows.Add(Two()));
    }

    [Fact]
    public void SelectingARowClearsTheSelectedOrder()
    {
        var rows = new BlockingRows();
        var (first, second) = (rows.Add(Two()), rows.Add(Two()));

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
        var id = rows.Add(Two());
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
        var id = rows.Add(Two());

        rows.SelectOrder(id, order);

        SelectedIs(rows, id);
    }

    [Fact]
    public void ARowLeftWithNoOrdersGoesWhenTheSelectionDoes()
    {
        var rows = new BlockingRows();
        var (empty, listed, other) = (rows.Add(Empty()), rows.Add(Two()), rows.Add(Empty()));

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
        var (first, second) = (rows.Add(Two()), rows.Add(Two()));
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
        var id = rows.Add(schedule);

        rows.Set(id, schedule.Actor, 1);

        Assert.Same(schedule, rows.Find(id)!.Schedule);
        SelectedIs(rows, id, 1);
    }

    [Fact]
    public void SettingAnotherRowsActorLeavesTheSelectionAlone()
    {
        var rows = new BlockingRows();
        var (first, second) = (rows.Add(Two()), rows.Add(Two()));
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
        var id = rows.Add(Two());
        rows.SelectOrder(id, 1);

        rows.Set(id, new Actor(Vector3.Zero, 0f, [Emote(start: 0.0)]), order);

        SelectedIs(rows, id, expected);
    }

    [Fact]
    public void ARowsFirstOrderKeepsIt()
    {
        var rows = new BlockingRows();
        var id = rows.Add(Empty());
        rows.Select(id);

        rows.Set(id, new Actor(Vector3.Zero, 0f, [Emote(start: 0.0)]), 0);
        rows.Select(null);

        Assert.NotNull(rows.Find(id));
    }

    [Fact]
    public void ARowWhoseLastOrderGoesIsRemovedAndDeselected()
    {
        var rows = new BlockingRows();
        var (first, second) = (rows.Add(Two()), rows.Add(Two()));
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
        var id = rows.Add(Empty());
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
        var id = rows.Add(schedule);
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
        var (first, second) = (rows.Add(Two()), rows.Add(Two()));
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
        var id = rows.Add(Two());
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
        rows.Add(Two());
        rows.Add(Empty());
        rows.Add(Schedule([Open(start: 4.0)]));

        // Two emotes of 3 s, and one endless from 4.
        Assert.Equal([(6.0, false), (4.0, true)], rows.Ends);
    }
}
