using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using Vista.Core.Camera;
using Vista.Core.Choreography;
using Vista.Plugin.Game;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Vista.Plugin.Choreography;

/// <summary>Takes hold of one actor, puts it where it's told each frame, and lets go of it. Everything is written from the framework update, through a pointer found and checked afresh each time.</summary>
internal sealed unsafe class ActorPuppet
{
    private const ushort Idle = 3;

    // The idle with the weapon drawn, battle/idle, which the game swaps the plain idle for while the weapon is out.
    private const ushort BattleIdle = 34;

    // How near, in seconds, an emote played once gets to its animation's end before it's held there: a few frames.
    private const double EndHeld = 0.06;

    // The game's own drawing and sheathing of the weapon.
    private const ushort DrawTimeline = 1;
    private const ushort SheatheTimeline = 2;
    private const ushort TurnLeft = 7;
    private const ushort TurnRight = 8;
    private const ushort Walk = 13;
    private const ushort Run = 22;

    /// <summary>How long, in seconds, a started animation is waited for before whatever the body plays is read and moved instead.</summary>
    private const double LoadWait = 0.5;

    /// <summary>How long, in seconds, an animation is given to load before its length is read.</summary>
    private const double LoadedAfter = 0.5;

    /// <summary>The same for an emote's opening movement, which can be over sooner.</summary>
    private const double OpeningLoadedAfter = 0.1;

    /// <summary>How far, in yalms, the actor has to move before the ground is looked for again.</summary>
    private const float GroundMoved = 0.001f;

    /// <summary>How many animation slots are held still: base, upper body, facial and add.</summary>
    private const int Slots = 4;

    /// <summary>How long, in seconds, an aimed emote waits for its target to take before it starts anyway.</summary>
    private const double LongestWait = 4 * ActorSchedule.TargetLead;

    private GposeCharacter? actor;
    private ActorMemory? memory;
    private readonly BrioBridge brio = new();

    private readonly LengthReading reading = new();

    // The body's animations when one was last started, by Vista or by the game going on to an emote's loop, which it shows for a frame or more until the new one loads.
    private (HashSet<nint> Controls, long At)? outgoing;

    // The body's animation read and moved, and whether it's known to be the one started last rather than the first found.
    private nint? body;
    private bool trusted;

    // The timeline slot 0 played when last looked at, and the body's animations then.
    private ushort lastPlaying;
    private readonly HashSet<nint> seen = [];
    private ActorObserver observer = new(0);
    private bool overridden;
    private bool throughBrio;
    private string? leaving;
    private (Activity Activity, EmoteAction? Emote, double Began, bool Aimed)? shown;
    private int? shownAction;
    private ActorRefusal? refusal;

    // Where the game ends each emote played once by itself, and when one it ended is started again.
    private readonly GameEndWatch gameEnd = new();

    // The character the hard and soft target were last set to, and when they became that.
    private (ulong Id, long Since)? aiming;

    // True while the head and eyes are pointed at a point.
    private bool lookingAtPoint;

    // The gaze last written since the last put-back, as logged: the character targeted and whether a point is looked at; null when none was.
    private (ulong? Character, bool Point)? gazeShown;

    // How many frames in a row the targets had to be set again, so a game that never keeps them is logged once.
    private int retargets;

    /// <summary>After this many frames in a row of setting the targets again, the log says what they read back as.</summary>
    private const int RetargetsLogged = 30;

    // The point last written to the head's look-at, and how many times the game was seen to have changed it since, of which the first few are logged.
    private Vector3? lookedAt;
    private int lookOverwrites;
    private const int LookOverwritesLogged = 5;

    // True while an aimed emote waits for its target to take before it's started, and when it began to.
    private bool startWaits;
    private long waitingSince;

    // Whether the emote started last plays its aimed version.
    private bool aimedPlayed;

    // True once the emote started last was moved on from its opening, which is done once a start so the game and Vista don't switch it back and forth.
    private bool openingSkipped;

    // Where the ground was last looked for, and what was found.
    private (Vector3 At, float? Height)? ground;

    /// <summary>The time now in seconds, as the length is read by.</summary>
    private static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <summary>The actor held, until it's been let go.</summary>
    public GposeCharacter? Target => actor;

    /// <summary>True while an actor is held, from its first write until it's been let go.</summary>
    public bool Busy => memory is not null;

    /// <summary>True while an actor is held and is written to.</summary>
    public bool Holds => Busy && leaving is null;

    /// <summary>Why the held actor wasn't written to this frame, or null.</summary>
    public string? Problem => refusal?.Problem;

    /// <summary>How long an emote's animation was seen to be as of the last placing, when that's newly known.</summary>
    public EmoteMeasure? Measured { get; private set; }

    /// <summary>Takes hold of <paramref name="target"/>, remembering how it was. Writes nothing yet. Returns why it was refused, or null.</summary>
    public ActorRefusal? Take(GposeCharacter target)
    {
        if (Busy)
            return ActorCast.StillHeld;
        if (!GposeCharacters.TryFind(target, out var character, out var refused))
            return refused;

        Plugin.Log.Information(
            "[actors] taking hold of index {Index}, kind {Kind}, base id {Base}",
            target.Index,
            target.Kind,
            target.BaseId
        );
        var was = ActorMemory.Of(character, Slots);
        Plugin.Log.Information("[actors] it was: {State:l}", was.Text);
        actor = target;
        memory = was;
        leaving = null;
        observer = new ActorObserver(target.Index);
        shown = null;
        ground = null;
        brio.Retry();
        Refuse(null);
        return null;
    }

    /// <summary>Puts the held actor where <paramref name="moment"/> has it, looking as <paramref name="gaze"/> says, its animation started afresh when that changed or on <paramref name="restart"/>, and held while <paramref name="still"/>; while <paramref name="dragging"/> it's started only as the action or what the actor does in it changes. An emote's <paramref name="run"/> is how long its opening and each run take, as the schedule has it; one played once that's held still is put short of where the game ends it. An <paramref name="aimed"/> emote plays at <paramref name="aimAt"/> once the target has taken, and as with no target when that's null.</summary>
    public void Place(
        ActorMoment moment,
        GameEmote? emote,
        bool aimed,
        GazeOrder? gaze,
        ulong? aimAt,
        bool? weapon,
        bool still,
        bool dragging,
        bool restart,
        EmoteRun run
    )
    {
        Measured = null;
        if (!Holds || actor is not { } target)
            return;
        if (!GposeCharacters.TryFind(target, out var character, out var refused))
        {
            // Whatever is there when it's back starts afresh.
            shown = null;
            if (refused.Gone)
                Forget(refused.Why);
            else
                Refuse(refused);
            return;
        }

        if (!Vectors.IsFinite(moment.Position) || !float.IsFinite(moment.Rotation))
        {
            Refuse(new ActorRefusal(ActorProblem.NoPosition, "where it should be isn't a number"));
            return;
        }

        Refuse(null);
        observer.Read(character);
        var position = moment.Grounded ? OnGround(moment.Position) : moment.Position;
        // A plugin holding the actor throws SetPosition away, which shows only when there's somewhere to move from.
        if (throughBrio || shown is null)
            character->Position = position + Vector3.UnitY;
        Move(character, position, moment.Rotation, position, moment.Rotation);
        Insist(target, character, position, moment.Rotation);
        observer.Wrote(position);

        var aim = aimed ? aimAt : null;
        var now = (moment.Activity, moment.Emote, moment.Began, aimed);
        var changed = dragging ? moment.ActionIndex != shownAction || moment.Activity != shown?.Activity : shown != now;
        var once = PlayedOnce(moment, emote);
        // One played once that the game no longer plays has been ended by it.
        var revives =
            !changed
            && shown is { Activity: Activity.Emoting }
            && once is not null
            && !Plays(character, once)
            && gameEnd.Revives(moment.Into, run.EndOf(1), still);
        var starts = restart || startWaits || shown is null || changed || revives;
        // An aimed emote about to start holds the game target on its own target, which a later flag may have changed.
        var aimsNow = starts && moment.Activity == Activity.Emoting && emote is not null && aim is not null;
        Look(target, character, aimsNow ? new GazeOrder(aim, null) : gaze);
        if (starts)
        {
            if (aimsNow && aim is { } id && WaitsForAim(target, id))
            {
                SetSpeeds(character, moment, still: true);
                return;
            }

            startWaits = false;
            Start(character, moment, emote, aim, run.Opening);
            shown = now;
        }

        shownAction = moment.ActionIndex;
        var put =
            still && once is not null
                ? moment with
                {
                    Into = gameEnd.Hold(new EmoteVersion(once.Id, aimedPlayed), moment.Into, run.EndOf(1)),
                }
                : moment;
        // One played once that's at its end while its block goes on stays on its last frame, so the game never ends it.
        var ends = AtEnd(character, put, emote, run.Opening);
        SetSpeeds(character, moment, still || ends);
        Seek(character, put, emote, still || ends, run.Opening);
        // Not on a start's frame, when slot 0 can still show what played before.
        if (!starts && once is not null && Plays(character, once))
            gameEnd.Put(put.Into);
        // An emote that draws or puts away the weapon does so itself as it plays; held or scrubbed, it skips the moment it does, so the weapon is set.
        if (still || emote is not { Weapon: not WeaponChange.None })
            HoldWeapon(character, moment, weapon ?? memory?.WeaponDrawn, still);
    }

    /// <summary>The moment's emote when it's played once, which the game can end early by itself, or null; one that draws or puts away the weapon ends into an idle as it should.</summary>
    private static GameEmote? PlayedOnce(ActorMoment moment, GameEmote? emote) =>
        moment is { Activity: Activity.Emoting, Emote.Repeats: false }
        && emote is { Loops: false, Weapon: WeaponChange.None }
            ? emote
            : null;

    /// <summary>True while slot 0 plays the opening or main timeline of <paramref name="emote"/>'s version started last.</summary>
    private bool Plays(Character* character, GameEmote emote)
    {
        var playing = character->Timeline.TimelineSequencer.TimelineIds[0];
        return playing == MainOf(emote) || (emote.Intro != 0 && playing == emote.Intro);
    }

    /// <summary>Points the actor's targets and look-at where <paramref name="gaze"/> says, saving them as they were before the first write; with none, puts back whatever was written.</summary>
    private void Look(GposeCharacter target, Character* character, GazeOrder? gaze)
    {
        if (memory is not { } was)
            return;
        if (gaze is not { } order)
        {
            if (gazeShown is not null && was.Gaze is { } before)
                PutBackGaze(target, character, before);
            return;
        }

        var saved = was.Gaze;
        if (saved is null)
        {
            saved = ActorGaze.Read(character);
            memory = was with { Gaze = saved };
        }

        if (order.Point is null && lookingAtPoint)
        {
            ActorGaze.LookAsBefore(character, saved);
            lookingAtPoint = false;
        }

        var retargeted = ActorGaze.Target(character, order.Character ?? GposeCharacters.NoEntity);
        retargets = retargeted ? retargets + 1 : 0;
        if (retargets == RetargetsLogged)
            Plugin.Log.Warning(
                "[actors] index {Index}'s targets keep reading back as {Hard:X} and {Soft:X}",
                target.Index,
                character->TargetId.Id,
                character->SoftTargetId.Id
            );
        aiming =
            order.Character is not { } who ? null
            : retargeted || aiming?.Id != who ? (who, Stopwatch.GetTimestamp())
            : aiming;
        if (order.Point is { } point)
        {
            NoteLookOverwritten(target, character);
            ActorGaze.Look(character, point);
            lookingAtPoint = true;
            lookedAt = point;
        }
        else
        {
            lookedAt = null;
        }

        var kind = (order.Character, order.Point is not null);
        if (kind == gazeShown)
            return;
        gazeShown = kind;
        if (order.Character is { } id)
            Plugin.Log.Information("[actors] index {Index} targets object {Id:X}", target.Index, id);
        else if (order.Point is not null)
            Plugin.Log.Information("[actors] index {Index} looks at the camera", target.Index);
        else
            Plugin.Log.Information("[actors] index {Index}'s targets cleared", target.Index);
    }

    /// <summary>Logs, the first few times, when the head's look-at no longer holds what was written to it last frame.</summary>
    private void NoteLookOverwritten(GposeCharacter target, Character* character)
    {
        if (lookedAt is not { } wrote || lookOverwrites >= LookOverwritesLogged)
            return;
        var (type, point, count) = ActorGaze.HeadLook(character);
        if (type == CharacterLookAtTargetParam.TargetInfoType.Unk3 && Vector3.Distance(point, wrote) < 0.01f)
            return;
        lookOverwrites++;
        Plugin.Log.Warning(
            "[actors] index {Index}'s head look-at reads back as {Type} at {Point} (of {Count} params), not as written at {Wrote}",
            target.Index,
            type,
            point,
            count,
            wrote
        );
    }

    /// <summary>Puts the targets and look-at back as they were before the first write.</summary>
    private void PutBackGaze(GposeCharacter target, Character* character, GazeMemory was)
    {
        ActorGaze.PutBack(character, was);
        (aiming, lookingAtPoint, gazeShown) = (null, false, null);
        Plugin.Log.Information("[actors] index {Index}'s targets and look-at put back", target.Index);
    }

    /// <summary>True while an aimed emote's start waits for the game target to have been <paramref name="id"/> for <see cref="ActorSchedule.TargetLead"/>, give or take a frame, and for no longer than <see cref="LongestWait"/>.</summary>
    private bool WaitsForAim(GposeCharacter target, ulong id)
    {
        var lead = ActorSchedule.TargetLead - FrameTime.Seconds;
        if (aiming is { } held && held.Id == id && Stopwatch.GetElapsedTime(held.Since).TotalSeconds >= lead)
            return false;
        if (!startWaits)
        {
            (startWaits, waitingSince) = (true, Stopwatch.GetTimestamp());
            Plugin.Log.Information("[actors] index {Index}'s aimed emote waits for its target", target.Index);
            return true;
        }

        if (Stopwatch.GetElapsedTime(waitingSince).TotalSeconds < LongestWait)
            return true;
        Plugin.Log.Information("[actors] index {Index}'s aimed emote starts without its target taking", target.Index);
        return false;
    }

    /// <summary>Draws or sheathes the weapon when it isn't as it should be, standing and playing as the game does it, and otherwise at once.</summary>
    private void HoldWeapon(Character* character, ActorMoment moment, bool? drawn, bool still)
    {
        if (drawn is not { } wanted || character->IsWeaponDrawn == wanted)
            return;
        character->Timeline.IsWeaponDrawn = wanted;
        Plugin.Log.Information("[actors] weapon {State:l}", wanted ? "drawn" : "sheathed");
        if (moment.Activity != Activity.Standing || still)
            return;
        var timeline = wanted ? DrawTimeline : SheatheTimeline;
        character->Timeline.TimelineSequencer.PlayTimeline(timeline);
        observer.Started(timeline);
    }

    /// <summary>Puts the held actor back as it was and lets go of it. One that can't be written to now is tried again at the next call; one that's gone is forgotten.</summary>
    public void LetGo(string reason)
    {
        if (actor is not { } target || memory is not { } was)
            return;
        if (!GposeCharacters.TryFind(target, out var character, out var refused, anyMode: true))
        {
            if (refused.Gone)
            {
                Forget($"{reason}, {refused.Why}");
                return;
            }

            if (leaving is null)
                Plugin.Log.Information("[actors] letting go waits ({Reason:l}): {Why:l}", reason, refused.Why);
            leaving ??= reason;
            return;
        }

        var why = leaving ?? reason;
        var (wasOverridden, wasThroughBrio, gazeWritten) = (overridden, throughBrio, gazeShown is not null);
        // Forgotten first, so a fault while putting it back isn't repeated every frame.
        Clear();
        try
        {
            if (gazeWritten && was.Gaze is { } gaze)
                PutBackGaze(target, character, gaze);
            PutBack(character, was);
            if (wasOverridden)
            {
                character->Position = was.Position;
                character->Rotation = was.Rotation;
                SetModel(target, character, was.ModelPosition, was.ModelRotation, wasThroughBrio);
            }
        }
        finally
        {
            // Last and whatever else failed, so the actor is never left standing still.
            // A slot at the overall speed goes to what that is now, which GPose's slow motion may have changed since.
            for (var slot = 0; slot < Slots; slot++)
            {
                var remembered = was.SlotSpeeds[slot];
                var overall = character->Timeline.OverallSpeed;
                var speed = remembered == was.OverallSpeed ? overall : remembered;
                character->Timeline.TimelineSequencer.SetSlotSpeed((uint)slot, speed);
            }
        }

        Plugin.Log.Information("[actors] let go of index {Index}: {Reason:l}", target.Index, why);
        Plugin.Log.Information("[actors] it is now: {State:l}", ActorMemory.Of(character, Slots).Text);
    }

    /// <summary>Forgets the held actor and how it was, writing nothing.</summary>
    public void Forget(string reason)
    {
        if (actor is not { } held)
            return;
        Plugin.Log.Information("[actors] forgot index {Index}, nothing put back: {Reason:l}", held.Index, reason);
        Clear();
    }

    private void Clear()
    {
        actor = null;
        memory = null;
        leaving = null;
        shown = null;
        ground = null;
        overridden = false;
        throughBrio = false;
        refusal = null;
        Measured = null;
        aiming = null;
        lookingAtPoint = false;
        gazeShown = null;
        retargets = 0;
        lookedAt = null;
        lookOverwrites = 0;
        startWaits = false;
        aimedPlayed = false;
    }

    /// <summary>Keeps why nothing is written, logging it as it changes.</summary>
    private void Refuse(ActorRefusal? why)
    {
        if (why is { } now && why != refusal && actor is { } held)
            Plugin.Log.Information("[actors] not writing to index {Index}: {Why:l}", held.Index, now.Why);
        refusal = why;
    }

    /// <summary>The position on the ground under it, looked for again only once it has moved, or while none was found.</summary>
    private Vector3 OnGround(Vector3 position)
    {
        if (ground is not { Height: not null } known || Vector3.Distance(known.At, position) > GroundMoved)
            ground = known = (position, Ground.Within(position, Footing.Reach));
        return position with { Y = Footing.Height(position.Y, known.Height) };
    }

    /// <summary>Writes a position and rotation, and the ones GPose puts the actor back to.</summary>
    private static void Move(
        Character* character,
        Vector3 position,
        float rotation,
        Vector3 defaultPosition,
        float defaultRotation
    )
    {
        character->DefaultPosition = defaultPosition;
        character->SetPosition(position.X, position.Y, position.Z);
        character->DefaultRotation = defaultRotation;
        character->SetRotation(rotation);
    }

    /// <summary>Puts the actor and its model there when another plugin kept them from going: Brio answers for an actor it has moved, and Ktisis can keep a model from following.</summary>
    private void Insist(GposeCharacter target, Character* character, Vector3 position, float rotation)
    {
        var expected = position + (Vector3)character->DrawOffset;
        var refused = Vector3.Distance(character->Position, position) > SeenPlace.Held;
        if (throughBrio && !refused)
        {
            Plugin.Log.Information("[actors] Brio no longer holds index {Index}", target.Index);
            (overridden, throughBrio) = (false, false);
        }

        if (!refused && !overridden && !SeenPlace.Apart(character->DrawObject->Object.Position, expected))
            return;

        if (!overridden)
            Plugin.Log.Information(
                "[actors] something else holds the {What:l}, so it's put there directly",
                refused ? "actor" : "model"
            );
        overridden = true;
        // Only an actor Brio has already moved goes through it, since its call makes it hold the actor from then on.
        throughBrio |= refused;
        character->Position = position;
        character->Rotation = rotation;
        SetModel(target, character, expected, Turning.ModelRotation(rotation), throughBrio);
    }

    /// <summary>Puts the model there, through Brio when asked and it's there, so that it doesn't put the model back.</summary>
    private void SetModel(
        GposeCharacter target,
        Character* character,
        Vector3 position,
        Quaternion rotation,
        bool asksBrio
    )
    {
        if (asksBrio && brio.Move(target.Index, position, rotation))
            return;
        character->DrawObject->Object.Position = position;
        character->DrawObject->Object.Rotation = rotation;
    }

    /// <summary>Starts the moment's animation at its first frame, interrupting whatever plays; an emote in its aimed version at <paramref name="aimAt"/>, or with none, its version for no target, and at its main animation when the moment is past its <paramref name="opening"/>.</summary>
    private void Start(Character* character, ActorMoment moment, GameEmote? emote, ulong? aimAt, double opening)
    {
        var aimed = aimAt is not null;
        reading.Restart(Now);
        gameEnd.Started(PlayedOnce(moment, emote) is { } once ? new EmoteVersion(once.Id, aimed) : null);
        openingSkipped = false;
        outgoing = (AnimationSeek.Bodies(character), Stopwatch.GetTimestamp());
        body = null;
        switch (moment.Activity)
        {
            case Activity.TurningLeft:
                StartBase(character, TurnLeft);
                break;
            case Activity.TurningRight:
                StartBase(character, TurnRight);
                break;
            case Activity.Walking:
                StartBase(character, Walk);
                break;
            case Activity.Running:
                StartBase(character, Run);
                break;
            case Activity.Emoting when emote is not null && moment.Emote is { Repeats: true } && !emote.Loops:
                aimedPlayed = aimed;
                StartBase(character, emote.Version(aimed).Main);
                break;
            case Activity.Emoting when emote is not null:
                aimedPlayed = aimed;
                var (row, main) = emote.Version(aimed);
                StandNormally(character, 0);
                var earlier = character->EmoteController.EmoteId;
                var played = PlayEmote(character, row, aimAt);
                var now = character->EmoteController.EmoteId;
                // The game may play another in its place, but one refused leaves what was there.
                if (now == 0 || (!played && now == earlier))
                {
                    StartIdle(character);
                    break;
                }

                observer.Started(main, emote.Intro);
                // An opening read as none is left to play, so the game moves on by itself and its length can be measured.
                if (
                    played
                    && emote.Intro != 0
                    && IntroOf(emote, opening) is > 0.0 and var intro
                    && moment.Into >= intro
                )
                    SkipOpening(character, emote);
                break;
            default:
                var endedItself = EndedItself(character);
                StandNormally(character, 0);
                if (!endedItself)
                    StartIdle(character);
                break;
        }
    }

    /// <summary>True when the game has ended the emote shown last and gone back to standing by itself, so starting the idle again would restart it.</summary>
    private bool EndedItself(Character* character) =>
        shown is { Activity: Activity.Emoting }
        && character->Mode == CharacterModes.Normal
        && character->EmoteController.EmoteId == 0
        && character->Timeline.BaseOverride == 0;

    /// <summary>Puts the animation as far through as the moment is into it, when the game plays what was started. An emote that begins with a movement of its own is put past it by its <paramref name="opening"/> as the schedule has it.</summary>
    private void Seek(Character* character, ActorMoment moment, GameEmote? emote, bool still, double opening)
    {
        var into = moment.Into;
        var playing = character->Timeline.TimelineSequencer.TimelineIds[0];
        reading.See(playing, Now);
        if (Watched(character) is not { } watched)
            return;
        switch (moment.Activity)
        {
            case Activity.TurningLeft when playing == TurnLeft:
            case Activity.TurningRight when playing == TurnRight:
            case Activity.Walking when playing == Walk:
            case Activity.Running when playing == Run:
                AnimationSeek.Set(character, watched, into, loops: true, still);
                break;
            case Activity.Emoting when emote is { Intro: not 0 } && playing == emote.Intro:
                Measure(watched, emote, ofOpening: true, OpeningLoadedAfter);
                if (!openingSkipped && PastOpening(watched, emote, into, still, opening))
                    SkipOpening(character, emote);
                else
                    AnimationSeek.Set(character, watched, into, loops: false, still);
                break;
            case Activity.Emoting when emote is not null && moment.Emote is { } action && playing == MainOf(emote):
                Measure(watched, emote, ofOpening: false, LoadedAfter);
                // Held back within the opening, the game would show the loop's start, so the opening is played again.
                if (still && IntroOf(emote, opening) is > 0.0 and var held && into < held)
                {
                    ReplayOpening(character, emote);
                    break;
                }

                AnimationSeek.Set(
                    character,
                    watched,
                    Math.Max(into - IntroOf(emote, opening), 0.0),
                    action.Repeats || emote.Loops,
                    still
                );
                break;
        }
    }

    /// <summary>The body's animation to read and move: the one that loaded after the last start, or after the game went on to another, kept while it's there; null while that's loading.</summary>
    private nint? Watched(Character* character)
    {
        var playing = character->Timeline.TimelineSequencer.TimelineIds[0];
        // The game may load the new animation in the update that changed slot 0, so what was there before that counts as old.
        if (playing != lastPlaying && outgoing is null)
            (outgoing, body) = ((new HashSet<nint>(seen), Stopwatch.GetTimestamp()), null);
        lastPlaying = playing;
        AnimationSeek.Bodies(character, seen);

        if (outgoing is { } before)
        {
            if (AnimationSeek.Body(character, before.Controls) is { } fresh)
                (body, trusted, outgoing) = (fresh, true, null);
            else if (Stopwatch.GetElapsedTime(before.At).TotalSeconds <= LoadWait)
                return null;
            else
                (body, trusted, outgoing) = (AnimationSeek.Body(character), false, null);
        }

        if (body is not { } held || !AnimationSeek.Has(character, held))
            (body, trusted) = (AnimationSeek.Body(character), false);
        return body;
    }

    /// <summary>True when an emote played once is within a few frames of the end of the animation the game plays for it.</summary>
    private bool AtEnd(Character* character, ActorMoment moment, GameEmote? emote, double opening)
    {
        if (
            PlayedOnce(moment, emote) is not { } played
            || character->Timeline.TimelineSequencer.TimelineIds[0] != MainOf(played)
            || Watched(character) is not { } watched
        )
            return false;
        return moment.Into - IntroOf(played, opening) >= AnimationSeek.Length(watched) - EndHeld;
    }

    /// <summary>The main timeline of the version of <paramref name="emote"/> started last.</summary>
    private ushort MainOf(GameEmote emote) => emote.Version(aimedPlayed).Main;

    /// <summary>How long an emote's opening movement is: 0 when it has none, and otherwise its <paramref name="opening"/> as the schedule has it.</summary>
    private static double IntroOf(GameEmote emote, double opening) => emote.Intro == 0 ? 0.0 : opening;

    /// <summary>Reports how long the animation started last is, once that's believed; <paramref name="ofOpening"/> when it's the emote's opening movement.</summary>
    private void Measure(nint watched, GameEmote emote, bool ofOpening, double after)
    {
        if (reading.Read(trusted ? AnimationSeek.Length(watched) : null, after, Now) is { } length)
            Measured = new EmoteMeasure(emote.Id, aimedPlayed, ofOpening, length);
    }

    /// <summary>Plays the main timeline of <paramref name="emote"/>'s version started last in the place of its opening, whose animation then counts as old.</summary>
    /// <summary>True when a moment <paramref name="into"/> the emote is past its opening: held, against the schedule's opening, the same mark <see cref="ReplayOpening"/> goes back by, else against the animation's own length.</summary>
    private static bool PastOpening(nint watched, GameEmote emote, double into, bool still, double opening) =>
        still && IntroOf(emote, opening) is > 0.0 and var held
            ? into >= held
            : AnimationSeek.Past(watched, into, still);

    /// <summary>Plays the emote's opening again, from the loop, counting the loop's animation as old.</summary>
    private void ReplayOpening(Character* character, GameEmote emote)
    {
        openingSkipped = false;
        outgoing = (AnimationSeek.Bodies(character), Stopwatch.GetTimestamp());
        body = null;
        character->Timeline.TimelineSequencer.PlayTimeline(emote.Intro);
        observer.Started(emote.Intro);
    }

    private void SkipOpening(Character* character, GameEmote emote)
    {
        openingSkipped = true;
        outgoing = (AnimationSeek.Bodies(character), Stopwatch.GetTimestamp());
        body = null;
        var main = MainOf(emote);
        character->Timeline.TimelineSequencer.PlayTimeline(main);
        observer.Started(main);
    }

    /// <summary>Plays the idle timeline, also interrupting the ending emote that leaving a looping emote's mode plays.</summary>
    private void StartIdle(Character* character)
    {
        var idle = character->IsWeaponDrawn ? BattleIdle : Idle;
        character->Timeline.TimelineSequencer.PlayTimeline(idle);
        observer.Started(idle);
    }

    /// <summary>Plays <paramref name="timeline"/> as the base animation, which the game plays again when it ends.</summary>
    private void StartBase(Character* character, ushort timeline)
    {
        if (character->Mode != CharacterModes.AnimLock)
            character->SetMode(CharacterModes.AnimLock, 0);
        character->Timeline.BaseOverride = timeline;
        // Setting the base animation doesn't restart one that's already set.
        character->Timeline.TimelineSequencer.PlayTimeline(timeline);
        observer.Started(timeline);
    }

    /// <summary>Puts the character in its normal mode with <paramref name="baseOverride"/> as its base animation.</summary>
    private static void StandNormally(Character* character, ushort baseOverride)
    {
        if (character->Mode != CharacterModes.Normal)
            character->SetMode(CharacterModes.Normal, 0);
        character->Timeline.BaseOverride = baseOverride;
    }

    /// <summary>Plays an emote with no log message, at the object with <paramref name="target"/> or at none. True when the game took it; its own return value doesn't say.</summary>
    private static bool PlayEmote(Character* character, uint emote, ulong? target = null)
    {
        // Targeting 0 sets a soft target, and other flags turn the character or log a message.
        var table = EmoteController.PlayEmoteOption.StaticVirtualTablePointer;
        if (table == null)
        {
            Plugin.Log.Warning("[actors] emote {Emote} not played: its options' virtual table wasn't found", emote);
            return false;
        }

        var options = new EmoteController.PlayEmoteOption
        {
            VirtualTable = table,
            TargetId = target ?? GposeCharacters.NoEntity,
            Flags = 1,
        };
        character->EmoteController.PlayEmote(emote, &options);
        var now = character->EmoteController.EmoteId;
        Plugin.Log.Information(
            now == emote
                ? "[actors] emote {Emote} played at {Target:X}: emote now {Now}, mode {Mode}"
                : "[actors] emote {Emote} refused at {Target:X}: emote now {Now}, mode {Mode}",
            emote,
            target ?? GposeCharacters.NoEntity,
            now,
            character->Mode
        );
        return now == emote;
    }

    /// <summary>Holds the animation still, or plays it at its speed. The game recomputes speeds each update, so this is written each frame, after any play call.</summary>
    private static void SetSpeeds(Character* character, ActorMoment moment, bool still)
    {
        var speed = moment.Activity is Activity.Walking or Activity.Running ? moment.Pace : 1f;
        for (var slot = 0; slot < Slots; slot++)
        {
            var slotSpeed = slot == 0 ? speed : 1f;
            character->Timeline.TimelineSequencer.SetSlotSpeed((uint)slot, still ? 0f : slotSpeed);
        }
    }

    /// <summary>Puts the character back as <paramref name="memory"/> has it but for its speeds, or to idle where that can't be done exactly.</summary>
    private static void PutBack(Character* character, ActorMemory memory)
    {
        Move(character, memory.Position, memory.Rotation, memory.DefaultPosition, memory.DefaultRotation);
        character->Timeline.IsWeaponDrawn = memory.WeaponDrawn;
        if (!GposeCharacters.Allowed(character->Mode))
        {
            // Left in place it would play again once the mode ends.
            character->Timeline.BaseOverride = memory.BaseOverride;
            Plugin.Log.Information("[actors] left its animation alone: it's in mode {Mode}", character->Mode);
            return;
        }

        StandNormally(character, memory.BaseOverride);
        // An idle pose chosen with /cpose is an emote too, in the normal mode, whose pose isn't always set.
        var looped = memory.Mode is CharacterModes.EmoteLoop or CharacterModes.InPositionLoop or CharacterModes.Normal;
        var replayed = looped && memory.Emote != 0 && PlayEmote(character, memory.Emote);
        if (!replayed)
        {
            // Again, since an emote that was refused can have changed the mode.
            StandNormally(character, memory.BaseOverride);
            if (memory.Mode == CharacterModes.AnimLock)
                character->SetMode(CharacterModes.AnimLock, memory.ModeParam);
            character->Timeline.TimelineSequencer.PlayTimeline(memory.BaseOverride == 0 ? Idle : memory.BaseOverride);
        }

        // Leaving a looping emote's mode can reset the draw offset; the model takes it up when it's next moved.
        if ((Vector3)character->DrawOffset != memory.DrawOffset)
        {
            character->DrawOffset = memory.DrawOffset;
            character->SetPosition(memory.Position.X, memory.Position.Y, memory.Position.Z);
        }
    }
}
