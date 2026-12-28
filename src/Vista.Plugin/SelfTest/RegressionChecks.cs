#if DEBUG
using Vista.Core.Camera;
using Vista.Core.Scenes;
using Vista.Core.SelfTest;
using Vista.Core.Session;
using Vista.Plugin.Game;
using Vista.Plugin.Session;

namespace Vista.Plugin.SelfTest;

/// <summary>Plays the camera regression scene's cases in Live, faster than real time, and reports each as it ends. Each frame Vista writes is judged once the camera hook reads it back.</summary>
internal sealed class RegressionChecks(GameSession game)
{
    /// <summary>How long, in milliseconds, the cases are given to finish: they take about 22 s, and longer only below ten frames a second.</summary>
    private const long PlayWait = 120000;

    private SelfTestCaseRuns? runs;

    // The frame written last, until it's read back.
    private (int Entry, double Time, CameraState Frame, bool Finished)? written;

    // True once the frame that finished the playlist is written.
    private bool finished;
    private int writes;
    private float longest;

    /// <summary>Why the cases couldn't go on, or null.</summary>
    public string? Refusal { get; private set; }

    /// <summary>Plays the open scene's cases from Off and back to it, each result given to <paramref name="report"/> as its case ends; stops with <see cref="Refusal"/> when they can't go on.</summary>
    public IEnumerable<int> Run(Action<SelfTestResult> report)
    {
        (Refusal, written, finished, writes, longest) = (null, null, false, 0, 0f);
        if (SelfTestStage.Carried(SelfTestChecks.RegressionCases) is not { } listed)
        {
            Refusal = $"this build doesn't carry {SelfTestChecks.RegressionCases}";
            yield break;
        }

        var cases = SelfTestCase.Read(listed);
        var items = game.State.PlaylistItems(PlaylistEditing.Selected(game.State.Scene));
        Refusal = SelfTestCaseRuns.Refusal(cases, items);
        if (Refusal is not null)
            yield break;
        runs = new SelfTestCaseRuns(
            cases,
            items,
            game.Characters,
            CameraAccess.ReadFovLimits()?.Min ?? float.NegativeInfinity
        );
        try
        {
            // A frame for the Timeline to notice the scene, and one to notice the mode.
            yield return 0;
            game.CueLive();
            if (game.State.Mode != CameraMode.Live)
            {
                Refusal = $"Live didn't start: {game.State.LiveRefusal ?? "it gives no reason"}";
                yield break;
            }

            yield return 0;
            foreach (var frame in Play(cases, report))
                yield return frame;
        }
        finally
        {
            Plugin.Camera.SelfTestProbe(null, null);
            game.SelfTestStep = null;
            (runs, written) = (null, null);
        }

        game.Release("self-test");
    }

    /// <summary>Plays the playlist to its end, reporting each case once the next begins.</summary>
    private IEnumerable<int> Play(IReadOnlyList<SelfTestCase> cases, Action<SelfTestResult> report)
    {
        var judged = runs!;
        Plugin.Camera.SelfTestWatch(Wrote, ReadBack);
        game.SelfTestStep = Step;
        game.StartPlay();
        if (!game.State.IsPlaying)
        {
            Refusal = "Live didn't play";
            yield break;
        }

        var began = Environment.TickCount64;
        var ended = 0;
        try
        {
            var (head, headAt, caseAt) = (0.0, began, began);
            while (!judged.Done)
            {
                yield return 0;
                var now = Environment.TickCount64;
                while (judged.TakeOver() is { } over)
                {
                    Plugin.Log.Information(
                        "[selftest] {Facts:l}, in {Took:0.00} s",
                        over.Facts,
                        (now - caseAt) / 1000.0
                    );
                    caseAt = now;
                    ended++;
                    report(over.Result());
                }

                if (judged.Done)
                    break;
                if (game.State.CurrentTake is not { } take)
                {
                    Refusal = $"Vista left Live in {cases[ended].Name}";
                    yield break;
                }

                if (take.Head != head)
                    (head, headAt) = (take.Head, now);
                Refusal =
                    now - headAt > RunSteps.Wait ? $"Live stood still in {cases[ended].Name}"
                    : now - began > PlayWait
                        ? $"the cases hadn't finished after {PlayWait / 1000} s, in {cases[ended].Name}"
                    : null;
                if (Refusal is not null)
                    yield break;
            }
        }
        finally
        {
            Plugin.Log.Information(
                "[selftest] camera regression: {Ended} of {Cases} cases, {Writes} frames, at {Speed:0.#} times real time, in {Took:0.00} s; the longest frame moved them on {Longest:0.000} s",
                ended,
                cases.Count,
                writes,
                SelfTestCaseRuns.Speed,
                (Environment.TickCount64 - began) / 1000.0,
                longest
            );
        }
    }

    /// <summary>How far a frame of <paramref name="dt"/> seconds moves Live on.</summary>
    private float Step(float dt)
    {
        var step = SelfTestCaseRuns.Step(dt);
        longest = MathF.Max(longest, step);
        return step;
    }

    /// <summary>Notes a frame as the hook writes it, with the entry it's from, up to the one that finishes the playlist.</summary>
    private void Wrote(CameraState frame)
    {
        if (finished || game.State is not { LivePlaylist: { } shot, CurrentTake: { } take })
            return;
        writes++;
        finished = take.Finished;
        var (entry, time) = SelfTestCaseRuns.At(shot);
        written = (entry, time, frame, finished);
    }

    /// <summary>Judges the frame written last by the camera as the game now has it, before the game's own update.</summary>
    private void ReadBack()
    {
        if (written is not var (entry, time, frame, last))
            return;
        written = null;
        runs?.Check(entry, time, frame, SelfTestRunner.ReadBack(), last);
    }
}
#endif
