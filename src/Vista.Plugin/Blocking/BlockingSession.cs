#if DEBUG
using System.Numerics;
using Vista.Core.Blocking;
using Vista.Core.Camera;
using Vista.Core.Display;
using Vista.Core.Session;
using Vista.Plugin.Game;
using Vista.Plugin.Session;

namespace Vista.Plugin.Blocking;

/// <summary>One actor's fixed orders, the timeline's clock, and when the actor is held. The window only asks; every write to the actor is made from the framework update.</summary>
internal sealed class BlockingSession(GameSession game, Faults faults)
{
    /// <summary>The slowest a move can be, in yalms a second.</summary>
    public const float MinMove = 0.1f;

    /// <summary>The fastest a move can be, in yalms a second.</summary>
    public const float MaxMove = 20f;

    /// <summary>The slowest an animation can play, as a share of its own speed.</summary>
    public const float MinAnimation = 0.05f;

    /// <summary>The fastest an animation can play, as a share of its own speed.</summary>
    public const float MaxAnimation = 5f;

    /// <summary>The slowest an actor can turn on the spot, in degrees a second.</summary>
    public const float MinTurn = 10f;

    /// <summary>The fastest an actor can turn on the spot, in degrees a second.</summary>
    public const float MaxTurn = 1440f;

    private readonly BlockingClock clock = new();
    private readonly ActorPuppet puppet = new();
    private FixedEmotes? emotes;
    private EmoteLengths? lengths;
    private GposeActor? requested;
    private bool releaseRequested;
    private uint territory;
    private Vector3 position;
    private float rotation;
    private ActorSchedule? schedule;
    private GaitSpeeds moves = GaitSpeeds.Default;
    private GaitSpeeds animation = new(1f, 1f);
    private float turn = Angles.Degrees(ActorSchedule.TurnSpeed);
    private bool turnsOnly;
    private bool waveTwice;
    private bool cutWave;

    private bool wasGposing;
    private CameraMode lastMode;

    // False after the mode or GPose changed, until a frame has passed: what that does to the clock isn't playing or moving it.
    private bool settled;

    // Set by the window between frames, and taken by the next one.
    private bool moved;
    private bool dragged;

    // As of the last frame placed, to see playing begin, time go back and a drag end.
    private bool wasPlaying;
    private bool wasDragging;
    private double lastTime;

    /// <summary>The actor chosen, whether or not it's held.</summary>
    public GposeActor? Chosen { get; private set; }

    /// <summary>Where the orders start from and which way the actor faces there, or null with none chosen.</summary>
    public (Vector3 Position, float Rotation)? Start => Chosen is null ? null : (position, rotation);

    /// <summary>Whether the gizmo that moves the starting position is shown.</summary>
    public bool MovesStart { get; set; }

    /// <summary>True when the starting position can be moved: in GPose and Edit, with an actor chosen.</summary>
    public bool CanMoveStart =>
        Chosen is not null && !Stopped && game.State.Mode == CameraMode.Editing && Plugin.ClientState.IsGPosing;

    /// <summary>The timeline's end, as of the last frame.</summary>
    public TimelineEnd End { get; private set; } = BlockingTimeline.Of([], null, playlistLoops: false);

    /// <summary>Where the playhead is drawn, in seconds.</summary>
    public double Playhead => clock.Playhead(End);

    /// <summary>True while time moves on, or Live's playlist is held by the slate.</summary>
    public bool Playing => FollowsLive(out var take) && !take.Finished ? game.State.IsPlaying : clock.Playing;

    /// <summary>True while the actor is held.</summary>
    public bool Holds => puppet.Holds;

    /// <summary>What the actor is doing at the time, or null with none chosen.</summary>
    public ActorMoment? Moment => schedule?.At(clock.Time);

    /// <summary>Why the actor isn't held or written to, or null.</summary>
    public string? Refusal { get; private set; }

    /// <summary>What's odd about the held actor's animation, or null.</summary>
    public string? Note => puppet.Note;

    /// <summary>The emotes the game doesn't have under the names looked for, or null.</summary>
    public string? MissingEmotes => emotes?.Missing;

    /// <summary>True when the window's Play, Restart and playhead do something.</summary>
    public bool CanPlay => Chosen is not null && game.State.Mode != CameraMode.Off && !Stopped;

    /// <summary>How fast a walk and a run cover the ground.</summary>
    public GaitSpeeds Moves
    {
        get => moves;
        set
        {
            moves = new GaitSpeeds(Held(value.Walk, moves.Walk), Held(value.Run, moves.Run));
            Rebuild();

            static float Held(float speed, float otherwise) => SettingRange.Hold(speed, MinMove, MaxMove, otherwise);
        }
    }

    /// <summary>How fast the walk's and the run's animations play.</summary>
    public GaitSpeeds Animation
    {
        get => animation;
        set
        {
            animation = new GaitSpeeds(Held(value.Walk, animation.Walk), Held(value.Run, animation.Run));

            static float Held(float speed, float otherwise) =>
                SettingRange.Hold(speed, MinAnimation, MaxAnimation, otherwise);
        }
    }

    /// <summary>How fast the actor turns on the spot, in degrees a second.</summary>
    public float Turn
    {
        get => turn;
        set
        {
            turn = SettingRange.Hold(value, MinTurn, MaxTurn, turn);
            Rebuild();
        }
    }

    /// <summary>Whether the routine is the one of turns, rather than a bit of everything.</summary>
    public bool TurnsOnly
    {
        get => turnsOnly;
        set
        {
            turnsOnly = value;
            clock.Seek(0.0);
            Rebuild();
        }
    }

    /// <summary>Whether the timeline starts again when it reaches its end, outside Live.</summary>
    public bool Repeats { get; set; }

    /// <summary>Whether the wave is done twice.</summary>
    public bool WaveTwice
    {
        get => waveTwice;
        set
        {
            waveTwice = value;
            Rebuild();
        }
    }

    /// <summary>Whether the wave is cut short.</summary>
    public bool CutWave
    {
        get => cutWave;
        set
        {
            cutWave = value;
            Rebuild();
        }
    }

    private bool Stopped => game.State.Stopped || faults.Any;

    /// <summary>Chooses <paramref name="actor"/> at the next framework update, letting go of any other.</summary>
    public void Choose(GposeActor actor) => requested = actor;

    /// <summary>Lets go of the actor at the next framework update.</summary>
    public void Release() => releaseRequested = true;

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

    /// <summary>Puts the playhead at <paramref name="time"/> while it's dragged, pausing Live there too; call each frame it's held.</summary>
    public void Drag(double time)
    {
        if (!CanPlay)
            return;
        if (FollowsLive(out _))
            game.State.SeekLive(time);
        clock.Seek(time);
        dragged = true;
    }

    /// <summary>Moves where the orders start from, and the actor with them; call each frame while it's dragged.</summary>
    public void MoveStart(Vector3 to, float facing)
    {
        if (!CanMoveStart || !Vectors.IsFinite(to) || !float.IsFinite(facing))
            return;
        (position, rotation) = (to, facing);
        Rebuild();
        dragged = true;
    }

    /// <summary>Moves where the orders start from to the ground under the free camera, facing the way it looks.</summary>
    public void BringStartToCamera()
    {
        var camera = game.CameraPosition;
        if (Ground.Below(camera) is { } ground && game.CameraAngles is { } look)
            MoveStart(camera with { Y = ground }, Angles.Wrap(look.Yaw - MathF.PI));
    }

    /// <summary>Lets go of the actor when it must be, and notices the mode and GPose changing. Runs each framework update before anything else of blocking's, and again before placing the actor.</summary>
    public void Watch()
    {
        if (!Plugin.ClientState.IsGPosing)
            puppet.Forget("GPose ended");
        else if (LetGoReason() is { } reason)
            puppet.LetGo(reason);

        if (releaseRequested && !FollowsLive(out _))
            clock.Pause();
        releaseRequested = false;

        var mode = game.State.Mode;
        var gposing = Plugin.ClientState.IsGPosing;
        if (mode == lastMode && gposing == wasGposing)
            return;
        clock.Pause();
        if (mode != lastMode && mode == CameraMode.Live)
            clock.Seek(0.0);
        lastMode = mode;
        wasGposing = gposing;
        settled = false;
    }

    /// <summary>Lets go of the actor, or forgets it once GPose has ended, when Vista stops or unloads.</summary>
    public void LetGo(string reason)
    {
        clock.Pause();
        puppet.LetGo(reason);
    }

    /// <summary>Lets go of the actor for the last time, forgetting one that can't be put back now.</summary>
    public void Unload()
    {
        LetGo("plugin unload");
        puppet.Forget("it couldn't be put back before unloading");
    }

    /// <summary>Puts the actor where the timeline has it. Runs each framework update, after the keys.</summary>
    public void Place()
    {
        Watch();
        if (Stopped)
            return;
        TakeRequest();
        ReadEnd();
        if (game.State.CurrentTake is { } take)
            clock.Follow(take, take, 0.0, End);

        var dragging = dragged || game.State.CurrentTake is { Scrubbing: true };
        var plays = settled && !dragging && clock.Playing;
        var began = plays && !wasPlaying;
        var wentBack = plays && clock.Time < lastTime;
        var restart = began || wentBack || (moved && !dragging) || (wasDragging && !dragging);
        var takes = began || wentBack || moved || dragging;
        settled = true;
        moved = false;
        dragged = false;
        wasPlaying = clock.Playing;
        wasDragging = dragging;
        lastTime = clock.Time;

        if (takes && !puppet.Busy)
            Take();
        if (!puppet.Holds || schedule is null)
            return;
        var moment = schedule.At(clock.Time);
        var emote = moment.Emote is { } order ? emotes?.ById(order.Emote) : null;
        puppet.Place(moment, emote, animation, clock.Time, still: dragging || !clock.Playing, dragging, restart);
        Refusal = puppet.Refusal;
    }

    /// <summary>Moves the timeline on by a frame of <paramref name="dt"/>, which Live began at <paramref name="before"/>. Runs from the camera hook, after Live's own frame.</summary>
    public void MoveOn(LiveTake? before, float dt)
    {
        if (Stopped || game.State.Mode == CameraMode.Off)
            return;
        if (before is { } was && game.State.CurrentTake is { } now)
            clock.Follow(was, now, dt, End);
        else
            AdvanceAlone(dt);
    }

    /// <summary>Moves the timeline on by itself, starting it again at the end when it repeats.</summary>
    private void AdvanceAlone(float dt)
    {
        var played = clock.Playing;
        clock.Advance(dt, End);
        if (Repeats && played && !clock.Playing && clock.AtEnd(End))
            clock.Restart();
    }

    /// <summary>Why a held actor must be let go now, or null.</summary>
    private string? LetGoReason() =>
        !Plugin.ClientState.IsLoggedIn ? "logged out"
        : Plugin.ClientState.TerritoryType != territory ? "the territory changed"
        : Stopped ? "Vista stopped"
        : game.State.Mode == CameraMode.Off ? "Off"
        : releaseRequested ? "Release"
        : puppet is { Busy: true, Holds: false } ? "let go of earlier"
        : null;

    /// <summary>True in Live without the switchboard, where the timeline follows the playlist.</summary>
    private bool FollowsLive(out LiveTake take)
    {
        take = game.State.CurrentTake ?? default;
        return game.State.CurrentTake is not null;
    }

    /// <summary>Chooses the actor the window asked for, laying the orders out from where it stands.</summary>
    private void TakeRequest()
    {
        if (requested is not { } actor)
            return;
        requested = null;
        puppet.LetGo("another was chosen");
        if (puppet.Busy)
        {
            Refuse("an actor is still being let go");
            return;
        }

        if (ActorPuppet.Where(actor, out var refusal) is not { } place)
        {
            Refuse(refusal);
            return;
        }

        emotes ??= new FixedEmotes();
        lengths = EmoteLengths.For(actor);
        Chosen = actor;
        territory = Plugin.ClientState.TerritoryType;
        (position, rotation) = place;
        Rebuild();
        if (!FollowsLive(out _))
        {
            clock.Pause();
            clock.Seek(0.0);
        }

        Take();
    }

    /// <summary>Takes hold of the chosen actor, unless the mode is Off or it was chosen somewhere else.</summary>
    private void Take()
    {
        if (Chosen is not { } actor)
            return;
        Refuse(
            game.State.Mode == CameraMode.Off ? "the mode is Off"
            : Plugin.ClientState.TerritoryType != territory ? "it was chosen in another territory"
            : puppet.Take(actor)
        );
    }

    /// <summary>Keeps why the actor isn't held, logging it as it changes.</summary>
    private void Refuse(string? why)
    {
        if (why is not null && why != Refusal)
            Plugin.Log.Information("[blocking] didn't take hold: {Why:l}", why);
        Refusal = why;
    }

    /// <summary>Lays the orders out again after a change to them or their speeds.</summary>
    private void Rebuild()
    {
        if (Chosen is null || emotes is null || lengths is null)
            return;
        schedule = turnsOnly
            ? TurnOrders.Schedule(position, rotation, emotes, Runs, moves, Angles.Radians(turn))
            : FixedOrders.Schedule(position, rotation, emotes, Runs, moves, Angles.Radians(turn), waveTwice, cutWave);
    }

    /// <summary>How long one of the fixed emotes takes the chosen actor.</summary>
    private EmoteRun Runs(uint emote) =>
        emotes?.ById(emote) is { } found && lengths is not null ? lengths.Of(found) : default;

    /// <summary>Reads the timeline's end. With no actor, the playlist is read only in Live, so editing a scene isn't slowed.</summary>
    private void ReadEnd()
    {
        var row = Chosen is not null || game.State.Mode == CameraMode.Live ? game.State.SelectedPlaylistRow : null;
        End = BlockingTimeline.Of(
            schedule is null ? [] : [(schedule.End, schedule.Endless)],
            row?.Timeline,
            row?.Loops ?? false
        );
    }
}
#endif
