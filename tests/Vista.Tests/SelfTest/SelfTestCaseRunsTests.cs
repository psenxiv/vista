#if DEBUG
using System.Numerics;
using Vista.Core.Scenes;
using Vista.Core.SelfTest;
using Vista.Core.Tracks.Playback;
using Vista.Tests.Regression;
using Xunit;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.SelfTest;

public class SelfTestCaseRunsTests
{
    private static PlaylistItem Item(string name) =>
        new(Guid.NewGuid(), TrackThrough([Point(0f, 0f, 0f), Point(10f, 0f, 0f)]) with { Name = name }, null);

    private static readonly PlaylistItem[] Items = [Item("A"), Item("B"), Item("C")];

    private static readonly SelfTestCase[] Cases = [new("A", 0), new("B", 0), new("C", 0)];

    /// <summary>The names of the cases that are over and not yet taken, taking them.</summary>
    private static List<string> Over(SelfTestCaseRuns runs)
    {
        var names = new List<string>();
        while (runs.TakeOver() is { } run)
            names.Add(run.Result().Check);
        return names;
    }

    [Fact]
    public void ACaseIsOverOnceTheNextBeginsAndTheLastOnceThePlaylistFinishes()
    {
        var runs = new SelfTestCaseRuns(Cases, Items, null, 0f);

        runs.Check(0, 0.5, WellFormedFrame, WellFormedFrame, finished: false);
        Assert.Empty(Over(runs));
        runs.Check(1, 0.0, WellFormedFrame, WellFormedFrame, finished: false);
        Assert.Equal(["A"], Over(runs));
        runs.Check(2, 0.0, WellFormedFrame, WellFormedFrame, finished: false);
        Assert.Equal(["B"], Over(runs));
        Assert.False(runs.Done);
        runs.Check(2, 2.0, WellFormedFrame, WellFormedFrame, finished: true);
        Assert.Equal(["C"], Over(runs));
        Assert.True(runs.Done);
    }

    [Fact]
    public void ACasePassedOverIsOverAndFails()
    {
        var runs = new SelfTestCaseRuns(Cases, Items, null, 0f);

        runs.Check(0, 0.5, WellFormedFrame, WellFormedFrame, finished: false);
        runs.Check(2, 0.5, WellFormedFrame, WellFormedFrame, finished: false);

        runs.TakeOver();
        Assert.Equal(SelfTestResult.Fail("B", "no frames checked"), runs.TakeOver()!.Result());
    }

    [Fact]
    public void CasesThatDontMatchThePlaylistNameForNameAreRefused()
    {
        const string refusal = "the camera cases' playlist isn't the cases listed";

        Assert.Null(SelfTestCaseRuns.Refusal(Cases, Items));
        Assert.Equal(refusal, SelfTestCaseRuns.Refusal(Cases, Items[..2]));
        Assert.Equal(refusal, SelfTestCaseRuns.Refusal(Cases, [Items[1], Items[0], Items[2]]));
        Assert.Equal(refusal, SelfTestCaseRuns.Refusal([], []));
    }

    [Fact]
    public void AFrameMovesTheCasesOnTenTimesItsLengthUpToASecond()
    {
        Assert.Equal(0f, SelfTestCaseRuns.Step(0f));
        Assert.Equal(0.2f, SelfTestCaseRuns.Step(0.02f), 1e-6f);
        // 0.3 s would be 3 s, longer than the shortest case.
        Assert.Equal(1f, SelfTestCaseRuns.Step(0.3f));
    }

    [Fact]
    public void EveryCaseIsLongerThanTheLongestStep()
    {
        var scene = SelfTestScene.ReadOnCases();
        var state = EmptyPlaylistSession();
        Assert.Null(state.LoadScene(scene));

        Assert.All(
            state.SelectedPlaylistRow!.Value.Timeline.Segments,
            segment =>
                Assert.True(segment.Length >= 2.0 * SelfTestCaseRuns.LongestStep, $"{segment.Index}: {segment.Length}")
        );
    }

    /// <summary>Frame times in seconds: 60 and 20 a second, and an uneven mix with a frame long enough to be held to the longest step.</summary>
    public static TheoryData<float[]> FrameTimes =>
        [
            [1f / 60f],
            [0.05f],
            [1f / 144f, 1f / 30f, 0.3f, 1f / 60f, 0f, 1f / 45f],
        ];

    [Theory]
    [MemberData(nameof(FrameTimes))]
    public void EveryRegressionCasePassesInLiveOverTheLead(float[] frames)
    {
        var state = EmptyPlaylistSession();
        Assert.Null(state.LoadScene(SelfTestScene.Read()));
        state.Edit();
        Assert.Null(SelfTestStaging.Set(state, new Vector3(120f, 4f, -80f), "Wol", null));
        Assert.Null(state.SelectChoreography(SelfTestChecks.RegressionTimeline));
        state.Release();
        var cases = SelfTestCase.Read(File.ReadAllText(RegressionScene.CasesFilePath()));
        var items = state.PlaylistItems(PlaylistEditing.Selected(state.Scene));
        Assert.Null(SelfTestCaseRuns.Refusal(cases, items));
        var runs = new SelfTestCaseRuns(cases, items, null, 0f);
        var results = new List<SelfTestResult>();

        state.Cue();
        state.Play();
        for (var i = 0; !runs.Done; i++)
        {
            var frame = state.LiveFrame(SelfTestCaseRuns.Step(frames[i % frames.Length]))!.Value;
            var (entry, time) = SelfTestCaseRuns.At(state.LivePlaylist!);
            runs.Check(entry, time, frame, frame, state.CurrentTake!.Value.Finished);
            while (runs.TakeOver() is { } run)
                results.Add(run.Result());
        }

        Assert.Equal(cases.Select(c => c.Name), results.Select(r => r.Check));
        Assert.All(results, result => Assert.Equal(SelfTestOutcome.Pass, result.Outcome));
    }
}
#endif
