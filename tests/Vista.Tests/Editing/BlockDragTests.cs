using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.Display;
using Vista.Core.Editing;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;

namespace Vista.Tests.Editing;

/// <summary>A run of Wave is 1.5 s, and <c>Emote()</c> 3 s.</summary>
public class BlockDragTests
{
    // 0 to 10 s over 100 px: 10 px a second, so the 8 px a block snaps from is 0.8 s.
    private static readonly TimelineRow Row = new(new TimingView(0f, 10f), 0f, 100f);

    private static readonly TimelineHit Middle = new(0, RightEdge: false);
    private static readonly TimelineHit Right = new(0, RightEdge: true);
    private static readonly TimelineHit Left = new(0, RightEdge: false, LeftEdge: true);

    private static Actor Moved(
        ActorSchedule schedule,
        int action,
        BlockDragKind kind,
        float pixels,
        bool free = false
    ) => BlockDrag.Moved(Row, schedule, action, schedule.Blocks[action].End, kind, pixels, free);

    [Theory]
    // More than 4 px either way begins a drag.
    [InlineData(4f, 4f, false)]
    [InlineData(4.5f, 0f, true)]
    [InlineData(0f, -4.5f, true)]
    public void APressInTheMiddleIsADragOnceTheMouseGoesFarEnough(float x, float y, bool begins) =>
        Assert.Equal(begins, BlockDrag.Begins(Middle, new Vector2(x, y)));

    [Fact]
    public void AnEdgeIsDraggedOnlyAcross()
    {
        Assert.False(BlockDrag.Begins(Right, new Vector2(0f, 10f)));
        Assert.False(BlockDrag.Begins(Left, new Vector2(4f, 10f)));
        Assert.True(BlockDrag.Begins(Right, new Vector2(-4.5f, 0f)));
    }

    [Theory]
    [InlineData(false, false, BlockDragKind.Shift)]
    [InlineData(true, false, BlockDragKind.ShiftWithRest)]
    [InlineData(false, true, BlockDragKind.Carry)]
    // Ctrl wins over Alt: the block shifts with what's after it.
    [InlineData(true, true, BlockDragKind.ShiftWithRest)]
    public void TheMiddleShiftsOrWithAltCarries(bool ctrl, bool alt, BlockDragKind kind) =>
        Assert.Equal(kind, BlockDrag.KindOf(Middle, Emote(), ctrl, alt));

    [Fact]
    public void AnEdgeResizesOrCutsTheStartWhateverIsHeld()
    {
        Assert.Equal(BlockDragKind.Resize, BlockDrag.KindOf(Right, Emote(), ctrl: true, alt: true));
        Assert.Equal(BlockDragKind.Skip, BlockDrag.KindOf(Left, Emote(), ctrl: true, alt: true));
    }

    [Fact]
    public void ALeftEdgeOfAMoveShiftsItAndNeverCarries()
    {
        Assert.Equal(BlockDragKind.Shift, BlockDrag.KindOf(Left, Walk(0f, 0f, 4f), ctrl: false, alt: true));
        Assert.Equal(BlockDragKind.ShiftWithRest, BlockDrag.KindOf(Left, Walk(0f, 0f, 4f), ctrl: true, alt: false));
    }

    [Fact]
    public void NotMovingChangesNothing()
    {
        var schedule = Schedule([Emote(start: 0.0)]);

        Assert.Same(schedule.Actor, Moved(schedule, 0, BlockDragKind.Shift, 0f));
    }

    [Fact]
    public void ALeftEdgeSetsHowFarIntoTheEmoteItBegins()
    {
        // 5 px is 0.5 s into a wave that began at its start, within the 1.5 − 0.1 it can skip.
        var dragged = Moved(Schedule([Emote(start: 0.0)]), 0, BlockDragKind.Skip, 5f);

        Assert.Equal(0.5, ((EmoteAction)dragged.Actions[0]).Skip, 1e-9);
    }

    [Fact]
    public void ARightEdgeGoesToWholeRunsUnlessFree()
    {
        // Two runs, 0 to 3, and 14 px more is 4.4 s: 2.93 runs, so 3; free, 4.4 s.
        var schedule = Schedule([Waves(2, start: 0.0)]);

        Assert.Equal(
            new EmoteLength.Times(3),
            ((EmoteAction)Moved(schedule, 0, BlockDragKind.Resize, 14f).Actions[0]).Length
        );
        var free = Assert.IsType<EmoteLength.Seconds>(
            ((EmoteAction)Moved(schedule, 0, BlockDragKind.Resize, 14f, free: true).Actions[0]).Length
        );
        Assert.Equal(4.4, free.Value, 1e-6);
    }

    [Fact]
    public void AShiftedBlockSnapsToARunsEndUnlessFree()
    {
        // An open wave's runs end at 1.5, 3, 4.5 and 6. From 5, 4 px back is 4.6, 0.1 s from 4.5 and within 0.8.
        var schedule = Schedule([Open(start: 0.0), Emote(start: 5.0)]);

        StartsAre(Moved(schedule, 1, BlockDragKind.Shift, -4f), 0.0, 4.5);
        StartsAre(Moved(schedule, 1, BlockDragKind.Shift, -4f, free: true), 0.0, 4.6);
    }

    [Fact]
    public void ShiftingWithTheRestTakesWhatIsAfterAlong()
    {
        // 10 px is 1 s: 0 to 1, and the block after from 5 to 6 only with the rest.
        var schedule = Schedule([Emote(start: 0.0), Emote(start: 5.0)]);

        StartsAre(Moved(schedule, 0, BlockDragKind.Shift, 10f), 1.0, 5.0);
        StartsAre(Moved(schedule, 0, BlockDragKind.ShiftWithRest, 10f), 1.0, 6.0);
    }
}
