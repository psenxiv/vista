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

    private readonly BrioBridge brio = new();
    private PuppetHold? hold;

    /// <summary>The time now in seconds, as the length is read by.</summary>
    private static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <summary>The actor held, until it's been let go.</summary>
    public GposeCharacter? Target => hold?.Target;

    /// <summary>True while an actor is held, from its first write until it's been let go.</summary>
    public bool Busy => hold is not null;

    /// <summary>True while an actor is held and is written to.</summary>
    public bool Holds => hold is { Leaving: null };

    /// <summary>Why the held actor wasn't written to this frame, or null.</summary>
    public string? Problem => hold?.Refusal?.Problem;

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
        hold = new PuppetHold(target, was);
        brio.Retry();
        Refuse(null);
        return null;
    }

    /// <summary>Puts the held actor where <paramref name="direction"/> has it, looking as <paramref name="gaze"/> says, wearing <paramref name="face"/> or with null the game's own face, an aimed emote at <paramref name="aimAt"/>, held while <paramref name="still"/>, and started afresh as its animation changes or on <paramref name="restart"/>, but while <paramref name="dragging"/> only as the action or what the actor does in it changes.</summary>
    public void Place(
        ActorDirection direction,
        GazeOrder? gaze,
        GameExpression? face,
        ulong? aimAt,
        bool still,
        bool dragging,
        bool restart
    )
    {
        var (moment, emote, run, weapon) = (direction.Moment, direction.Emote, direction.Run, direction.WeaponDrawn);
        var aimed = direction.Aim is not null;
        Measured = null;
        if (hold is not { Leaving: null } held)
            return;
        var target = held.Target;
        if (!GposeCharacters.TryFind(target, out var character, out var refused))
        {
            // Whatever is there when it's back starts afresh.
            held.Shown = null;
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
        held.Observer.Read(character);
        var position = moment.Grounded ? OnGround(held, moment.Position) : moment.Position;
        // A plugin holding the actor throws SetPosition away, which shows only when there's somewhere to move from.
        if (held.ThroughBrio || held.Shown is null)
            character->Position = position + Vector3.UnitY;
        Move(character, position, moment.Rotation, position, moment.Rotation);
        Insist(held, character, position, moment.Rotation);
        held.Observer.Wrote(position);

        var aim = aimed ? aimAt : null;
        var now = direction.Key;
        var changed = dragging
            ? moment.ActionIndex != held.ShownAction || moment.Activity != held.Shown?.Activity
            : held.Shown != now;
        var once = PlayedOnce(moment, emote);
        var fresh = restart || held.Shown is null || changed;
        // One played once that the game no longer plays has been ended by it.
        var replays = !fresh && once is not null && held.Replay.Replays(still, Plays(held, character, once));
        var starts = fresh || replays;
        // An aimed emote about to start holds the game target on its own target, which a later flag may have changed.
        var aimsNow = starts && moment.Activity == Activity.Emoting && emote is not null && aim is not null;
        Look(held, character, aimsNow ? new GazeOrder(aim, null) : gaze);
        if (starts)
        {
            held.Replay.Started(replays);
            Start(held, character, moment, emote, aim, run.Opening);
            held.Shown = now;
        }

        held.ShownAction = moment.ActionIndex;
        var put = still && once is not null ? moment with { Into = GameEnd.Hold(moment.Into, run) } : moment;
        Face(held, character, face);
        SetSpeeds(character, moment, still, held.FaceShown);
        Unfreeze(held, character, moment, still);
        Seek(held, character, put, emote, still, run.Opening);
        // Not on a start's frame, when slot 0 can still show what played before.
        if (!starts && once is not null && Plays(held, character, once))
            held.Replay.Saw();
        // An emote that draws or puts away the weapon does so itself as it plays; held or scrubbed, it skips the moment it does, so the weapon is set.
        if (still || emote is not { Weapon: not WeaponChange.None })
            HoldWeapon(held, character, moment, weapon ?? held.Memory.WeaponDrawn, still);
    }

    /// <summary>The moment's emote when it doesn't loop, so the game plays it once and ends it by itself, or null.</summary>
    private static GameEmote? PlayedOnce(ActorMoment moment, GameEmote? emote) =>
        moment.Activity == Activity.Emoting && emote is { Loops: false } ? emote : null;

    /// <summary>True while slot 0 plays the opening or main timeline of <paramref name="emote"/>'s version started last.</summary>
    private static bool Plays(PuppetHold held, Character* character, GameEmote emote)
    {
        var playing = character->Timeline.TimelineSequencer.TimelineIds[0];
        return playing == MainOf(held, emote) || (emote.Intro != 0 && playing == emote.Intro);
    }

    /// <summary>Shows <paramref name="face"/> whenever the facial slot doesn't, or with none hands back the face shown last.</summary>
    private static void Face(PuppetHold held, Character* character, GameExpression? face)
    {
        if (face is not null)
        {
            if (held.FaceFaded || !ActorFace.Shows(character, face.Timeline))
                ActorFace.Show(character, face.Timeline);
            if (ActorFace.Has(character))
                (held.FaceShown, held.FaceFaded) = (true, false);
        }
        else if (held.FaceShown)
        {
            ActorFace.Release(character);
            held.FaceShown = false;
            held.FaceFaded = true;
        }
    }

    /// <summary>Points the actor's targets and look-at where <paramref name="gaze"/> says, saving them as they were before the first write; with none, puts back whatever was written.</summary>
    private static void Look(PuppetHold held, Character* character, GazeOrder? gaze)
    {
        var was = held.Memory;
        if (gaze is not { } order)
        {
            if (held.Gazing && was.Gaze is { } before)
                PutBackGaze(held, character, before, held.LookingAtPoint);
            return;
        }

        if (was.Gaze is null)
            held.Memory = was with { Gaze = ActorGaze.Read(character) };

        if (order.Point is null && held.LookingAtPoint)
        {
            ActorGaze.LookAway(character);
            held.LookingAtPoint = false;
        }

        held.Gazing = true;
        ActorGaze.Target(character, order.Character ?? GposeCharacters.NoEntity);
        if (order.Point is { } point)
        {
            ActorGaze.Look(character, point);
            held.LookingAtPoint = true;
        }
    }

    /// <summary>Turns the head and eyes back from the point they looked at, if <paramref name="atPoint"/>, and puts the targets back as they were before the first write.</summary>
    private static void PutBackGaze(PuppetHold held, Character* character, GazeMemory was, bool atPoint)
    {
        if (atPoint)
            ActorGaze.LookAway(character);
        ActorGaze.PutBack(character, was);
        (held.LookingAtPoint, held.Gazing) = (false, false);
        Plugin.Log.Information("[actors] index {Index}'s targets and look-at put back", held.Target.Index);
    }

    /// <summary>Draws or sheathes the weapon when it isn't as it should be, standing and playing as the game does it, and otherwise at once.</summary>
    private static void HoldWeapon(PuppetHold held, Character* character, ActorMoment moment, bool? drawn, bool still)
    {
        if (drawn is not { } wanted || character->IsWeaponDrawn == wanted)
            return;
        character->Timeline.IsWeaponDrawn = wanted;
        if (moment.Activity != Activity.Standing || still)
            return;
        var timeline = wanted ? DrawTimeline : SheatheTimeline;
        character->Timeline.TimelineSequencer.PlayTimeline(timeline);
        held.Observer.Started(timeline);
    }

    /// <summary>Puts the held actor back as it was and lets go of it. One that can't be written to now is tried again at the next call; one that's gone is forgotten.</summary>
    public void LetGo(string reason)
    {
        if (hold is not { } held)
            return;
        var (target, was) = (held.Target, held.Memory);
        if (!GposeCharacters.TryFind(target, out var character, out var refused, anyMode: true))
        {
            if (refused.Gone)
            {
                Forget($"{reason}, {refused.Why}");
                return;
            }

            if (held.Leaving is null)
                Plugin.Log.Information("[actors] letting go waits ({Reason:l}): {Why:l}", reason, refused.Why);
            held.Leaving ??= reason;
            return;
        }

        var why = held.Leaving ?? reason;
        var (wasOverridden, wasThroughBrio, gazeWritten, atPoint, faced) = (
            held.Overridden,
            held.ThroughBrio,
            held.Gazing,
            held.LookingAtPoint,
            held.FaceShown
        );
        // Forgotten first, so a fault while putting it back isn't repeated every frame.
        Clear();
        try
        {
            if (gazeWritten && was.Gaze is { } gaze)
                PutBackGaze(held, character, gaze, atPoint);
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
            // Whatever else failed, so the actor is never left standing still.
            // A slot at the overall speed goes to what that is now, which another plugin may have changed since.
            for (var slot = 0; slot < Slots; slot++)
            {
                var remembered = was.SlotSpeeds[slot];
                var overall = character->Timeline.OverallSpeed;
                var speed = remembered == was.OverallSpeed ? overall : remembered;
                character->Timeline.TimelineSequencer.SetSlotSpeed((uint)slot, speed);
            }

            if (faced)
                ActorFace.Release(character);
        }

        Plugin.Log.Information("[actors] let go of index {Index}: {Reason:l}", target.Index, why);
        Plugin.Log.Information("[actors] it is now: {State:l}", ActorMemory.Of(character, Slots).Text);
    }

    /// <summary>Forgets the held actor and how it was, writing nothing.</summary>
    public void Forget(string reason)
    {
        if (hold is not { } held)
            return;
        Plugin.Log.Information(
            "[actors] forgot index {Index}, nothing put back: {Reason:l}",
            held.Target.Index,
            reason
        );
        Clear();
    }

    private void Clear()
    {
        hold = null;
        Measured = null;
    }

    /// <summary>Keeps why nothing is written, logging it as it changes.</summary>
    private void Refuse(ActorRefusal? why)
    {
        if (hold is not { } held)
            return;
        if (why is { } now && why != held.Refusal)
            Plugin.Log.Information("[actors] not writing to index {Index}: {Why:l}", held.Target.Index, now.Why);
        held.Refusal = why;
    }

    /// <summary>The position on the ground under it, looked for again only once it has moved, or while none was found.</summary>
    private static Vector3 OnGround(PuppetHold held, Vector3 position)
    {
        if (held.Ground is not { Height: not null } known || Vector3.Distance(known.At, position) > GroundMoved)
            held.Ground = known = (position, Ground.Within(position, Footing.Reach));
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
    private void Insist(PuppetHold held, Character* character, Vector3 position, float rotation)
    {
        var target = held.Target;
        var expected = position + (Vector3)character->DrawOffset;
        var refused = Vector3.Distance(character->Position, position) > SeenPlace.Held;
        if (held.ThroughBrio && !refused)
        {
            Plugin.Log.Information("[actors] Brio no longer holds index {Index}", target.Index);
            (held.Overridden, held.ThroughBrio) = (false, false);
        }

        if (!refused && !held.Overridden && !SeenPlace.Apart(character->DrawObject->Object.Position, expected))
            return;

        if (!held.Overridden)
            Plugin.Log.Information(
                "[actors] something else holds the {What:l}, so it's put there directly",
                refused ? "actor" : "model"
            );
        held.Overridden = true;
        // Only an actor Brio has already moved goes through it, since its call makes it hold the actor from then on.
        held.ThroughBrio |= refused;
        character->Position = position;
        character->Rotation = rotation;
        SetModel(target, character, expected, Turning.ModelRotation(rotation), held.ThroughBrio);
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
    private static void Start(
        PuppetHold held,
        Character* character,
        ActorMoment moment,
        GameEmote? emote,
        ulong? aimAt,
        double opening
    )
    {
        var aimed = aimAt is not null;
        held.Reading.Restart(Now);
        held.OpeningSkipped = false;
        held.Outgoing = (AnimationSeek.Bodies(character), Stopwatch.GetTimestamp());
        held.Body = null;
        switch (moment.Activity)
        {
            case Activity.TurningLeft:
                StartBase(held, character, TurnLeft);
                break;
            case Activity.TurningRight:
                StartBase(held, character, TurnRight);
                break;
            case Activity.Walking:
                StartBase(held, character, Walk);
                break;
            case Activity.Running:
                StartBase(held, character, Run);
                break;
            case Activity.Emoting when emote is not null:
                held.AimedPlayed = aimed;
                var (row, main) = emote.Version(aimed);
                StandNormally(character, 0);
                var earlier = character->EmoteController.EmoteId;
                var played = PlayEmote(character, row, aimAt);
                var now = character->EmoteController.EmoteId;
                // The game may play another in its place, but one refused leaves what was there.
                if (now == 0 || (!played && now == earlier))
                {
                    StartIdle(held, character);
                    break;
                }

                held.Observer.Started(main, emote.Intro);
                // An opening read as none is left to play, so the game moves on by itself and its length can be measured.
                if (
                    played
                    && emote.Intro != 0
                    && IntroOf(emote, opening) is > 0.0 and var intro
                    && moment.Into >= intro
                )
                    SkipOpening(held, character, emote);
                break;
            default:
                var endedItself = EndedItself(held, character);
                StandNormally(character, 0);
                if (!endedItself)
                    StartIdle(held, character);
                break;
        }
    }

    /// <summary>True when the game has ended the emote shown last and gone back to standing by itself, so starting the idle again would restart it.</summary>
    private static bool EndedItself(PuppetHold held, Character* character) =>
        held.Shown is { Activity: Activity.Emoting }
        && character->Mode == CharacterModes.Normal
        && character->EmoteController.EmoteId == 0
        && character->Timeline.BaseOverride == 0;

    /// <summary>Puts the animation as far through as the moment is into it, when the game plays what was started. An emote that begins with a movement of its own is put past it by its <paramref name="opening"/> as the schedule has it.</summary>
    private void Seek(
        PuppetHold state,
        Character* character,
        ActorMoment moment,
        GameEmote? emote,
        bool still,
        double opening
    )
    {
        var into = moment.Into;
        var playing = character->Timeline.TimelineSequencer.TimelineIds[0];
        state.Reading.See(playing, Now);
        if (Watched(state, character) is not { } watched)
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
                Measure(state, watched, emote, ofOpening: true, OpeningLoadedAfter);
                if (!state.OpeningSkipped && PastOpening(watched, emote, into, still, opening))
                    SkipOpening(state, character, emote);
                else
                    AnimationSeek.Set(character, watched, into, loops: false, still);
                break;
            case Activity.Emoting when emote is not null && playing == MainOf(state, emote):
                Measure(state, watched, emote, ofOpening: false, LoadedAfter);
                // Held back within the opening, the game would show the loop's start, so the opening is played again.
                if (still && IntroOf(emote, opening) is > 0.0 and var held && into < held)
                {
                    ReplayOpening(state, character, emote);
                    break;
                }

                AnimationSeek.Set(
                    character,
                    watched,
                    Math.Max(into - IntroOf(emote, opening), 0.0),
                    emote.Loops,
                    still
                );
                break;
        }
    }

    /// <summary>The body's animation to read and move: the one that loaded after the last start, or after the game went on to another, kept while it's there; null while that's loading.</summary>
    private static nint? Watched(PuppetHold state, Character* character)
    {
        var playing = character->Timeline.TimelineSequencer.TimelineIds[0];
        // The game may load the new animation in the update that changed slot 0, so what was there before that counts as old.
        if (playing != state.LastPlaying && state.Outgoing is null)
            (state.Outgoing, state.Body) = ((new HashSet<nint>(state.Seen), Stopwatch.GetTimestamp()), null);
        state.LastPlaying = playing;
        AnimationSeek.Bodies(character, state.Seen);

        if (state.Outgoing is { } before)
        {
            if (AnimationSeek.Body(character, before.Controls) is { } fresh)
                (state.Body, state.Trusted, state.Outgoing) = (fresh, true, null);
            else if (Stopwatch.GetElapsedTime(before.At).TotalSeconds <= LoadWait)
                return null;
            else
                (state.Body, state.Trusted, state.Outgoing) = (AnimationSeek.Body(character), false, null);
        }

        if (state.Body is not { } held || !AnimationSeek.Has(character, held))
            (state.Body, state.Trusted) = (AnimationSeek.Body(character), false);
        return state.Body;
    }

    /// <summary>The main timeline of the version of <paramref name="emote"/> started last.</summary>
    private static ushort MainOf(PuppetHold held, GameEmote emote) => emote.Version(held.AimedPlayed).Main;

    /// <summary>How long an emote's opening movement is: 0 when it has none, and otherwise its <paramref name="opening"/> as the schedule has it.</summary>
    private static double IntroOf(GameEmote emote, double opening) => emote.Intro == 0 ? 0.0 : opening;

    /// <summary>Reports how long the animation started last is, once that's believed; <paramref name="ofOpening"/> when it's the emote's opening movement.</summary>
    private void Measure(PuppetHold held, nint watched, GameEmote emote, bool ofOpening, double after)
    {
        if (held.Reading.Read(held.Trusted ? AnimationSeek.Length(watched) : null, after, Now) is { } length)
            Measured = new EmoteMeasure(emote.Id, held.AimedPlayed, ofOpening, length);
    }

    /// <summary>True when a moment <paramref name="into"/> the emote is past its opening: held, against the schedule's opening, the same mark <see cref="ReplayOpening"/> goes back by, else against the animation's own length.</summary>
    private static bool PastOpening(nint watched, GameEmote emote, double into, bool still, double opening) =>
        still && IntroOf(emote, opening) is > 0.0 and var held
            ? into >= held
            : AnimationSeek.Past(watched, into, still);

    /// <summary>Plays the emote's opening again, from the loop, counting the loop's animation as old.</summary>
    private static void ReplayOpening(PuppetHold held, Character* character, GameEmote emote)
    {
        held.OpeningSkipped = false;
        held.Outgoing = (AnimationSeek.Bodies(character), Stopwatch.GetTimestamp());
        held.Body = null;
        character->Timeline.TimelineSequencer.PlayTimeline(emote.Intro);
        held.Observer.Started(emote.Intro);
    }

    /// <summary>Plays the main timeline of <paramref name="emote"/>'s version started last in the place of its opening, whose animation then counts as old.</summary>
    private static void SkipOpening(PuppetHold held, Character* character, GameEmote emote)
    {
        held.OpeningSkipped = true;
        held.Outgoing = (AnimationSeek.Bodies(character), Stopwatch.GetTimestamp());
        held.Body = null;
        var main = MainOf(held, emote);
        character->Timeline.TimelineSequencer.PlayTimeline(main);
        held.Observer.Started(main);
    }

    /// <summary>Plays the idle timeline, also interrupting the ending emote that leaving a looping emote's mode plays.</summary>
    private static void StartIdle(PuppetHold held, Character* character)
    {
        var idle = character->IsWeaponDrawn ? BattleIdle : Idle;
        character->Timeline.TimelineSequencer.PlayTimeline(idle);
        held.Observer.Started(idle);
    }

    /// <summary>Plays <paramref name="timeline"/> as the base animation, which the game plays again when it ends.</summary>
    private static void StartBase(PuppetHold held, Character* character, ushort timeline)
    {
        if (character->Mode != CharacterModes.AnimLock)
            character->SetMode(CharacterModes.AnimLock, 0);
        character->Timeline.BaseOverride = timeline;
        // Setting the base animation doesn't restart one that's already set.
        character->Timeline.TimelineSequencer.PlayTimeline(timeline);
        held.Observer.Started(timeline);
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
        if (now != emote)
            Plugin.Log.Information(
                "[actors] emote {Emote} refused at {Target:X}: emote now {Now}, mode {Mode}",
                emote,
                target ?? GposeCharacters.NoEntity,
                now,
                character->Mode
            );
        return now == emote;
    }

    /// <summary>Holds the animation still, or plays it at its speed, with the face held still while <paramref name="faceHeld"/>. The game recomputes speeds each update, so this is written each frame, after any play call.</summary>
    private static void SetSpeeds(Character* character, ActorMoment moment, bool still, bool faceHeld)
    {
        var speed = PaceOf(moment);
        for (var slot = 0; slot < Slots; slot++)
        {
            // The game plays an expression for 5 s, then goes back to its own face.
            var held = still || (slot == ActorFace.Slot && faceHeld);
            var slotSpeed = slot == 0 ? speed : 1f;
            character->Timeline.TimelineSequencer.SetSlotSpeed((uint)slot, held ? 0f : slotSpeed);
        }
    }

    /// <summary>How fast slot 0 plays while the actor isn't held still.</summary>
    private static float PaceOf(ActorMoment moment) =>
        moment.Activity is Activity.Walking or Activity.Running ? moment.Pace : 1f;

    /// <summary>Sets playing the body's animations left frozen while the actor plays, logging the first the game froze as it played.</summary>
    private static void Unfreeze(PuppetHold held, Character* character, ActorMoment moment, bool still)
    {
        if (still)
        {
            AnimationSeek.Bodies(character, held.HeldStill);
            held.Stopped.Clear();
            return;
        }

        if (!AnimationSeek.Unfreeze(character, PaceOf(moment), held.HeldStill, held.Stopped) || held.FrozenLogged)
            return;
        held.FrozenLogged = true;
        Plugin.Log.Warning(
            "[actors] index {Index}: the game left its animation frozen while {Activity}; set it playing",
            held.Target.Index,
            moment.Activity
        );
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
