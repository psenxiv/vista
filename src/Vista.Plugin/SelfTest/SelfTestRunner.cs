#if DEBUG
using Dalamud.Game.ClientState.Conditions;
using Vista.Core.Camera;
using Vista.Core.Scenes;
using Vista.Core.SelfTest;
using Vista.Core.Session;
using Vista.Core.Tracks.Playback;
using Vista.Plugin.Choreography;
using Vista.Plugin.Game;
using Vista.Plugin.Session;

namespace Vista.Plugin.SelfTest;

/// <summary>Runs the self-test: its checks one after another across frames, each line to the Self-test window and the log.</summary>
internal sealed class SelfTestRunner(
    GameSession game,
    Func<IReadOnlyList<(string Name, bool Passed)>> touchPoints,
    ChoreographySession choreography,
    SelfTestStage stage
)
{
    /// <summary>How many frames a check waits for the camera hook before giving up.</summary>
    private const int HookWaitFrames = 30;

    /// <summary>How many frames the error handling check waits for Vista to stop.</summary>
    private const int StopWaitFrames = 10;

    private const string Reason = "self-test";

    private readonly List<SelfTestResult> results = [];
    private readonly List<SeenCharacter> characters = [];
    private readonly GameSideChecks gameSide = new(game, choreography);
    private IEnumerator<int>? steps;
    private bool stopNotified;
    private string? cutShort;

    // True during the GPose checks, which end with GPose or once the lead or the partner leaves it.
    private bool onStage;

    // When letting go of everyone counts as failed, once the run is ending.
    private long? endsBy;

    /// <summary>The last run's lines as the window shows them, with any refusal since.</summary>
    public List<string> Lines { get; } = [];

    /// <summary>The character chosen to play the lead, or null with nobody to.</summary>
    public GposeCharacter? Lead { get; private set; }

    /// <summary>The character chosen to play the partner, or null for none.</summary>
    public GposeCharacter? Partner { get; private set; }

    /// <summary>True from the start line until the end line.</summary>
    public bool Running => steps is not null;

    /// <summary>Starts a run with the characters chosen, or says why it can't under the last run's lines.</summary>
    public void Start(GposeCharacter? lead, GposeCharacter? partner)
    {
        var refusal = SelfTestRules.Refusal(
            Running,
            Plugin.ClientState.IsLoggedIn,
            Plugin.Condition[ConditionFlag.InCombat],
            Plugin.BetweenAreas,
            game.State.Mode,
            game.State.Stopped
        );
        if (refusal is not null)
        {
            Say(refusal);
            return;
        }

        Lines.Clear();
        results.Clear();
        (Lead, Partner) = (lead, partner);
        stopNotified = false;
        cutShort = null;
        onStage = false;
        endsBy = null;
        game.SelfTestRunning = true;
        var now = DateTime.Now;
        Say(SelfTestReport.WindowStartLine(Plugin.Build, now), SelfTestReport.StartLine(Plugin.Build, now));
        if (CameraAccess.ReadFovLimits() is { } limits)
            Plugin.Log.Information(
                "[selftest] the game's field of view limits: {Min:G9} to {Max:G9}",
                limits.Min,
                limits.Max
            );
        steps = Run().GetEnumerator();
    }

    /// <summary>Ends the run at its next step, letting go of everything as a fault does, and reports it cut short by <paramref name="reason"/>.</summary>
    public void Stop(string reason = "stopped")
    {
        if (Running && endsBy is null)
            cutShort ??= reason;
    }

    /// <summary>Makes <paramref name="call"/> into the session or the Timeline as the run's own, which the lock lets through.</summary>
    public void Act(Action call)
    {
        game.SelfTestActing = true;
        try
        {
            call();
        }
        finally
        {
            game.SelfTestActing = false;
        }
    }

    /// <summary>Adds a check's result to the run, with its line.</summary>
    public void Report(SelfTestResult result)
    {
        results.Add(result);
        Say(result.WindowLine, result.Line);
    }

    /// <summary>True while running, saying that what was asked for must wait.</summary>
    public bool Refuses()
    {
        if (Running)
            Say(SelfTestRules.Running);
        return Running;
    }

    /// <summary>Lets go of the lead when the checks hold them, as Vista stops.</summary>
    public void LetGo(string reason) => gameSide.LetGo(reason);

    /// <summary>Drops the run and lets go of the lead for the last time, forgetting them when they can't be put back now.</summary>
    public void Unload()
    {
        if (steps is { } running)
            Faults.Attempt("ending the self-test's checks", running.Dispose);
        steps = null;
        Faults.Attempt("letting go of the self-test's lead", () => LetGo("plugin unload"));
        gameSide.Forget("they couldn't be put back before unloading");
    }

    /// <summary>Takes the run's next step, or its ending's. Call once a frame from the framework update, after everything else of Vista's.</summary>
    public void Tick()
    {
        if (steps is null)
        {
            // Someone the last run couldn't let go of in time.
            if (gameSide.Holds)
                Faults.Attempt("letting go of the self-test's lead", () => LetGo(Reason));
            return;
        }

        if (endsBy is null && Advance())
            return;
        End();
    }

    /// <summary>Takes the next step of the checks. False once they're over or cut short.</summary>
    private bool Advance()
    {
        try
        {
            WatchStage();
            if (cutShort is null && steps!.MoveNext() && cutShort is null)
                return true;
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "[selftest] the run threw");
            Report(SelfTestResult.Fail("run", $"threw {ex.GetType().Name}: {ex.Message}"));
            Stop("a check threw");
        }

        return false;
    }

    /// <summary>Cuts the run short during the GPose checks when Vista stops, GPose ends, or the lead or the partner leaves.</summary>
    private void WatchStage()
    {
        if (!onStage)
            return;
        if (game.State.Stopped)
            FailStopped();
        else if (!Plugin.ClientState.IsGPosing)
            Stop("GPose ended");
        else if (Lead is { } lead && !ActorReading.InGpose(lead))
            Stop("the lead left GPose");
        else if (Partner is { } partner && !ActorReading.InGpose(partner))
            Stop("the partner left GPose");
    }

    /// <summary>Reports that Vista stopped under the run, and cuts it short.</summary>
    private void FailStopped()
    {
        Report(SelfTestResult.Fail("run", $"Vista stopped before the checks ended: {game.State.StopReason}"));
        Stop("Vista stopped");
    }

    /// <summary>Notes that Vista told the player it stopped, for the error handling check.</summary>
    public void NoteStopNotified() => stopNotified = true;

    /// <summary>The checks in order, each yielding once per frame it waits; error handling last, since it leaves Vista stopped.</summary>
    private IEnumerable<int> Run()
    {
        Report(SelfTestRules.TouchPoints(touchPoints()));
        IEnumerable<int>[] checks =
        [
            RoundTrip(),
            MovementLock(),
            GameUiCheck(),
            InputHooks(),
            DryRun(),
            GposeChecks(),
            ErrorHandling(),
        ];
        foreach (var check in checks)
        {
            if (cutShort is not null)
                yield break;
            if (game.State.Stopped)
            {
                FailStopped();
                yield break;
            }

            foreach (var frame in check)
                yield return frame;
        }
    }

    /// <summary>Check 2: writes three known frames through the hook, reads each back before the game's next update, then hands the camera back.</summary>
    private IEnumerable<int> RoundTrip()
    {
        if (CameraAccess.ReadState() is not { } before)
        {
            Report(SelfTestResult.Fail("camera round trip", "the camera couldn't be read"));
            yield break;
        }

        var frames = SelfTestRules.RoundTripFrames(before);
        var waiting = new Queue<CameraState>(frames);
        var readBacks = new List<(CameraState Written, CameraState Read)>();
        CameraState? written = null;
        game.SelfTestHold();
        Plugin.Camera.SelfTestProbe(
            () => written = waiting.TryDequeue(out var next) ? next : null,
            () =>
            {
                if (written is { } wrote && ReadBack() is { } read)
                    readBacks.Add((wrote, read));
                written = null;
            }
        );
        for (var i = 0; i < HookWaitFrames && readBacks.Count < frames.Count; i++)
            yield return i;

        Plugin.Camera.SelfTestProbe(null, null);
        game.Release(Reason);
        yield return 0;
        yield return 0;
        Report(SelfTestRules.CameraRoundTrip(readBacks, frames.Count, before, CameraAccess.ReadState()));
    }

    /// <summary>Check 3: holds the movement lock for a frame, then lets it go.</summary>
    private IEnumerable<int> MovementLock()
    {
        var start = Plugin.Movement.Count;
        Plugin.Movement.Hold();
        yield return 0;
        var held = Plugin.Movement.Count;
        Plugin.Movement.Release();
        yield return 0;
        Report(SelfTestRules.MovementLock(start, held, Plugin.Movement.Count));
    }

    /// <summary>Check 4: hides the game UI and restores it, reading each back a frame later.</summary>
    private IEnumerable<int> GameUiCheck()
    {
        var before = GameUi.Visible;
        if (before != true)
        {
            Report(SelfTestRules.GameUi(before, null, null));
            yield break;
        }

        GameUi.Hide();
        yield return 0;
        var whileHidden = GameUi.Visible;
        GameUi.Restore();
        yield return 0;
        Report(SelfTestRules.GameUi(before, whileHidden, GameUi.Visible));
    }

    /// <summary>Check 5: holds the camera for a frame so the input hooks sync on, then releases so they go off.</summary>
    private IEnumerable<int> InputHooks()
    {
        game.SelfTestHold();
        yield return 0;
        var (whileHeld, total) = Plugin.Input.SelfTestHookState();
        game.Release(Reason);
        yield return 0;
        Report(SelfTestRules.InputHooks(whileHeld, Plugin.Input.SelfTestHookState().Enabled, total));
    }

    /// <summary>Check 6: plays the open scene's selected playlist once through the Director and the camera hook, checking every frame.</summary>
    private IEnumerable<int> DryRun()
    {
        if (SelfTestDryRun.Shot(game.State.PlaylistItems(PlaylistEditing.Selected(game.State.Scene))) is not { } shot)
        {
            Report(SelfTestDryRun.Skipped);
            yield break;
        }

        var run = new SelfTestDryRun(game.State.Scene, CameraAccess.ReadFovLimits()?.Min ?? float.NegativeInfinity);
        var director = new Director(game.Characters);
        director.GoLive(shot);
        (Guid Entry, double Time, CameraState Frame)? written = null;
        var ended = false;
        var hookCalls = 0;
        game.SelfTestHold();
        Plugin.Camera.SelfTestProbe(
            () =>
            {
                if (ended)
                    return null;
                var frame = director.Tick(FrameTime.Seconds * SelfTestDryRun.Speed);
                ended = director.IsFinished;
                written = frame is { } f ? (director.Playlist!.EntryId, director.ShotTime, f) : null;
                return frame;
            },
            () =>
            {
                hookCalls++;
                if (written is { } wrote && ReadBack() is { } read)
                    run.Check(wrote.Entry, wrote.Time, wrote.Frame, read);
                written = null;
            }
        );

        var idle = 0;
        var seen = 0;
        while (!(ended && written is null) && idle < HookWaitFrames)
        {
            idle = hookCalls == seen ? idle + 1 : 0;
            seen = hookCalls;
            yield return 0;
        }

        Plugin.Camera.SelfTestProbe(null, null);
        game.Release(Reason);
        Report(run.Result(finished: ended && written is null));
    }

    /// <summary>The checks run in GPose: sets the stage and runs them, or says why they can't start.</summary>
    private IEnumerable<int> GposeChecks()
    {
        if (GposeRefusal() is { } refusal)
        {
            Say(refusal);
            yield break;
        }

        // Neither is null once that has passed.
        var (lead, partner) = (Lead!, Partner!);

        onStage = true;
        foreach (var frame in stage.Set(lead, partner, Act))
            yield return frame;
        // In the same step as the rows were given, so that the Timeline never takes anyone: these checks hold the lead themselves.
        game.Release(Reason);
        if (stage.Refusal is { } unset)
        {
            Stop(unset);
            yield break;
        }

        var ground = gameSide.Ground(lead);
        Report(ground);
        if (ground.Outcome == SelfTestOutcome.Fail)
        {
            Stop("the ground check failed");
            yield break;
        }

        foreach (var frame in gameSide.Run(lead, Report))
            yield return frame;
        if (gameSide.Refusal is { } refused)
        {
            Stop(refused);
            yield break;
        }

        foreach (var check in SelfTestChecks.InGpose.SkipWhile(check => check != SelfTestChecks.Playback))
            Report(SelfTestResult.Skip(check, "not built yet"));
        onStage = false;
    }

    /// <summary>Why the GPose checks can't start now, or null.</summary>
    private string? GposeRefusal()
    {
        GposeCharacters.List(characters);
        var lead = characters.Find(character => character.Actor.Equals(Lead));
        var partner = characters.Find(character => character.Actor.Equals(Partner));
        return SelfTestChecks.Refusal(
            running: false,
            Plugin.ClientState.IsLoggedIn,
            game.State.Stopped,
            Plugin.BetweenAreas,
            Plugin.ClientState.IsGPosing,
            leadPresent: lead.Actor is not null,
            leadDrawn: lead.Drawn,
            partnerPresent: partner.Actor is not null,
            partnerDrawn: partner.Drawn,
            game.State.LoadRefusal
        );
    }

    /// <summary>Check 7: holds everything as Live does, then makes the camera hook's work throw once and watches Vista stop.</summary>
    private IEnumerable<int> ErrorHandling()
    {
        var uiBefore = GameUi.Visible;
        var counterBefore = Plugin.Movement.Count;
        game.SelfTestHold();
        if (uiBefore == true)
            GameUi.Hide();
        yield return 0;

        Plugin.Camera.SelfTestThrowOnce();
        for (var i = 0; i < StopWaitFrames && !game.State.Stopped; i++)
            yield return i;
        yield return 0;

        var after = new SelfTestAfterFault(
            game.State.StopReason,
            game.State.Mode,
            game.OwnsCamera,
            counterBefore,
            Plugin.Movement.Count,
            uiBefore,
            GameUi.Visible,
            Plugin.Input.SelfTestHookState().Enabled,
            stopNotified
        );
        Report(SelfTestRules.ErrorHandling(after, SessionState.FaultReason(CameraController.Name)));
    }

    /// <summary>Hands everything back as a normal release does, then lets go of everyone, trying again each frame until it's done or has taken too long, and writes the end line; whatever the run did.</summary>
    private void End()
    {
        if (endsBy is null)
        {
            endsBy = Environment.TickCount64 + GameSideChecks.LetGoWait;
            Faults.Attempt("ending the self-test's checks", steps!.Dispose);
            Faults.Attempt("clearing the self-test probe", () => Plugin.Camera.SelfTestProbe(null, null));
            Faults.Attempt("releasing after the self-test", () => game.Release(Reason));
            Faults.Attempt("releasing the movement lock after the self-test", Plugin.Movement.Release);
            Faults.Attempt("restoring the game UI after the self-test", GameUi.Restore);
        }

        try
        {
            LetGo(Reason);
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "[selftest] letting go threw");
            Report(SelfTestResult.Fail("run", $"letting go threw {ex.GetType().Name}: {ex.Message}"));
        }

        // The Timeline lets go of its own once in Off, trying again each frame too.
        if (gameSide.Holds || choreography.HoldsAnyone)
        {
            if (Environment.TickCount64 < endsBy)
                return;
            Report(
                SelfTestResult.Fail("run", $"couldn't let go of everyone within {GameSideChecks.LetGoWait / 1000} s")
            );
        }

        steps = null;
        game.SelfTestRunning = false;
        if (cutShort is { } reason)
            Say(SelfTestReport.CutShort(reason));
        Say(SelfTestReport.Summary(results), SelfTestReport.EndLine(results, game.State.Stopped));
    }

    /// <summary>The camera as the hook last left it, field for field, with no rounding.</summary>
    private static CameraState? ReadBack() =>
        CameraAccess.Capture() is { } raw ? new CameraState(raw.Position, raw.LookAt, raw.Up, raw.Fov) : null;

    /// <summary>Writes a line to the window, and to the log with the tag.</summary>
    private void Say(string line) => Say(line, SelfTestReport.Line(line));

    /// <summary>Writes a line to the window and the log, each in its own form.</summary>
    private void Say(string line, string logged)
    {
        Lines.Add(line);
        Plugin.Log.Information("{Line:l}", logged);
    }
}
#endif
