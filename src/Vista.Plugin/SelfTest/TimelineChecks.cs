#if DEBUG
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using Vista.Core.Choreography;
using Vista.Core.SelfTest;
using Vista.Core.Session;
using Vista.Plugin.Choreography;
using Vista.Plugin.Game;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Windows;

namespace Vista.Plugin.SelfTest;

/// <summary>The checks of the Timeline, made in View by playing and scrubbing the test scene through its own calls. What it places in one frame is judged by what the game holds as the next begins.</summary>
internal sealed class TimelineChecks(GameSession game, ChoreographySession choreography, TimelineWindow window)
{
    /// <summary>How long, in milliseconds, each step waited for is given, and the playhead to move on: taking hold is tried every quarter of a second.</summary>
    private const long StepWait = 5000;

    private const string Lead = "Lead";
    private const string Partner = "Partner";

    // What the last update placed, to be judged as the next begins, and how.
    private readonly List<(ActorRow Row, double Time)> placed = [];
    private Action<ActorRow, double>? judge;

    // Who plays each part, and the target the lead held as this frame began.
    private GposeCharacter? lead;
    private GposeCharacter? partner;
    private ulong? leadTarget;

    /// <summary>Why the checks couldn't go on, or null.</summary>
    public string? Refusal { get; private set; }

    /// <summary>Reads what the game holds of what was placed last frame. Call before the Timeline places anyone.</summary>
    public void Read()
    {
        if (lead is null)
            return;
        leadTarget = ActorReading.Target(lead);
        foreach (var (row, time) in placed)
            judge?.Invoke(row, time);
        placed.Clear();
    }

    /// <summary>Plays and scrubs the timeline with its rows given to <paramref name="leads"/> and <paramref name="partners"/>, ending in Off with both let go, with the Timeline's calls made through <paramref name="act"/> and each result given to <paramref name="report"/>; stops with <see cref="Refusal"/> at the first step that can't go on.</summary>
    public IEnumerable<int> Run(
        GposeCharacter leads,
        GposeCharacter partners,
        Action<Action> act,
        Action<SelfTestResult> report
    )
    {
        (Refusal, lead, partner, leadTarget) = (null, leads, partners, null);
        try
        {
            IEnumerable<int>[] parts =
            [
                Begin(act),
                Play(act, report),
                Scrub(act, report),
                CloseWindow(act, report),
                End(act),
            ];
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
            placed.Clear();
            (judge, lead, partner) = (null, null, null);
            window.IsOpen = true;
        }
    }

    /// <summary>Goes to View with the Timeline open and at its start, and waits for it to hold both actors.</summary>
    private IEnumerable<int> Begin(Action<Action> act)
    {
        game.Release("self-test", CameraMode.View);
        window.IsOpen = true;
        // At least a frame, since the Timeline pauses itself as it notices the mode.
        yield return 0;
        foreach (var frame in Until(() => choreography.PanelOpen))
            yield return frame;
        if (!choreography.PanelOpen)
        {
            Refusal = "the Timeline window didn't open";
            yield break;
        }

        act(choreography.GoToStart);
        var began = Environment.TickCount64;
        foreach (var frame in Until(() => NotHeld() is null))
            yield return frame;
        if (NotHeld() is var (part, row))
        {
            Refusal =
                $"the Timeline didn't take hold of the {part}: {choreography.ProblemOf(row) ?? "it gives no reason"}";
            yield break;
        }

        Plugin.Log.Information(
            "[selftest] the Timeline held both actors {Waited} ms after going to its start",
            Environment.TickCount64 - began
        );
    }

    /// <summary>Plays from the start to the end, judging every frame.</summary>
    private IEnumerable<int> Play(Action<Action> act, Action<SelfTestResult> report)
    {
        var places = new SelfTestPlaces(SelfTestChecks.Playback, Lead, Partner);
        var animations = new SelfTestAnimations(
            (Lead, AskedAnimation.Walk),
            (Lead, AskedAnimation.Emote),
            (Lead, AskedAnimation.Run),
            (Lead, AskedAnimation.Sit),
            (Partner, AskedAnimation.Emote)
        );
        var sitting = new SelfTestSitting(Lead, (byte)CharacterModes.InPositionLoop);
        var looks = new SelfTestLooks(
            SelfTestLooks.Target(Lead),
            SelfTestLooks.Target(Partner),
            SelfTestLooks.Face(Lead)
        );
        judge = (row, time) =>
        {
            var (who, name) = Of(row);
            var read = ActorReading.Of(who);
            CheckPlace(places, row, time, read);
            if (
                AskedAnimation.At(
                    row.Schedule,
                    time,
                    PuppetBody.Walk,
                    PuppetBody.Run,
                    choreography.Emotes.Find,
                    choreography.Seats
                ) is
                { } asked
            )
            {
                animations.Check(name, time, asked, read?.Timeline);
                if (asked.Action == AskedAnimation.Sit && row.Schedule.SittingAt(time) is { } seat)
                    sitting.Check(time, seat, read);
            }

            CheckLooks(looks, row, time);
        };

        act(choreography.TogglePlay);
        if (!choreography.Playing)
        {
            Refusal = "the Timeline didn't play";
            yield break;
        }

        try
        {
            var (head, movedAt) = (choreography.Playhead, Environment.TickCount64);
            while (choreography.Playing)
            {
                yield return 0;
                if (LostHold())
                    yield break;
                placed.AddRange(choreography.Placed);
                if (choreography.Playhead != head)
                    (head, movedAt) = (choreography.Playhead, Environment.TickCount64);
                else if (choreography.Playing && Environment.TickCount64 - movedAt > StepWait)
                {
                    Refusal = $"the Timeline stood still at {Seconds(head)} while playing";
                    yield break;
                }
            }

            if (choreography.Playhead < choreography.End.Seconds - TimelineLength.SameSeconds)
            {
                Refusal = $"the Timeline stopped playing at {Seconds(choreography.Playhead)}, before its end";
                yield break;
            }

            // The last frame placed is read as the next begins.
            yield return 0;
        }
        finally
        {
            foreach (var facts in new[] { places.Facts, animations.Facts, sitting.Facts, looks.Facts })
                Plugin.Log.Information("[selftest] {Facts:l}", facts);
        }

        report(places.Result());
        report(animations.Result());
        report(sitting.Result());
        report(looks.Result());
    }

    /// <summary>Holds the playhead at each time as the ruler's drag does, paused, judging the first frame placed there.</summary>
    private IEnumerable<int> Scrub(Action<Action> act, Action<SelfTestResult> report)
    {
        if (choreography.Playing)
            act(choreography.TogglePlay);
        var places = new SelfTestPlaces(SelfTestChecks.Scrubbing, Lead, Partner);
        judge = (row, time) => CheckPlace(places, row, time, ActorReading.Of(Of(row).Who));
        foreach (var time in SelfTestChecks.ScrubTimes)
        {
            act(() => choreography.Drag(time));
            yield return 0;
            if (LostHold())
                yield break;
            // Judged against the time asked for, not the one the Timeline says it's at.
            placed.AddRange(choreography.Placed.Select(p => (p.Row, time)));
            act(() => choreography.Drag(time));
            yield return 0;
        }

        Plugin.Log.Information("[selftest] {Facts:l}", places.Facts);
        report(places.Result(least: SelfTestChecks.ScrubTimes.Count));
    }

    /// <summary>Closes the window while the timeline plays, judges the lead's target a little later, and opens it again.</summary>
    private IEnumerable<int> CloseWindow(Action<Action> act, Action<SelfTestResult> report)
    {
        judge = null;
        act(() => choreography.Drag(SelfTestChecks.WindowTime));
        yield return 0;
        act(choreography.TogglePlay);
        if (!choreography.Playing)
        {
            Refusal = "the Timeline didn't play from the middle";
            yield break;
        }

        var asked = partner!.Id;
        for (
            var until = Environment.TickCount64 + (long)(SelfTestTimelineRules.Settle * 1000.0);
            leadTarget != asked && Environment.TickCount64 < until;

        )
            yield return 0;
        var before = leadTarget;

        // What the window's own close button sets; it's told it has closed when it's next drawn.
        window.IsOpen = false;
        foreach (var frame in Until(() => !choreography.PanelOpen))
            yield return frame;
        if (choreography.PanelOpen)
        {
            Refusal = "the Timeline window didn't close";
            yield break;
        }

        var closed = Environment.TickCount64;
        double Since() => (Environment.TickCount64 - closed) / 1000.0;
        while (Since() < SelfTestTimelineRules.ClosedSeconds)
        {
            yield return 0;
            if (LostHold())
                yield break;
            if (choreography.Playing)
                continue;
            Refusal = $"the Timeline stopped playing {Seconds(Since())} after its window closed";
            yield break;
        }

        Plugin.Log.Information(
            "[selftest] window closed: the lead's target {Before:l} before and {After:l} after {Closed:0.00} s, asked for {Asked:X}",
            before is { } first ? $"{first:X}" : "not read",
            leadTarget is { } last ? $"{last:X}" : "not read",
            Since(),
            asked
        );
        report(SelfTestTimelineRules.WindowClosed(Since(), asked, before, leadTarget));
        window.IsOpen = true;
        foreach (var frame in Until(() => choreography.PanelOpen))
            yield return frame;
        if (!choreography.PanelOpen)
            Refusal = "the Timeline window didn't open again";
    }

    /// <summary>Pauses, goes to Off and waits for the Timeline to let go of both actors.</summary>
    private IEnumerable<int> End(Action<Action> act)
    {
        if (choreography.Playing)
            act(choreography.TogglePlay);
        game.Release("self-test");
        foreach (var frame in Until(() => !choreography.HoldsAnyone))
            yield return frame;
        if (choreography.HoldsAnyone)
            Refusal = "the Timeline didn't let go of everyone";
    }

    /// <summary>Judges a row's actor by where the schedule has them at <paramref name="time"/> and the ground there.</summary>
    private void CheckPlace(SelfTestPlaces places, ActorRow row, double time, ActorRead? read)
    {
        var scheduled = row.Schedule.At(time);
        places.Check(Of(row).Name, time, scheduled, Ground.Within(scheduled.Position, Footing.Reach), read);
    }

    /// <summary>Judges the target and the expression a row's flags give its actor at <paramref name="time"/>, from each flag on.</summary>
    private void CheckLooks(SelfTestLooks looks, ActorRow row, double time)
    {
        var (who, name) = Of(row);
        var (targets, faces) = (row.Schedule.Actor.Targets, row.Schedule.Actor.Expressions);
        if (targets.IndexAt(time) is { } target && targets.Points[target] is { Value: TargetRow to, Time: var looked })
            looks.CheckTarget(
                name,
                time,
                time - looked,
                (to.Row == SelfTestChecks.LeadRow ? lead : partner)!.Id,
                ActorReading.Target(who)
            );
        if (faces.IndexAt(time) is { } face)
            looks.CheckFace(
                name,
                time,
                time - faces.Points[face].Time,
                choreography.Expressions.Find(faces.Points[face].Value.Emote) is { } expression
                    ? ActorReading.Shows(who, expression)
                    : null
            );
    }

    /// <summary>Who plays a row, and what the lines call them.</summary>
    private (GposeCharacter Who, string Name) Of(ActorRow row) =>
        row.Id == SelfTestChecks.LeadRow ? (lead!, Lead) : (partner!, Partner);

    /// <summary>The first part whose own actor the Timeline doesn't hold, and its row; null when it holds both.</summary>
    private (string Part, int Row)? NotHeld() =>
        !Holds(SelfTestChecks.LeadRow, lead!) ? ("lead", SelfTestChecks.LeadRow)
        : !Holds(SelfTestChecks.PartnerRow, partner!) ? ("partner", SelfTestChecks.PartnerRow)
        : null;

    private bool Holds(int row, GposeCharacter who) => choreography.Holds(row) && choreography.RowOf(who) == row;

    /// <summary>True, with why, once the Timeline has let go of either actor.</summary>
    private bool LostHold()
    {
        if (NotHeld() is not var (part, _))
            return false;
        Refusal = $"the Timeline let go of the {part} at {Seconds(choreography.Playhead)}";
        return true;
    }

    /// <summary>Yields a frame at a time until <paramref name="met"/> or it has taken too long.</summary>
    private static IEnumerable<int> Until(Func<bool> met)
    {
        for (var until = Environment.TickCount64 + StepWait; !met() && Environment.TickCount64 < until; )
            yield return 0;
    }

    private static string Seconds(double time) => FormattableString.Invariant($"{time:0.00} s");
}
#endif
