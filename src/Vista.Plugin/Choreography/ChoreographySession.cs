#if DEBUG
using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.Session;
using Vista.Plugin.Game;
using Vista.Plugin.Session;

namespace Vista.Plugin.Choreography;

/// <summary>The actors' rows, the timeline's clock, and when the actors are held. The panel only asks; every write to an actor is made from the framework update.</summary>
internal sealed partial class ChoreographySession
{
    /// <summary>How many framework updates in a row may pass undrawn before whatever the mouse holds counts as let go.</summary>
    public const int MostUndrawn = 10;

    /// <summary>How often, in milliseconds, rows whose actor isn't found are looked for while the panel is open.</summary>
    private const long MatchEvery = 250;

    private readonly GameSession game;
    private readonly Faults faults;
    private readonly TimelineClock clock = new();
    private readonly ActorCast cast;
    private readonly ChoreographyHistory history;
    private readonly List<SeenCharacter> seen = [];
    private List<(GposeCharacter Actor, Vector3 Feet)> shown = [];
    private List<(GposeCharacter Actor, Vector3 Feet)> spare = [];
    private EmoteCatalogue? emotes;
    private bool panelOpen;
    private bool dragging;

    // False until the panel first opens: before then no actor is taken and nothing is written into the scene.
    private bool opened;
    private long lastMatch;

    private bool wasGposing;
    private CameraMode lastMode;

    // False after the mode or GPose changed, until a frame has passed: what that does to the clock isn't playing or moving it.
    private bool settled;

    // Set by the panel between frames, and taken by the next one.
    private bool moved;
    private bool scrubbed;

    // As of the last frame placed, to see playing begin, time go back and a scrub end.
    private bool wasPlaying;

    // The row whose start is being dragged, if any.
    private int? startShown;
    private bool wasScrubbing;
    private double lastTime;

    public ChoreographySession(GameSession game, Faults faults)
    {
        this.game = game;
        this.faults = faults;
        cast = new ActorCast(Rows, faults);
        history = new ChoreographyHistory(
            () => ChoreographyStep.Of(game.State.Scene, Rows.Snapshot()),
            RestoreStep,
            game.State.EditOrder
        );
        game.State.ChoreographiesReanchored += (_, e) => history.Reanchor(e.From, e.To);
    }

    /// <summary>The actors' rows and which is selected.</summary>
    public ActorRows Rows { get; } = new();

    /// <summary>The characters in GPose and where they're seen to stand, as of the last framework update; none while the panel is closed.</summary>
    public IReadOnlyList<(GposeCharacter Actor, Vector3 Feet)> Actors => shown;

    /// <summary>The game's emotes, read the first time they're asked for.</summary>
    public EmoteCatalogue Emotes => emotes ??= new EmoteCatalogue();

    /// <summary>Whether the panel is open; opening it puts everyone where the timeline has them, and closing it ends a drag and lets go of nobody.</summary>
    public bool PanelOpen
    {
        get => panelOpen;
        set
        {
            // Opening it puts everyone where the timeline has them.
            moved |= value && !panelOpen;
            opened |= value;
            panelOpen = value;
            Dragging &= value;
        }
    }

    /// <summary>Whether a block, an edge or a start is being dragged: until it's let go every actor is held still, nobody new is taken, and nothing is laid out again for other emote lengths. The whole drag is one step to undo.</summary>
    public bool Dragging
    {
        get => dragging;
        set
        {
            if (value == dragging)
                return;
            Follow();
            dragging = value;
            if (value)
                history.Hold();
            else
                EndDrag();
        }
    }

    /// <summary>True when actions can be changed: in View or Edit in GPose, with Vista not stopped and no self-test running.</summary>
    public bool CanEdit =>
        game.State.Mode is CameraMode.View or CameraMode.Editing
        && Plugin.ClientState.IsGPosing
        && !Stopped
        && !game.SelfTestRunning;

    /// <summary>The timeline's end, as of the last frame.</summary>
    public TimelineEnd End { get; private set; } = TimelineLength.Of([], null, playlistLoops: false);

    /// <summary>Where the playhead is drawn, in seconds.</summary>
    public double Playhead => clock.Playhead(End);

    /// <summary>True while time moves on, or Live's playlist is held by the slate.</summary>
    public bool Playing => FollowsLive(out var take) && !take.Finished ? game.State.IsPlaying : clock.Playing;

    /// <summary>True when the panel's Play, Restart and playhead do something.</summary>
    public bool CanPlay => game.State.Mode != CameraMode.Off && !Stopped && !game.SelfTestRunning;

    private bool Stopped => game.State.Stopped || faults.Any;

    /// <summary>The name shown for a row's actor.</summary>
    public string NameOf(int row) => cast.Of(row)?.Name ?? string.Empty;

    /// <summary>Why a row's actor isn't written to, or null when nothing's wrong.</summary>
    public string? ProblemOf(int row) => cast.Of(row)?.Problem;

    /// <summary>True when a row's actor isn't in this GPose.</summary>
    public bool IsMissing(int row) => cast.Of(row) is { IsMissing: true };

    /// <summary>Plays or pauses: Live where the timeline follows it, or the timeline alone outside it and past a finished playlist.</summary>
    public void TogglePlay()
    {
        if (!CanPlay)
            return;
        if (FollowsLive(out var take) && (!take.Finished || clock.AtEnd(End)))
            game.TogglePlay();
        else if (clock.Playing)
            clock.Pause();
        else
            clock.Play(End);
    }

    /// <summary>True in Edit, where the camera's preview and the timeline can play together.</summary>
    public bool CanPlayTogether => CanPlay && game.State.Mode == CameraMode.Editing;

    /// <summary>In Edit, plays or pauses the timeline with the camera following it on the edited track.</summary>
    public void PlayTogether()
    {
        if (!CanPlayTogether)
            return;
        if (game.State.IsPlaying || clock.Playing)
        {
            if (game.State.IsPlaying)
                game.StopPlay();
            clock.Pause();
            return;
        }

        game.PlayAlong(() => clock.Time);
        if (game.State.Transport.Following)
            clock.Play(End);
    }

    /// <summary>In Edit, plays the timeline from its start with the camera following it on the edited track.</summary>
    public void RestartTogether()
    {
        if (!CanPlayTogether)
            return;
        game.PlayAlong(() => clock.Time);
        if (!game.State.Transport.Following)
            return;
        clock.Restart();
        moved = true;
    }

    /// <summary>Plays from the start: Live where the timeline follows it, or the timeline alone.</summary>
    public void Restart()
    {
        if (!CanPlay)
            return;
        if (FollowsLive(out _))
            game.RestartPlay();
        else
            clock.Restart();
        moved = true;
    }

    /// <summary>Plays from the start while playing, otherwise goes to it and stays paused: Live where the timeline follows it, or the timeline alone.</summary>
    public void GoToStart()
    {
        if (Playing)
        {
            Restart();
            return;
        }

        if (!CanPlay)
            return;
        if (FollowsLive(out _))
            game.GoToStart();
        else
            clock.Seek(0.0);
        moved = true;
    }

    /// <summary>Puts the playhead at <paramref name="time"/> while it's dragged, pausing Live there too; call each frame it's held.</summary>
    public void Drag(double time)
    {
        if (!CanPlay)
            return;
        if (FollowsLive(out _))
            game.State.SeekLive(time);
        clock.Seek(time);
        scrubbed = true;
    }

    /// <summary>Lets go of the actors that must be, keeps the rows and the scene in step, and notices the mode and GPose changing. Runs each framework update before anything else of the choreography's, and again before placing them.</summary>
    public void Watch()
    {
        cast.Watch(LetGoReason());
        Follow();
        Dragging &= !Stopped;

        var mode = game.State.Mode;
        var gposing = Plugin.ClientState.IsGPosing;
        if (mode == lastMode && gposing == wasGposing)
            return;
        clock.Pause();
        moved = true;
        if (mode != lastMode && mode == CameraMode.Live)
            clock.Seek(0.0);
        lastMode = mode;
        wasGposing = gposing;
        settled = false;
        Dragging = false;
        cast.AskNone();
    }

    /// <summary>Lets go of every actor, or forgets them once GPose has ended, when Vista stops or unloads.</summary>
    public void LetGo(string reason)
    {
        Dragging = false;
        clock.Pause();
        cast.LetGo(reason);
    }

    /// <summary>Lets go of every actor for the last time, forgetting those that can't be put back now, and writes the rows into the scene before it's saved.</summary>
    public void Unload()
    {
        LetGo("plugin unload");
        cast.Forget("it couldn't be put back before unloading");
        Faults.Attempt("writing the choreography into the scene", () => Follow());
    }

    /// <summary>Puts the actors where the timeline has them. Runs each framework update, after the keys.</summary>
    public void Place()
    {
        Watch();
        ReadActors();
        FollowGait();
        if (Stopped)
            return;
        ReadEnd();
        PlaceActors();
    }

    /// <summary>Moves the timeline on by a frame of <paramref name="dt"/>, which Live began at <paramref name="before"/>. Runs from the camera hook, after Live's own frame.</summary>
    public void MoveOn(LiveTake? before, float dt)
    {
        if (Stopped || game.State.Mode == CameraMode.Off)
            return;
        if (before is { } was && game.State.CurrentTake is { } now)
            clock.Follow(was, now, dt, End);
        else
            clock.Advance(dt, End);
    }

    /// <summary>Takes hold of the actors that are to be taken and places every one that's held.</summary>
    private void PlaceActors()
    {
        if (game.State.Transport.Following && !clock.Playing)
            game.StopPlay();

        if (game.State.CurrentTake is { } take)
            clock.Follow(take, take, 0.0, End);

        var scrubbing = scrubbed || game.State.CurrentTake is { Scrubbing: true };
        var plays = settled && !scrubbing && clock.Playing;
        var began = plays && !wasPlaying;
        var wentBack = plays && clock.Time < lastTime;
        var scrubs = scrubbing && (!wasScrubbing || clock.Time != lastTime);
        var restart = began || wentBack || (moved && !scrubbing) || (wasScrubbing && !scrubbing);
        var asks = began || wentBack || moved || scrubs;
        if (asks && opened && game.State.Mode != CameraMode.Off && Plugin.ClientState.IsGPosing)
            cast.AskAll();
        settled = true;
        moved = false;
        scrubbed = false;
        wasPlaying = clock.Playing;
        wasScrubbing = scrubbing;
        lastTime = clock.Time;

        if (!Dragging && opened)
            cast.TakeAsked();
        for (var i = 0; i < Rows.Rows.Count && !Stopped; i++)
            Place(Rows.Rows[i], scrubbing || Dragging, restart);
    }

    /// <summary>Puts a row's actor where the timeline has them, when they're held.</summary>
    private void Place(ActorRow row, bool dragging, bool restart)
    {
        if (cast.Of(row.Id) is not { Puppet.Holds: true } actor)
            return;
        try
        {
            // One whose start is dragged stands at it, to show where they begin.
            var time = row.Id == startShown ? 0.0 : clock.Time;
            var moment = row.Schedule.At(time);
            var emote = moment.Emote is { } action ? Emotes.Find(action.Emote) : null;
            var weapon = Weapon.At(row.Schedule, time, id => Emotes.Find(id)?.Weapon ?? WeaponChange.None);
            actor.Puppet.Place(moment, emote, weapon, still: dragging || !clock.Playing, dragging, restart);
            // One who's gone joins in again when they're back.
            actor.Asked |= !actor.Puppet.Busy;
            if (actor.Puppet.Measured is { } measure)
                actor.Lengths?.Saw(measure);
            if (!Dragging && actor.Lengths is { Changed: true } lengths)
                Rows.Relay(row.Id, lengths.Runs());
        }
        catch (Exception ex)
        {
            cast.Fault("placing an actor", actor, ex);
        }
    }

    /// <summary>Reads who's in GPose while the panel is open, and looks there for rows' actors that aren't found.</summary>
    private void ReadActors()
    {
        var now = Environment.TickCount64;
        if (panelOpen && Plugin.ClientState.IsGPosing && now - lastMatch >= MatchEvery)
        {
            lastMatch = now;
            cast.Match();
        }

        // Filled apart, so that whoever still has the last one sees no change in it.
        spare.Clear();
        seen.Clear();
        if (panelOpen)
            GposeCharacters.List(seen);
        foreach (var actor in seen)
            if (actor.Drawn)
                spare.Add((actor.Actor, actor.Feet));
        (shown, spare) = (spare, shown);
    }

    /// <summary>Why every held actor must be let go of now, or null.</summary>
    private string? LetGoReason() =>
        !Plugin.ClientState.IsLoggedIn ? "logged out"
        : Stopped ? "Vista stopped"
        : game.State.Mode == CameraMode.Off ? "Off"
        : null;

    /// <summary>True in Live without the switchboard, where the timeline follows the playlist.</summary>
    private bool FollowsLive(out LiveTake take)
    {
        take = game.State.CurrentTake ?? default;
        return game.State.CurrentTake is not null;
    }

    /// <summary>Reads the timeline's end. The playlist is read only when it's needed, so editing a scene isn't slowed.</summary>
    private void ReadEnd()
    {
        var needed = panelOpen || game.State.Mode == CameraMode.Live || AnyListed();
        var row = needed ? game.State.SelectedPlaylistRow : null;
        End = TimelineLength.Of(Rows.Ends, row?.Timeline, row?.Loops ?? false);
    }

    private bool AnyListed()
    {
        for (var i = 0; i < Rows.Rows.Count; i++)
            if (Rows.Rows[i].Listed)
                return true;
        return false;
    }
}
#endif
