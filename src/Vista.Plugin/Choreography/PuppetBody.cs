using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using Vista.Core.Choreography;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Vista.Plugin.Choreography;

/// <summary>A held actor's body animation: starting it, putting it as far through as the moment is, reading its length, its speeds and the weapon.</summary>
internal sealed unsafe class PuppetBody(GposeCharacter target, ActorObserver observer)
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

    /// <summary>How many animation slots are held still: base, upper body, facial and add.</summary>
    internal const int Slots = 4;

    private readonly LengthReading reading = new();

    // The body's animations when one was last started, by Vista or by the game going on to an emote's loop, which it shows for a frame or more until the new one loads.
    private (HashSet<nint> Controls, long At)? outgoing;

    // The body's animation read and moved, and whether it's known to be the one started last rather than the first found.
    private nint? body;
    private bool trusted;

    // The timeline slot 0 played when last looked at, and the body's animations then.
    private ushort lastPlaying;
    private readonly HashSet<nint> seen = [];

    // The body's animations when it was last held still, which are frozen as it plays on, and whether one the game froze while it played was logged.
    private readonly HashSet<nint> heldStill = [];
    private bool frozenLogged;

    // The body's animations seen stopped last frame while playing, which are frozen if they still are.
    private readonly HashSet<nint> stopped = [];
    private AnimationKey? shown;
    private int? shownAction;

    // When an emote played once that the game ended is started again.
    private readonly EndReplay endReplay = new();

    // Whether the emote started last plays its aimed version.
    private bool aimedPlayed;

    // True once the emote started last was moved on from its opening, which is done once a start so the game and Vista don't switch it back and forth.
    private bool openingSkipped;

    // How long the emote's animation was seen to be this frame, when that's newly known.
    private EmoteMeasure? measured;

    /// <summary>The time now in seconds, as the length is read by.</summary>
    private static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <summary>True once an animation has been started, until the actor went missing.</summary>
    public bool Shown => shown is not null;

    /// <summary>Forgets the animation started, for an actor that went missing.</summary>
    public void Lose() => shown = null;

    /// <summary>Whether the moment's animation is started this frame: as it changes, on <paramref name="restart"/>, or once the game ended one played once, which is a replay; while <paramref name="dragging"/>, only as the action or what the actor does in it changes.</summary>
    public (bool Starts, bool Replays) Starting(
        Character* character,
        ActorDirection direction,
        bool still,
        bool dragging,
        bool restart
    )
    {
        var (moment, emote) = (direction.Moment, direction.Emote);
        var now = direction.Key;
        var changed = dragging ? moment.ActionIndex != shownAction || moment.Activity != shown?.Activity : shown != now;
        var once = PlayedOnce(moment, emote);
        var fresh = restart || shown is null || changed;
        // One played once that the game no longer plays has been ended by it.
        var replays = !fresh && once is not null && endReplay.Replays(still, Plays(character, once));
        return (fresh || replays, replays);
    }

    /// <summary>Starts the moment's animation, an aimed emote at <paramref name="aimAt"/>, as a replay when <paramref name="replays"/>.</summary>
    public void Start(Character* character, ActorDirection direction, ulong? aimAt, bool replays)
    {
        endReplay.Started(replays);
        Start(character, direction.Moment, direction.Emote, aimAt, direction.Run.Opening);
        shown = direction.Key;
    }

    /// <summary>Puts the animation as far through as the moment is, started this frame when <paramref name="started"/>, held while <paramref name="still"/> and the face held while <paramref name="faceHeld"/>, with the weapon as it should be. Returns the emote's length when that's newly known.</summary>
    public EmoteMeasure? Animate(
        Character* character,
        ActorDirection direction,
        bool started,
        bool still,
        bool faceHeld,
        ActorMemory memory
    )
    {
        var (moment, emote, run, weapon) = (direction.Moment, direction.Emote, direction.Run, direction.WeaponDrawn);
        measured = null;
        var once = PlayedOnce(moment, emote);
        shownAction = moment.ActionIndex;
        var put = still && once is not null ? moment with { Into = GameEnd.Hold(moment.Into, run) } : moment;
        SetSpeeds(character, moment, still, faceHeld);
        Unfreeze(character, moment, still);
        Seek(character, put, emote, still, run.Opening);
        // Not on a start's frame, when slot 0 can still show what played before.
        if (!started && once is not null && Plays(character, once))
            endReplay.Saw();
        // An emote that draws or puts away the weapon does so itself as it plays; held or scrubbed, it skips the moment it does, so the weapon is set.
        if (still || emote is not { Weapon: not WeaponChange.None })
            HoldWeapon(character, moment, weapon ?? memory.WeaponDrawn, still);
        return measured;
    }

    /// <summary>The moment's emote when it doesn't loop, so the game plays it once and ends it by itself, or null.</summary>
    private static GameEmote? PlayedOnce(ActorMoment moment, GameEmote? emote) =>
        moment.Activity == Activity.Emoting && emote is { Loops: false } ? emote : null;

    /// <summary>True while slot 0 plays the opening or main timeline of <paramref name="emote"/>'s version started last.</summary>
    private bool Plays(Character* character, GameEmote emote)
    {
        var playing = character->Timeline.TimelineSequencer.TimelineIds[0];
        return playing == MainOf(emote) || (emote.Intro != 0 && playing == emote.Intro);
    }

    /// <summary>Draws or sheathes the weapon when it isn't as it should be, standing and playing as the game does it, and otherwise at once.</summary>
    private void HoldWeapon(Character* character, ActorMoment moment, bool? drawn, bool still)
    {
        if (drawn is not { } wanted || character->IsWeaponDrawn == wanted)
            return;
        character->Timeline.IsWeaponDrawn = wanted;
        if (moment.Activity != Activity.Standing || still)
            return;
        var timeline = wanted ? DrawTimeline : SheatheTimeline;
        character->Timeline.TimelineSequencer.PlayTimeline(timeline);
        observer.Started(timeline);
    }

    /// <summary>Starts the moment's animation at its first frame, interrupting whatever plays; an emote in its aimed version at <paramref name="aimAt"/>, or with none, its version for no target, and at its main animation when the moment is past its <paramref name="opening"/>.</summary>
    private void Start(Character* character, ActorMoment moment, GameEmote? emote, ulong? aimAt, double opening)
    {
        var aimed = aimAt is not null;
        reading.Restart(Now);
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
        // The game goes on to the loop before the opening's animation ends, even held there, so the opening lasts until it did.
        if (
            !openingSkipped
            && emote is { Intro: not 0 }
            && playing == MainOf(emote)
            && lastPlaying == emote.Intro
            && body is { } opened
            && trusted
        )
            measured = new EmoteMeasure(emote.Id, aimedPlayed, Opening: true, AnimationSeek.Time(opened));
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
                if (!openingSkipped && PastOpening(watched, emote, into, still, opening))
                    SkipOpening(character, emote);
                else
                    AnimationSeek.Set(character, watched, into, loops: false, still);
                break;
            case Activity.Emoting when emote is not null && playing == MainOf(emote):
                Measure(watched, emote);
                // Held back within the opening, the game would show the loop's start, so the opening is played again.
                if (still && IntroOf(emote, opening) is > 0.0 and var held && into < held)
                {
                    ReplayOpening(character, moment, emote, opening);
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

    /// <summary>The main timeline of the version of <paramref name="emote"/> started last.</summary>
    private ushort MainOf(GameEmote emote) => emote.Version(aimedPlayed).Main;

    /// <summary>How long an emote's opening movement is: 0 when it has none, and otherwise its <paramref name="opening"/> as the schedule has it.</summary>
    private static double IntroOf(GameEmote emote, double opening) => emote.Intro == 0 ? 0.0 : opening;

    /// <summary>Reports how long the emote's main animation is, once that's believed.</summary>
    private void Measure(nint watched, GameEmote emote)
    {
        if (reading.Read(trusted ? AnimationSeek.Length(watched) : null, LoadedAfter, Now) is { } length)
            measured = new EmoteMeasure(emote.Id, aimedPlayed, Opening: false, length);
    }

    /// <summary>True when a moment <paramref name="into"/> the emote is past its opening: held, against the schedule's opening, the same mark <see cref="ReplayOpening"/> goes back by, else against the animation's own length.</summary>
    private static bool PastOpening(nint watched, GameEmote emote, double into, bool still, double opening) =>
        still && IntroOf(emote, opening) is > 0.0 and var held
            ? into >= held
            : AnimationSeek.Past(watched, into, still);

    /// <summary>Plays the emote's opening again, from the loop, counting the loop's animation as old; a seated one is started again whole.</summary>
    private void ReplayOpening(Character* character, ActorMoment moment, GameEmote emote, double opening)
    {
        // Played by itself on a seated character, the opening makes the game end the emote two seconds later.
        if (character->Mode == CharacterModes.InPositionLoop && !aimedPlayed)
        {
            Start(character, moment, emote, null, opening);
            return;
        }

        openingSkipped = false;
        outgoing = (AnimationSeek.Bodies(character), Stopwatch.GetTimestamp());
        body = null;
        character->Timeline.TimelineSequencer.PlayTimeline(emote.Intro);
        observer.Started(emote.Intro);
    }

    /// <summary>Plays the main timeline of <paramref name="emote"/>'s version started last in the place of its opening, whose animation then counts as old.</summary>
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
    private void Unfreeze(Character* character, ActorMoment moment, bool still)
    {
        if (still)
        {
            AnimationSeek.Bodies(character, heldStill);
            stopped.Clear();
            return;
        }

        if (!AnimationSeek.Unfreeze(character, PaceOf(moment), heldStill, stopped) || frozenLogged)
            return;
        frozenLogged = true;
        Plugin.Log.Warning(
            "[actors] index {Index}: the game left its animation frozen while {Activity}; set it playing",
            target.Index,
            moment.Activity
        );
    }

    /// <summary>Puts the character's weapon, mode and animation back as <paramref name="memory"/> has them, or to idle where that can't be done exactly.</summary>
    internal static void PutBack(Character* character, ActorMemory memory)
    {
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

    /// <summary>Puts each held slot's speed back as <paramref name="memory"/> has it; one at the overall speed goes to what that is now, which another plugin may have changed since.</summary>
    internal static void PutBackSpeeds(Character* character, ActorMemory memory)
    {
        for (var slot = 0; slot < Slots; slot++)
        {
            var remembered = memory.SlotSpeeds[slot];
            var overall = character->Timeline.OverallSpeed;
            var speed = remembered == memory.OverallSpeed ? overall : remembered;
            character->Timeline.TimelineSequencer.SetSlotSpeed((uint)slot, speed);
        }
    }
}
