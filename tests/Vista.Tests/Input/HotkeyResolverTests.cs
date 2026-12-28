using System.Numerics;
using Vista.Core.Editing;
using Vista.Core.Input;
using Vista.Core.Session;
using Xunit;
using static Vista.Tests.Session.SessionFixtures;

namespace Vista.Tests.Input;

public class HotkeyResolverTests
{
    private static readonly HotkeyContext Edit = new(
        CameraMode.Editing,
        OverlayShown: true,
        PointsSelected: false,
        GizmoTarget: false
    );
    private static readonly HotkeyContext Live = new(
        CameraMode.Live,
        OverlayShown: false,
        PointsSelected: false,
        GizmoTarget: false
    );
    private static readonly HotkeyContext View = new(
        CameraMode.View,
        OverlayShown: true,
        PointsSelected: false,
        GizmoTarget: false
    );
    private static readonly HotkeyContext Off = new(
        CameraMode.Off,
        OverlayShown: false,
        PointsSelected: false,
        GizmoTarget: false
    );

    [Fact]
    public void SpacePlaysAndIsHiddenInEditAndLive()
    {
        Assert.Equal(
            new HotkeyPress(HotkeyTable.Play, Acts: true, Hidden: true),
            HotkeyResolver.Resolve(Key.Space, Modifiers.None, Edit)
        );
        Assert.Equal(
            new HotkeyPress(HotkeyTable.Play, Acts: true, Hidden: true),
            HotkeyResolver.Resolve(Key.Space, Modifiers.None, Live)
        );
    }

    [Fact]
    public void SpaceIsTheGamesInOffAndView()
    {
        Assert.Null(HotkeyResolver.Resolve(Key.Space, Modifiers.None, Off));
        Assert.Null(HotkeyResolver.Resolve(Key.Space, Modifiers.None, View));
    }

    [Fact]
    public void ShiftNeverStopsAPress()
    {
        Assert.Equal(HotkeyTable.Play, HotkeyResolver.Resolve(Key.Space, Modifiers.Shift, Edit)?.Entry);
        Assert.Equal(
            HotkeyTable.GoToStart,
            HotkeyResolver.Resolve(Key.Space, Modifiers.Ctrl | Modifiers.Shift, Edit)?.Entry
        );
        Assert.Equal(HotkeyTable.AddToEnd, HotkeyResolver.Resolve(Key.Backtick, Modifiers.Shift, Edit)?.Entry);
        Assert.Equal(
            HotkeyTable.LevelRoll,
            HotkeyResolver.Resolve(Key.R, Modifiers.Alt | Modifiers.Shift, Edit)?.Entry
        );
        Assert.Equal(HotkeyTable.Undo, HotkeyResolver.Resolve(Key.Z, Modifiers.Ctrl | Modifiers.Shift, Edit)?.Entry);
    }

    [Fact]
    public void AnExtraCtrlOrAltMatchesNothing()
    {
        // Alt + Space without the Timeline, Ctrl + R, Ctrl + Alt + Backtick and Ctrl + Alt + Z resolve to nothing.
        Assert.Null(HotkeyResolver.Resolve(Key.Space, Modifiers.Alt, Edit));
        Assert.Null(HotkeyResolver.Resolve(Key.R, Modifiers.Ctrl, Edit));
        Assert.Null(HotkeyResolver.Resolve(Key.Backtick, Modifiers.Ctrl | Modifiers.Alt, Edit));
        Assert.Null(HotkeyResolver.Resolve(Key.Z, Modifiers.Ctrl | Modifiers.Alt, Edit));
    }

    [Fact]
    public void AMissingCtrlMatchesNothingOrTheBareKey()
    {
        // Z alone and Y alone are in no row; Space alone is Play, not Go to start.
        Assert.Null(HotkeyResolver.Resolve(Key.Z, Modifiers.None, Edit));
        Assert.Null(HotkeyResolver.Resolve(Key.Y, Modifiers.None, Edit));
        Assert.Equal(HotkeyTable.Play, HotkeyResolver.Resolve(Key.Space, Modifiers.None, Edit)?.Entry);
    }

    [Fact]
    public void RIsHiddenInEditButOnlyTogglesWithAGizmoTarget()
    {
        Assert.Equal(
            new HotkeyPress(HotkeyTable.GizmoToggle, Acts: false, Hidden: true),
            HotkeyResolver.Resolve(Key.R, Modifiers.None, Edit)
        );
        Assert.Equal(
            new HotkeyPress(HotkeyTable.GizmoToggle, Acts: true, Hidden: true),
            HotkeyResolver.Resolve(Key.R, Modifiers.None, Edit with { GizmoTarget = true })
        );
        Assert.Null(HotkeyResolver.Resolve(Key.R, Modifiers.None, Live with { GizmoTarget = true }));
    }

    [Fact]
    public void DeleteAndBackspaceAreOursOnlyWithPointsSelected()
    {
        var selected = Edit with { PointsSelected = true };
        Assert.Null(HotkeyResolver.Resolve(Key.Delete, Modifiers.None, Edit));
        Assert.Equal(
            new HotkeyPress(HotkeyTable.DeleteSelectedPoints, Acts: true, Hidden: true),
            HotkeyResolver.Resolve(Key.Delete, Modifiers.None, selected)
        );
        Assert.Equal(
            new HotkeyPress(HotkeyTable.DeleteSelectedPoints, Acts: true, Hidden: true),
            HotkeyResolver.Resolve(Key.Backspace, Modifiers.None, selected)
        );
    }

    [Fact]
    public void DeleteNeverFiresOutsideEditOrWithAnExtraModifier()
    {
        Assert.Null(HotkeyResolver.Resolve(Key.Delete, Modifiers.None, Live with { PointsSelected = true }));
        Assert.Null(HotkeyResolver.Resolve(Key.Delete, Modifiers.None, View with { PointsSelected = true }));
        Assert.Null(HotkeyResolver.Resolve(Key.Delete, Modifiers.None, Off with { PointsSelected = true }));
        Assert.Null(HotkeyResolver.Resolve(Key.Delete, Modifiers.Ctrl, Edit with { PointsSelected = true }));
    }

    [Fact]
    public void AltCTogglesCleanFeedAndIsHiddenInViewEditAndLive()
    {
        var expected = new HotkeyPress(HotkeyTable.CleanFeed, Acts: true, Hidden: true);

        Assert.Equal(expected, HotkeyResolver.Resolve(Key.C, Modifiers.Alt, View));
        Assert.Equal(expected, HotkeyResolver.Resolve(Key.C, Modifiers.Alt, Edit));
        Assert.Equal(expected, HotkeyResolver.Resolve(Key.C, Modifiers.Alt, Live));
        Assert.Equal(expected, HotkeyResolver.Resolve(Key.C, Modifiers.Alt | Modifiers.Shift, Edit));
    }

    [Fact]
    public void AltCStillTogglesCleanFeedWhileTheOverlayIsHidden()
    {
        Assert.Equal(
            HotkeyTable.CleanFeed,
            HotkeyResolver.Resolve(Key.C, Modifiers.Alt, Edit with { OverlayShown = false })?.Entry
        );
    }

    [Fact]
    public void AltCIsTheGamesInOff()
    {
        Assert.Null(HotkeyResolver.Resolve(Key.C, Modifiers.Alt, Off));
    }

    [Fact]
    public void PlainCAndCtrlAltCAreTheGamesEverywhere()
    {
        foreach (var context in new[] { Off, View, Edit, Live })
        {
            Assert.Null(HotkeyResolver.Resolve(Key.C, Modifiers.None, context));
            Assert.Null(HotkeyResolver.Resolve(Key.C, Modifiers.Ctrl | Modifiers.Alt, context));
        }
    }

    [Theory]
    [InlineData(Key.R)]
    [InlineData(Key.G)]
    [InlineData(Key.Delete)]
    [InlineData(Key.Backspace)]
    public void UnderCleanFeedKeysForWhatItHidesDoNothingAndStayHidden(Key key)
    {
        var context = Edit with { PointsSelected = true, GizmoTarget = true };
        Assert.True(HotkeyResolver.Resolve(key, Modifiers.None, context)?.Acts);

        var clean = context with { OverlayShown = false, CleanFeed = true };
        var press = HotkeyResolver.Resolve(key, Modifiers.None, clean);
        Assert.Equal((false, true), (press?.Acts, press?.Hidden));
    }

    [Fact]
    public void UnderCleanFeedPointsCanStillBeAddedAndOverwritten()
    {
        var context = Edit with { PointsSelected = true, CleanFeed = true };
        foreach (
            var (modifiers, entry) in new[]
            {
                (Modifiers.None, HotkeyTable.AddToEnd),
                (Modifiers.Alt, HotkeyTable.AddAfterSelected),
                (Modifiers.Ctrl, HotkeyTable.OverwriteSelected),
            }
        )
            Assert.Equal(
                new HotkeyPress(entry, Acts: true, Hidden: true),
                HotkeyResolver.Resolve(Key.Backtick, modifiers, context)
            );
    }

    [Fact]
    public void TheContextReadsCleanFeedFromTheSession()
    {
        var state = new SessionState();
        Assert.False(HotkeyContext.Of(state).CleanFeed);

        state.CleanFeed = true;
        Assert.True(HotkeyContext.Of(state).CleanFeed);
    }

    [Fact]
    public void GTogglesColourWhileTheOverlayShowsAndIsHiddenOnlyInEdit()
    {
        Assert.Equal(
            new HotkeyPress(HotkeyTable.ColourByTurnSpeed, Acts: true, Hidden: true),
            HotkeyResolver.Resolve(Key.G, Modifiers.None, Edit)
        );
        Assert.Equal(
            new HotkeyPress(HotkeyTable.ColourByTurnSpeed, Acts: true, Hidden: false),
            HotkeyResolver.Resolve(Key.G, Modifiers.None, View)
        );
        // Edit while a preview plays without the ghost hides the overlay.
        Assert.Null(HotkeyResolver.Resolve(Key.G, Modifiers.None, Edit with { OverlayShown = false }));
        Assert.Null(HotkeyResolver.Resolve(Key.G, Modifiers.Ctrl, View));
    }

    [Fact]
    public void EscapeRestoresTheUiOnlyInLiveAndIsNeverHiddenHere()
    {
        Assert.Equal(
            new HotkeyPress(HotkeyTable.RestoreGameUi, Acts: true, Hidden: false),
            HotkeyResolver.Resolve(Key.Escape, Modifiers.None, Live)
        );
        Assert.Null(HotkeyResolver.Resolve(Key.Escape, Modifiers.None, Edit));
        Assert.Null(HotkeyResolver.Resolve(Key.Escape, Modifiers.Ctrl, Live));
    }

    [Fact]
    public void BacktickAddsInEditOnlyAndIsAlwaysHidden()
    {
        Assert.Equal(
            new HotkeyPress(HotkeyTable.AddToEnd, Acts: true, Hidden: true),
            HotkeyResolver.Resolve(Key.Backtick, Modifiers.None, Edit)
        );
        Assert.Equal(
            new HotkeyPress(HotkeyTable.AddAfterSelected, Acts: true, Hidden: true),
            HotkeyResolver.Resolve(Key.Backtick, Modifiers.Alt, Edit)
        );
        Assert.Equal(
            new HotkeyPress(HotkeyTable.OverwriteSelected, Acts: true, Hidden: true),
            HotkeyResolver.Resolve(Key.Backtick, Modifiers.Ctrl, Edit)
        );
        Assert.Null(HotkeyResolver.Resolve(Key.Backtick, Modifiers.None, Live));
        Assert.Null(HotkeyResolver.Resolve(Key.Backtick, Modifiers.None, View));
        Assert.Null(HotkeyResolver.Resolve(Key.Backtick, Modifiers.None, Off));
    }

    [Fact]
    public void CtrlSpaceGoesToStartInEditAndLiveOnly()
    {
        Assert.Equal(
            new HotkeyPress(HotkeyTable.GoToStart, Acts: true, Hidden: true),
            HotkeyResolver.Resolve(Key.Space, Modifiers.Ctrl, Edit)
        );
        Assert.Equal(
            new HotkeyPress(HotkeyTable.GoToStart, Acts: true, Hidden: true),
            HotkeyResolver.Resolve(Key.Space, Modifiers.Ctrl, Live)
        );
        Assert.Null(HotkeyResolver.Resolve(Key.Space, Modifiers.Ctrl, Off));
        Assert.Null(HotkeyResolver.Resolve(Key.Space, Modifiers.Ctrl, View));
    }

    [Fact]
    public void AltRLevelsRollInEditOnly()
    {
        Assert.Equal(
            new HotkeyPress(HotkeyTable.LevelRoll, Acts: true, Hidden: true),
            HotkeyResolver.Resolve(Key.R, Modifiers.Alt, Edit)
        );
        Assert.Null(HotkeyResolver.Resolve(Key.R, Modifiers.Alt, Live));
        Assert.Null(HotkeyResolver.Resolve(Key.R, Modifiers.Alt, View));
        Assert.Null(HotkeyResolver.Resolve(Key.R, Modifiers.Alt, Off));
    }

    [Fact]
    public void CtrlZUndoesAndCtrlYRedoesInEditOnly()
    {
        Assert.Equal(
            new HotkeyPress(HotkeyTable.Undo, Acts: true, Hidden: true),
            HotkeyResolver.Resolve(Key.Z, Modifiers.Ctrl, Edit)
        );
        Assert.Equal(
            new HotkeyPress(HotkeyTable.Redo, Acts: true, Hidden: true),
            HotkeyResolver.Resolve(Key.Y, Modifiers.Ctrl, Edit)
        );
        Assert.Null(HotkeyResolver.Resolve(Key.Z, Modifiers.Ctrl, Live));
        Assert.Null(HotkeyResolver.Resolve(Key.Y, Modifiers.Ctrl, Live));
    }

    [Fact]
    public void FlightKeysAreNeverPresses()
    {
        Assert.Null(HotkeyResolver.Resolve(Key.W, Modifiers.None, Edit));
        Assert.Null(HotkeyResolver.Resolve(Key.Q, Modifiers.Ctrl, Edit));
        Assert.Null(HotkeyResolver.Resolve(Key.Shift, Modifiers.Shift, Edit));
    }

    [Fact]
    public void QAndEFlyWithoutCtrlAndRollWithIt()
    {
        static bool QAndW(Key k) => k is Key.Q or Key.W;
        // W forward (+1), Q down (−1 up); no roll.
        Assert.Equal(new FlightKeys(new Vector3(1f, -1f, 0f), 0f, false), HotkeyResolver.Flight(QAndW, Modifiers.None));
        // With Ctrl, Q rolls left (−1) and no longer flies down; W still flies forward.
        Assert.Equal(new FlightKeys(new Vector3(1f, 0f, 0f), -1f, false), HotkeyResolver.Flight(QAndW, Modifiers.Ctrl));
    }

    [Fact]
    public void FlightIgnoresAltAndShiftAndShiftKeyFliesFaster()
    {
        static bool DEAndShift(Key k) => k is Key.D or Key.E or Key.Shift;
        // D right (+1), E up (+1); Alt changes nothing; Shift held flies faster.
        Assert.Equal(
            new FlightKeys(new Vector3(0f, 1f, 1f), 0f, true),
            HotkeyResolver.Flight(DEAndShift, Modifiers.Alt | Modifiers.Shift)
        );
    }

    [Fact]
    public void OppositeFlightKeysCancel()
    {
        static bool All(Key k) => k is Key.W or Key.A or Key.S or Key.D or Key.Q or Key.E;
        Assert.Equal(new FlightKeys(Vector3.Zero, 0f, false), HotkeyResolver.Flight(All, Modifiers.None));
        Assert.Equal(new FlightKeys(Vector3.Zero, 0f, false), HotkeyResolver.Flight(All, Modifiers.Ctrl));
    }

    [Fact]
    public void OfMarksTheGizmoTargetForOnePointOrAnAnchorButNotTwoPoints()
    {
        var state = EditingOverGround();
        state.Selection.Select(1);
        Assert.Equal(new HotkeyContext(CameraMode.Editing, true, true, true), HotkeyContext.Of(state));

        state.Selection.Select(0);
        state.Selection.ClickPoint(1, RowClick.Toggle);
        Assert.Equal(new HotkeyContext(CameraMode.Editing, true, true, false), HotkeyContext.Of(state));

        state.Selection.SelectSceneAnchor();
        Assert.Equal(new HotkeyContext(CameraMode.Editing, true, false, true), HotkeyContext.Of(state));

        state.Selection.SelectTrackAnchor(state.EditedTrackId);
        Assert.Equal(new HotkeyContext(CameraMode.Editing, true, false, true), HotkeyContext.Of(state));
    }

    [Fact]
    public void OfReflectsTheOverlayInViewAndOff()
    {
        var state = EditingOverGround();
        state.Release(CameraMode.View);
        Assert.Equal(new HotkeyContext(CameraMode.View, true, false, false), HotkeyContext.Of(state));

        state.Release();
        Assert.Equal(new HotkeyContext(CameraMode.Off, false, false, false), HotkeyContext.Of(state));
    }

    // One cell per entry in HotkeyResolver.Presses order: Acts then Hidden as T or F, or "-" when the press isn't Vista's.
    // Read from the resolver's rules before the timeline: Play and Go to start need Edit or Live; the three add keys, Alt+R,
    // Undo and Redo need Edit; R needs Edit; G needs the overlay; Alt+C needs a mode; Delete needs Edit and points; Escape needs Live.
    public static TheoryData<CameraMode, bool, string> TimelineDefaultTable =>
        new()
        {
            { CameraMode.Off, false, "- - - - - - - TF - - - - -" },
            { CameraMode.View, false, "- - - - - - - TF TT - - - -" },
            { CameraMode.Editing, false, "TT TT TT TT TT TT FT TT TT - TT TT -" },
            { CameraMode.Live, false, "TT TT - - - - - TF TT - - - TF" },
            { CameraMode.Off, true, "- - - - - - - TF - - - - -" },
            { CameraMode.View, true, "- - - - - - - TF TT - - - -" },
            { CameraMode.Editing, true, "TT TT TT TT TT TT TT TT TT TT TT TT -" },
            { CameraMode.Live, true, "TT TT - - - - - TF TT - - - TF" },
        };

    [Theory]
    [MemberData(nameof(TimelineDefaultTable))]
    public void WithNoTimelineEveryPressResolvesAsItAlwaysHas(CameraMode mode, bool selected, string table)
    {
        var context = new HotkeyContext(mode, true, selected, selected);
        var cells = table.Split(' ');
        Assert.Equal(HotkeyResolver.Presses.Count, cells.Length);
        for (var i = 0; i < cells.Length; i++)
        {
            var hotkey = HotkeyResolver.Presses[i].Hotkey;
            var press = HotkeyResolver.Resolve(hotkey.Key, hotkey.Modifiers, context);
            var actual = press is { } p ? $"{(p.Acts ? 'T' : 'F')}{(p.Hidden ? 'T' : 'F')}" : "-";
            Assert.Equal(cells[i], actual);
            Assert.False(press?.ForTimeline ?? false);
        }
    }

    // The table above has what each press is with no prompt open, the context's default.
    [Theory]
    [InlineData(CameraMode.Off)]
    [InlineData(CameraMode.View)]
    [InlineData(CameraMode.Editing)]
    [InlineData(CameraMode.Live)]
    public void BehindAPromptNoPressResolves(CameraMode mode)
    {
        foreach (var timeline in new[] { default, new TimelineKeys(true, true, true) })
        {
            var context = new HotkeyContext(mode, true, true, true, Timeline: timeline, PromptOpen: true);
            foreach (var hotkey in HotkeyResolver.Presses.Select(entry => entry.Hotkey))
            {
                Assert.Null(HotkeyResolver.Resolve(hotkey.Key, hotkey.Modifiers, context));
                if (hotkey.Alternate is { } alternate)
                    Assert.Null(HotkeyResolver.Resolve(alternate, hotkey.Modifiers, context));
            }
        }
    }

    private static readonly TimelineKeys Panel = new(Open: true, CanDelete: false, GizmoShown: false);

    [Theory]
    [InlineData(Key.Space, Modifiers.None)]
    [InlineData(Key.Space, Modifiers.Ctrl)]
    [InlineData(Key.Z, Modifiers.Ctrl)]
    [InlineData(Key.Y, Modifiers.Ctrl)]
    public void WithThePanelOpenViewPlaysGoesToStartUndoesAndRedoesTheTimeline(Key key, Modifiers modifiers)
    {
        var press = HotkeyResolver.Resolve(key, modifiers, View with { Timeline = Panel });
        Assert.True(press?.ForTimeline);
        Assert.Equal((true, true), (press?.Acts, press?.Hidden));
        Assert.Null(HotkeyResolver.Resolve(key, modifiers, View));
    }

    [Fact]
    public void WithThePanelOpenLiveKeepsItsOwnPresses()
    {
        // As the Live rows of TimelineDefaultTable have them: Space and Ctrl+Space are Live's; Ctrl+Z and Ctrl+Y aren't Vista's.
        foreach (var context in new[] { Live, Live with { Timeline = new TimelineKeys(true, true, true) } })
        {
            Assert.Equal(
                new HotkeyPress(HotkeyTable.Play, Acts: true, Hidden: true),
                HotkeyResolver.Resolve(Key.Space, Modifiers.None, context)
            );
            Assert.Equal(
                new HotkeyPress(HotkeyTable.GoToStart, Acts: true, Hidden: true),
                HotkeyResolver.Resolve(Key.Space, Modifiers.Ctrl, context)
            );
            Assert.Null(HotkeyResolver.Resolve(Key.Z, Modifiers.Ctrl, context));
            Assert.Null(HotkeyResolver.Resolve(Key.Y, Modifiers.Ctrl, context));
        }
    }

    [Theory]
    [InlineData(Key.Space, Modifiers.None)]
    [InlineData(Key.Space, Modifiers.Ctrl)]
    public void WithThePanelOpenEditPlaysAndGoesToStartOnTheTimeline(Key key, Modifiers modifiers)
    {
        var press = HotkeyResolver.Resolve(key, modifiers, Edit with { Timeline = Panel });
        Assert.True(press?.ForTimeline);
        Assert.Equal((true, true), (press?.Acts, press?.Hidden));
    }

    [Fact]
    public void WithThePanelOpenEditKeepsItsOwnUndoAndRedo()
    {
        var open = Edit with { Timeline = new TimelineKeys(true, true, true) };
        Assert.Equal(
            new HotkeyPress(HotkeyTable.Undo, Acts: true, Hidden: true),
            HotkeyResolver.Resolve(Key.Z, Modifiers.Ctrl, open)
        );
        Assert.Equal(
            new HotkeyPress(HotkeyTable.Redo, Acts: true, Hidden: true),
            HotkeyResolver.Resolve(Key.Y, Modifiers.Ctrl, open)
        );
    }

    [Fact]
    public void WithThePanelClosedNothingIsForTimeline()
    {
        var closed = new TimelineKeys(false, true, true);
        Assert.Null(HotkeyResolver.Resolve(Key.Space, Modifiers.None, View with { Timeline = closed }));
        Assert.Null(HotkeyResolver.Resolve(Key.Delete, Modifiers.None, View with { Timeline = closed }));
        Assert.Null(HotkeyResolver.Resolve(Key.R, Modifiers.None, View with { Timeline = closed }));
        Assert.Null(HotkeyResolver.Resolve(Key.Delete, Modifiers.None, Edit with { Timeline = closed }));
    }

    [Fact]
    public void DeleteAndBackspaceDeleteTheSelectedBlockWhenNoPointsAreSelected()
    {
        var timeline = new TimelineKeys(true, CanDelete: true, GizmoShown: false);
        var expected = new HotkeyPress(HotkeyTable.DeleteSelectedPoints, Acts: true, Hidden: true, ForTimeline: true);
        foreach (var context in new[] { Edit, View })
        foreach (var key in new[] { Key.Delete, Key.Backspace })
            Assert.Equal(expected, HotkeyResolver.Resolve(key, Modifiers.None, context with { Timeline = timeline }));

        Assert.Null(HotkeyResolver.Resolve(Key.Delete, Modifiers.None, View with { Timeline = Panel }));
        Assert.Null(HotkeyResolver.Resolve(Key.Delete, Modifiers.None, Live with { Timeline = timeline }));
    }

    [Fact]
    public void APressForTheTimelineAppliesAHeldFieldEditButNeverDropsIt()
    {
        // Deleting an action leaves the points, and so the edit, alone; playing the timeline can play the edited track.
        var timeline = Edit with
        {
            Timeline = new TimelineKeys(true, CanDelete: true, GizmoShown: false),
        };
        Assert.Equal(HeldEdit.Kept, HotkeyResolver.Resolve(Key.Delete, Modifiers.None, timeline)?.HeldEdit);
        Assert.Equal(HeldEdit.Applied, HotkeyResolver.Resolve(Key.Space, Modifiers.None, timeline)?.HeldEdit);
        Assert.Equal(
            HeldEdit.Dropped,
            HotkeyResolver.Resolve(Key.Delete, Modifiers.None, timeline with { PointsSelected = true })?.HeldEdit
        );
    }

    [Fact]
    public void DeleteWithPointsSelectedStaysThePointsInEditOnly()
    {
        var timeline = new TimelineKeys(true, CanDelete: true, GizmoShown: true);
        Assert.Equal(
            new HotkeyPress(HotkeyTable.DeleteSelectedPoints, Acts: true, Hidden: true),
            HotkeyResolver.Resolve(Key.Delete, Modifiers.None, Edit with { PointsSelected = true, Timeline = timeline })
        );
        // Edit's points stay selected in View, where they can't be seen or cleared.
        Assert.Equal(
            new HotkeyPress(HotkeyTable.DeleteSelectedPoints, Acts: true, Hidden: true, ForTimeline: true),
            HotkeyResolver.Resolve(Key.Delete, Modifiers.None, View with { PointsSelected = true, Timeline = timeline })
        );
    }

    [Fact]
    public void RGoesToThePointGizmoFirstThenToTheTimelineWhenShown()
    {
        var timeline = new TimelineKeys(true, CanDelete: false, GizmoShown: true);
        Assert.Equal(
            new HotkeyPress(HotkeyTable.GizmoToggle, Acts: true, Hidden: true),
            HotkeyResolver.Resolve(Key.R, Modifiers.None, Edit with { GizmoTarget = true, Timeline = timeline })
        );
        Assert.Equal(
            new HotkeyPress(HotkeyTable.GizmoToggle, Acts: true, Hidden: true, ForTimeline: true),
            HotkeyResolver.Resolve(Key.R, Modifiers.None, Edit with { Timeline = timeline })
        );
        Assert.Equal(
            new HotkeyPress(HotkeyTable.GizmoToggle, Acts: true, Hidden: true, ForTimeline: true),
            HotkeyResolver.Resolve(Key.R, Modifiers.None, View with { Timeline = timeline })
        );
        Assert.Null(HotkeyResolver.Resolve(Key.R, Modifiers.None, View with { Timeline = Panel }));
        Assert.Null(HotkeyResolver.Resolve(Key.R, Modifiers.None, Live with { Timeline = timeline }));
    }
}
