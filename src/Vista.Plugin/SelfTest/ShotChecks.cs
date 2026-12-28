#if DEBUG
using Vista.Core.Camera;
using Vista.Core.SelfTest;
using Vista.Core.Session;
using Vista.Core.Tracks.Aiming;
using Vista.Plugin.Choreography;
using Vista.Plugin.Game;
using Vista.Plugin.Session;

namespace Vista.Plugin.SelfTest;

/// <summary>The checks of the tracking shots, made by playing the test scene's playlist in Live with the Timeline following. Each frame Vista writes is judged once the camera hook reads it back.</summary>
internal sealed class ShotChecks(GameSession game, ChoreographySession choreography)
{
    /// <summary>How long, in milliseconds, the 18 s playlist is given to finish, for a game running slowly.</summary>
    private const long TakeWait = 60000;

    private GposeCharacter? lead;
    private GposeCharacter? partner;

    // The lead as the camera's lookup had them at the last framework update.
    private LoadedCharacter? seen;

    // The frame written last, until it's read back, and what it's judged by.
    private (Guid Track, double Head, double Playhead, CameraState Frame, LoadedCharacter? Lead)? written;
    private SelfTestShotRules? rules;

    // True once the frame that finished the playlist is written.
    private bool finished;
    private int updates;
    private int writes;
    private int still;

    /// <summary>Why the checks couldn't go on, or null.</summary>
    public string? Refusal { get; private set; }

    /// <summary>Plays the playlist in Live with the rows given to <paramref name="leads"/> and <paramref name="partners"/>, ending in Off with both let go, with the Timeline's calls made through <paramref name="act"/> and each result given to <paramref name="report"/>; stops with <see cref="Refusal"/> at the first step that can't go on.</summary>
    public IEnumerable<int> Run(
        GposeCharacter leads,
        GposeCharacter partners,
        Action<Action> act,
        Action<SelfTestResult> report
    )
    {
        (Refusal, lead, partner, seen, written, finished) = (null, leads, partners, null, null, false);
        (updates, writes, still) = (0, 0, 0);
        rules = new SelfTestShotRules(game.State.Scene, CameraAccess.ReadFovLimits()?.Min ?? float.NegativeInfinity);
        try
        {
            IEnumerable<int>[] parts = [Begin(), Play(act, report), End()];
            foreach (var part in parts)
            {
                foreach (var frame in part)
                    yield return frame;
                if (Refusal is not null)
                    yield break;
            }
        }
        finally
        {
            Plugin.Camera.SelfTestProbe(null, null);
            (lead, partner, seen, written, rules) = (null, null, null, null, null);
        }
    }

    /// <summary>Goes to Live paused, as the mode list does, and waits for the Timeline to hold both actors.</summary>
    private IEnumerable<int> Begin()
    {
        game.CueLive();
        if (game.State.Mode != CameraMode.Live)
        {
            Refusal = $"Live didn't start: {game.State.LiveRefusal ?? "it gives no reason"}";
            yield break;
        }

        // At least a frame, since the Timeline goes to 0 as it notices the mode, which would lose Live's first frame.
        yield return 0;
        if (game.State.CurrentTake is null)
        {
            Refusal = "the Timeline can't follow Live, which isn't playing the playlist";
            yield break;
        }

        foreach (var frame in RunSteps.Until(() => RunSteps.NotTaken(choreography, lead!, partner!) is null))
            yield return frame;
        Refusal = RunSteps.NotTaken(choreography, lead!, partner!);
    }

    /// <summary>Plays the playlist to its end, judging every frame.</summary>
    private IEnumerable<int> Play(Action<Action> act, Action<SelfTestResult> report)
    {
        var judged = rules!;
        SeeLead();
        Plugin.Camera.SelfTestWatch(Wrote, ReadBack);
        act(choreography.TogglePlay);
        if (!game.State.IsPlaying)
        {
            Refusal = "Live didn't play";
            yield break;
        }

        try
        {
            var began = Environment.TickCount64;
            var (head, headAt) = (0.0, began);
            var (playhead, playheadAt) = (choreography.Playhead, began);
            // The last frame is judged at the hook's next call.
            while (!finished || written is not null)
            {
                yield return 0;
                updates++;
                SeeLead();
                if (game.State.CurrentTake is not { } take)
                {
                    Refusal = $"Vista left Live at {RunSteps.Seconds(head)}";
                    yield break;
                }

                Refusal = RunSteps.LostHold(choreography, lead!, partner!);
                if (Refusal is not null)
                    yield break;

                var now = Environment.TickCount64;
                if (take.Head != head)
                    (head, headAt) = (take.Head, now);
                if (choreography.Playhead != playhead)
                    (playhead, playheadAt) = (choreography.Playhead, now);
                Refusal =
                    now - headAt > RunSteps.Wait ? $"Live stood still at {RunSteps.Seconds(head)}"
                    : now - playheadAt > RunSteps.Wait
                        ? $"the Timeline isn't following Live: it stood still at {RunSteps.Seconds(playhead)} with Live at {RunSteps.Seconds(head)}"
                    : now - began > TakeWait
                        ? $"Live hadn't finished after {TakeWait / 1000} s, at {RunSteps.Seconds(head)}"
                    : null;
                if (Refusal is not null)
                    yield break;
            }
        }
        finally
        {
            foreach (var facts in judged.Facts)
                Plugin.Log.Information("[selftest] {Facts:l}", facts);
            Plugin.Log.Information(
                "[selftest] Live: {Writes} frames written over {Updates} updates, {Still} of them with no time passing",
                writes,
                updates,
                still
            );
        }

        foreach (var result in judged.Results())
            report(result);
    }

    /// <summary>Goes to Off and waits for the Timeline to let go of both actors.</summary>
    private IEnumerable<int> End()
    {
        Plugin.Camera.SelfTestProbe(null, null);
        game.Release("self-test");
        foreach (var frame in RunSteps.Until(() => !choreography.HoldsAnyone))
            yield return frame;
        Refusal = RunSteps.NotLetGo(choreography);
    }

    /// <summary>Notes the lead as the camera's lookup has them, which it keeps until the next framework update. Looked for where they stand rather than from the shots' anchor, so a shot that takes someone else is caught.</summary>
    private void SeeLead() =>
        seen = ActorReading.Of(lead!) is { } at
            ? game.Characters.FindCharacter(lead!.Name, CharacterTable.WorldAt(lead.Index), at.Position)
            : null;

    /// <summary>Notes a frame as the hook writes it, with where Live, the Timeline and the lead are, up to the one that finishes the playlist.</summary>
    private void Wrote(CameraState frame)
    {
        if (finished || game.State.CurrentTake is not { } take || game.State.PlayingEntry is not { } entry)
            return;
        writes++;
        if (FrameTime.Seconds <= 0f)
            still++;
        written = (entry.TrackId, take.Head, choreography.Playhead, frame, seen);
        finished = take.Finished;
    }

    /// <summary>Judges the frame written last by the camera as the game now has it, before the game's own update.</summary>
    private void ReadBack()
    {
        if (written is not var (track, head, playhead, frame, on))
            return;
        written = null;
        rules?.Check(track, head, playhead, frame, SelfTestRunner.ReadBack(), on);
    }
}
#endif
