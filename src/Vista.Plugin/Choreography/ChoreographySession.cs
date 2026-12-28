using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.Session;
using Vista.Plugin.Game;
using Vista.Plugin.Session;
#if DEBUG
using Vista.Core.SelfTest;
#endif

namespace Vista.Plugin.Choreography;

/// <summary>The actors' rows, the timeline's clock, and when the actors are held. The panel only asks; every write to an actor is made from the framework update.</summary>
internal sealed partial class ChoreographySession
{
    private readonly GameSession game;
    private readonly Faults faults;
    private readonly Configuration config;
    private readonly TimelineClock clock = new();
    private readonly ActorCast cast;
    private readonly ChoreographyHistory history;
    private readonly PlacingCues cues = new();
    private readonly ChoreographyFollower follower = new();
    private readonly List<SeenCharacter> seen = [];
    private readonly List<(GposeCharacter Actor, Vector3 Feet)> shown = [];
    private readonly List<(ActorCharacter Who, Vector3 Feet)> drawn = [];
    private EmoteCatalogue? emotes;
    private ExpressionCatalogue? expressions;
    private bool panelOpen;
    private bool dragging;

    // False until the panel first opens: before then the rows are never written into the scene.
    private bool opened;

    private bool wasGposing;
    private CameraMode lastMode;

    // False after the mode or GPose changed, until a frame has passed: what that does to the clock isn't playing or moving it.
    private bool settled;

    // Set by the panel between frames, and taken by the next one.
    private bool moved;
    private bool scrubbed;

    // The row whose start is being dragged, if any.
    private int? startShown;

    public ChoreographySession(GameSession game, Faults faults, Configuration config)
    {
        this.config = config;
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

    /// <summary>The sit, stand-up and poses of <paramref name="kind"/>, or null when the game has none.</summary>
    public SeatEmotes? Seats(SeatKind kind) => Emotes.Seats(kind);

    /// <summary>The game's facial expressions, read the first time they're asked for.</summary>
    public ExpressionCatalogue Expressions => expressions ??= new ExpressionCatalogue();

    /// <summary>Whether the panel is open; opening it puts everyone where the timeline has them, and closing it ends a drag and lets go of nobody.</summary>
    public bool PanelOpen
    {
        get => panelOpen;
        set
        {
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
            DraggingField = false;
            if (value)
                history.Hold();
            else
                EndDrag();
        }
    }

    /// <summary>True while what's being dragged is a field.</summary>
    public bool DraggingField { get; private set; }

    /// <summary>True when actions can be changed: in View or Edit in GPose, with Vista not stopped and no self-test running.</summary>
    public bool CanEdit => TimelineLock.Of(game.State.Mode, Plugin.ClientState.IsGPosing) is null && !Blocked;

    /// <summary>The timeline's end, as of the last frame.</summary>
    public TimelineEnd End { get; private set; } = TimelineLength.Of([], null, playlistLoops: false);

    /// <summary>Where the playhead is drawn, in seconds.</summary>
    public double Playhead => clock.Playhead(End);

    /// <summary>True while time moves on, a camera preview plays together with it, or Live's playlist is held by the slate.</summary>
    public bool Playing =>
        FollowsLive(out var take) && !take.Finished ? game.State.IsPlaying
        : TogetherPlays ? clock.Playing || game.State.IsPlaying
        : clock.Playing;

    /// <summary>True when the panel's Play, Go to start and playhead do something.</summary>
    public bool CanPlay => game.State.Mode != CameraMode.Off && !Blocked;

    private bool Stopped => game.State.Stopped || faults.Any;

    /// <summary>True while Vista is stopped, or a self-test runs and this isn't a call of its own.</summary>
#if DEBUG
    private bool Blocked => Stopped || SelfTestLock.Blocks(game.SelfTestRunning, game.SelfTestActing);
#else
    private bool Blocked => Stopped;
#endif

    /// <summary>The name shown for a row's actor.</summary>
    public string NameOf(int row) => Rows.Find(row)?.ShownName ?? string.Empty;

    /// <summary>Why a row's actor isn't written to, or null when nothing's wrong.</summary>
    public string? ProblemOf(int row) => cast.Of(row)?.Problem;

    /// <summary>True when a row's actor isn't in this GPose.</summary>
    public bool IsMissing(int row) => cast.Of(row) is { IsMissing: true };

#if DEBUG
    /// <summary>True until the Timeline has let go of every actor.</summary>
    public bool HoldsAnyone => cast.HoldsAnyone;

    private readonly List<(ActorRow Row, double Time)> placed = [];

    /// <summary>The rows whose actors the last framework update placed, as they were laid out then, and the time each was placed at.</summary>
    public IReadOnlyList<(ActorRow Row, double Time)> Placed => placed;

    /// <summary>True while the actor of a row is held and written to.</summary>
    public bool Holds(int row) => cast.Of(row) is { Puppet.Holds: true };
#endif

    /// <summary>Plays or pauses: Live where the timeline follows it, or the timeline alone outside it and past a finished playlist.</summary>
    public void TogglePlay()
    {
        if (!CanPlay)
            return;
        if (TogetherPlays)
            PlayTogether();
        else if (FollowsLive(out var take) && (!take.Finished || clock.AtEnd(End)))
            game.TogglePlay();
        else if (clock.Playing)
            clock.Pause();
        else
            clock.Play(End);
    }

    /// <summary>True when Play and Go to start move the camera with the actors in Edit.</summary>
    public bool WithCamera => config.PlayWithCamera;

    /// <summary>Sets whether Play moves the camera, and while the actors play in Edit starts or stops the camera to match.</summary>
    public void SetWithCamera(bool on)
    {
        config.PlayWithCamera = on;
        config.Save();
        if (!CanPlayTogether || !clock.Playing)
            return;
        if (!on)
        {
            if (game.State.IsPlaying)
                game.StopPlay();
        }
        else if (!game.State.IsPlaying)
            game.PlayAlong(() => clock.Time);
    }

    private bool TogetherPlays => WithCamera && CanPlayTogether && game.State.CanStart;

    /// <summary>True in Edit, where the camera's preview and the timeline can play together.</summary>
    public bool CanPlayTogether => CanPlay && game.State.Mode == CameraMode.Editing;

    /// <summary>In Edit, plays or pauses the timeline with the camera following it on the edited track.</summary>
    private void PlayTogether()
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

    /// <summary>In Edit, plays the timeline from its start with the camera following it on the edited track while either plays, otherwise puts both at their start and stays paused.</summary>
    private void GoToStartTogether()
    {
        if (!CanPlayTogether)
            return;
        if (game.State.IsPlaying || clock.Playing)
        {
            game.PlayAlong(() => clock.Time);
            if (!game.State.Transport.Following)
                return;
            clock.Restart();
        }
        else
        {
            if (!game.State.CanGoToStart)
                return;
            game.GoToStart();
            clock.Seek(0.0);
        }

        moved = true;
    }

    /// <summary>Plays from the start while playing, otherwise goes to it and stays paused: Live where the timeline follows it, or the timeline alone.</summary>
    public void GoToStart()
    {
        if (!CanPlay)
            return;
        if (TogetherPlays)
        {
            GoToStartTogether();
            return;
        }

        var playing = Playing;
        if (FollowsLive(out _))
        {
            if (playing)
                game.RestartPlay();
            else
                game.GoToStart();
        }
        else if (playing)
        {
            clock.Restart();
        }
        else
        {
            clock.Seek(0.0);
        }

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
        Faults.Attempt("writing the timeline into the scene", () => Follow());
    }

    /// <summary>Puts the actors where the timeline has them. Runs each framework update, after the keys.</summary>
    public void Place()
    {
#if DEBUG
        placed.Clear();
#endif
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

        var (restart, asks, scrubbing) = cues.Next(
            settled,
            scrubbed,
            liveScrubbing: game.State.CurrentTake is { Scrubbing: true },
            clock.Playing,
            clock.Time,
            moved
        );
        if (asks && game.State.Mode != CameraMode.Off && Plugin.ClientState.IsGPosing)
            cast.AskAll();
        settled = true;
        moved = false;
        scrubbed = false;

        if (!Dragging)
            cast.TakeAsked(panelOpen ? seen : null);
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
            var direction = ActorDirection.At(row.Schedule, time, Emotes.Find, Seats);
            var gaze = GazeOf(direction.Gaze);
            var face = direction.Face is { } id ? Expressions.Find(id) : null;
            var aimAt = direction.Aim is null ? null : GazeOf(direction.Aim)?.Character;
            actor.Puppet.Place(direction, gaze, face, aimAt, still: dragging || !clock.Playing, dragging, restart);
#if DEBUG
            placed.Add((row, time));
#endif
            // One who's gone joins in again when they're back.
            actor.Asked |= !actor.Puppet.Busy;
            if (actor.Puppet.Measured is { } measure)
                actor.Lengths?.Saw(measure);
            if (!Dragging && actor.Lengths is { Changed: true } lengths)
                Rows.Relay(row.Id, lengths.Runs(), Emotes.Find);
        }
        catch (Exception ex)
        {
            cast.Fault("placing an actor", actor, ex);
        }
    }

    /// <summary>Where <paramref name="target"/> is for an actor to look at: a row's actor or a character by game object id, or the camera's position; nobody when they aren't there, and null for no target.</summary>
    private GazeOrder? GazeOf(ActorTarget? target) =>
        target switch
        {
            null => null,
            TargetRow { Row: var id } => new GazeOrder(IdOf(id), null),
            TargetCharacter { Who: var who } => new GazeOrder(
                Rows.RowOf(who) is { } row ? IdOf(row.Id) : IdOf(who),
                null
            ),
            TargetCamera => new GazeOrder(null, CameraAccess.ReadState()?.Position),
            _ => new GazeOrder(null, null),
        };

    /// <summary>The game object id of a row's actor, or null when they aren't there.</summary>
    private ulong? IdOf(int row) => cast.Of(row) is { Target: { } bound, IsMissing: false } ? bound.Id : null;

    /// <summary>The game object id of the first drawn character in GPose who resembles <paramref name="who"/>, or null.</summary>
    private ulong? IdOf(ActorCharacter who)
    {
        foreach (var character in seen)
            if (character.Drawn && character.Actor.Who().Resembles(who))
                return character.Actor.Id;
        return null;
    }

    /// <summary>Reads who's in GPose while the panel is open or a row targets a character, tells the rows where they stand, and looks there for rows' actors that aren't found.</summary>
    private void ReadActors()
    {
        shown.Clear();
        seen.Clear();
        drawn.Clear();
        if (panelOpen || Rows.SeesCharacters)
            GposeCharacters.List(seen);
        foreach (var actor in seen)
        {
            if (!actor.Drawn)
                continue;
            if (panelOpen)
                shown.Add((actor.Actor, actor.Feet));
            drawn.Add((actor.Actor.Who(), actor.Feet));
        }

        Rows.Seen(drawn);
        if (panelOpen && Plugin.ClientState.IsGPosing)
            cast.Look(seen);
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
