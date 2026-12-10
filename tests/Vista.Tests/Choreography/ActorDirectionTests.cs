using System.Numerics;
using Vista.Core.Choreography;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;

namespace Vista.Tests.Choreography;

public class ActorDirectionTests
{
    /// <summary>An emote that draws the weapon.</summary>
    private const uint Draw = 99;

    private static readonly GameEmote WaveEmote = new(Wave, "Wave", 100, 0, Loops: false);

    private static readonly GameEmote SitEmote = new(Sit, "Sit", 200, 300, Loops: true);

    private static readonly GameEmote DrawEmote = new(Draw, "Draw", 300, 0, Loops: false, WeaponChange.Draws);

    /// <summary>Wave, which the game plays once, Sit, which it loops, and Draw, which draws the weapon; nothing else.</summary>
    private static GameEmote? FindEmote(uint id) =>
        id switch
        {
            Wave => WaveEmote,
            Sit => SitEmote,
            Draw => DrawEmote,
            _ => null,
        };

    /// <summary>An actor at the origin facing +Z with <paramref name="actions"/>, targeting row 2 standing at <paramref name="at"/> from 0.</summary>
    private static ActorSchedule Aimed(Vector3 at, params ActorAction[] actions) =>
        new(Targeting(new Actor(Vector3.Zero, 0f, actions), (0.0, RowTwo)), Runs, RowTwoAt(at));

    private static ActorDirection At(ActorSchedule schedule, double time) =>
        ActorDirection.At(schedule, time, FindEmote, Seats);

    /// <summary>Asserts every part of <paramref name="key"/>.</summary>
    private static void AssertKey(
        AnimationKey key,
        Activity activity,
        uint? emote,
        double skip,
        bool aimed,
        double began
    )
    {
        Assert.Equal(activity, key.Activity);
        Assert.Equal(emote, key.Emote);
        Assert.Equal(skip, key.Skip, 1e-9);
        Assert.Equal(aimed, key.Aimed);
        Assert.Equal(began, key.Began, 1e-9);
    }

    [Fact]
    public void AnEmotePlayedAgainEachRunStartsOverEachRunUnlessDragged()
    {
        var schedule = Schedule([Waves(3)]);
        var shown = At(schedule, 0.5).Key;
        var next = At(schedule, 2.0);

        // Runs of 1.5 s from 0: 0.5 is in run 0 and 2.0 in run 1, which began afresh at 1.5; dragged, it's still action 0 emoting, so it's only moved on.
        Assert.True(next.StartsOver(shown, 0, dragging: false));
        Assert.False(next.StartsOver(shown, 0, dragging: true));
        Assert.False(At(schedule, 0.9).StartsOver(shown, 0, dragging: false));
    }

    [Fact]
    public void DraggedOntoAnotherActionItStartsOver()
    {
        var schedule = Schedule([Waves(1), Waves(1)]);
        var shown = At(schedule, 0.5).Key;

        // The second Wave begins at 1.5, after the first's one 1.5 s run.
        Assert.True(At(schedule, 2.0).StartsOver(shown, 0, dragging: true));
        Assert.True(At(schedule, 0.5).StartsOver(null, null, dragging: true));
    }

    [Fact]
    public void AnActionsVersionIsTheOneItPlaysAndNothingPlaysNone()
    {
        var schedule = Aimed(new Vector3(0f, 0f, 3f), Waves(1));

        // Row 2 is straight ahead, so there's no turn, and Wave plays aimed and standing from 0 to its 2 s aimed run's end.
        Assert.Equal(new EmoteVersion(Wave, true), At(schedule, 1.0).Version);
        Assert.Null(At(schedule, 3.0).Version);
        Assert.Null(At(schedule, 1.0).Hold);
    }

    [Fact]
    public void ARepeatedEmoteThatDoesntLoopIsTheRunUnderWay()
    {
        var direction = At(Schedule([Waves(3)]), 2.0);

        // Runs of 1.5 s from 0: 2.0 is in run 1 (floor(2.0 / 1.5) = 1), which began at 1.5 and is 0.5 in.
        Assert.Equal(1.5, direction.Moment.Began, 1e-9);
        Assert.Equal(0.5, direction.Moment.Into, 1e-9);
    }

    [Fact]
    public void AnEmoteThatLoopsIsLeftWhole()
    {
        var direction = At(Schedule([new EmoteAction(null, Sit, new EmoteLength.Times(3))]), 3.0);

        // Sit loops, so its three runs stay one animation from 0, 3.0 in.
        Assert.Equal(0.0, direction.Moment.Began, 1e-9);
        Assert.Equal(3.0, direction.Moment.Into, 1e-9);
        Assert.Equal(new EmoteLength.Times(3), direction.Moment.Emote!.Length);
    }

    [Fact]
    public void AnEmoteMissingFromTheCatalogueIsLeftWhole()
    {
        var direction = ActorDirection.At(Schedule([Waves(3)]), 2.0, _ => null, Seats);

        // Without the game's emote it isn't known to play once, so it stays one animation from 0, 2.0 in.
        Assert.Null(direction.Emote);
        Assert.Equal(0.0, direction.Moment.Began, 1e-9);
        Assert.Equal(2.0, direction.Moment.Into, 1e-9);
    }

    [Fact]
    public void TheRunIsTheActionsWhileEmotingAndNoneWalking()
    {
        // Wave runs 1.5 s with no opening.
        Assert.Equal(new EmoteRun(0.0, 1.5), At(Schedule([Waves(3)]), 2.0).Run);

        // 4 yalms at 2 a second walks from 0 to 2.0, straight ahead, so 1.0 is in the walk.
        Assert.Equal(default(EmoteRun), At(Schedule([Walk(0f, 0f, 4f)]), 1.0).Run);
    }

    [Fact]
    public void TheAimIsTheActionsDuringItsTurnAndNoneAfter()
    {
        var schedule = Aimed(new Vector3(3f, 0f, 3f), Once());

        // Facing (3, 0, 3) is π/4 to the left; at 0.75π rad/s that takes 1/3 s, so 0.1 is in the turn.
        Assert.Equal(RowTwo, At(schedule, 0.1).Aim);

        // The aimed run of 2 s ends at 1/3 + 2 = 2.333, so at 3.0 nothing is under way; the flag still holds for the gaze.
        var after = At(schedule, 3.0);
        Assert.Null(after.Aim);
        Assert.Equal(RowTwo, after.Gaze);
    }

    [Fact]
    public void TheWeaponIsAsTheCataloguedEmotesLeaveIt()
    {
        var schedule = Schedule([new EmoteAction(null, Draw, new EmoteLength.Times(1))]);

        // Draw acts at 0, so by 0.5 it has drawn the weapon; missing from the catalogue it changes nothing, so it's as it was.
        Assert.True(At(schedule, 0.5).WeaponDrawn);
        Assert.Null(ActorDirection.At(schedule, 0.5, _ => null, Seats).WeaponDrawn);
    }

    [Fact]
    public void BetweenActionsThereIsNoEmoteRunOrAim()
    {
        // One unaimed run of 1.5 s, so 2.0 is after it.
        var direction = At(Schedule([Once()]), 2.0);

        Assert.Null(direction.Emote);
        Assert.Equal(default(EmoteRun), direction.Run);
        Assert.Null(direction.Aim);
    }

    [Fact]
    public void TheFaceIsNullWithoutFlagsOrUnderNone()
    {
        Assert.Null(At(Schedule([]), 1.0).Face);

        var smiling = FlagEditing.AddExpression(Schedule([]).Actor, 1.0, Smile).Actor;
        var schedule = new ActorSchedule(FlagEditing.AddExpression(smiling, 2.0, ActorExpression.None).Actor, Runs);

        // Before the first flag the face is the game's own; Smile is emote 69 from 1.0 until None at 2.0.
        Assert.Null(At(schedule, 0.5).Face);
        Assert.Equal(69u, At(schedule, 1.5).Face);
        Assert.Null(At(schedule, 2.5).Face);
    }

    [Fact]
    public void TheKeyKeepsALoopingEmoteWhoseLengthChanged()
    {
        var three = Schedule([new EmoteAction(null, Sit, new EmoteLength.Times(3))]);
        var five = Schedule([new EmoteAction(null, Sit, new EmoteLength.Times(5))]);

        // Both sit from 0, unaimed and unskipped; Sit opens 0.5 s and runs 2 s, so 3.0 is in the second run of the animation begun at 0.
        AssertKey(At(three, 1.0).Key, Activity.Emoting, Sit, 0.0, false, 0.0);
        AssertKey(At(five, 1.0).Key, Activity.Emoting, Sit, 0.0, false, 0.0);
        AssertKey(At(three, 3.0).Key, Activity.Emoting, Sit, 0.0, false, 0.0);
    }

    [Fact]
    public void TheKeyChangesWithEachRunOfARepeatedEmote()
    {
        var schedule = Schedule([Waves(3)]);

        // Runs of 1.5 s: 1.0 is in the run begun at 0, 2.0 in the one begun at 1.5.
        AssertKey(At(schedule, 1.0).Key, Activity.Emoting, Wave, 0.0, false, 0.0);
        AssertKey(At(schedule, 2.0).Key, Activity.Emoting, Wave, 0.0, false, 1.5);
    }

    [Fact]
    public void TheKeyChangesWithTheAimedVersion()
    {
        var ahead = new Vector3(0f, 0f, 3f);
        var aimed = At(Aimed(ahead, Once()), 0.5);
        var plain = At(new ActorSchedule(new Actor(Vector3.Zero, 0f, [Once()]), Runs, RowTwoAt(ahead)), 0.5);

        // Row 2 is straight ahead, so neither turns and both begin at 0; only the aimed version differs.
        AssertKey(aimed.Key, Activity.Emoting, Wave, 0.0, true, 0.0);
        AssertKey(plain.Key, Activity.Emoting, Wave, 0.0, false, 0.0);
    }

    [Fact]
    public void TheKeyChangesWithTheEmote()
    {
        var waving = At(Schedule([new EmoteAction(null, Wave, new EmoteLength.Times(1))]), 0.1);
        var sitting = At(Schedule([new EmoteAction(null, Sit, new EmoteLength.Times(1))]), 0.1);

        // Both begin at 0, unaimed; only the emote differs.
        AssertKey(waving.Key, Activity.Emoting, Wave, 0.0, false, 0.0);
        AssertKey(sitting.Key, Activity.Emoting, Sit, 0.0, false, 0.0);
    }

    [Fact]
    public void TheKeyChangesWithTheSkip()
    {
        var skipped = At(Schedule([new EmoteAction(null, Sit, new EmoteLength.Times(3)) { Skip = 0.25 }]), 1.0);

        // Cutting 0.25 s off its start changes where the animation is entered, not when the action begins, at 0.
        AssertKey(skipped.Key, Activity.Emoting, Sit, 0.25, false, 0.0);
    }
}
