using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Choreography;
using Vista.Core.Editing;
using Vista.Core.Scenes;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Aiming;
using Vista.Core.Tracks.Playback;
using Vista.Core.Tracks.Timing;

namespace Vista.Core.Session;

/// <summary>The mode, what Live plays (the selected playlist, or the switchboard when the scene uses it), the scene and the edited track: the rules for moving between modes, and every edit as one undo step.</summary>
public sealed class SessionState
{
    private readonly History<EditSnapshot> history;
    private readonly Func<Vector3, float?> groundBelow;
    private readonly NearbyCharacters? aimTargets;
    private readonly EvaluatorCache liveStartEvaluator = new();
    private readonly SwitchboardPlayer live;
    private readonly Director playlistDirector;
    private readonly Func<SlateSettings> slateSettings;
    private bool slateUnseen;
    private EditSnapshot? liveEditStart;

    // The point linked to the camera, which counts only while the live edit it began is on, and the frame it handed the camera until the camera moves from it.
    private int? linked;
    private CameraState? linkHanded;

    // The field whose live edit is on, which counts only while that edit is.
    private uint? liveField;

    /// <summary>How far, in yalms or radians, the camera can be from the frame a link handed it and still not have moved: round-off, and less than anyone could see.</summary>
    private const float LinkRoundOff = 1e-3f;
    private CameraState? heldFrame;
    private CameraState? heldSteady;
    private Scene? playlistRowScene;
    private (PlaylistTimeline Timeline, bool Loops)? playlistRow;
    private Scene openScene = ChoreographyEditing.Follow(SceneEditing.New());

    /// <summary>A session; <paramref name="groundBelow"/> finds the ground's height under a world point, or null when it can't, <paramref name="aimTargets"/> finds watched or followed characters, and <paramref name="slateSettings"/> reads the slate's settings, all off without it.</summary>
    public SessionState(
        Func<Vector3, float?>? groundBelow = null,
        NearbyCharacters? aimTargets = null,
        Func<SlateSettings>? slateSettings = null
    )
    {
        this.groundBelow = groundBelow ?? (_ => null);
        this.aimTargets = aimTargets;
        this.slateSettings = slateSettings ?? (() => default);
        history = new History<EditSnapshot>(EditOrder);
        live = new SwitchboardPlayer(
            this,
            new Director(aimTargets),
            remembers: true,
            () => Scene.Switchboard.Live,
            air => Scene = Scene with { Switchboard = Scene.Switchboard with { Live = air } }
        );
        playlistDirector = new Director(aimTargets);
        Selection = new SelectionState(this);
        World = new WorldView(this, aimTargets);
        Transport = new Transport(this, aimTargets);
        EditedTrackId = Scene.Tracks[0].Id;
    }

    public CameraMode Mode { get; private set; }

    /// <summary>True while the scene uses its switchboard, so Live plays Program rather than the selected playlist.</summary>
    public bool UsesBoard => Scene.Switchboard.Enabled;

    /// <summary>The switchboard player for the mode: Live's in Live, Edit's throwaway one in Edit, otherwise null; always null while the scene doesn't use its switchboard.</summary>
    public SwitchboardPlayer? Board =>
        !UsesBoard
            ? null
            : Mode switch
            {
                CameraMode.Live => live,
                CameraMode.Editing => Transport.Board,
                _ => null,
            };

    /// <summary>The Program and Next slots the switchboard shows: the mode's player's, or the scene's saved Live ones in Off and View; neither while the scene doesn't use its switchboard.</summary>
    public (int? Program, int? Next) ShownAir =>
        !UsesBoard ? (null, null)
        : Board is { } board ? (board.Program, board.Next)
        : (Scene.Switchboard.Live.Program, Scene.Switchboard.Live.Next);

    /// <summary>The selected playlist as Live plays it, for its scrub bar; null unless in Live with the scene not using its switchboard.</summary>
    public IPlayingShot? LivePlaylist => Mode == CameraMode.Live && !UsesBoard ? playlistDirector : null;

    /// <summary>Where the playlist Live plays is; null unless in Live with the scene not using its switchboard.</summary>
    public LiveTake? CurrentTake =>
        LivePlaylist is null
            ? null
            : new LiveTake(
                playlistDirector.AtStart,
                Slate.Holding,
                playlistDirector.IsPaused,
                playlistDirector.IsFinished,
                playlistDirector.Scrubbing,
                playlistDirector.Head
            );

    /// <summary>The selected playlist laid end to end and whether it loops, in every mode; null while the scene uses its switchboard or with nothing to play. The same timeline until the scene changes.</summary>
    public (PlaylistTimeline Timeline, bool Loops)? SelectedPlaylistRow
    {
        get
        {
            if (!ReferenceEquals(playlistRowScene, Scene))
            {
                playlistRow = BuildPlaylistRow();
                playlistRowScene = Scene;
            }

            return playlistRow;
        }
    }

    /// <summary>The slate Live's playlist waits for and ends on.</summary>
    public Slate Slate { get; } = new();

    /// <summary>True in Live, not using the switchboard, with either slate on.</summary>
    public bool SlateReady => LivePlaylist is not null && slateSettings() is { Start: true } or { End: true };

    /// <summary>The selected playlist's entry Live is playing; null unless in Live with the scene not using its switchboard.</summary>
    public PlaylistEntry? PlayingEntry =>
        LivePlaylist is not null && playlistDirector.Playlist is { } playing
            ? PlaylistEditing.Selected(Scene).Entries.FirstOrDefault(e => e.Id == playing.EntryId)
            : null;

    /// <summary>What hovering switchboard slot <paramref name="slot"/> says: to turn the switchboard on while it is off, the slot's hint while there is a switchboard to drive, otherwise null.</summary>
    public string? SlotHint(int slot) => !UsesBoard || Board is not null ? SwitchboardEditing.Hint(Scene, slot) : null;

    /// <summary>What an empty Program says to do while there is a switchboard to drive, or null with a shot on Program or none to drive.</summary>
    public string? ProgramPrompt =>
        Board is not { Program: null } ? null
        : Scene.Switchboard.DirectCut ? SwitchboardEditing.DirectCutPrompt
        : SwitchboardEditing.CutPrompt;

    /// <summary>What's selected while editing.</summary>
    public SelectionState Selection { get; }

    /// <summary>The scene's tracks as they stand in the world.</summary>
    public WorldView World { get; }

    /// <summary>The Edit previews (the edited track's and the switchboard's), their tools and the edited track's scrub head.</summary>
    public Transport Transport { get; }

    /// <summary>The tracks being edited, their order and which are hidden; setting it makes the selected choreography refer to the selected playlist.</summary>
    public Scene Scene
    {
        get => openScene;
        private set
        {
            Transport.FollowSlots(openScene.Switchboard.Slots, value.Switchboard.Slots);
            var used = openScene.Switchboard.Enabled;
            openScene = ChoreographyEditing.Follow(value);
            if (Mode != CameraMode.Editing || used == value.Switchboard.Enabled)
                return;
            if (used)
                Transport.DropBoard();
            else
                Transport.OpenBoard();
        }
    }

    /// <summary>The Id of the track the editor works on.</summary>
    public Guid EditedTrackId { get; private set; }

    /// <summary>How many scenes have been loaded, one more on every <see cref="LoadScene"/>.</summary>
    public int SceneLoads { get; private set; }

    /// <summary>Raised with the anchor before and after whenever a scene step, or its undo or redo, re-expresses the choreographies so their actors stay where they are.</summary>
    public event EventHandler<ReanchoredEventArgs>? ChoreographiesReanchored;

    /// <summary>The edited track as stored, local to its anchor.</summary>
    private Track Local
    {
        get => SceneEditing.Get(Scene, EditedTrackId);
        set => Scene = SceneEditing.Replace(Scene, value);
    }

    /// <summary>The edited track as stored, local to its anchor; a new instance only when it is edited.</summary>
    public Track StoredTrack => Local;

    /// <summary>The edited track in the world as the editor shows it; Edit builds it.</summary>
    public Track Track => World.Shown(Local);

    /// <summary>The track's length in seconds: its last compiled key, or 0 with no points.</summary>
    public double Duration => World.Evaluator.Duration;

    /// <summary>True while the character is locked and flight keys and zoom are blocked.</summary>
    public bool LocksInput => !Released;

    /// <summary>True in Off and View, where the game has its camera.</summary>
    public bool Released => Mode is CameraMode.Off or CameraMode.View;

    /// <summary>True while a preview is running in Edit, or Live's shot is running and neither paused nor finished, or held by the slate.</summary>
    public bool IsPlaying =>
        Transport.Previewing
        || (Mode == CameraMode.Live && (UsesBoard ? live.IsPlaying : playlistDirector.IsPlaying || Slate.Holding));

    /// <summary>True while editing with a step to undo, or a live edit that has changed something.</summary>
    public bool CanUndo => Mode == CameraMode.Editing && (history.CanUndo || LiveEditChanged);

    /// <summary>True while editing with a step to redo, until a live edit changes something.</summary>
    public bool CanRedo => Mode == CameraMode.Editing && history.CanRedo && !LiveEditChanged;

    /// <summary>Stamps the scene's edits, and those of whatever else is undone in one order with them.</summary>
    public EditOrder EditOrder { get; } = new();

    /// <summary>When the step Undo would take was recorded or redone, later than any while a live edit has changed something; null with none and outside Edit.</summary>
    public long? UndoStamp =>
        Mode != CameraMode.Editing ? null
        : LiveEditChanged ? long.MaxValue
        : history.UndoStamp;

    /// <summary>When the step Redo would take was undone; null with none, once anything was edited since, while a live edit has changed something and outside Edit.</summary>
    public long? RedoStamp => Mode == CameraMode.Editing && !LiveEditChanged ? history.RedoStamp : null;

    /// <summary>True in Edit with the scene or a track anchor selected: whether <see cref="MoveAnchorTo"/> can run.</summary>
    public bool CanMoveAnchor => Mode == CameraMode.Editing && Selection.Anchor is AnchorKind.Scene or AnchorKind.Track;

    /// <summary>True until Vista has stopped, when the scene uses its switchboard or the selected playlist has an entry that can play.</summary>
    public bool CanGoLive => !Stopped && (UsesBoard || PlaylistEditing.CanPlay(Scene, PlaylistEditing.Selected(Scene)));

    /// <summary>Why Live can't be entered, or null when it can.</summary>
    public string? LiveRefusal =>
        Stopped ? StopMessage
        : CanGoLive ? null
        : NothingInPlaylist;

    /// <summary>Why a preview is refused outside a live edit.</summary>
    private const string NoLiveEdit = "No live edit is in progress.";

    /// <summary>Why a track edit is refused outside Edit.</summary>
    private const string TrackOnlyWhileEditing = "The track can only change while editing.";

    /// <summary>Why a switchboard change is refused in Off and View.</summary>
    private const string SwitchboardOnlyInEditOrLive = "The switchboard can only change in Edit or Live.";

    /// <summary>Why a switchboard change is refused while the scene doesn't use its switchboard.</summary>
    private const string TurnOnUseSwitchboard = "Turn on Use switchboard first.";

    /// <summary>Why Live can't be entered while the selected playlist has nothing to play.</summary>
    private const string NothingInPlaylist = "Add a track with points to the playlist.";

    /// <summary>Why Use switchboard is refused outside Edit.</summary>
    private const string UseSwitchboardOnlyInEdit = "Use switchboard can only change in Edit.";

    /// <summary>Why an edit of the selected point is refused with none selected.</summary>
    private const string SelectAPoint = "Select a point first.";

    /// <summary>Why an edit of the selected anchor is refused with none selected.</summary>
    private const string SelectAnchorFirst = "Select an anchor first.";

    /// <summary>Why a Follow Target point can't be placed while its character isn't found.</summary>
    private const string CharacterNotFound = "Character not found.";

    /// <summary>Why a choreography change was refused: Vista is Off or Live.</summary>
    private const string ChoreographiesOnlyInViewOrEdit = "Timelines can only change in View or Edit.";

    /// <summary>What the player is told once Vista has stopped, and why Edit and Live are refused.</summary>
    public const string StopMessage =
        "Vista has stopped. Reload it in /xlplugins, or check for an update if that doesn't help.";

    /// <summary>True once a fault or a failed touch point has stopped Vista; only reloading the plugin clears it.</summary>
    public bool Stopped => StopReason is not null;

    /// <summary>Why Vista first stopped, for the log; null until it stops.</summary>
    public string? StopReason { get; private set; }

    /// <summary>Stops Vista after a fault at <paramref name="where"/>. True when this is the first stop, so the player is told.</summary>
    public bool ReportFault(string where) => Halt(FaultReason(where));

    /// <summary>The stop reason for a fault at <paramref name="where"/>.</summary>
    public static string FaultReason(string where) => $"fault in {where}";

    /// <summary>Takes a touch point's startup check; a failed one stops Vista. True when this is the first stop, so the player is told.</summary>
    public bool ReportTouchPoint(string name, bool passed) => !passed && Halt($"{name} unavailable");

    /// <summary>Releases to Off and refuses Edit and Live from now on, keeping the first reason.</summary>
    private bool Halt(string reason)
    {
        Release();
        if (Stopped)
            return false;
        StopReason = reason;
        return true;
    }

    /// <summary>True when Play has something to do: the edited track's points in Edit, Live's playlist or a shot on Program in Live, otherwise going Live.</summary>
    public bool CanStart =>
        Mode switch
        {
            CameraMode.Editing => TrackEditing.CanPlay(Local),
            CameraMode.Live => UsesBoard ? live.HasProgram : playlistDirector.IsLive,
            _ => CanGoLive,
        };

    /// <summary>True when Go to start has something to act on, which Off and View never do.</summary>
    public bool CanGoToStart => !Released && CanStart;

    /// <summary>True in Edit while no preview is on the game camera: none plays, or the edited track's plays on the ghost. The overlay takes clicks and shows the gizmo.</summary>
    public bool OverlayEditable =>
        Mode == CameraMode.Editing
        && !CleanFeed
        && !Transport.BoardPreviewing
        && (Transport.Ghost || !Transport.Previewing);

    /// <summary>True when the tracks are drawn over the game: in View, and in Edit while no preview is on the game camera, unless clean feed is on.</summary>
    public bool OverlayShown => (Mode == CameraMode.View && !CleanFeed) || OverlayEditable;

    /// <summary>True while the guides and track drawings are hidden; not saved, so it starts off.</summary>
    public bool CleanFeed { get; set; }

    /// <summary>True when the framing guides draw: in View, Edit and Live, unless clean feed is on.</summary>
    public bool GuidesShown => Mode != CameraMode.Off && !CleanFeed;

    /// <summary>Why a point can't be taken from the camera now, or null.</summary>
    public string? AddPointRefusal =>
        Mode != CameraMode.Editing ? "Points can only be added while editing."
        : Transport.Scrubbing ? "Points cannot be added while scrubbing."
        : null;

    /// <summary>The edited Follow Target track's offset as an orbit round its character, or null unless it follows with its one point.</summary>
    public Orbit? FollowOrbit =>
        Local is { Aim: AimMode.FollowTarget, Points.Count: 1 } local
            ? Tracks.Aiming.FollowOrbit.Of(local.Points[0])
            : null;

    /// <summary>Enters editing; from Live, stops what it played, storing where a Program shot had got to. Refused once Vista has stopped.</summary>
    public EditOutcome Edit()
    {
        if (Stopped)
            return EditOutcome.Refused;
        Transport.StopPreview();
        switch (Mode)
        {
            case CameraMode.Editing:
                return EditOutcome.Unchanged;
            case CameraMode.Live:
                Transport.DropScrub();
                Transport.DropHandOff();
                OpenEditBoard();
                LeaveLive();
                Mode = CameraMode.Editing;
                return EditOutcome.FromLive;
            default:
                Transport.DropScrub();
                Transport.DropHandOff();
                OpenEditBoard();
                Mode = CameraMode.Editing;
                return EditOutcome.FromGame;
        }
    }

    /// <summary>In Edit, previews from the scrub head; in Live, plays Live's shot, from its start once finished; otherwise enters Live at <paramref name="start"/> and plays. Refused when nothing can play or Live can't be entered.</summary>
    public PlayOutcome Play(CameraState? start = null)
    {
        if (Mode == CameraMode.Editing)
            return Transport.Previewing ? PlayOutcome.Previewed : StartPreview(fromStart: false);
        if (Mode == CameraMode.Live)
        {
            if (!CanStart)
                return PlayOutcome.Refused;
            if (IsPlaying)
                return PlayOutcome.ReHid;
            var finished = UsesBoard ? live.IsFinished : playlistDirector.IsFinished;
            if (UsesBoard)
                live.Play();
            else
                PlayPlaylist();
            return finished ? PlayOutcome.Started : PlayOutcome.Resumed;
        }

        if (!CanGoLive)
            return PlayOutcome.Refused;
        EnterLive(start);
        if (!UsesBoard)
        {
            PlayPlaylist();
            return PlayOutcome.StartedFromGame;
        }

        if (!live.HasProgram)
            return PlayOutcome.CuedFromGame;
        live.Resume();
        return PlayOutcome.StartedFromGame;
    }

    /// <summary>In Edit, previews from the beginning; in Live, plays Live's shot from its start. Refused otherwise, or with nothing to play.</summary>
    public PlayOutcome Restart()
    {
        if (Mode == CameraMode.Editing)
            return StartPreview(fromStart: true);
        if (Mode != CameraMode.Live || !CanStart)
            return PlayOutcome.Refused;
        if (UsesBoard)
            live.Restart();
        else
            RestartPlaylist();
        return PlayOutcome.Started;
    }

    /// <summary>Restarts what plays; otherwise leaves Live's shot paused on its first frame, or in Edit scrubs to the edited track's start. Refused outside Edit and Live, or with nothing to play. Also returns a frame for the free-cam to fly on from, or null.</summary>
    public (PlayOutcome Outcome, CameraState? FlyFrom) GoToStart()
    {
        if (!CanGoToStart)
            return (PlayOutcome.Refused, null);
        if (IsPlaying)
            return (Restart(), null);
        if (Mode == CameraMode.Editing)
            return (PlayOutcome.WentToStart, Transport.GoToStart());
        if (UsesBoard)
            return (GoToStartBoard(), null);

        Slate.Cancel();
        playlistDirector.Restart();
        playlistDirector.Pause();
        return (PlayOutcome.WentToStart, null);
    }

    /// <summary>Plays Live's playlist on, or from its start once finished.</summary>
    private void PlayPlaylist()
    {
        if (playlistDirector.IsFinished)
            RestartPlaylist();
        else
            StartPlaylist();
    }

    /// <summary>Plays Live's playlist from its start.</summary>
    private void RestartPlaylist()
    {
        playlistDirector.Restart();
        StartPlaylist();
    }

    /// <summary>Plays Live's playlist from where it is, ending any slate; on its first frame the start slate holds it first, when on.</summary>
    private void StartPlaylist()
    {
        Slate.Cancel();
        if (playlistDirector.AtStart && slateSettings() is { Start: true } settings)
        {
            playlistDirector.Pause();
            Slate.BeginStart(settings);
            slateUnseen = true;
        }
        else
        {
            playlistDirector.Resume();
        }
    }

    /// <summary>Puts Live's playlist at <paramref name="time"/> on the choreography timeline, paused, ending any slate or scrub. No effect without one, or for a time that isn't finite.</summary>
    public void SeekLive(double time)
    {
        if (playlistDirector.Timeline is not { } timeline || !double.IsFinite(time))
            return;
        Slate.Cancel();
        playlistDirector.EndScrub();
        if (time <= 0.0)
            playlistDirector.Restart();
        else
            playlistDirector.Seek(PlaylistSeek.At(timeline, PlaylistEditing.Selected(Scene).Loops, time), moved: true);
        playlistDirector.Pause();
    }

    /// <summary>True when the mode's switchboard has a shot on Program, so its Play/Pause and Go to start can act.</summary>
    public bool CanPlayBoard => Board?.HasProgram ?? false;

    /// <summary>True while the mode's switchboard plays its Program shot, neither paused nor finished.</summary>
    public bool BoardPlaying => Board?.IsPlaying ?? false;

    /// <summary>Plays the mode's switchboard's Program shot: in Live as Play does; in Edit, on from a pause or from its start once finished. Refused with nothing on Program.</summary>
    public PlayOutcome PlayBoard()
    {
        if (Board is not { HasProgram: true } board)
            return PlayOutcome.Refused;
        if (Mode == CameraMode.Live)
            return Play();
        board.Play();
        return PlayOutcome.Previewed;
    }

    /// <summary>Restarts the mode's switchboard's Program shot while it plays, otherwise leaves it paused on its first frame. Refused with nothing on Program.</summary>
    public PlayOutcome GoToStartBoard()
    {
        if (Board is not { HasProgram: true } board)
            return PlayOutcome.Refused;
        if (board.IsPlaying)
            return RestartBoard(board);
        board.Restart();
        board.Pause();
        return PlayOutcome.WentToStart;
    }

    /// <summary>Plays <paramref name="board"/>'s Program shot from its start: in Live as Restart does.</summary>
    private PlayOutcome RestartBoard(SwitchboardPlayer board)
    {
        if (Mode == CameraMode.Live)
            return Restart();
        board.Restart();
        return PlayOutcome.Previewed;
    }

    /// <summary>Holds the mode's switchboard's Program shot on its frame.</summary>
    public void PauseBoard() => Board?.Pause();

    /// <summary>Enters Live at <paramref name="start"/>, paused: on the selected playlist's first frame, or with the Program shot where it had got to. Refused in Live or when Live can't be entered.</summary>
    public PlayOutcome Cue(CameraState? start = null)
    {
        if (!CanGoLive || Mode == CameraMode.Live)
            return PlayOutcome.Refused;
        var fromGame = Released;
        EnterLive(start);
        return fromGame ? PlayOutcome.CuedFromGame : PlayOutcome.Cued;
    }

    /// <summary>In Live, pauses Live's shot; in Edit, stops a preview. Returns false when there was nothing to stop.</summary>
    public bool Stop()
    {
        if (Mode == CameraMode.Editing)
            return Transport.StopPreview();
        if (Mode != CameraMode.Live || !CanStart)
            return false;
        if (UsesBoard)
            live.Pause();
        else
        {
            Slate.Cancel();
            playlistDirector.Pause();
        }

        return true;
    }

    /// <summary>Hands the camera to the game in <paramref name="to"/>, Off or View; from Live, stops what it played, storing where a Program shot had got to. Returns false if the game already had it.</summary>
    public bool Release(CameraMode to = CameraMode.Off)
    {
        if (to is not (CameraMode.Off or CameraMode.View))
            throw new ArgumentOutOfRangeException(nameof(to), to, "Release goes to Off or View.");
        Transport.StopPreview();
        Transport.CloseBoard();
        var owned = !Released;
        if (owned)
        {
            Transport.DropScrub();
            EndLiveEdit();
            if (Mode == CameraMode.Live)
                LeaveLive();
        }

        Selection.DropGroup();
        Mode = to;
        return owned;
    }

    /// <summary>Live's last frame before Handheld and Shake, for the free-cam to start from; null outside Live.</summary>
    public CameraState? LiveSteadyFrame => Mode == CameraMode.Live ? heldSteady : null;

    /// <summary>Live's camera this frame, <paramref name="dt"/> seconds on: the frame of the playlist or the Program shot, or with nothing playing the last frame shown, first the frame Live began at. Null outside Live.</summary>
    public CameraState? LiveFrame(float dt)
    {
        if (Mode != CameraMode.Live)
            return null;
        if ((UsesBoard ? live.Tick(dt) : PlaylistFrame(dt)) is { } frame)
            (heldFrame, heldSteady) = (frame, UsesBoard ? live.SteadyFrame : playlistDirector.SteadyFrame);
        return heldFrame;
    }

    /// <summary>The playlist's frame, with the slate moved on.</summary>
    private CameraState? PlaylistFrame(float dt)
    {
        if (playlistDirector.Scrubbing || (Slate.Holding && !playlistDirector.AtStart))
            Slate.Cancel();

        // Play can come earlier in this same game frame, so a start slate is shown once before it moves on.
        var startFlashEnded = Slate.Advance(slateUnseen ? 0f : dt);
        slateUnseen = false;

        // Restarting aims afresh at a character who moved while the slate held, behind the flash.
        if (startFlashEnded)
            playlistDirector.Restart();
        var wasFinished = playlistDirector.IsFinished;
        var frame = playlistDirector.Tick(startFlashEnded ? 0f : dt);
        if (!wasFinished && playlistDirector.IsFinished && slateSettings() is { End: true } settings)
            Slate.BeginEnd(settings);
        return frame;
    }

    /// <summary>Enters Live holding <paramref name="start"/>, paused: the selected playlist at its start, or the Program shot restored.</summary>
    private void EnterLive(CameraState? start)
    {
        var steady = Transport.ShownSteady ?? start;
        Transport.StopPreview();
        Transport.CloseBoard();
        Transport.DropScrub();
        EndLiveEdit();
        Selection.DropGroup();
        heldFrame = start;
        heldSteady = steady;
        if (UsesBoard)
        {
            Mode = CameraMode.Live;
            live.Restore();
            return;
        }

        var selected = PlaylistEditing.Selected(Scene);
        playlistDirector.GoLive(new PlaylistShot(PlaylistItems(selected), selected.Loops));
        playlistDirector.Pause();
        Mode = CameraMode.Live;
    }

    /// <summary>Stops what Live played, with any slate: takes the playlist offline, or stores where the Program shot had got to.</summary>
    private void LeaveLive()
    {
        Slate.Cancel();
        if (UsesBoard)
            live.Store();
        else
            playlistDirector.GoOffline();
    }

    /// <summary>Gives Edit a fresh switchboard when the scene uses one.</summary>
    private void OpenEditBoard()
    {
        if (UsesBoard)
            Transport.OpenBoard();
    }

    /// <summary><paramref name="playlist"/>'s entries whose tracks have points, in order and in the world, as Live plays them.</summary>
    public IReadOnlyList<PlaylistItem> PlaylistItems(Playlist playlist) =>
        playlist
            .Entries.Select(entry => (Entry: entry, Track: SceneEditing.Get(Scene, entry.TrackId)))
            .Where(x => TrackEditing.CanPlay(x.Track))
            .Select(x => new PlaylistItem(x.Entry.Id, World.WorldOf(x.Track), x.Entry.Loops))
            .ToList();

    /// <summary>The selected playlist's row, as <see cref="SelectedPlaylistRow"/> gives it.</summary>
    private (PlaylistTimeline Timeline, bool Loops)? BuildPlaylistRow()
    {
        var selected = PlaylistEditing.Selected(Scene);
        if (UsesBoard || !PlaylistEditing.CanPlay(Scene, selected))
            return null;
        return (new PlaylistPlayback(PlaylistItems(selected)).Timeline, selected.Loops);
    }

    /// <summary>In Edit, previews the edited track in step with the timeline's <paramref name="time"/>, from where its entry first plays in the selected playlist or from 0, holding its first and last frames. Refused outside Edit or with nothing to play.</summary>
    public PlayOutcome PlayAlong(Func<double> time)
    {
        if (Mode != CameraMode.Editing || !CanStart)
            return PlayOutcome.Refused;
        EndLiveEdit();
        Transport.DropScrub();
        Transport.FollowPreview(new TrackPlayback(World.WorldOf(Local), aimTargets), ShotOnTimeline(), time);
        return PlayOutcome.Previewed;
    }

    /// <summary>Where the edited track plays on the timeline: its first entry's segment in the selected playlist, else once from 0.</summary>
    private FollowedShot ShotOnTimeline()
    {
        if (SelectedPlaylistRow is var (timeline, _))
        {
            var entries = PlaylistEditing
                .Selected(Scene)
                .Entries.Where(e => e.TrackId == EditedTrackId)
                .Select(e => e.Id)
                .ToHashSet();
            if (timeline.Segments.FirstOrDefault(s => entries.Contains(s.EntryId)) is { } segment)
                return new FollowedShot(segment.Start, segment.PassLength, segment.Passes, segment.LoopsForever);
        }

        return new FollowedShot(0.0, PlaybackClock.CycleLength(Local.Direction, Duration), 1, Local.Loop);
    }

    /// <summary>Starts an Edit preview from the scrub head, or from the beginning when asked or when the scrub head is where the shot finishes.</summary>
    private PlayOutcome StartPreview(bool fromStart)
    {
        if (!CanStart)
            return PlayOutcome.Refused;
        EndLiveEdit();
        Transport.DropScrub();
        Transport.StartPreview(new TrackPlayback(World.WorldOf(Local), aimTargets), fromStart);
        return PlayOutcome.Previewed;
    }

    /// <summary>Why a scene can't be loaded now, or null.</summary>
    public string? LoadRefusal => Mode == CameraMode.Live ? "A scene can't be loaded while Live." : null;

    /// <summary>Opens <paramref name="scene"/> editing its first track, shown if hidden, clearing the selection, scrub head, undo history and Edit's switchboard; the mode stays. Returns why it was refused, or null.</summary>
    public string? LoadScene(Scene scene)
    {
        if (LoadRefusal is { } refusal)
            return refusal;
        Transport.StopPreview();
        liveEditStart = null;
        var first = scene.Tracks[0].Id;
        Scene = SceneEditing.SetHidden(scene, [first], false);
        EditedTrackId = first;
        ClearForSwitch();
        World.Clear();
        history.Clear();
        if (Mode == CameraMode.Editing)
            OpenEditBoard();
        SceneLoads++;
        return null;
    }

    /// <summary>Adds <paramref name="preset"/> as a new track on the ground under <paramref name="camera"/>, or at its height with no ground, and edits it. Returns why it was refused, or null.</summary>
    public string? AddPreset(Preset preset, Vector3 camera) =>
        CommitScene(scene => Presets.Place(scene, preset, camera with { Y = groundBelow(camera) ?? camera.Y }));

    /// <summary>Adds <paramref name="shape"/> as a new track at <paramref name="anchor"/> and edits it. Returns why it was refused, or null.</summary>
    public string? AddShape(Track shape, Anchor anchor) =>
        CommitScene(scene => Presets.Place(scene, new Preset(shape, anchor.Yaw), anchor.Position));

    /// <summary>Edits track <paramref name="id"/>, showing it first if hidden. Not an undo step itself. Returns why it was refused, or null.</summary>
    public string? SwitchTrack(Guid id)
    {
        if (Mode != CameraMode.Editing)
            return "Tracks can only be switched while editing.";
        if (!SceneEditing.TryGet(Scene, id, out _))
            return SceneEditing.NoSuchTrack;
        if (Scene.Hidden.Contains(id) && SetTracksHidden([id], false) is { } refusal)
            return refusal;
        if (id == EditedTrackId)
            return null;

        Transport.StopPreview();
        EndLiveEdit();
        ClearForSwitch();
        EditedTrackId = id;
        return null;
    }

    /// <summary>Moves the scrub head to point <paramref name="index"/> while editing, ending any link. Returns the frame there for the free-cam, or null.</summary>
    public CameraState? JumpToPoint(int index)
    {
        if (Mode != CameraMode.Editing || !TrackEditing.IsPoint(Track, index))
            return null;
        Unlink();
        Transport.ScrubTo(World.Evaluator.PointSeconds(index));
        Transport.DropHandOff();
        return World.FrameAt(Transport.ScrubHead);
    }

    /// <summary>Edits track <paramref name="track"/> and selects its point <paramref name="index"/>. Returns why it was refused, or null.</summary>
    public string? SelectPoint(Guid track, int index)
    {
        var refusal = SwitchTrack(track);
        if (refusal is null)
            Selection.Select(index);
        return refusal;
    }

    /// <summary>Adds an empty track at the end and edits it. Returns why it was refused, or null.</summary>
    public string? AddTrack() => CommitScene(scene => SceneEditing.Add(scene));

    /// <summary>Renames track <paramref name="id"/>. Returns why it was refused, or null.</summary>
    public string? RenameTrack(Guid id, string name) =>
        CommitScene(scene => (SceneEditing.Rename(scene, id, name), EditedTrackId));

    /// <summary>Copies track <paramref name="id"/> after itself and edits the copy. Returns why it was refused, or null.</summary>
    public string? DuplicateTrack(Guid id) => CommitScene(scene => SceneEditing.Duplicate(scene, id));

    /// <summary>Deletes tracks <paramref name="ids"/>; deleting the edited track edits the first remaining track after it, or the last, shown if it was hidden. Returns why it was refused, or null.</summary>
    public string? DeleteTracks(IReadOnlyCollection<Guid> ids) =>
        CommitScene(scene =>
        {
            var (result, next) = SceneEditing.Delete(scene, ids, EditedTrackId);
            if (result.Hidden.Contains(next))
                result = SceneEditing.SetHidden(result, [next], false);
            return (result, next);
        });

    /// <summary>Moves tracks <paramref name="ids"/>, grabbed by <paramref name="grabbed"/>, as a block onto <paramref name="target"/>, or the end when null. Returns why it was refused, or null.</summary>
    public string? MoveTracks(IReadOnlyCollection<Guid> ids, Guid grabbed, Guid? target) =>
        CommitScene(scene =>
        {
            var order = BlockMove.Order(
                scene.Tracks.Count,
                ids.Select(id => SceneEditing.Require(scene, id)).ToArray(),
                SceneEditing.Require(scene, grabbed),
                target is { } t ? SceneEditing.Require(scene, t) : null
            );
            return (order is null ? scene : SceneEditing.Reorder(scene, order), EditedTrackId);
        });

    /// <summary>Hides or shows tracks <paramref name="ids"/>; hiding skips the edited track, which is always shown. Returns why it was refused, or null.</summary>
    public string? SetTracksHidden(IReadOnlyCollection<Guid> ids, bool hidden)
    {
        var change = hidden ? ids.Where(id => id != EditedTrackId).ToArray() : ids;
        if (hidden && ids.Count > 0 && change.Count == 0)
            return "The track being edited is always shown.";
        return CommitScene(scene => (SceneEditing.SetHidden(scene, change, hidden), EditedTrackId));
    }

    /// <summary>Selects playlist <paramref name="id"/>. Not an undo step itself. Returns why it was refused, or null.</summary>
    public string? SelectPlaylist(Guid id)
    {
        if (Mode != CameraMode.Editing)
            return "Playlists can only be switched while editing.";
        EndLiveEdit();
        return Refusal(() => Scene = PlaylistEditing.Select(Scene, id));
    }

    /// <summary>Adds an empty playlist named <paramref name="name"/> and selects it. Returns why it was refused, or null.</summary>
    public string? NewPlaylist(string name) => CommitScene(scene => (PlaylistEditing.New(scene, name), EditedTrackId));

    /// <summary>Renames playlist <paramref name="id"/>. Returns why it was refused, or null.</summary>
    public string? RenamePlaylist(Guid id, string name) =>
        CommitScene(scene => (PlaylistEditing.Rename(scene, id, name), EditedTrackId));

    /// <summary>Copies playlist <paramref name="id"/> under <paramref name="name"/>. Returns why it was refused, or null.</summary>
    public string? DuplicatePlaylist(Guid id, string name) =>
        CommitScene(scene => (PlaylistEditing.Duplicate(scene, id, name), EditedTrackId));

    /// <summary>Deletes playlist <paramref name="id"/>, refusing the last. Returns why it was refused, or null.</summary>
    public string? DeletePlaylist(Guid id) => CommitScene(scene => (PlaylistEditing.Delete(scene, id), EditedTrackId));

    /// <summary>Replaces the selected choreography's actors with <paramref name="world"/>, kept relative to the scene's anchor. Not an undo step. Returns why it was refused, or null.</summary>
    public string? SetChoreographyActors(IReadOnlyList<ActorEntry> world)
    {
        if (ChoreographyRefusal is { } refusal)
            return refusal;
        Scene = ChoreographyPlaces.WithActors(Scene, world);
        return null;
    }

    /// <summary>Selects choreography <paramref name="id"/> and its playlist, in View too. Not an undo step. Returns why it was refused, or null.</summary>
    public string? SelectChoreography(Guid id) => ChangeChoreographies(scene => ChoreographyEditing.Select(scene, id));

    /// <summary>Adds an empty choreography named <paramref name="name"/> and selects it. Not a scene undo step. Returns why it was refused, or null.</summary>
    public string? NewChoreography(string name) => ChangeChoreographies(scene => ChoreographyEditing.New(scene, name));

    /// <summary>Renames choreography <paramref name="id"/>. Not a scene undo step. Returns why it was refused, or null.</summary>
    public string? RenameChoreography(Guid id, string name) =>
        ChangeChoreographies(scene => ChoreographyEditing.Rename(scene, id, name));

    /// <summary>Copies choreography <paramref name="id"/> under <paramref name="name"/>, selecting the copy when the original was selected. Not a scene undo step. Returns why it was refused, or null.</summary>
    public string? DuplicateChoreography(Guid id, string name) =>
        ChangeChoreographies(scene => ChoreographyEditing.Duplicate(scene, id, name));

    /// <summary>Deletes choreography <paramref name="id"/>, refusing the last. Not a scene undo step. Returns why it was refused, or null.</summary>
    public string? DeleteChoreography(Guid id) => ChangeChoreographies(scene => ChoreographyEditing.Delete(scene, id));

    /// <summary>Puts back <paramref name="choreographies"/> with <paramref name="selected"/> selected, each keeping its current playlist reference; a change of selection selects that one's playlist. Returns why it was refused, or null.</summary>
    public string? RestoreChoreographies(IReadOnlyList<SceneChoreography> choreographies, Guid selected) =>
        ChangeChoreographies(scene => ChoreographyEditing.Restore(scene, choreographies, selected));

    /// <summary>Why the choreographies can't change in this mode, or null.</summary>
    public string? ChoreographyRefusal =>
        Mode is CameraMode.Off or CameraMode.Live ? ChoreographiesOnlyInViewOrEdit : null;

    /// <summary>Applies a change to the scene's choreographies in View or Edit, outside the scene's undo history. Returns why it was refused, or null.</summary>
    private string? ChangeChoreographies(Func<Scene, Scene> change)
    {
        if (ChoreographyRefusal is { } refusal)
            return refusal;
        EndLiveEdit();
        return Refusal(() => Scene = change(Scene));
    }

    /// <summary>Adds an entry for each of tracks <paramref name="ids"/>, in Hierarchy order, at <paramref name="index"/>, or at the end. Returns why it was refused, or null.</summary>
    public string? AddToPlaylist(IReadOnlyCollection<Guid> ids, int? index = null) =>
        CommitScene(scene =>
            (
                PlaylistEditing.Add(scene, ids.OrderBy(id => SceneEditing.IndexOf(scene, id)).ToArray(), index),
                EditedTrackId
            )
        );

    /// <summary>Removes playlist entries <paramref name="ids"/>. Returns why it was refused, or null.</summary>
    public string? RemoveFromPlaylist(IReadOnlyCollection<Guid> ids) =>
        CommitScene(scene => (PlaylistEditing.Remove(scene, ids), EditedTrackId));

    /// <summary>Moves playlist entries <paramref name="ids"/>, grabbed by <paramref name="grabbed"/>, as a block onto <paramref name="target"/>, or the end when null. Returns why it was refused, or null.</summary>
    public string? MoveEntries(IReadOnlyCollection<Guid> ids, Guid grabbed, Guid? target) =>
        CommitScene(scene =>
        {
            var order = BlockMove.Order(
                PlaylistEditing.Selected(scene).Entries.Count,
                ids.Select(id => PlaylistEditing.Require(scene, id)).ToArray(),
                PlaylistEditing.Require(scene, grabbed),
                target is { } t ? PlaylistEditing.Require(scene, t) : null
            );
            return (order is null ? scene : PlaylistEditing.Reorder(scene, order), EditedTrackId);
        });

    /// <summary>Sets how many times an entry plays, or null to follow its track. Returns why it was refused, or null.</summary>
    public string? SetEntryLoops(Guid entryId, int? loops) =>
        CommitScene(scene => (PlaylistEditing.SetLoops(scene, entryId, loops), EditedTrackId));

    /// <summary>Sets whether the selected playlist loops, as one undo step. Returns why it was refused, or null.</summary>
    public string? SetPlaylistLoops(bool loops) =>
        CommitScene(scene => (PlaylistEditing.SetPlaylistLoops(scene, loops), EditedTrackId));

    /// <summary>Points switchboard slot <paramref name="slot"/> at the track or playlist <paramref name="id"/>. Returns why it was refused, or null.</summary>
    public string? AssignSlot(int slot, Guid id) =>
        ChangeSwitchboard(scene => SwitchboardEditing.Assign(scene, slot, id));

    /// <summary>Renames switchboard slot <paramref name="slot"/>. Returns why it was refused, or null.</summary>
    public string? RenameSlot(int slot, string name) =>
        ChangeSwitchboard(scene => SwitchboardEditing.Rename(scene, slot, name));

    /// <summary>Empties switchboard slot <paramref name="slot"/>. Returns why it was refused, or null.</summary>
    public string? ClearSlot(int slot) => ChangeSwitchboard(scene => SwitchboardEditing.Clear(scene, slot));

    /// <summary>Turns a switchboard toggle on or off. Returns why it was refused, or null.</summary>
    public string? SetSwitchboardToggle(SwitchboardToggle toggle, bool on) =>
        ChangeSwitchboard(scene => SwitchboardEditing.SetToggle(scene, toggle, on));

    /// <summary>True in Edit, the only mode Use switchboard can change in.</summary>
    public bool CanSetUseSwitchboard => Mode == CameraMode.Editing;

    /// <summary>The Use switchboard toggle's tooltip: its name, with where to change it when it can't change here.</summary>
    public string UseSwitchboardTooltip =>
        CanSetUseSwitchboard ? SwitchboardEditing.UseTooltip : SwitchboardEditing.UseTooltipOutsideEdit;

    /// <summary>Sets whether the scene uses its switchboard, as one undo step in Edit, leaving the edited track's preview playing. Returns why it was refused, or null.</summary>
    public string? SetUseSwitchboard(bool on) =>
        CanSetUseSwitchboard
            ? RecordScene(scene => (SwitchboardEditing.SetEnabled(scene, on), EditedTrackId))
            : UseSwitchboardOnlyInEdit;

    /// <summary>Applies a switchboard change as one undo step, in Edit or Live, leaving the switchboard's shot playing. Returns why it was refused, or null.</summary>
    private string? ChangeSwitchboard(Func<Scene, Scene> change)
    {
        if (Mode is not (CameraMode.Editing or CameraMode.Live))
            return SwitchboardOnlyInEditOrLive;
        if (!UsesBoard)
            return TurnOnUseSwitchboard;
        return RecordScene(scene => (change(scene), EditedTrackId));
    }

    /// <summary>Applies <paramref name="change"/> if editing and the result can be played. Returns why it was refused, or null once applied.</summary>
    public string? ChangeTrack(Func<Track, Track> change) =>
        Apply(change, result => Selection.Points.Where(p => TrackEditing.IsPoint(result, p)).ToArray());

    /// <summary>Appends a world point, placing the anchors under a first point; the selection is unchanged.</summary>
    public string? AddToEnd(ControlPoint point) =>
        ApplyScene(scene => WithPoint(scene, point, TrackEditing.Append), _ => Selection.Points);

    /// <summary>Inserts a world point after the selected one and selects it.</summary>
    public string? AddAfterSelected(ControlPoint point)
    {
        if (SelectionRefusal() is { } refusal)
            return refusal;
        var s = Selection.Point!.Value;
        var added = ApplyScene(
            scene => WithPoint(scene, point, (t, p) => TrackEditing.InsertAfter(t, s, p)),
            _ => [s + 1]
        );
        if (added is null)
            Selection.LastPoint = s + 1;
        return added;
    }

    /// <summary>Replaces the selected point, keeping its timing and the selection.</summary>
    public string? OverwriteSelected(ControlPoint point)
    {
        if (SelectionRefusal() is { } refusal)
            return refusal;
        return ReplacePoint(Selection.Point!.Value, point);
    }

    /// <summary>Replaces point <paramref name="index"/> with a world point, keeping its timing and the selection.</summary>
    public string? ReplacePoint(int index, ControlPoint point) =>
        Apply(t => TrackEditing.Replace(t, index, ToLocal(point)), _ => Selection.Points);

    /// <summary>Deletes the selected points.</summary>
    public string? DeleteSelected()
    {
        if (Mode != CameraMode.Editing)
            return TrackOnlyWhileEditing;
        return Selection.Points.Count == 0 ? SelectAPoint : DeletePoints(Selection.Points);
    }

    /// <summary>Deletes points <paramref name="indices"/>; any other selected point stays selected.</summary>
    public string? DeletePoints(IReadOnlyCollection<int> indices)
    {
        if (indices.Count == 0 || !indices.All(i => TrackEditing.IsPoint(Local, i)))
            return TrackEditing.NoSuchPoint;
        int? Kept(int p) => indices.Contains(p) ? null : p - indices.Distinct().Count(d => d < p);
        var kept = Selection.Points.Select(Kept).OfType<int>().ToArray();
        var last = Selection.LastPoint is { } l ? Kept(l) : null;
        var refusal = Apply(t => TrackEditing.Delete(t, indices), _ => kept);
        if (refusal is null)
            Selection.LastPoint = last;
        return refusal;
    }

    /// <summary>Inserts an exact copy of each of points <paramref name="points"/> straight after it and selects the copies, as one undo step. Returns why it was refused, or null.</summary>
    public string? DuplicatePoints(IReadOnlyList<int> points)
    {
        if (Mode != CameraMode.Editing)
            return TrackOnlyWhileEditing;
        if (points.Count == 0 || !points.All(i => TrackEditing.IsPoint(Local, i)))
            return TrackEditing.NoSuchPoint;

        var copied = points.Distinct().Order().ToArray();

        // A point moves down one for each copy at or above it, so a copied point's index lands on its copy.
        int Shifted(int p) => p + copied.Count(c => c <= p);
        var copies = copied.Select(Shifted).ToArray();
        var last = Selection.LastPoint is { } l ? Shifted(l) : (int?)null;
        var refusal = Apply(t => copied.OrderDescending().Aggregate(t, TrackEditing.Duplicate), _ => copies);
        if (refusal is null)
            Selection.LastPoint = last;
        return refusal;
    }

    /// <summary>Moves points <paramref name="indices"/> to the end of track <paramref name="destination"/>, or a new track when null, keeping their places in the world, then edits it with them selected. Returns why it was refused, or null.</summary>
    public string? MovePointsTo(IReadOnlyCollection<int> indices, Guid? destination)
    {
        if (Mode != CameraMode.Editing)
            return TrackOnlyWhileEditing;
        if (indices.Count == 0 || !indices.All(i => TrackEditing.IsPoint(Local, i)))
            return TrackEditing.NoSuchPoint;

        var points = indices.Distinct().Order().ToArray();
        var world = Track;
        IReadOnlyList<int> moved = [];

        // The undo step records these points as selected, so undoing the move selects them even when they weren't.
        var before = Selection.Value;
        Selection.Value = new SelectedItems(points, [], []);
        var refusal = CommitScene(scene =>
        {
            var (result, to, landed) = PointTransfer.Move(
                scene,
                EditedTrackId,
                points,
                points.Select(i => world.Points[i]).ToArray(),
                destination,
                groundBelow
            );
            moved = landed;
            return (SceneEditing.SetHidden(result, [to], false), to);
        });
        if (refusal is null)
            Selection.SelectPoints(moved);
        else
            Selection.Value = before;
        return refusal;
    }

    /// <summary>Moves points <paramref name="points"/>, grabbed by <paramref name="grabbed"/>, as a block onto <paramref name="target"/>, or the end when null; the selection stays on the same points.</summary>
    public string? MovePoints(IReadOnlyCollection<int> points, int grabbed, int? target)
    {
        int[]? order = null;
        if (Refusal(() => order = BlockMove.Order(Local.Points.Count, points, grabbed, target)) is { } refused)
            return refused;
        if (order is null)
            return null;

        var moved = Selection.Points.Select(p => BlockMove.NewIndex(order, p)).Order().ToArray();
        var last = Selection.LastPoint is { } l && l < order.Length ? BlockMove.NewIndex(order, l) : (int?)null;
        var refusal = Apply(t => TrackEditing.Reorder(t, order), _ => moved);
        if (refusal is null)
            Selection.LastPoint = last;
        return refusal;
    }

    /// <summary>A world point as the edited track stores it: relative to its character for a Follow track, otherwise to its anchor.</summary>
    private ControlPoint ToLocal(ControlPoint world) =>
        World.FollowFrame(Local) is { } frame
            ? frame.ToLocal(world)
            : SceneGeometry.WorldAnchor(Scene, Local).ToLocal(world);

    /// <summary>Places the anchors under a first point if needed, then adds the world point to the edited track with <paramref name="add"/>.</summary>
    private Scene WithPoint(Scene scene, ControlPoint world, Func<Track, ControlPoint, Track> add)
    {
        var local = SceneEditing.Get(scene, EditedTrackId);
        if (local.Aim == AimMode.FollowTarget)
        {
            if (local.Points.Count >= 1)
                throw new ArgumentException(TrackEditing.FollowHasOnePoint);
            if (local.TargetName is null)
                throw new ArgumentException("Choose a character to follow.");
            if (World.FollowFrame(scene, local) is null)
                throw new ArgumentException(CharacterNotFound);
        }

        var placed =
            scene.AnchorPlaced && SceneEditing.Get(scene, EditedTrackId).AnchorPlaced
                ? scene
                : SceneGeometry.PlaceFor(
                    scene,
                    EditedTrackId,
                    world.Position,
                    groundBelow(world.Position) ?? world.Position.Y
                );
        var track = SceneEditing.Get(placed, EditedTrackId);
        var stored = World.FollowFrame(placed, track) is { } frame
            ? frame.ToLocal(world)
            : SceneGeometry.WorldAnchor(placed, track).ToLocal(world);
        return SceneEditing.Replace(placed, add(track, stored));
    }

    private string? SelectionRefusal() =>
        Mode != CameraMode.Editing ? TrackOnlyWhileEditing
        : Selection.Points.Count == 0 ? SelectAPoint
        : Selection.Points.Count > 1 ? "Select one point first."
        : null;

    /// <summary>Sets the track's speed. Returns why it was refused, or null.</summary>
    public string? SetTrackSpeed(float speed) => ApplyTiming(t => TrackEditing.SetSpeed(t, speed));

    /// <summary>Sets the track's speed so the shot takes about <paramref name="seconds"/>. Returns why it was refused, or null.</summary>
    public string? SetTrackDuration(float seconds) => ApplyTiming(t => TrackEditing.SetDuration(t, seconds));

    /// <summary>Pins leg <paramref name="leg"/> at the speed that takes <paramref name="seconds"/>. Returns why it was refused, or null.</summary>
    public string? SetLegDuration(int leg, float seconds) =>
        ApplyTiming(t => TrackEditing.SetLegDuration(t, leg, seconds));

    /// <summary>Pins leg <paramref name="leg"/> at <paramref name="speed"/>. Returns why it was refused, or null.</summary>
    public string? SetLegSpeed(int leg, float speed) => ApplyTiming(t => TrackEditing.SetLegSpeed(t, leg, speed));

    /// <summary>Unpins leg <paramref name="leg"/> so it follows the track speed again. Returns why it was refused, or null.</summary>
    public string? ResetLeg(int leg) => ApplyTiming(t => TrackEditing.ResetLeg(t, leg));

    /// <summary>Sets leg <paramref name="leg"/>'s easing. Returns why it was refused, or null.</summary>
    public string? SetEasing(int leg, Easing easing) => ApplyTiming(t => LegEasing.Set(t, leg, easing));

    /// <summary>Sets key <paramref name="key"/>'s sides to Auto, Linear or Flat. Returns why it was refused, or null.</summary>
    public string? SetKeyMode(int key, TangentMode mode) => ApplyTiming(t => TimingEditing.SetKeyMode(t, key, mode));

    /// <summary>Removes the hold a hold end closes, clearing the timing selection. Returns why it was refused, or null.</summary>
    public string? RemoveHold(int key)
    {
        var refusal = ApplyTiming(t => TimingEditing.RemoveHold(t, key));
        if (refusal is null)
            Selection.Key = null;
        return refusal;
    }

    /// <summary>Lets key <paramref name="key"/>'s handles move separately. Returns why it was refused, or null.</summary>
    public string? BreakHandles(int key) => ApplyTiming(t => TimingEditing.SetBroken(t, key, true));

    /// <summary>Joins key <paramref name="key"/>'s handles at the slope the <paramref name="from"/> side has in the graph. Returns why it was refused, or null.</summary>
    public string? UnifyHandles(int key, KeySide from) =>
        ApplyTiming(t =>
        {
            var joined = TimingEditing.SetBroken(t, key, false);
            return Collinear(joined, World.Evaluator, key, World.Evaluator.SideSlope(key, from), null);
        });

    /// <summary>Sets Manual slopes from one graph slope on the handled sides: <paramref name="only"/> alone, or both when null.</summary>
    private static Track Collinear(
        Track track,
        TrackEvaluator evaluator,
        int key,
        float distancePerSecond,
        KeySide? only
    )
    {
        float? Side(KeySide side) =>
            (only is null || only == side) && TimingEditing.HasHandle(track, key, side)
                ? evaluator.ToStoredSlope(key, side, distancePerSecond)
                : null;
        return TimingEditing.SetHandles(track, key, Side(KeySide.In), Side(KeySide.Out));
    }

    /// <summary>Sets the aim mode, keeping a one-point track's point where it is shown; the first Look At places its point from the first point, or from the world <paramref name="camera"/> with no points. Returns why it was refused, or null.</summary>
    public string? SetAim(AimMode aim, ControlPoint camera)
    {
        var anchor = SceneGeometry.WorldAnchor(Scene, Local);
        var local = anchor.ToLocal(camera);
        var shown = ShownPoint;
        return ApplySetting(t =>
        {
            if (TrackEditing.AimRefusal(t, aim) is { } refusal)
                throw new ArgumentException(refusal);
            if (t.Aim == aim)
                return t;
            var leaving =
                t.Aim == AimMode.FollowTarget && shown is { } s ? TrackEditing.Replace(t, 0, anchor.ToLocal(s)) : t;
            var result = TrackEditing.SetAim(leaving, aim, local);
            return shown is { } p && World.FollowFrame(Scene, result) is { } frame
                ? TrackEditing.Replace(result, 0, frame.ToLocal(p))
                : result;
        });
    }

    /// <summary>Names the character to watch or follow by name and home world, or none; a Follow point stays where it is shown for a first character and keeps its orbit for a new one. Returns why it was refused, or null.</summary>
    public string? SetTarget(string? name, string? world)
    {
        var shown = ShownPoint;
        return ApplySetting(t =>
        {
            var result = TrackEditing.SetTarget(t, name, world);
            // A first character takes the camera where it is; a new one keeps the orbit, so the shot moves with the choice.
            return
                !ReferenceEquals(result, t)
                && t.TargetName is null
                && shown is { } s
                && World.FollowFrame(Scene, result) is { } frame
                ? TrackEditing.Replace(result, 0, frame.ToLocal(s))
                : result;
        });
    }

    /// <summary>The edited track's only point where it is shown, or null unless it has exactly one.</summary>
    private ControlPoint? ShownPoint => Local.Points.Count == 1 ? Track.Points[0] : null;

    /// <summary>Sets how far ahead along the path Direction of travel looks, in yalms. Returns why it was refused, or null.</summary>
    public string? SetLookAhead(float yalms) => ApplySetting(t => TrackEditing.SetLookAhead(t, yalms));

    /// <summary>Sets how heavily the aim eases onto the character. Returns why it was refused, or null.</summary>
    public string? SetSmoothing(float smoothing) => ApplySetting(t => TrackEditing.SetSmoothing(t, smoothing));

    /// <summary>Sets whether a Follow Target offset turns as the character turns. Returns why it was refused, or null.</summary>
    public string? SetFollowTurns(bool turns) => ApplySetting(t => TrackEditing.SetFollowTurns(t, turns));

    /// <summary>Sets whether a Follow Target camera looks at the character. Returns why it was refused, or null.</summary>
    public string? SetFollowLooks(bool looks) => ApplySetting(t => TrackEditing.SetFollowLooks(t, looks));

    /// <summary>True from <see cref="BeginLiveEdit"/> until the live edit ends, which an undo or leaving Edit also does.</summary>
    public bool LiveEditing => liveEditStart is not null;

    /// <summary>True while a live edit has changed the scene, so ending it would record a step.</summary>
    public bool LiveEditChanged =>
        liveEditStart is { } start && !ReferenceEquals(start.Scene, Scene) && !SameValues(start.Scene, Scene);

    /// <summary>Starts a live edit: previews change the track at once and end as one undo step. Editing only. Ends a point's link to the camera first.</summary>
    public void BeginLiveEdit()
    {
        if (LinkedPoint is not null)
            EndLiveEdit();
        Transport.StopPreview();
        if (Mode == CameraMode.Editing && liveEditStart is null)
            (liveEditStart, linked, liveField) = (Current, null, null);
    }

    /// <summary>Starts a live edit for the field <paramref name="field"/>, ending one another field still holds as its own undo step.</summary>
    public void BeginFieldEdit(uint field)
    {
        if (liveField is { } holder && holder != field)
            EndLiveEdit();
        BeginLiveEdit();
        liveField = field;
    }

    /// <summary>Ends the live edit when the field <paramref name="field"/> is let go, unless it ended before or is no longer that field's.</summary>
    public void EndFieldEdit(uint field)
    {
        if (liveField == field)
            EndLiveEdit();
    }

    /// <summary>The point that follows the camera, or null; whatever ends a live edit ends it.</summary>
    public int? LinkedPoint => liveEditStart is null ? null : linked;

    /// <summary>In Edit, links point <paramref name="index"/> to the camera as one undo step, ending any other link, and gives the point's frame for the camera to start from; null when refused.</summary>
    public CameraState? LinkPoint(int index)
    {
        if (JumpToPoint(index) is not { } frame)
            return null;
        EndLiveEdit();
        BeginLiveEdit();
        (linked, linkHanded) = (index, frame);
        return frame;
    }

    /// <summary>Moves the linked point to <paramref name="camera"/>, keeping its timing, once the camera has moved from the frame the link handed it; a refused move, or a Follow Target character not found, ends the link. Returns why it was refused, or null.</summary>
    public string? FollowLinked(ControlPoint camera)
    {
        if (LinkedPoint is not { } index)
            return "No point is linked to the camera.";
        // Without its character, a Follow Target point would be stored against the anchor instead.
        if (Local.Aim == AimMode.FollowTarget && World.StateOfTarget(World.WorldOf(Local)) == TargetState.Lost)
        {
            Unlink();
            return CharacterNotFound;
        }

        if (linkHanded is { } handed)
        {
            var frame = CameraState.FromAngles(camera.Position, camera.Yaw, camera.Pitch, camera.Roll, camera.Fov);
            if (handed.Near(frame, LinkRoundOff))
                return null;
            linkHanded = null;
        }

        var refusal = PreviewPoint(index, camera);
        if (refusal is not null)
            Unlink();
        return refusal;
    }

    /// <summary>Ends the link, leaving the point where the camera put it, as one undo step.</summary>
    public void Unlink()
    {
        if (LinkedPoint is not null)
            EndLiveEdit();
    }

    /// <summary>Replaces point <paramref name="index"/> during a live edit without recording a step. Returns why it was refused, or null.</summary>
    public string? PreviewPoint(int index, ControlPoint point)
    {
        if (liveEditStart is null)
            return NoLiveEdit;
        return Refusal(() =>
        {
            var result = TrackEditing.Replace(Local, index, ToLocal(point));
            _ = new TrackEvaluator(result);
            Local = result;
        });
    }

    /// <summary>During a live edit, sets the aim height without recording a step. Returns why it was refused, or null.</summary>
    public string? PreviewAimHeight(float yalms)
    {
        if (liveEditStart is null)
            return NoLiveEdit;
        Local = TrackEditing.SetAimHeight(Local, yalms);
        return null;
    }

    /// <summary>During a live edit, moves the Follow Target point to <paramref name="orbit"/> without recording a step. Returns why it was refused, or null.</summary>
    public string? PreviewFollowOrbit(Orbit orbit)
    {
        if (liveEditStart is null)
            return NoLiveEdit;
        if (Local is not { Aim: AimMode.FollowTarget, Points.Count: 1 } local)
            return "Only a Follow Target track with its point has an orbit.";
        Local = TrackEditing.Replace(local, 0, Tracks.Aiming.FollowOrbit.With(local.Points[0], orbit));
        return null;
    }

    /// <summary>During a live edit, drags key <paramref name="key"/> towards <paramref name="time"/> from the track as the edit began; <paramref name="ripple"/> carries every later key with it.</summary>
    public string? PreviewKeyMove(int key, float time, bool ripple = false) =>
        PreviewFromStart(
            (start, evaluator) =>
                ripple
                    ? TimingEditing.RippleKey(start, evaluator, key, time)
                    : TimingEditing.MoveKey(start, evaluator, key, time)
        );

    /// <summary>During a live edit, sets a handle to a slope in distance per second, both sides unless the key is broken.</summary>
    public string? PreviewHandle(int key, KeySide side, float distancePerSecond) =>
        PreviewFromStart(
            (start, evaluator) =>
                Collinear(
                    start,
                    evaluator,
                    key,
                    distancePerSecond,
                    start.Timing[TrackEditing.PointOf(start, key)].Broken ? side : null
                )
        );

    /// <summary>During a live edit, moves the selected anchor from where it was when the edit began. Returns why it was refused, or null.</summary>
    public string? PreviewAnchor(Anchor world, bool carry)
    {
        if (liveEditStart is not { } start)
            return NoLiveEdit;
        if (Selection.Anchor is not { } kind || kind == AnchorKind.LookAt)
            return SelectAnchorFirst;
        if (Selection.UnplacedRefusal(kind) is { } unplaced)
            return unplaced;
        Scene =
            kind == AnchorKind.Scene
                ? SceneGeometry.MoveSceneAnchor(start.Scene, world, carry)
                : SceneGeometry.MoveTrackAnchor(start.Scene, EditedTrackId, world, carry);
        return null;
    }

    /// <summary>Moves the selected scene or track anchor to <paramref name="world"/>, keeping its yaw, as one undo step; none if it doesn't move. Returns why it was refused, or null.</summary>
    public string? MoveAnchorTo(Vector3 world, bool carry)
    {
        if (Selection.Anchor is not { } kind || kind == AnchorKind.LookAt)
            return SelectAnchorFirst;
        if (Selection.UnplacedRefusal(kind) is { } unplaced)
            return unplaced;
        var target = new Anchor(world, Selection.AnchorInWorld!.Value.Yaw);
        return CommitScene(scene =>
            (
                kind == AnchorKind.Scene
                    ? SceneGeometry.MoveSceneAnchor(scene, target, carry)
                    : SceneGeometry.MoveTrackAnchor(scene, EditedTrackId, target, carry),
                EditedTrackId
            )
        );
    }

    /// <summary>During a live edit, moves the selected Look At point to <paramref name="world"/>. Returns why it was refused, or null.</summary>
    public string? PreviewLookAt(Vector3 world)
    {
        if (liveEditStart is null)
            return NoLiveEdit;
        if (Selection.Anchor != AnchorKind.LookAt)
            return "Select the Look At point first.";
        if (Selection.UnplacedRefusal(AnchorKind.LookAt) is { } unused)
            return unused;
        Local = TrackEditing.SetLookAt(Local, SceneGeometry.WorldAnchor(Scene, Local).ToLocal(world));
        return null;
    }

    /// <summary>Ends a live edit, recording it as one undo step if the scene changed.</summary>
    public void EndLiveEdit()
    {
        if (liveEditStart is not { } start)
            return;
        liveEditStart = null;
        if (ReferenceEquals(start.Scene, Scene))
            return;

        // Previews rebuild the lists, so compare values: a drag back to the start is no step.
        if (SameValues(start.Scene, Scene))
        {
            Scene = ChoreographyPlaces.WithCurrent(start.Scene, Scene);
            return;
        }

        var step = Step(start, Scene);
        history.Record(step);
        Transport.StopPreviews();
        TellReanchored(step.Reanchored, start.Scene.Anchor, Scene.Anchor);
    }

    /// <summary>Replaces the track with <paramref name="change"/> of the live edit's starting track. Returns why it was refused, or null.</summary>
    private string? PreviewFromStart(Func<Track, TrackEvaluator, Track> change)
    {
        if (liveEditStart is not { } start)
            return NoLiveEdit;
        var startTrack = SceneEditing.Get(start.Scene, start.Edited);
        var evaluator = liveStartEvaluator.For(startTrack);
        return Refusal(() =>
        {
            var result = change(startTrack, evaluator);
            _ = new TrackEvaluator(result);
            Local = result;
        });
    }

    /// <summary>Restores the scene, the edited track and the selection before the last change. Returns false if nothing was undone.</summary>
    public bool Undo()
    {
        Transport.StopPreviews();
        EndLiveEdit();
        if (
            Mode != CameraMode.Editing
            || !history.TryUndo(s => Current with { Reanchored = s.Reanchored }, out var before)
        )
            return false;
        Restore(before);
        return true;
    }

    /// <summary>Re-applies the last undone change. Returns false if nothing was redone.</summary>
    public bool Redo()
    {
        Transport.StopPreviews();
        EndLiveEdit();
        if (
            Mode != CameraMode.Editing
            || !history.TryRedo(s => Current with { Reanchored = s.Reanchored }, out var after)
        )
            return false;
        Restore(after);
        return true;
    }

    private EditSnapshot Current => new(Scene, EditedTrackId, Selection.Value);

    /// <summary><paramref name="before"/> as the undo step to <paramref name="after"/>, marked when the step moved the anchor and re-expressed the choreographies with it.</summary>
    private static EditSnapshot Step(EditSnapshot before, Scene after) =>
        before with
        {
            Reanchored =
                (before.Scene.Anchor != after.Anchor || before.Scene.AnchorPlaced != after.AnchorPlaced)
                && !ReferenceEquals(before.Scene.Choreographies, after.Choreographies),
        };

    private string? Apply(Func<Track, Track> change, Func<Track, IReadOnlyList<int>> selectAfter) =>
        ApplyScene(ChangeEdited(change), selectAfter);

    /// <summary>Applies a scene change to the edited track's points, keeping the timing selection in step.</summary>
    private string? ApplyScene(Func<Scene, Scene> change, Func<Track, IReadOnlyList<int>> selectAfter)
    {
        var pointsBefore = Local.Points;
        var refusal = CommitEdit(change, selectAfter);
        if (refusal is null)
            Selection.RefreshTiming(pointsBefore);
        return refusal;
    }

    /// <summary>Applies a timing change, keeping the point selection and any timing selection still in range.</summary>
    private string? ApplyTiming(Func<Track, Track> change)
    {
        var refusal = CommitEdit(ChangeEdited(change), _ => Selection.Points);
        if (refusal is not null)
            return refusal;
        Selection.AfterTiming();
        return null;
    }

    /// <summary>Applies a change to the edited track's settings as one undo step, keeping the selection.</summary>
    private string? ApplySetting(Func<Track, Track> change) => CommitEdit(ChangeEdited(change), _ => Selection.Points);

    /// <summary>A scene change that applies <paramref name="change"/> to the edited track, refusing one that swaps the track.</summary>
    private Func<Scene, Scene> ChangeEdited(Func<Track, Track> change) =>
        scene =>
        {
            var before = SceneEditing.Get(scene, EditedTrackId);
            var result = change(before);
            if (ReferenceEquals(result, before))
                return scene;
            if (result.Id != EditedTrackId)
                throw new ArgumentException("A change cannot replace the track.");
            return SceneEditing.Replace(scene, result);
        };

    /// <summary>Applies a change to the scene as one undo step if the edited track can still be played. Returns why it was refused, or null.</summary>
    private string? CommitEdit(Func<Scene, Scene> change, Func<Track, IReadOnlyList<int>> selectAfter)
    {
        Transport.StopPreviews();
        if (Mode != CameraMode.Editing)
            return TrackOnlyWhileEditing;
        EndLiveEdit();

        return Refusal(() =>
        {
            var result = change(Scene);
            if (ReferenceEquals(result, Scene))
                return;

            var edited = SceneEditing.Get(result, EditedTrackId);
            _ = new TrackEvaluator(edited);
            PlaylistEditing.RequireLastLoops(Scene, result);
            var step = Step(Current, result);
            history.Record(step);
            var selected = selectAfter(edited);
            Scene = result;
            Selection.AfterCommit(selected, edited);
            TellReanchored(step.Reanchored, step.Scene.Anchor, result.Anchor);
        });
    }

    /// <summary>Applies a scene change and the edited track it leaves, as one undo step in Edit, stopping both previews. Returns why it was refused, or null.</summary>
    private string? CommitScene(Func<Scene, (Scene Scene, Guid Edited)> change)
    {
        Transport.StopPreviews();
        return Mode == CameraMode.Editing ? RecordScene(change) : "The scene can only change while editing.";
    }

    /// <summary>Records a scene change and the edited track it leaves as one undo step. Returns why it was refused, or null.</summary>
    private string? RecordScene(Func<Scene, (Scene Scene, Guid Edited)> change)
    {
        EndLiveEdit();

        return Refusal(() =>
        {
            var (result, edited) = change(Scene);
            if (edited == EditedTrackId && (ReferenceEquals(result, Scene) || SameValues(result, Scene)))
                return;

            PlaylistEditing.RequireLastLoops(Scene, result);
            var step = Step(Current, result);
            history.Record(step);
            if (edited != EditedTrackId)
                ClearForSwitch();
            Scene = result;
            EditedTrackId = edited;
            TellReanchored(step.Reanchored, step.Scene.Anchor, result.Anchor);
        });
    }

    /// <summary>Runs <paramref name="attempt"/>; returns the refusal an <see cref="ArgumentException"/> carries, or null when it ran.</summary>
    private static string? Refusal(Action attempt)
    {
        try
        {
            attempt();
            return null;
        }
        catch (ArgumentException ex)
        {
            return ex.Message;
        }
    }

    private void Restore(EditSnapshot s)
    {
        var pointsBefore = Local.Points;
        var from = Scene.Anchor;
        if (s.Edited != EditedTrackId)
            ClearForSwitch();
        var board = s.Scene.Switchboard;
        var air = SwitchboardEditing.Follow(Scene.Switchboard.Live, Scene.Switchboard.Slots, board.Slots);
        Scene = ChoreographyPlaces.WithCurrent(s.Scene, Scene, s.Reanchored) with
        {
            Switchboard = board with { Live = air },
        };
        EditedTrackId = s.Edited;
        Selection.Restore(s.Selection, pointsBefore);
        TellReanchored(s.Reanchored, from, s.Scene.Anchor);
    }

    /// <summary>Raises <see cref="ChoreographiesReanchored"/> from <paramref name="from"/> to <paramref name="to"/> when <paramref name="reanchored"/>.</summary>
    private void TellReanchored(bool reanchored, Anchor from, Anchor to)
    {
        if (reanchored)
            ChoreographiesReanchored?.Invoke(this, new ReanchoredEventArgs(from, to));
    }

    /// <summary>Clears every selection, key and leg and puts the scrub head at 0, as switching tracks does.</summary>
    private void ClearForSwitch()
    {
        Selection.Clear();
        Transport.Park(0.0);
    }

    /// <summary>True when two scenes hold the same anchor, hidden set, playlists, selected playlist, switchboard and tracks by value.</summary>
    private static bool SameValues(Scene a, Scene b)
    {
        if (
            !SameSwitchboard(a.Switchboard, b.Switchboard)
            || a.Anchor != b.Anchor
            || a.AnchorPlaced != b.AnchorPlaced
            || a.SelectedPlaylistId != b.SelectedPlaylistId
            || a.Playlists.Count != b.Playlists.Count
            || a.Tracks.Count != b.Tracks.Count
            || !a.Hidden.SetEquals(b.Hidden)
        )
            return false;
        for (var i = 0; i < a.Playlists.Count; i++)
        {
            var x = a.Playlists[i];
            var y = b.Playlists[i];
            if (x with { Entries = y.Entries } != y || !x.Entries.SequenceEqual(y.Entries))
                return false;
        }

        for (var i = 0; i < a.Tracks.Count; i++)
        {
            var x = a.Tracks[i];
            var y = b.Tracks[i];
            if (ReferenceEquals(x, y))
                continue;
            if (
                x with { Points = y.Points, Timing = y.Timing } != y
                || !x.Points.SequenceEqual(y.Points)
                || !x.Timing.SequenceEqual(y.Timing)
            )
                return false;
        }

        return true;
    }

    /// <summary>True when two switchboards hold the same slots, toggles, Live and use by value.</summary>
    private static bool SameSwitchboard(Switchboard a, Switchboard b) =>
        a.Slots.SequenceEqual(b.Slots)
        && a.Live.Resume.SequenceEqual(b.Live.Resume)
        && a with { Slots = b.Slots, Live = a.Live with { Resume = b.Live.Resume } } == b;
}
