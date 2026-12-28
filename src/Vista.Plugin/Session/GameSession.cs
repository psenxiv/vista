using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Choreography;
using Vista.Core.Scenes;
using Vista.Core.Session;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Aiming;
using Vista.Plugin.Game;
using Vista.Plugin.Ui.Widgets;
#if DEBUG
using Vista.Core.SelfTest;
#endif

namespace Vista.Plugin.Session;

/// <summary>Carries out the session's mode changes in game: free-cam, movement lock, camera ownership and UI; and edits that need the camera.</summary>
internal sealed class GameSession
{
    /// <summary>Why an edit that needs the camera is refused when it can't be read.</summary>
    private const string CameraUnreadable = "Cannot read the camera.";

    private readonly NearbyCharacters characters = new();
    private readonly SessionState state;
    private readonly FreeCam freeCam = new();
    private readonly Configuration config;
    private readonly MovementLock movement;
    private bool owned;
    private CameraAccess.Snapshot? snapshotBeforeTakeover;
    private CameraState? lastFrame;

    public GameSession(Configuration config, MovementLock movement)
    {
        this.config = config;
        this.movement = movement;
        state = new SessionState(
            Ground.Below,
            characters,
            () =>
            {
                var slates = new SlateSettings(
                    config.StartSlate,
                    config.SlateCountIn,
                    config.EndSlate,
                    config.SlateFlash,
                    config.SlateChimes
                );
#if DEBUG
                slates = SelfTestLock.Slates(SelfTestRunning, slates);
#endif
                return slates;
            }
        );
    }

    /// <summary>The session this carries out.</summary>
    public SessionState State => state;

    /// <summary>What playing in Live hides; changing it while Live plays applies at once.</summary>
    public LiveUi WhenLive
    {
        get => config.WhenLive ?? LiveUiRules.FromLegacy(config.HideUiInLive);
        set
        {
            if (WhenLive == value)
                return;
            config.WhenLive = value;
            config.Save();
            if (state.Mode != CameraMode.Live)
                return;
            if (HidesGameUi && state.IsPlaying)
                GameUi.Hide();
            else if (!HidesGameUi)
                GameUi.Restore();
        }
    }

    /// <summary>True while Vista goes on drawing though the game UI is hidden.</summary>
    public bool KeepsDrawing => LiveUiRules.KeepsDrawing(WhenLiveNow, GameUi.HiddenByUs, state.SlateReady);

    /// <summary>True while Vista draws its windows; a game UI that can't be read counts as shown.</summary>
    public bool DrawsWindows =>
        LiveUiRules.DrawsWindows(WhenLiveNow, GameUi.HiddenByUs, GameUi.Visible == false, state.SlateReady);

    /// <summary>What playing in Live hides now: the choice, or nothing while a self-test runs.</summary>
#if DEBUG
    private LiveUi WhenLiveNow => SelfTestLock.WhenLive(SelfTestRunning, WhenLive);
#else
    private LiveUi WhenLiveNow => WhenLive;
#endif

    private bool HidesGameUi => LiveUiRules.HidesGameUi(WhenLiveNow);

    /// <summary>The characters loaded nearby, as last read.</summary>
    public NearbyCharacters Characters => characters;

    /// <summary>Reads the characters loaded nearby. Call once a frame from Framework.Update.</summary>
    public void RefreshCharacters() => characters.Update(CharacterTable.Read());

    /// <summary>True while the plugin writes the camera.</summary>
    public bool OwnsCamera => owned;

    /// <summary>True while flight keys and zoom are blocked: whenever the session locks input, and while a self-test holds the camera.</summary>
    public bool LocksInput
    {
        get
        {
#if DEBUG
            if (selfTestHolds)
                return true;
#endif
            return state.LocksInput;
        }
    }

    /// <summary>Called after every frame, whoever has the camera, with where Live's playlist was before it and how long it was.</summary>
    public Action<LiveTake?, float>? FrameMoved { get; set; }

    /// <summary>In Edit, previews the edited track in step with the timeline's <paramref name="time"/>.</summary>
    public void PlayAlong(Func<double> time) => Apply(state.PlayAlong(time), previewRefusal: true);

#if DEBUG
    private bool selfTestHolds;

    /// <summary>True while a self-test runs; Vista's controls and hotkeys do nothing until it ends.</summary>
    public bool SelfTestRunning { get; set; }

    /// <summary>True only during a call the self-test makes, which the lock lets through.</summary>
    public bool SelfTestActing { get; set; }

    /// <summary>How far a frame of the game's moves Vista's own on, while a self-test plays faster than the game; null for as far as the game's. Any release clears it.</summary>
    public Func<float, float>? SelfTestStep { get; set; }

    /// <summary>Takes the camera and holds movement as going to Edit or Live does, without changing mode, until the next release.</summary>
    public void SelfTestHold()
    {
        movement.Hold();
        TakeCamera();
        selfTestHolds = true;
    }
#endif

    /// <summary>The free-cam's speed setting.</summary>
    public FlySpeed Speed => freeCam.Speed;

    /// <summary>The free camera's position while editing.</summary>
    public Vector3 CameraPosition
    {
        get => freeCam.Position;
        set => freeCam.Position = value;
    }

    /// <summary>The free camera's roll in radians; setting it rolls about the facing, which stays put.</summary>
    public float CameraRoll
    {
        get => CameraRotation.ToAngles(freeCam.Rotation).Roll;
        set => freeCam.Rotation = FreeCamMotion.Roll(freeCam.Rotation, value - CameraRoll);
    }

    /// <summary>The field of view the camera is looking through, in radians.</summary>
    public float CameraFov
    {
        get => freeCam.Fov;
        set => freeCam.Fov = value;
    }

    /// <summary>The game's field of view from just before Vista took the camera, or null when Vista does not hold it.</summary>
    public float? TakeoverFov => snapshotBeforeTakeover?.Fov;

    /// <summary>The camera's yaw and pitch: the free cam's while it flies, otherwise the game's, or null when the game's cannot be read.</summary>
    public (float Yaw, float Pitch)? CameraAngles
    {
        get
        {
            if (!freeCam.Enabled)
                return CameraAccess.ReadAngles();
            var (yaw, pitch, _) = CameraRotation.ToAngles(freeCam.Rotation);
            return (yaw, pitch);
        }
    }

    /// <summary>Turns the free camera to face <paramref name="yaw"/> and <paramref name="pitch"/>, keeping its roll.</summary>
    public void TurnCamera(float yaw, float pitch) =>
        freeCam.Rotation = CameraRotation.FromAngles(yaw, pitch, CameraRoll);

    /// <summary>Turns the free camera's picture upright about its facing.</summary>
    public void LevelCameraRoll()
    {
        var forward = CameraRotation.Forward(freeCam.Rotation);
        freeCam.Rotation = CameraRotation.FromBasis(forward, CameraRotation.Upright(forward));
    }

    /// <summary>Moves the free camera by (forward, up, right) along its own axes, as the fly keys do.</summary>
    public void NudgeCamera(Vector3 input) =>
        freeCam.Position = FreeCamMotion.Step(freeCam.Position, input, freeCam.Rotation, 1f, 1f);

    /// <summary>Starts free-cam: from Off or View at the game camera, from Live at the current frame. No-op while editing.</summary>
    public void EnterEdit()
    {
        if (state.Mode == CameraMode.Editing)
            return;

        var start =
            state.Mode == CameraMode.Live
                ? state.LiveSteadyFrame ?? lastFrame ?? CameraAccess.ReadState()
                : CameraAccess.ReadState();
        if (start is null)
        {
            Plugin.Log.Error("cannot read camera state.");
            return;
        }

        switch (state.Edit())
        {
            case EditOutcome.FromGame:
                var (yaw, pitch) = CameraAccess.ReadAngles() ?? (0f, 0f);
                freeCam.Enable(start.Value.Position, CameraRotation.FromAngles(yaw, pitch, 0f), start.Value.Fov);
                movement.Hold();
                TakeCamera();
                break;
            case EditOutcome.FromLive:
                FlyFrom(start.Value);
                break;
            default:
                return;
        }

        GameUi.Restore();
        Plugin.Log.Information("mode: editing");
    }

    /// <summary>In Edit, previews from the scrub head; in Live, plays its shot; otherwise enters Live and plays, taking the camera. Refused when nothing can play.</summary>
    public void StartPlay()
    {
        var previewing = state.Mode == CameraMode.Editing;
        Apply(state.Play(LiveStart()), previewing);
    }

    /// <summary>In Edit, previews from the beginning; in Live, plays its shot from the start. Refused when nothing can play.</summary>
    public void RestartPlay()
    {
        var previewing = state.Mode == CameraMode.Editing;
        Apply(state.Restart(), previewing);
    }

    /// <summary>Restarts what plays, or goes to its start and stays paused; in Edit the free-cam flies on from any frame Core gives.</summary>
    public void GoToStart()
    {
        var editing = state.Mode == CameraMode.Editing;
        var (outcome, flyFrom) = state.GoToStart();
        Apply(outcome, editing);
        if (flyFrom is { } frame)
            FlyFrom(frame);
    }

    /// <summary>Enters Live paused, leaving the UI shown.</summary>
    public void CueLive() => Apply(state.Cue(LiveStart()));

    /// <summary>Live, holds the current frame; in Edit, stops a preview.</summary>
    public void StopPlay()
    {
        var editing = state.Mode == CameraMode.Editing;
        if (state.Stop())
            Plugin.Log.Information(editing ? "preview stopped" : "paused");
    }

    /// <summary>What Play/Pause does: stops a running shot or preview, starts one otherwise.</summary>
    public void TogglePlay()
    {
        if (state.IsPlaying)
            StopPlay();
        else
            StartPlay();
    }

    /// <summary>The switchboard's Play/Pause: holds its Program shot while it plays, plays it otherwise.</summary>
    public void ToggleBoard()
    {
        if (state.BoardPlaying)
        {
            state.PauseBoard();
            Plugin.Log.Information("switchboard paused");
        }
        else
        {
            Apply(state.PlayBoard());
        }
    }

    /// <summary>The switchboard's Go to start: restarts its Program shot while it plays, otherwise leaves it paused on its first frame.</summary>
    public void GoToStartBoard() => Apply(state.GoToStartBoard());

    /// <summary>Goes to Off, or to View when asked: stops playback and free-cam, unlocks, and hands the camera back. Every step is attempted, whatever the others do.</summary>
    public void Release(string reason, CameraMode to = CameraMode.Off)
    {
#if DEBUG
        SelfTestStep = null;
#endif
        var changed = true;
        Faults.Attempt("releasing the session", () => changed = state.Release(to));
        if (!changed && !owned)
            return;

        var snapshot = snapshotBeforeTakeover;
        lastFrame = null;
        owned = false;
        snapshotBeforeTakeover = null;
#if DEBUG
        selfTestHolds = false;
#endif

        Faults.Attempt("turning the free cam off", freeCam.Disable);
        Faults.Attempt("restoring the game UI", GameUi.Restore);
        Faults.Attempt("releasing the movement lock", movement.Release);
        // Without this the game carries on from our values rather than its own,
        // which leaves the camera wrong long after we stop writing.
        if (snapshot is { } taken)
            Faults.Attempt("restoring the camera", () => CameraAccess.Restore(taken));
        Faults.Attempt("disabling the input hooks", () => Plugin.Input.DisableHooks());

        Plugin.Log.Information("camera released: {Reason}", reason);
    }

    /// <summary>Adds a preset as a new track on the ground under the camera and edits it. Returns why it was refused, or null.</summary>
    public string? AddPreset(Preset preset) => state.AddPreset(preset, CameraPosition);

    /// <summary>Adds a built shape as a new track at <paramref name="anchor"/> and edits it. Returns why it was refused, or null.</summary>
    public string? AddShape(Track shape, Anchor anchor) => state.AddShape(shape, anchor);

    /// <summary>Moves the selected anchor to the camera, the one points are added from, with its points or on its own. Returns why it was refused, or null.</summary>
    public string? MoveAnchorToCamera(bool carry) =>
        CameraPoint() is { } camera ? state.MoveAnchorTo(camera.Position, carry) : CameraUnreadable;

    /// <summary>Adds the current camera to the end of the track. Returns why it was refused, or null.</summary>
    public string? AddToEnd() => WithCurrentPoint(state.AddToEnd);

    /// <summary>Adds the current camera after the selected point and selects it. Returns why it was refused, or null.</summary>
    public string? AddAfterSelected() => WithCurrentPoint(state.AddAfterSelected);

    /// <summary>Replaces the selected point with the current camera. Returns why it was refused, or null.</summary>
    public string? OverwriteSelected() => WithCurrentPoint(state.OverwriteSelected);

    /// <summary>Sets the aim mode; the first Look At with no points goes ahead of the camera. Returns why it was refused, or null.</summary>
    public string? SetAim(AimMode aim)
    {
        if (CameraPoint() is { } camera)
            return state.SetAim(aim, camera);
        var placesFromCamera = TrackEditing.LookAtFromCamera(state.Track, aim);
        return state.Mode == CameraMode.Editing && placesFromCamera
            ? CameraUnreadable
            : state.SetAim(aim, new ControlPoint(Vector3.Zero, 0f, 0f, 1f));
    }

    /// <summary>Edits a track and flies the editor camera to its first point, as a point's double-click does. Returns why it was refused, or null.</summary>
    public string? FlyToFirstPoint(Guid id)
    {
        var refusal = state.SwitchTrack(id);
        if (refusal is null)
            JumpToPoint(0);
        return refusal;
    }

    /// <summary>Stops dragging the scrub head; the free-cam flies on from any frame Core gives.</summary>
    public void FinishScrub()
    {
        if (state.Transport.EndScrub() is { } frame)
            FlyFrom(frame);
    }

    /// <summary>Links point <paramref name="index"/> to the camera, flying the free-cam from it, or ends the link when it's the point linked.</summary>
    public void ToggleLink(int index)
    {
        if (state.LinkedPoint == index)
            state.Unlink();
        else if (state.LinkPoint(index) is { } frame)
            FlyFrom(frame);
    }

    /// <summary>Puts the free-cam at point <paramref name="index"/> while editing, as a scrub release would.</summary>
    public void JumpToPoint(int index)
    {
        if (state.JumpToPoint(index) is { } frame)
            FlyFrom(frame);
    }

    /// <summary>Where the camera goes this frame, or null to leave it to the game. Called from the camera hook.</summary>
    public CameraState? Frame(float dt)
    {
#if DEBUG
        if (SelfTestStep is { } step)
            dt = step(dt);
#endif
        var before = state.CurrentTake;
        var frame = OwnedFrame(dt);
        FrameMoved?.Invoke(before, dt);
        return frame;
    }

    /// <summary>Where the camera goes this frame, or null while the game has it.</summary>
    private CameraState? OwnedFrame(float dt)
    {
        if (!owned)
            return null;

        var frame = state.Mode switch
        {
            CameraMode.Editing => EditingFrame(dt),
            CameraMode.Live => state.LiveFrame(dt),
            _ => null,
        };

        lastFrame = frame;
        return frame;
    }

    /// <summary>Runs <paramref name="edit"/> with the current camera as a control point, or the previewed frame while previewing.</summary>
    private string? WithCurrentPoint(Func<ControlPoint, string?> edit)
    {
        if (state.AddPointRefusal is { } refusal)
            return refusal;
        return CameraPoint() is { } point ? edit(point) : CameraUnreadable;
    }

    /// <summary>The current camera as a control point, or the previewed frame while previewing; null when the camera can't be read.</summary>
    public ControlPoint? CameraPoint()
    {
        if (state.Transport.FrameForNewPoints is { } previewed)
            return ControlPoint.FromFrame(previewed);

        var camera = CameraAccess.ReadState();
        if (camera is null)
            return null;
        if (freeCam.Enabled)
            return ControlPoint.FromRotation(camera.Value.Position, freeCam.Rotation, camera.Value.Fov);

        return CameraAccess.ReadAngles() is { } angles
            ? new ControlPoint(camera.Value.Position, angles.Yaw, angles.Pitch, camera.Value.Fov)
            : null;
    }

    /// <summary>While editing: the frame Core shows, or the free-cam, first flying it from any hand-off Core gives.</summary>
    private CameraState? EditingFrame(float dt)
    {
        var step = state.Transport.EditingFrame(dt, FreeCam.HasFlightInput());
        if (step.FlyFrom is { } handOff)
            FlyFrom(handOff);
        if (step.Shown is { } shown)
            return shown;
        var flown = freeCam.Tick(dt);
        // The linked point follows the free-cam only, never a frame of its own track.
        if (state.LinkedPoint is not null && flown is { } camera)
            Refusal.Report(state.FollowLinked(ControlPoint.FromFrame(camera)));
        return flown;
    }

    /// <summary>Where Live begins, holding until something plays: the Edit camera's last frame, otherwise the game camera's; null when it can't be read.</summary>
    private CameraState? LiveStart() =>
        state.Mode == CameraMode.Editing ? lastFrame ?? CameraAccess.ReadState() : CameraAccess.ReadState();

    /// <summary>Carries out a play, restart or go to start outcome in game. <paramref name="previewRefusal"/> says a refusal is the edited track's, not Live's.</summary>
    private void Apply(PlayOutcome outcome, bool previewRefusal = false)
    {
        switch (outcome)
        {
            case PlayOutcome.Previewed:
                Plugin.Log.Information("preview");
                return;
            case PlayOutcome.WentToStart:
                Plugin.Log.Information("went to the start");
                return;
            case PlayOutcome.Refused:
                Plugin.Log.Debug(previewRefusal ? "cannot preview a track with no points." : "nothing to play.");
                return;
            case PlayOutcome.ReHid:
                if (HidesGameUi)
                    GameUi.Hide();
                return;
            case PlayOutcome.Resumed:
                if (HidesGameUi)
                    GameUi.Hide();
                Plugin.Log.Information("resumed");
                return;
            case PlayOutcome.StartedFromGame or PlayOutcome.CuedFromGame:
                movement.Hold();
                TakeCamera();
                break;
        }

        freeCam.Disable();
        if (outcome is PlayOutcome.Cued or PlayOutcome.CuedFromGame)
        {
            Plugin.Log.Information("mode: live, cued");
            return;
        }

        if (HidesGameUi)
            GameUi.Hide();
        Plugin.Log.Information(
            outcome == PlayOutcome.StartedFromGame ? "mode: live, playing" : "playing from the start"
        );
    }

    /// <summary>Takes the camera, remembering what to put back on release.</summary>
    private void TakeCamera()
    {
        snapshotBeforeTakeover ??= CameraAccess.Capture();
        owned = true;
    }

    /// <summary>Puts the free-cam at <paramref name="frame"/>, facing its way with its up.</summary>
    private void FlyFrom(CameraState frame)
    {
        freeCam.Enable(frame.Position, CameraRotation.FromBasis(frame.LookAt - frame.Position, frame.Up), frame.Fov);
    }
}
