using System.Numerics;
using Vista.Core.Choreography;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Choreography;

/// <summary>What a seated actor plays: times come from <see cref="ChoreographyFixtures.SeatedRuns"/>.</summary>
public class SeatedDirectionTests
{
    private const double Seconds = 1e-9;

    private static ActorDirection At(ActorSchedule schedule, double time) =>
        ActorDirection.At(schedule, time, SeatedEmotes, Seats);

    /// <summary>An actor at the origin facing +Z with <paramref name="actions"/> and a sitting flag at each of <paramref name="flags"/>, laid out knowing the seated emotes.</summary>
    private static ActorSchedule Laid(ActorAction[] actions, params (double Time, ActorSitting Sitting)[] flags) =>
        Seated(Sitting(new Actor(Vector3.Zero, 0f, actions), flags));

    private static ActorSitting Chair(int pose = 0, float height = 0f) => new(SeatKind.Chair, pose, height);

    /// <summary>Asserts the moment is a seat's own <paramref name="emote"/> filling in for no action, begun at <paramref name="began"/>, <paramref name="into"/> seconds in, cutting <paramref name="skip"/> off its start.</summary>
    private static void StandsIn(ActorDirection direction, uint emote, double began, double into, double skip = 0.0)
    {
        Assert.Equal(Activity.Emoting, direction.Moment.Activity);
        Assert.Null(direction.Moment.ActionIndex);
        Assert.Equal(emote, direction.Moment.Emote?.Emote);
        Assert.Equal(emote, direction.Emote?.Id);
        Assert.Equal(began, direction.Moment.Began, Seconds);
        Assert.Equal(into, direction.Moment.Into, Seconds);
        Assert.Equal(skip, direction.Moment.Emote!.Skip, Seconds);
        Assert.Null(direction.Aim);
    }

    /// <summary>Asserts action <paramref name="action"/>, emote <paramref name="emote"/>, is under way.</summary>
    private static void Plays(ActorDirection direction, int action, uint emote)
    {
        Assert.Equal(Activity.Emoting, direction.Moment.Activity);
        Assert.Equal(action, direction.Moment.ActionIndex);
        Assert.Equal(emote, direction.Moment.Emote?.Emote);
    }

    /// <summary>Asserts the actor stands with nothing playing and no seat.</summary>
    private static void Stands(ActorDirection direction)
    {
        Assert.Equal(Activity.Standing, direction.Moment.Activity);
        Assert.Null(direction.Moment.ActionIndex);
        Assert.Null(direction.Emote);
        Assert.Null(direction.Seated);
        Assert.False(direction.StandsUp);
    }

    [Fact]
    public void WithNothingToPlayAChairHoldsItsSitFromTheFlag()
    {
        var schedule = Laid([], (1.0, OnChair));

        // Before the flag the actor stands; from it, the sit plays from its start: at the flag itself, and 0.2 s in at 1.2.
        Stands(At(schedule, 0.5));
        StandsIn(At(schedule, 1.0), Sit, began: 1.0, into: 0.0);
        var sitting = At(schedule, 1.2);
        StandsIn(sitting, Sit, began: 1.0, into: 0.2);
        Assert.Equal(OnChair, sitting.Seated);
        Assert.False(sitting.StandsUp);
        Assert.Equal(new EmoteRun(0.5, 2.0), sitting.Run);
        Assert.Equal(new EmoteLength.Open(), sitting.Moment.Emote!.Length);
    }

    [Fact]
    public void SittingDownIntoAPosePlaysTheSitsOpeningAndThenThePose()
    {
        var schedule = Laid([], (0.0, Chair(pose: 1)));

        // From standing, the sit plays its 0.5 s opening from the flag at 0, 0.25 s in at 0.25.
        var sitting = At(schedule, 0.25);
        StandsIn(sitting, Sit, began: 0.0, into: 0.25);
        Assert.Equal(new EmoteRun(0.5, 2.0), sitting.Run);
        Assert.Equal(Chair(pose: 1), sitting.Seated);

        // Then chair pose 1, emote 95, opening 0.75 s and running 3 s, from its start at 0.5 as the sit's opening ends: 0.5 s in at 1.0.
        StandsIn(At(schedule, 0.5), ChairPose1, began: 0.5, into: 0.0);
        var posing = At(schedule, 1.0);
        StandsIn(posing, ChairPose1, began: 0.5, into: 0.5);
        Assert.Equal(new EmoteRun(0.75, 3.0), posing.Run);
        Assert.Equal(Chair(pose: 1), posing.Seated);
    }

    [Fact]
    public void ChangingKindIntoAPosePlaysTheNewSitsOpeningAndThenThePose()
    {
        var schedule = Laid([], (0.0, OnChair), (3.0, new ActorSitting(SeatKind.Ground, 1)));

        // Sit on Ground opens 1 s from the flag at 3.0, so 0.5 s in at 3.5; ground pose 1 (emote 97) follows at 4.0, 0.5 s in at 4.5.
        StandsIn(At(schedule, 3.5), SitOnGround, began: 3.0, into: 0.5);
        StandsIn(At(schedule, 4.5), GroundPose1, began: 4.0, into: 0.5);
    }

    [Fact]
    public void SittingDownIntoAPoseHoldsTheSitAndThenThePose()
    {
        var schedule = Laid([], (0.0, Chair(pose: 1)));

        // The sit's 0.5 s opening from 0 is the sit itself, pose 0; chair pose 1 (emote 95) from 0.5 holds pose 1.
        var sitting = At(schedule, 0.25);
        Assert.Equal(new SeatHold(SeatedEmotes(Sit)!, 0), sitting.Hold);
        Assert.Equal(new EmoteVersion(Sit, false), sitting.Version);
        var posing = At(schedule, 1.0);
        Assert.Equal(new SeatHold(SeatedEmotes(Sit)!, 1), posing.Hold);
        Assert.Equal(new EmoteVersion(ChairPose1, false), posing.Version);
    }

    [Theory]
    // Chair pose 2 is the game's; pose 5 is past its two, so the game holds the sit's own loop, 0.
    [InlineData(2, 2)]
    [InlineData(5, 0)]
    public void ASeatedEmoteHoldsTheSeatsPoseAndPlaysItsChairVersion(int pose, int held)
    {
        var direction = At(Laid([Waves(1, start: 1.0)], (0.0, Chair(pose: pose))), 2.0);

        // Wave's 2.5 s chair run from 1.0 is under way at 2.0.
        Plays(direction, 0, Wave);
        Assert.Equal(new EmoteVersion(Wave, false, SeatKind.Chair), direction.Version);
        Assert.Equal(new SeatHold(SeatedEmotes(Sit)!, held), direction.Hold);
    }

    [Fact]
    public void NothingIsHeldWhileStandingUpOrPlayingStanding()
    {
        var bow = new EmoteAction(1.0, Bow, new EmoteLength.Times(1));
        var schedule = Laid([bow], (0.0, OnChair), (3.0, ActorSitting.Standing));

        // Bow plays standing from 1.0 to 2.5; the stand-up from the flag at 3.0 runs 1.25 s; after 4.25 the actor stands.
        Assert.Null(At(schedule, 2.0).Hold);
        Assert.Equal(new EmoteVersion(Bow, false), At(schedule, 2.0).Version);
        var rising = At(schedule, 3.5);
        Assert.Null(rising.Hold);
        Assert.Equal(new EmoteVersion(StandUp, false), rising.Version);
        Assert.Null(At(schedule, 5.0).Hold);
        Assert.Null(At(schedule, 5.0).Version);
    }

    [Fact]
    public void DraggedFromOneStandInToAnotherItStartsOver()
    {
        var bow = new EmoteAction(2.0, Bow, new EmoteLength.Times(1));
        var schedule = Laid([bow], (0.0, OnChair), (5.0, Chair(pose: 1)));
        var sat = At(schedule, 1.0).Key;

        // The sit from 0, still at 1.5; Bow from 2.0 to 3.5; the sit back from 3.5, past its opening; pose 1 from 5.0.
        Assert.False(At(schedule, 1.5).StartsOver(sat, null, dragging: true));
        Assert.True(At(schedule, 4.0).StartsOver(sat, null, dragging: true));
        Assert.True(At(schedule, 5.5).StartsOver(At(schedule, 4.0).Key, null, dragging: true));
    }

    [Fact]
    public void AnEmoteSwitchedBetweenItsStandingAndSeatedVersionStartsOver()
    {
        // Wave from 2.0, seated by a chair flag at 1.0, or standing once the flag is dragged to 4.0, past the playhead at 3.0.
        var seated = At(Laid([Waves(1, start: 2.0)], (1.0, OnChair)), 3.0);
        var standing = At(Laid([Waves(1, start: 2.0)], (4.0, OnChair)), 3.0);

        // The same action, begun at 2.0 either way: the chair version's 2.5 s run, or the standing 1.5 s one, is under way at 3.0.
        Plays(seated, 0, Wave);
        Plays(standing, 0, Wave);
        Assert.Equal(SeatKind.Chair, seated.Key.Seat);
        Assert.Null(standing.Key.Seat);
        Assert.True(standing.StartsOver(seated.Key, 0, dragging: true));
        Assert.True(seated.StartsOver(standing.Key, 0, dragging: true));
        Assert.True(standing.StartsOver(seated.Key, 0, dragging: false));
    }

    [Fact]
    public void AnAimedEmoteWithNoAimedChairVersionPlaysStanding()
    {
        // Wave here has a chair version but no aimed one.
        Func<uint, GameEmote?> emotes = id =>
            id == Wave ? SeatedEmotes(Wave)! with { AimedChairMain = 0 } : SeatedEmotes(id);
        var actor = Targeting(Sitting(new Actor(Vector3.Zero, 0f, [Waves(1)]), (0.0, OnChair)), (0.0, RowTwo));
        var schedule = new ActorSchedule(actor, SeatedRuns, RowTwoAt(new Vector3(3f, 0f, 3f)), emotes);

        // Standing, the actor turns the eighth of a turn to face the target, 0.125 s at a whole turn a second, then the aimed run's 2 s; 1.0 is in it.
        var direction = ActorDirection.At(schedule, 1.0, emotes, Seats);
        Plays(direction, 0, Wave);
        Assert.Equal(new EmoteVersion(Wave, true), direction.Version);
        Assert.Null(direction.Seated);
    }

    [Fact]
    public void AnEmoteInAChairPlaysSeated()
    {
        var direction = At(Laid([Waves(1, start: 1.0)], (0.0, OnChair)), 2.0);

        // Wave's chair version runs 2.5 s from 1.0, so 2.0 is in it.
        Plays(direction, 0, Wave);
        Assert.Equal(OnChair, direction.Seated);
        Assert.Equal(new EmoteRun(0.0, 2.5), direction.Run);
        Assert.Equal(Wave, direction.Emote?.Id);
    }

    [Fact]
    public void AFlagAtAnEmotesStartDoesntCutIt()
    {
        var schedule = Laid([Waves(1, start: 1.0)], (1.0, OnChair));

        // The chair from 1.0 seats Wave, starting then, for its 2.5 s run.
        Plays(At(schedule, 1.0), 0, Wave);
        Plays(At(schedule, 3.0), 0, Wave);
        Assert.Equal(OnChair, At(schedule, 3.0).Seated);
    }

    [Fact]
    public void AnAimedSeatedEmoteIsAimed()
    {
        var actor = Targeting(Sitting(new Actor(Vector3.Zero, 0f, [Waves(1)]), (0.0, OnChair)), (0.0, RowTwo));
        var direction = At(Seated(actor, RowTwoAt(new Vector3(3f, 0f, 3f))), 1.0);

        // No turn seated, so the aimed chair version plays from 0, and 1.0 is in its 2.5 s run.
        Plays(direction, 0, Wave);
        Assert.Equal(RowTwo, direction.Aim);
        Assert.Equal(OnChair, direction.Seated);
        Assert.True(direction.Key.Aimed);
    }

    [Fact]
    public void ASeatedEmotesTurnPlaysStanding()
    {
        var schedule = Laid([Waves(1, QuarterTurn, start: 1.0)], (0.0, OnChair));

        // A quarter turn at a whole turn a second goes from 1.0 to 1.25 standing; then the chair version plays.
        var turning = At(schedule, 1.1);
        Assert.Equal(Activity.TurningLeft, turning.Moment.Activity);
        Assert.Null(turning.Seated);
        Plays(At(schedule, 2.0), 0, Wave);
        Assert.Equal(OnChair, At(schedule, 2.0).Seated);
    }

    [Fact]
    public void AnEmoteWithNoSeatedVersionPlaysStandingAndTheSeatComesBackPastItsOpening()
    {
        var schedule = Laid([new EmoteAction(1.0, Bow, new EmoteLength.Times(1))], (0.0, OnChair));

        // Bow has no chair version: 1.5 s standing from 1.0 to 2.5. Then the sit, already sat: 0.5 s of opening skipped, 0.5 s on at 3.0.
        var bowing = At(schedule, 2.0);
        Plays(bowing, 0, Bow);
        Assert.Null(bowing.Seated);
        var back = At(schedule, 3.0);
        StandsIn(back, Sit, began: 2.5, into: 1.0, skip: 0.5);
        Assert.Equal(OnChair, back.Seated);
    }

    [Fact]
    public void AfterASeatedEmoteTheSeatComesBackPastItsOpening()
    {
        var direction = At(Laid([Waves(1, start: 1.0)], (0.0, OnChair)), 4.0);

        // Wave's chair run ends at 1.0 + 2.5 = 3.5; the sit is past its 0.5 s opening, 0.5 s on at 4.0.
        StandsIn(direction, Sit, began: 3.5, into: 1.0, skip: 0.5);
    }

    [Fact]
    public void AWalkIsntCutByAFlagAndTheSeatComesAfterIt()
    {
        var schedule = Laid([Walk(0f, 0f, 4f)], (1.0, OnChair));

        // 4 yalms at 2 a second walks from 0 to 2.0, standing past the flag at 1.0.
        var walking = At(schedule, 1.5);
        Assert.Equal(Activity.Walking, walking.Moment.Activity);
        Assert.Null(walking.Seated);

        // Then the sit, at the mark, past its 0.5 s opening, 0.5 s on at 2.5.
        var sitting = At(schedule, 2.5);
        StandsIn(sitting, Sit, began: 2.0, into: 1.0, skip: 0.5);
        Near(new Vector3(0f, 0f, 4f), sitting.Moment.Position, 0.0001f);
    }

    private static double SeatShows(ActorSchedule schedule, int flag) =>
        ActorDirection.SeatShows(schedule, flag, SeatedEmotes, Seats);

    [Fact]
    public void WithNothingUnderWayTheSeatShowsAtItsFlag() =>
        // The chair's sit stands in from the flag at 1.0.
        Assert.Equal(1.0, SeatShows(Laid([], (1.0, OnChair)), 0), Seconds);

    [Fact]
    public void AFlagInsideAWalkShowsItsSeatWhereTheWalkEnds()
    {
        var schedule = Laid([Walk(0f, 0f, 4f)], (1.0, OnChair));

        // 4 yalms at 2 a second walks from 0 to 2.0, so the seat shows then, at the walk's mark.
        var shows = SeatShows(schedule, 0);
        Assert.Equal(2.0, shows, Seconds);
        Near(new Vector3(0f, 0f, 4f), schedule.At(shows).Position, 0.0001f);
    }

    [Fact]
    public void AFlagInsideAWalkWaitsForAStandingEmoteJoinedToIt()
    {
        var bow = new EmoteAction(null, Bow, new EmoteLength.Times(1));
        var schedule = Laid([Walk(0f, 0f, 4f), bow], (1.0, OnChair));

        // The walk ends at 2.0; Bow, with no chair version, follows standing for 1.5 s to 3.5, and the sit comes after it.
        Assert.Equal(3.5, SeatShows(schedule, 0), Seconds);
    }

    [Fact]
    public void AFlagCuttingAnEmoteShowsItsSeatAtTheFlag() =>
        // Four 1.5 s standing runs of Wave from 0 to 6.0, cut by the chair at 2.0.
        Assert.Equal(2.0, SeatShows(Laid([Waves(4)], (2.0, OnChair)), 0), Seconds);

    [Fact]
    public void AFlagInsideAnEmotesTurnShowsItsSeatAsTheTurnEnds() =>
        // A quarter turn at a whole turn a second runs from 0 to 0.25 whatever the flag at 0.1 says; Wave after it is cut.
        Assert.Equal(0.25, SeatShows(Laid([Waves(1, QuarterTurn)], (0.1, OnChair)), 0), Seconds);

    [Fact]
    public void AFlagWhoseSeatNeverShowsKeepsItsTime()
    {
        var schedule = Laid([Walk(0f, 0f, 4f)], (1.0, OnChair), (1.5, OnGround));

        // The walk to 2.0 outlasts both flags, so the ground is the first seat shown, and the chair's flag keeps its 1.0.
        Assert.Equal(1.0, SeatShows(schedule, 0), Seconds);
        Assert.Equal(2.0, SeatShows(schedule, 1), Seconds);
    }

    [Fact]
    public void AMoveGoingNowhereStillPutsTheSeatBackAtItsStart()
    {
        var schedule = Laid([Walk(0f, 0f, 0f, start: 3.0)], (1.0, OnChair));

        // The walk to where the actor already stands takes no time at 3.0; from then the sit is back past its 0.5 s opening.
        BlockIs(schedule, 0, 3.0, 3.0);
        StandsIn(At(schedule, 3.0), Sit, began: 3.0, into: 0.5, skip: 0.5);
    }

    [Fact]
    public void AnEmotesTurnIsntCutByAFlag()
    {
        var schedule = Laid([Waves(1, QuarterTurn)], (0.1, OnChair));

        // Begun standing, Wave turns from 0 to 0.25 whatever the flag at 0.1 says.
        Assert.Equal(Activity.TurningLeft, At(schedule, 0.2).Moment.Activity);

        // Its wave is cut, so the turn was the last thing played: the sit follows it past its 0.5 s opening, 0.75 s on at 1.0.
        StandsIn(At(schedule, 1.0), Sit, began: 0.25, into: 1.25, skip: 0.5);
    }

    [Fact]
    public void AFlagCutsAnEmoteBegunBeforeItThoughItsBlockGoesOn()
    {
        var schedule = Laid([Waves(4)], (2.0, OnChair));

        // Four 1.5 s standing runs from 0 to 6.0; the chair at 2.0 cuts it, and the sit plays from its start, at the flag itself and 1.0 in at 3.0.
        BlockIs(schedule, 0, 0.0, 6.0);
        StandsIn(At(schedule, 2.0), Sit, began: 2.0, into: 0.0);
        StandsIn(At(schedule, 3.0), Sit, began: 2.0, into: 1.0);
        Assert.Equal(OnChair, At(schedule, 3.0).Seated);

        // Past the block's end it's the same sit, 5.0 in.
        StandsIn(At(schedule, 7.0), Sit, began: 2.0, into: 5.0);
    }

    [Fact]
    public void APoseChangeCutsASeatedEmote()
    {
        var direction = At(Laid([Waves(2)], (0.0, OnChair), (1.0, Chair(pose: 2))), 2.0);

        // Wave's chair version would run to 5.0; pose 2 (emote 96) from 1.0 cuts it, 1.0 into its movement at 2.0.
        StandsIn(direction, ChairPose2, began: 1.0, into: 1.0);
        Assert.Equal(Chair(pose: 2), direction.Seated);
    }

    [Theory]
    // From pose 1 to pose 2: pose 2's movement into it, from the flag.
    [InlineData(1, 2, ChairPose2, 0.0)]
    // From the sit to pose 1: pose 1's movement into it.
    [InlineData(0, 1, ChairPose1, 0.0)]
    // Back to the sit, or a pose past the chair's two, which is the sit: past its 0.5 s opening, which would sit down again.
    [InlineData(1, 0, Sit, 0.5)]
    [InlineData(1, 5, Sit, 0.5)]
    public void AChangeOfPosePlaysTheNewPoseFromTheFlag(int from, int to, uint emote, double skip)
    {
        var direction = At(Laid([], (0.0, Chair(pose: from)), (3.0, Chair(pose: to))), 3.5);

        // 0.5 s after the flag at 3.0, past what it skips.
        StandsIn(direction, emote, began: 3.0, into: skip + 0.5, skip: skip);
    }

    [Fact]
    public void APosePastTheGamesCountIsTheSitDownFromStanding()
    {
        // Pose 5 is past the chair's two, so the sit, from its start since the actor stood.
        StandsIn(At(Laid([], (0.0, Chair(pose: 5))), 0.25), Sit, began: 0.0, into: 0.25);
    }

    [Fact]
    public void AChangeOfKindIsTheNewKindsSitFromTheFlag()
    {
        var direction = At(Laid([], (0.0, OnChair), (3.0, OnGround)), 3.5);

        // Sit on Ground (emote 52) from its start at 3.0, with no stand-up between.
        StandsIn(direction, SitOnGround, began: 3.0, into: 0.5);
        Assert.Equal(OnGround, direction.Seated);
        Assert.Equal(new EmoteRun(1.0, 3.0), direction.Run);
    }

    [Theory]
    [InlineData(SeatKind.Chair, StandUp)]
    [InlineData(SeatKind.Ground, GroundStandUp)]
    public void StandingFromASeatPlaysItsStandUpOnce(SeatKind kind, uint standUp)
    {
        var seat = new ActorSitting(kind, 0, 0.2f, 0.1f);
        var schedule = Laid([], (0.0, seat), (3.0, ActorSitting.Standing));

        // The stand-up from the Standing flag at 3.0, with the old seat still under it.
        var rising = At(schedule, 3.5);
        StandsIn(rising, standUp, began: 3.0, into: 0.5);
        Assert.True(rising.StandsUp);
        Assert.Equal(seat, rising.Seated);
        Assert.Equal(new EmoteRun(0.25, 1.0), rising.Run);
        Assert.Equal(new EmoteLength.Times(1), rising.Moment.Emote!.Length);
        Assert.False(rising.Moment.Emote.Repeats);

        // Though the game loops it, it's played once: 1.2 s in at 4.2, not wrapped to a second run; its 0.25 s opening and 1 s run end at 4.25, from when the actor stands.
        Assert.True(rising.Emote!.Loops);
        StandsIn(At(schedule, 4.2), standUp, began: 3.0, into: 1.2);
        var stood = At(schedule, 4.25);
        Stands(stood);
        Assert.Equal(4.25, stood.Moment.Began, Seconds);
        Stands(At(schedule, 4.3));
    }

    [Fact]
    public void AStandUpCutsASeatedEmoteAndThenTheActorStands()
    {
        var schedule = Laid([Waves(4)], (0.0, OnChair), (2.0, ActorSitting.Standing));

        // Four 2.5 s chair runs to 10.0, cut at 2.0 by the stand-up, which ends at 2.0 + 1.25 = 3.25.
        BlockIs(schedule, 0, 0.0, 10.0);
        StandsIn(At(schedule, 2.5), StandUp, began: 2.0, into: 0.5);
        var standing = At(schedule, 4.0);
        Stands(standing);
        Assert.Equal(3.25, standing.Moment.Began, Seconds);
        Assert.Equal(0.75, standing.Moment.Into, Seconds);

        // Past the block's end at 10.0 the actor still stands from 3.25, so nothing starts afresh.
        Assert.Equal(standing.Key, At(schedule, 11.0).Key);
        Assert.Equal(7.75, At(schedule, 11.0).Moment.Into, Seconds);
    }

    [Fact]
    public void AStandingFlagDoesntCutAnEmotePlayingStanding()
    {
        var bow = new EmoteAction(1.0, Bow, new EmoteLength.Times(1));
        var schedule = Laid([bow], (0.0, OnChair), (2.0, ActorSitting.Standing));

        // Bow has no chair version, so it plays standing from 1.0 to 2.5, and the Standing flag at 2.0 doesn't cut it.
        var bowing = At(schedule, 2.2);
        Plays(bowing, 0, Bow);
        Assert.Null(bowing.Seated);
        Assert.False(bowing.StandsUp);

        // The body already stands, so no stand-up follows it: the actor stands from Bow's end at 2.5.
        var standing = At(schedule, 3.0);
        Stands(standing);
        Assert.Equal(2.5, standing.Moment.Began, Seconds);
    }

    [Fact]
    public void AnActionCutsAStandUpAndNoneFollowsIt()
    {
        var schedule = Laid(
            [new EmoteAction(3.5, Bow, new EmoteLength.Times(1))],
            (0.0, OnChair),
            (3.0, ActorSitting.Standing)
        );

        // Bow from 3.5 cuts the stand-up begun at 3.0 and plays standing to 5.0; after it the actor stands.
        var bowing = At(schedule, 3.6);
        Plays(bowing, 0, Bow);
        Assert.Null(bowing.Seated);
        Assert.False(bowing.StandsUp);
        Stands(At(schedule, 5.5));
    }

    [Fact]
    public void AFlagChangingOnlyHeightCutsNothing()
    {
        var schedule = Laid([Waves(2)], (0.0, OnChair), (1.0, Chair(height: 0.2f)));

        // Wave's chair version plays on to 5.0, its seat 0.2 higher from 1.0.
        Assert.Equal(OnChair, At(schedule, 0.5).Seated);
        Plays(At(schedule, 2.0), 0, Wave);
        Assert.Equal(Chair(height: 0.2f), At(schedule, 2.0).Seated);
    }

    [Fact]
    public void AFlagChangingOnlyHeightKeepsTheSit()
    {
        var schedule = Laid([], (0.0, OnChair), (2.0, Chair(height: 0.2f)));

        // The same sit from 0 throughout, raised from 2.0.
        Assert.Equal(At(schedule, 1.0).Key, At(schedule, 3.0).Key);
        StandsIn(At(schedule, 3.0), Sit, began: 0.0, into: 3.0);
        Assert.Equal(Chair(height: 0.2f), At(schedule, 3.0).Seated);
    }

    [Fact]
    public void AFlagRepeatingTheSittingCutsNothing()
    {
        var schedule = Laid([Waves(2)], (0.0, OnChair), (1.0, OnChair));

        // Wave's chair version plays on to 5.0.
        Plays(At(schedule, 2.0), 0, Wave);
    }

    [Fact]
    public void TheKeyChangesWithEachStandInAndNotWithinOne()
    {
        var bow = new EmoteAction(2.0, Bow, new EmoteLength.Times(1));
        var schedule = Laid([bow], (0.0, OnChair), (5.0, Chair(pose: 1)), (8.0, OnGround));

        // The sit from 0; Bow from 2.0 to 3.5; the sit back from 3.5; pose 1 from 5.0; the ground's sit from 8.0.
        Assert.Equal(At(schedule, 0.5).Key, At(schedule, 1.5).Key);
        Assert.Equal(At(schedule, 4.0).Key, At(schedule, 4.5).Key);
        Assert.NotEqual(At(schedule, 1.5).Key, At(schedule, 4.0).Key);
        Assert.NotEqual(At(schedule, 4.5).Key, At(schedule, 5.5).Key);
        Assert.NotEqual(At(schedule, 5.5).Key, At(schedule, 8.5).Key);

        // Flags after Bow's block don't cut it: the sit comes back where it ends, 0.5 s past the opening at 4.0.
        StandsIn(At(schedule, 4.0), Sit, began: 3.5, into: 1.0, skip: 0.5);
    }

    [Fact]
    public void AnOldBlockOfAnEmoteNotOfferedPlaysAsItAlwaysHas()
    {
        var sit = new EmoteAction(1.0, Sit, new EmoteLength.Times(1));
        var schedule = Laid([sit], (0.0, OnChair), (2.0, OnGround));

        // The Sit block plays its own 0.5 s opening and 2 s run from 1.0 to 3.5, with no seat, and the ground at 2.0 doesn't cut it.
        Plays(At(schedule, 1.5), 0, Sit);
        Assert.Null(At(schedule, 1.5).Seated);
        Plays(At(schedule, 3.0), 0, Sit);
        Assert.Null(At(schedule, 3.0).Seated);

        // After it, the ground's sit past its 1 s opening, 0.5 s on at 4.0.
        StandsIn(At(schedule, 4.0), SitOnGround, began: 3.5, into: 1.5, skip: 1.0);
    }

    [Fact]
    public void WithoutEmotesTheSittingRowChangesNothing()
    {
        var schedule = new ActorSchedule(Sitting(new Actor(Vector3.Zero, 0f, []), (0.0, OnChair)), SeatedRuns);

        Stands(At(schedule, 1.0));
    }

    [Fact]
    public void WithoutTheSeatsEmotesTheActorStands()
    {
        var schedule = Laid([], (0.0, OnChair), (1.0, ActorSitting.Standing));

        // Neither the sit before the Standing flag nor the stand-up after it.
        Stands(ActorDirection.At(schedule, 0.5, SeatedEmotes, NoSeats));
        Stands(ActorDirection.At(schedule, 1.5, SeatedEmotes, NoSeats));
    }
}
