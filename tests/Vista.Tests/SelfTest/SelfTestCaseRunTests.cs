#if DEBUG
using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Scenes;
using Vista.Core.SelfTest;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Aiming;
using Vista.Core.Tracks.Playback;
using Vista.Tests.Regression;
using Xunit;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.SelfTest;

public class SelfTestCaseRunTests
{
    /// <summary>10 yalms along x at 5 yalms a second, looking along −z: 2 s.</summary>
    private static readonly PlaylistItem Straight = new(
        Guid.NewGuid(),
        TrackEditing.SetSpeed(TrackThrough([Point(0f, 0f, 0f), Point(10f, 0f, 0f)]), 5f),
        null
    );

    private static CameraState FrameAt(double time) => new TrackEvaluator(Straight.Track).Evaluate(time, null)!.Value;

    /// <summary>The straight shot declared to have <paramref name="snaps"/>, with the frames at 1 and 2 s written and read back.</summary>
    private static SelfTestCaseRun Played(int snaps)
    {
        var run = new SelfTestCaseRun(new SelfTestCase("Straight", snaps), Straight, null, 0f);
        run.Check(1.0, FrameAt(1.0), FrameAt(1.0));
        run.Check(2.0, FrameAt(2.0), FrameAt(2.0));
        return run;
    }

    [Fact]
    public void ACasePlayedToItsEndWithItsDeclaredSnapsPasses() =>
        Assert.Equal(
            SelfTestResult.Pass("Straight", "2 frames read back exactly; 0 snaps, 0 declared"),
            Played(0).Result()
        );

    [Fact]
    public void ACaseWithFewerSnapsThanDeclaredFails() =>
        Assert.Equal(SelfTestResult.Fail("Straight", "0 snaps, 1 declared"), Played(1).Result());

    [Fact]
    public void ACaseWithMoreSnapsThanDeclaredFailsNamingThem()
    {
        // 15 yalms out at 5 yalms a second and straight back: it turns round at 3 s, timed from up to 10 ms / 256 before.
        var item = new PlaylistItem(
            Guid.NewGuid(),
            TrackEditing.SetLookAhead(
                TrackThrough(
                    PathShapes.Doubleback.Select(p => new ControlPoint(p, 0f, 0f, 1f)),
                    AimMode.PathTangent,
                    5f
                ),
                0f
            ),
            null
        );
        var run = new SelfTestCaseRun(new SelfTestCase("Back", 0), item, null, 0f);
        var first = new TrackEvaluator(item.Track).Evaluate(0.0, null)!.Value;
        run.Check(0.0, first, first);

        var result = run.Result();

        Assert.Equal(SelfTestOutcome.Fail, result.Outcome);
        Assert.Matches(
            @"^1 snap, 0 declared; facing turns 180° at (3|2\.9999|2\.9998|2\.9997|2\.9996) s$",
            result.Detail
        );
    }

    [Fact]
    public void AFrameOffTheShotFailsThoughItReadBackAsWritten()
    {
        // At 1 s the shot is at x = 5; it's written 2 yalms higher, and shown there for that frame only.
        var high = FrameAt(1.0) with
        {
            Position = FrameAt(1.0).Position + new Vector3(0f, 2f, 0f),
            LookAt = FrameAt(1.0).LookAt + new Vector3(0f, 2f, 0f),
        };
        var run = new SelfTestCaseRun(new SelfTestCase("Straight", 0), Straight, null, 0f);
        run.Check(1.0, high, high);

        var result = run.Result();

        Assert.Equal(SelfTestOutcome.Fail, result.Outcome);
        Assert.StartsWith("1 snap, 0 declared; position jumps 2 yalms at ", result.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void AFrameReadBackDifferentlyFailsAheadOfTheRest()
    {
        var run = Played(1);
        run.Check(1.25, WellFormedFrame, WellFormedFrame with { Fov = 0.5f });
        run.Check(1.5, WellFormedFrame with { Fov = 3f }, WellFormedFrame);

        Assert.Equal(
            SelfTestResult.Fail(
                "Straight",
                "4 frames checked; first failure at 1.25 s: the field of view read back as 0.5, written 1"
            ),
            run.Result()
        );
    }

    [Fact]
    public void AMalformedFrameFails()
    {
        var run = new SelfTestCaseRun(new SelfTestCase("Straight", 0), Straight, null, 0f);
        // A 3 rad field of view is above the 120° (2.0944 rad) maximum.
        var wide = WellFormedFrame with
        {
            Fov = 3f,
        };
        run.Check(0.5, wide, wide);

        Assert.Equal(
            SelfTestResult.Fail(
                "Straight",
                "1 frame checked; first failure at 0.50 s: the field of view is out of range (3)"
            ),
            run.Result()
        );
    }

    [Fact]
    public void AFrameBelowTheGamesFieldOfViewFloorMayReadBackAsTheFloor()
    {
        // A 0.6 rad frame reading back as the game's 0.69 floor is as written; the zoom from the shot's own 1 rad is the one snap.
        var run = new SelfTestCaseRun(new SelfTestCase("Straight", 1), Straight, null, 0.69f);
        run.Check(1.0, FrameAt(1.0) with { Fov = 0.6f }, FrameAt(1.0) with { Fov = 0.69f });

        Assert.Equal(SelfTestOutcome.Pass, run.Result().Outcome);
    }

    [Fact]
    public void AFrameNotReadBackFails()
    {
        var run = Played(0);
        run.Check(2.0, FrameAt(2.0), null);

        Assert.Equal(
            SelfTestResult.Fail("Straight", "3 frames checked; first failure at 2.00 s: the camera wasn't read back"),
            run.Result()
        );
    }

    [Fact]
    public void TheLogGivesACasesFramesAndSnapsThoughAFrameFailed()
    {
        var run = Played(1);
        run.Check(2.0, FrameAt(2.0), null);

        Assert.Equal("Straight: 3 frames; 0 snaps, 1 declared", run.Facts);
    }

    [Fact]
    public void ACaseWithNoFramesFails() =>
        Assert.Equal(
            SelfTestResult.Fail("Straight", "no frames checked"),
            new SelfTestCaseRun(new SelfTestCase("Straight", 0), Straight, null, 0f).Result()
        );

    /// <summary>Frame times in seconds: 60 fps, 30 fps, an uneven mix, and 60 fps and the mix at ten times real time.</summary>
    public static TheoryData<float[]> FrameTimes =>
        [
            [1f / 60f],
            [1f / 30f],
            [1f / 144f, 1f / 30f, 1f / 60f, 0.1f, 1f / 45f],
            [10f / 60f],
            [10f / 144f, 10f / 30f, 10f / 60f, 1f, 10f / 45f],
        ];

    [Theory]
    [MemberData(nameof(FrameTimes))]
    public void EveryRegressionCasePassesWhateverTheFrameTimes(float[] steps) =>
        AssertEveryCasePasses(SceneJson.Read(File.ReadAllText(RegressionScene.FilePath())), null, steps);

    [Fact]
    public void EveryRegressionCasePassesWhereverTheSceneIsPut()
    {
        // About as far out as the game's zones go, where a position is rounded to 6e-5 yalms.
        var scene = SceneJson.Read(File.ReadAllText(RegressionScene.FilePath()));

        AssertEveryCasePasses(
            scene with
            {
                Anchor = new Anchor(new Vector3(913.7f, 88.3f, -871.9f), 0f),
            },
            null,
            1f / 60f
        );
    }

    [Fact]
    public void EveryRegressionCasePassesWithTheWatchedCharacterThere()
    {
        var scene = SceneJson.Read(File.ReadAllText(RegressionScene.FilePath()));
        var watched = SceneGeometry.InWorld(scene, scene.Tracks[^1]);

        AssertEveryCasePasses(scene, GuardStanding(watched.Anchor.Position), 1f / 60f);
    }

    /// <summary>Plays <paramref name="scene"/>'s playlist through the Director, moving on by <paramref name="steps"/> in turn, and checks every case passes.</summary>
    private static void AssertEveryCasePasses(Scene scene, NearbyCharacters? targets, params float[] steps)
    {
        var items = Entries(scene)
            .Select(e => new PlaylistItem(
                e.Id,
                SceneGeometry.InWorld(scene, SceneEditing.Get(scene, e.TrackId)),
                e.Loops
            ))
            .ToArray();
        var cases = SelfTestCase.Read(File.ReadAllText(RegressionScene.CasesFilePath()));
        var runs = cases.Zip(items, (c, item) => new SelfTestCaseRun(c, item, targets, 0f)).ToArray();
        var director = new Director(targets);
        director.GoLive(new PlaylistShot(items));
        for (var i = 0; !director.IsFinished; i++)
        {
            var frame = director.Tick(steps[i % steps.Length])!.Value;
            var start = director.Timeline!.Segments[director.EntryIndex].Start;
            runs[director.EntryIndex].Check(director.Head - start, frame, frame);
        }

        var failed = runs.Select(run => run.Result())
            .Where(result => result.Outcome != SelfTestOutcome.Pass)
            .Select(result => result.WindowLine)
            .ToArray();
        Assert.True(failed.Length == 0, string.Join("\n", failed));
        Assert.Equal(28, runs.Length);
    }
}
#endif
