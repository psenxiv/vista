#if DEBUG
using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Choreography;
using Vista.Core.Scenes;
using Vista.Core.SelfTest;
using Vista.Core.Tracks.Aiming;
using Xunit;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.SelfTest;

// The test scene watches the lead 1.3 y above their feet, and follows them from 2 y up and 3 y behind.
public class SelfTestShotRulesTests
{
    private static readonly Guid Watch = SelfTestChecks.WatchTrack;
    private static readonly Guid Follow = SelfTestChecks.FollowTrack;

    /// <summary>At (4, 0, 3), so the aim point is (4, 1.3, 3), and turned half round to face -Z.</summary>
    private static readonly ActorRead Lead = At(new Vector3(4f, 0f, 3f), MathF.PI);

    /// <summary>An actor standing there with their body on them.</summary>
    private static ActorRead At(Vector3 place, float rotation) =>
        new(place, rotation, place, rotation, Vector3.Zero, 1, 0, 3);

    private static SelfTestShotRules Rules(float fovFloor = 0f) => new(SelfTestScene.Build(), fovFloor);

    /// <summary>A well-formed camera on the level with up +Y.</summary>
    private static CameraState Camera(Vector3 at, Vector3 lookAt) => new(at, lookAt, Vector3.UnitY, 1f);

    /// <summary>The three results of one frame at 3.2 s, read back as written with the Timeline in step unless said.</summary>
    private static IReadOnlyList<SelfTestResult> Of(
        Guid track,
        CameraState camera,
        ActorRead? lead,
        double playhead = 3.2
    )
    {
        var rules = Rules();
        rules.Check(track, 3.2, playhead, camera, camera, lead);
        return rules.Results();
    }

    private static SelfTestResult Failed(string check, string shot, string wrong) =>
        SelfTestResult.Fail(check, $"1 frame judged, 1 failed; first failure: {shot} at 3.20 s: {wrong}");

    private static SelfTestResult LiveFailed(string wrong) =>
        Failed("live with the timeline", "the Watch Target shot", wrong);

    private static SelfTestResult WatchFailed(string wrong) => Failed("watch target", "the Watch Target shot", wrong);

    private static SelfTestResult FollowFailed(string wrong) =>
        Failed("follow target", "the Follow Target shot", wrong);

    /// <summary>4 y from the aim point, looking along +Z from <paramref name="aside"/> y beside the line through it.</summary>
    private static CameraState Watching(float aside) =>
        Camera(new Vector3(4f + aside, 1.3f, -1f), new Vector3(4f + aside, 1.3f, 9f));

    [Fact]
    public void AShotOfEachReadBackInStepAndOnTheLeadPasses()
    {
        var rules = Rules();
        var watching = Watching(0.001f);
        rules.Check(Watch, 3.2, 3.2, watching, watching, Lead);
        // The lead faces -Z, so behind is +Z: (4, 2, 6), here 0.0015 y high.
        var following = Camera(new Vector3(4f, 2.0015f, 6f), new Vector3(4f, 2.0015f, -4f));
        rules.Check(Follow, 12.0, 12.001, following, following, Lead);

        Assert.Equal(
            [
                SelfTestResult.Pass(
                    "live with the timeline",
                    "2 frames; read back exactly, the Timeline within 0.001 s of Live"
                ),
                SelfTestResult.Pass(
                    "watch target",
                    "1 frame; the line of sight within 0.0010 y of the lead's aim point"
                ),
                SelfTestResult.Pass(
                    "follow target",
                    "1 frame; the camera within 0.0015 y of its place beside the lead"
                ),
            ],
            rules.Results()
        );
        Assert.Equal(
            [
                "live with the timeline: largest 0.0010 s between Live and the Timeline (the Follow Target shot at 12.00 s); 0 of 2 failed",
                "watch target: largest 0.0010 y from the aim point (the Watch Target shot at 3.20 s); 0 of 1 failed",
                "follow target: largest 0.0015 y from its place (the Follow Target shot at 12.00 s); 0 of 1 failed",
            ],
            rules.Facts
        );
    }

    [Fact]
    public void ACheckWithNoFramesFails()
    {
        Assert.Equal(
            [
                SelfTestResult.Fail("live with the timeline", "no frames judged for the Watch Target shot"),
                SelfTestResult.Fail("watch target", "no frames judged for the Watch Target shot"),
                SelfTestResult.Fail("follow target", "no frames judged for the Follow Target shot"),
            ],
            Rules().Results()
        );
        Assert.Equal(
            SelfTestResult.Fail("live with the timeline", "no frames judged for the Follow Target shot"),
            Of(Watch, Watching(0f), Lead)[0]
        );
    }

    [Theory]
    [InlineData(3.2025, "3.203")]
    [InlineData(3.1, "3.100")]
    [InlineData(double.NaN, "NaN")]
    public void ATimelineOutOfStepWithLiveFails(double playhead, string shown) =>
        Assert.Equal(
            LiveFailed($"the Timeline was at {shown} s, expected 3.200 s within 0.002 s"),
            Of(Watch, Watching(0f), Lead, playhead)[0]
        );

    [Fact]
    public void ErrorsOfExactlyTheLimitsPass()
    {
        // The lead at the origin facing +Z: the aim point is (0, 1.3, 0) and the camera's place (0, 2, -3), so every error is the literal itself.
        var lead = At(Vector3.Zero, 0f);
        var rules = Rules();
        // 0.002 s at a head of 0; a line of sight along +Z, 0.002 y beside the aim point.
        var watching = Camera(new Vector3(0.002f, 1.3f, -4f), new Vector3(0.002f, 1.3f, -3f));
        rules.Check(Watch, 0.0, 0.002, watching, watching, lead);
        var following = Camera(new Vector3(0.002f, 2f, -3f), new Vector3(0.002f, 2f, 7f));
        rules.Check(Follow, 12.0, 12.0, following, following, lead);

        Assert.Equal(
            [
                SelfTestResult.Pass(
                    "live with the timeline",
                    "2 frames; read back exactly, the Timeline within 0.002 s of Live"
                ),
                SelfTestResult.Pass(
                    "watch target",
                    "1 frame; the line of sight within 0.0020 y of the lead's aim point"
                ),
                SelfTestResult.Pass(
                    "follow target",
                    "1 frame; the camera within 0.0020 y of its place beside the lead"
                ),
            ],
            rules.Results()
        );
    }

    [Fact]
    public void AFrameReadBackDifferentlyIsNamedBeforeATimelineOutOfStep()
    {
        var rules = Rules();
        rules.Check(Watch, 3.2, 3.1, Watching(0f), Watching(0f) with { Fov = 0.5f }, Lead);

        Assert.Equal(LiveFailed("the field of view read back as 0.5, written 1"), rules.Results()[0]);
    }

    [Fact]
    public void AFrameReadBackDifferentlyFails()
    {
        var rules = Rules();
        rules.Check(Watch, 3.2, 3.2, Watching(0f), Watching(0f) with { Fov = 0.5f }, Lead);

        Assert.Equal(LiveFailed("the field of view read back as 0.5, written 1"), rules.Results()[0]);
        Assert.Equal(SelfTestOutcome.Pass, rules.Results()[1].Outcome);
    }

    [Fact]
    public void AFieldOfViewBelowTheGamesFloorMayReadBackAsTheFloor()
    {
        var rules = Rules(0.69f);
        rules.Check(Watch, 3.2, 3.2, Watching(0f) with { Fov = 0.6f }, Watching(0f) with { Fov = 0.69f }, Lead);

        Assert.EndsWith("0 of 1 failed", rules.Facts[0], StringComparison.Ordinal);
    }

    [Fact]
    public void AMissingReadingFails()
    {
        var rules = Rules();
        rules.Check(Watch, 3.2, 3.2, Watching(0f), null, Lead);

        Assert.Equal(LiveFailed("the camera wasn't read back"), rules.Results()[0]);
        Assert.Equal(WatchFailed("the camera wasn't read back"), rules.Results()[1]);
        Assert.Equal(WatchFailed("the lead wasn't read"), Of(Watch, Watching(0f), null)[1]);
        Assert.Equal(FollowFailed("the lead wasn't read"), Of(Follow, Watching(0f), null)[2]);
    }

    [Fact]
    public void ALineOfSightBesideTheAimPointFails()
    {
        // Parallel to the line through the aim point and 0.1 y beside it.
        Assert.Equal(
            WatchFailed("the line of sight passed 0.100 y from (4.000, 1.300, 3.000), expected within 0.002 y"),
            Of(Watch, Watching(0.1f), Lead)[1]
        );
        Assert.Equal(SelfTestOutcome.Fail, Of(Watch, Watching(0.0025f), Lead)[1].Outcome);
    }

    [Fact]
    public void TheMissIsMeasuredAtTheAimPointHoweverFarTheLookAtIs()
    {
        // From (0, 1.3, 0) toward (3, 1.3, 4) with the aim point at (4, 1.3, 3): the cross product is 4·4 − 3·3 = 7, over 5 is 1.4.
        Assert.Equal(
            WatchFailed("the line of sight passed 1.400 y from (4.000, 1.300, 3.000), expected within 0.002 y"),
            Of(Watch, Camera(new Vector3(0f, 1.3f, 0f), new Vector3(3f, 1.3f, 4f)), Lead)[1]
        );
    }

    [Fact]
    public void FacingAwayFromTheAimPointFailsByTheWholeDistance() =>
        Assert.Equal(
            WatchFailed("the line of sight passed 4.000 y from (4.000, 1.300, 3.000), expected within 0.002 y"),
            Of(Watch, Camera(new Vector3(4f, 1.3f, -1f), new Vector3(4f, 1.3f, -11f)), Lead)[1]
        );

    [Fact]
    public void ACameraLookingAtItsOwnPlaceFailsByTheWholeDistance() =>
        // 3 − (−1) = 4 from the aim point, with no line of sight to measure from.
        Assert.Equal(
            WatchFailed("the line of sight passed 4.000 y from (4.000, 1.300, 3.000), expected within 0.002 y"),
            Of(Watch, Camera(new Vector3(4f, 1.3f, -1f), new Vector3(4f, 1.3f, -1f)), Lead)[1]
        );

    // A rotation of 0 faces +Z with -X on the right; a quarter turn faces +X with +Z on the right. The offset is 1 right, 2 up, 3 behind.
    [Theory]
    [InlineData(0f, 9f, 17f)]
    [InlineData(MathF.PI / 2f, 7f, 21f)]
    [InlineData(MathF.PI, 11f, 23f)]
    public void TheCameraKeepsItsPlaceAsTheLeadTurns(float rotation, float x, float z)
    {
        var scene = SelfTestScene.Build();
        var follow = SceneEditing.Get(scene, Follow);
        var shifted = follow with { Points = [follow.Points[0] with { Position = new Vector3(1f, 2f, 3f) }] };
        var rules = new SelfTestShotRules(scene with { Tracks = [scene.Tracks[0], shifted] }, 0f);
        var lead = At(new Vector3(10f, 1f, 20f), rotation);
        var camera = Camera(new Vector3(x, 3f, z), new Vector3(x, 3f, z + 10f));

        rules.Check(Follow, 12.0, 12.0, camera, camera, lead);

        Assert.Equal(SelfTestOutcome.Pass, rules.Results()[2].Outcome);
    }

    /// <summary>The lead seated with a draw offset 0.3 up and 0.2 back, which facing -Z is +Z, so their body is at (4, 0.3, 3.2).</summary>
    private static readonly ActorRead SeatedLead = Lead with
    {
        ModelPosition = new Vector3(4f, 0.3f, 3.2f),
        DrawOffset = new Vector3(0f, 0.3f, -0.2f),
    };

    [Fact]
    public void ASeatedLeadIsFollowedAndWatchedByTheirPlaceNotTheirBody()
    {
        // From the actor at (4, 0, 3): 2 up and 3 behind is (4, 2, 6), and the aim point is (4, 1.3, 3).
        var onActor = Camera(new Vector3(4f, 2f, 6f), new Vector3(4f, 2f, -4f));
        Assert.Equal(SelfTestOutcome.Pass, Of(Follow, onActor, SeatedLead)[2].Outcome);
        Assert.Equal(SelfTestOutcome.Pass, Of(Watch, Watching(0f), SeatedLead)[1].Outcome);

        // From the body it would be (4, 2.3, 6.2): √(0.3² + 0.2²) = 0.361 off. The line of sight 0.3 up misses by 0.3.
        var onBody = Camera(new Vector3(4f, 2.3f, 6.2f), new Vector3(4f, 2.3f, -3.8f));
        Assert.Equal(
            FollowFailed("at (4.000, 2.300, 6.200), 0.361 y from (4.000, 2.000, 6.000), expected within 0.002 y"),
            Of(Follow, onBody, SeatedLead)[2]
        );
        Assert.Equal(
            WatchFailed("the line of sight passed 0.300 y from (4.000, 1.300, 3.000), expected within 0.002 y"),
            Of(Watch, Camera(new Vector3(4f, 1.6f, -1f), new Vector3(4f, 1.6f, 9f)), SeatedLead)[1]
        );
    }

    [Fact]
    public void ACameraAwayFromItsPlaceFails()
    {
        // Its place is (4, 2, 6); 0.3 and 0.4 off along X and Z are 0.5 y.
        var camera = Camera(new Vector3(4.3f, 2f, 6.4f), new Vector3(4.3f, 2f, -3.6f));

        Assert.Equal(
            FollowFailed("at (4.300, 2.000, 6.400), 0.500 y from (4.000, 2.000, 6.000), expected within 0.002 y"),
            Of(Follow, camera, Lead)[2]
        );
        Assert.Equal(
            SelfTestOutcome.Fail,
            Of(Follow, Camera(new Vector3(4f, 2.0025f, 6f), new Vector3(4f, 2.0025f, -4f)), Lead)[2].Outcome
        );
    }

    /// <summary>The whole test scene played in Live around <paramref name="feet"/> in frames of 17 ms, the Timeline following and the lead where their schedule has them, judged with the lead as they were <paramref name="late"/> frames before.</summary>
    private static SelfTestShotRules Played(Vector3 feet, int late)
    {
        const float dt = 0.017f;
        var characters = new NearbyCharacters();
        var state = EmptyPlaylistSession(characters);
        Assert.Null(state.LoadScene(SelfTestScene.Build()));
        state.Edit();
        Assert.Null(SelfTestStaging.Set(state, feet, "Wol", "Omega"));
        state.Release();
        var rows = SelfTestScene.Restored(state.Scene);
        var schedule = rows.Find(SelfTestChecks.LeadRow)!.Schedule;
        var (playlist, loops) = state.SelectedPlaylistRow!.Value;
        var end = TimelineLength.Of(rows.Ends, playlist, loops);
        var clock = new TimelineClock();
        var rules = new SelfTestShotRules(state.Scene, 0f);
        var places = new List<ActorRead>();

        state.Cue();
        state.Play();
        while (!state.CurrentTake!.Value.Finished)
        {
            var on = schedule.At(clock.Time);
            places.Add(At(on.Position, on.Rotation));
            // A character's facing is their rotation turned half round.
            characters.Update([new LoadedCharacter("Wol", "Omega", on.Position, on.Rotation + MathF.PI)]);
            var before = state.CurrentTake!.Value;
            var frame = state.LiveFrame(dt)!.Value;
            var after = state.CurrentTake!.Value;
            clock.Follow(before, after, dt, end);
            rules.Check(
                state.PlayingEntry!.TrackId,
                after.Head,
                clock.Playhead(end),
                frame,
                frame,
                places[Math.Max(places.Count - 1 - late, 0)]
            );
        }

        return rules;
    }

    [Fact]
    public void TheWholeSceneInLivePassesAcrossTheCutFarFromTheOrigin()
    {
        var results = Played(new Vector3(900f, 40f, -900f), late: 0).Results();

        Assert.All(results, result => Assert.Equal(SelfTestOutcome.Pass, result.Outcome));
        // 18 s is 1058.8 frames of 17 ms, so the 1059th finishes; the cut at 9.5 s is 558.8 in, so the 559th is the second shot's first.
        Assert.StartsWith("1059 frames; ", results[0].Detail, StringComparison.Ordinal);
        Assert.StartsWith("558 frames; ", results[1].Detail, StringComparison.Ordinal);
        Assert.StartsWith("501 frames; ", results[2].Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void ALeadAFrameOldFailsBothShots() =>
        Assert.Equal(
            [SelfTestOutcome.Pass, SelfTestOutcome.Fail, SelfTestOutcome.Fail],
            Played(Vector3.Zero, late: 1).Results().Select(result => result.Outcome)
        );
}
#endif
