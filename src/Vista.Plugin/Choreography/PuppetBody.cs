using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using Lumina.Excel.Sheets;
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

    /// <summary>How many times a start sits the character down for an emote played seated before it plays it as they are.</summary>
    private const int SitDowns = 2;

    private readonly LengthReading reading = new();

    // The body's animations when one was last started, by Vista or by the game going on to an emote's loop, which it shows for a frame or more until the new one loads.
    private (HashSet<nint> Controls, long At)? outgoing;

    // The body's animation read and moved, and whether it's known to be the one started last rather than the first found.
    private nint? body;
    private bool trusted;

    // The timeline the watched slot played when last looked at, and the body's animations then.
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

    // The version of the emote started last, null when none was.
    private Played? played;

    // The body's animations as the character was sat down for an emote played seated, which starts once the sit's loop has loaded.
    private (HashSet<nint> Before, long At)? satDown;

    // True when the emote started last began just after the character was sat down, whose loop could be taken for it, so its length isn't read.
    private bool doubtful;

    // How many times the character was sat down for the emote being started, and whether one the game didn't seat was logged.
    private int sitDowns;
    private bool unseatedLogged;

    // The body's animations new since a seated version started, and their lengths, kept between frames so as not to allocate.
    private readonly List<nint> loaded = [];
    private readonly List<float> loadedLengths = [];

    // True once Vista told the game which pose the character holds, until the pose it held is put back as they stand.
    private bool posed;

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

    /// <summary>Whether the moment's animation is started this frame: as it changes, which while <paramref name="dragging"/> is as <see cref="ActorDirection.StartsOver"/> has it, on <paramref name="restart"/>, once the character sat down for it, or once the game ended one played once, which is a replay.</summary>
    public (bool Starts, bool Replays) Starting(
        Character* character,
        ActorDirection direction,
        bool still,
        bool dragging,
        bool restart
    )
    {
        var once = PlayedOnce(direction.Moment, direction.Emote);
        var fresh = restart || shown is null || direction.StartsOver(shown, shownAction, dragging) || Sat(character);
        // One played once that the game no longer plays has been ended by it.
        var replays = !fresh && once is not null && endReplay.Replays(still, Plays(character));
        return (fresh || replays, replays);
    }

    /// <summary>Starts the moment's animation, an aimed emote at <paramref name="aimAt"/>, as a replay when <paramref name="replays"/>; one that stands puts back the pose the game held as <paramref name="memory"/> has it.</summary>
    public void Start(Character* character, ActorDirection direction, ulong? aimAt, bool replays, ActorMemory memory)
    {
        endReplay.Started(replays);
        if (satDown is null)
            sitDowns = 0;
        if (direction.Seated is null && posed)
        {
            PutBackPose(character, memory);
            posed = false;
        }

        Start(character, direction, aimAt);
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
        Seek(character, direction with { Moment = put }, still);
        // Not on a start's frame, when the slot can still show what played before.
        if (!started && once is not null && Plays(character))
            endReplay.Saw();
        // An emote that draws or puts away the weapon does so itself as it plays; held or scrubbed, it skips the moment it does, so the weapon is set.
        if (still || emote is not { Weapon: not WeaponChange.None })
            HoldWeapon(character, moment, weapon ?? memory.WeaponDrawn, still);
        return measured;
    }

    /// <summary>The moment's emote when it doesn't loop, so the game plays it once and ends it by itself, or null.</summary>
    private static GameEmote? PlayedOnce(ActorMoment moment, GameEmote? emote) =>
        moment.Activity == Activity.Emoting && emote is { Loops: false } ? emote : null;

    /// <summary>True while the version of the emote started last plays its opening or main timeline in its slot.</summary>
    private bool Plays(Character* character)
    {
        if (played is not { Main: not 0 } version)
            return false;
        var playing = character->Timeline.TimelineSequencer.TimelineIds[version.Slot];
        return playing == version.Main || (version.Intro != 0 && playing == version.Intro);
    }

    /// <summary>True once the character sat down for an emote played seated has the sit's loop, or it was waited for long enough.</summary>
    private bool Sat(Character* character) =>
        satDown is { } sat
        && (
            AnimationSeek.Body(character, sat.Before) is not null
            || Stopwatch.GetElapsedTime(sat.At).TotalSeconds > LoadWait
        );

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

    /// <summary>Starts the moment's animation at its first frame, interrupting whatever plays; an emote in its aimed version at <paramref name="aimAt"/>, or with none, its version for no target, seated as the direction has it, and at its main animation when the moment is past its opening.</summary>
    private void Start(Character* character, ActorDirection direction, ulong? aimAt)
    {
        var (moment, emote, opening) = (direction.Moment, direction.Emote, direction.Run.Opening);
        reading.Restart(Now);
        openingSkipped = false;
        outgoing = (AnimationSeek.Bodies(character), Stopwatch.GetTimestamp());
        body = null;
        played = null;
        doubtful = satDown is not null;
        satDown = null;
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
                var version = new EmoteVersion(emote.Id, aimAt is not null, direction.Version?.Seat);
                var (row, main, intro) = emote.Timelines(version);
                played = new Played(version, main, intro, SlotOf(version, main));
                if (!Seat(character, direction))
                    break;
                var earlier = character->EmoteController.EmoteId;
                var took = PlayEmote(character, row, aimAt);
                var now = character->EmoteController.EmoteId;
                // The game may play another in its place, but one refused leaves what was there.
                if (now == 0 || (!took && now == earlier))
                {
                    StartIdle(character);
                    break;
                }

                observer.StartedIn(played.Value.Slot, main, intro);
                // An opening read as none is left to play, so the game moves on by itself and its length can be measured.
                if (took && IntroOf(played.Value, opening) is > 0.0 and var opened && moment.Into >= opened)
                    SkipOpening(character);
                break;
            default:
                var endedItself = EndedItself(character);
                StandNormally(character, 0);
                if (!endedItself)
                    StartIdle(character);
                break;
        }
    }

    /// <summary>Puts the character as an emote starts from: standing, or for one played in a seat, seated in it and holding the pose the direction has; false when it was first sat down, and the emote waits for that.</summary>
    private bool Seat(Character* character, ActorDirection direction)
    {
        if (direction is not { Seated.Kind: { } kind, Hold: { } hold })
        {
            StandNormally(character, 0);
            return true;
        }

        var sitting =
            character->Mode == CharacterModes.InPositionLoop && character->ModeParam == EmoteRules.ModeOf(kind);
        // The sit itself is started again whole, through standing, which the game shows seated with no sit-down.
        var sits = direction.Emote?.Id == hold.Sit.Id;
        if (sitting && !sits)
        {
            Pose(character, kind, hold.Pose);
            return true;
        }

        if (!sits && sitDowns >= SitDowns)
        {
            if (!unseatedLogged)
                Plugin.Log.Warning(
                    "[actors] index {Index}: sat down {Times} times but not seated, mode {Mode} {Param}; emote {Emote} played as it is",
                    target.Index,
                    sitDowns,
                    character->Mode,
                    character->ModeParam,
                    direction.Emote?.Id ?? 0
                );
            unseatedLogged = true;
            Pose(character, kind, hold.Pose);
            return true;
        }

        StandNormally(character, 0);
        if (sits)
        {
            Pose(character, kind, 0);
            return true;
        }

        // The game refuses a seat's pose or seated version to a character that isn't seated.
        return !SitDown(character, kind, hold.Sit);
    }

    /// <summary>Seats the character in <paramref name="sit"/>, past its opening, for an emote that starts once the sit's loop has loaded; false when the game refused it.</summary>
    private bool SitDown(Character* character, SeatKind kind, GameEmote sit)
    {
        Pose(character, kind, 0);
        sitDowns++;
        var before = AnimationSeek.Bodies(character);
        if (!PlayEmote(character, sit.Plays))
            return false;
        character->Timeline.TimelineSequencer.PlayTimeline(sit.Main);
        observer.Started(sit.Main);
        satDown = (before, Stopwatch.GetTimestamp());
        return true;
    }

    /// <summary>Tells the game which kind of sit the character is in and which of its poses it holds, which it reads as an emote starts in a seat.</summary>
    private void Pose(Character* character, SeatKind kind, int pose)
    {
        posed = true;
        character->EmoteController.CurrentPoseType =
            kind == SeatKind.Chair ? EmoteController.PoseType.Sit : EmoteController.PoseType.GroundSit;
        character->EmoteController.CPoseState = (byte)pose;
    }

    /// <summary>The timeline slot <paramref name="version"/> plays in: its main timeline's for a seated version, and otherwise the base slot.</summary>
    private static int SlotOf(EmoteVersion version, ushort main)
    {
        if (version.Seat is null)
            return 0;
        var slot = Plugin.Data.GetExcelSheet<ActionTimeline>().GetRowOrDefault(main)?.Stance ?? 0;
        return slot < Slots ? slot : 0;
    }

    /// <summary>True when the game has ended the emote shown last and gone back to standing by itself, so starting the idle again would restart it.</summary>
    private bool EndedItself(Character* character) =>
        shown is { Activity: Activity.Emoting }
        && character->Mode == CharacterModes.Normal
        && character->EmoteController.EmoteId == 0
        && character->Timeline.BaseOverride == 0;

    /// <summary>Puts the animation as far through as the moment is into it, when the game plays what was started, in the slot of the emote's version. An emote that begins with a movement of its own is put past it by its opening as the schedule has it.</summary>
    private void Seek(Character* character, ActorDirection direction, bool still)
    {
        var (moment, emote, opening) = (direction.Moment, direction.Emote, direction.Run.Opening);
        var into = moment.Into;
        var version = moment.Activity == Activity.Emoting ? played : null;
        var slot = version?.Slot ?? 0;
        var playing = character->Timeline.TimelineSequencer.TimelineIds[slot];
        // The game goes on to the loop before the opening's animation ends, even held there, so the opening lasts until it did.
        if (
            !openingSkipped
            && version is { Intro: not 0 } opens
            && playing == opens.Main
            && lastPlaying == opens.Intro
            && body is { } opened
            && trusted
        )
            measured = new EmoteMeasure(opens.Version, Opening: true, AnimationSeek.Time(opened));
        reading.See(playing, Now);
        var seatedLength = version?.Version.Seat is not null ? direction.Run.Seconds : (double?)null;
        if (Watched(character, playing, seatedLength) is not { } watched)
            return;
        switch (moment.Activity)
        {
            case Activity.TurningLeft when playing == TurnLeft:
            case Activity.TurningRight when playing == TurnRight:
            case Activity.Walking when playing == Walk:
            case Activity.Running when playing == Run:
                AnimationSeek.Set(character, watched, into, loops: true, still);
                break;
            case Activity.Emoting when version is { Intro: not 0 } && playing == version.Value.Intro:
                if (!openingSkipped && PastOpening(watched, version.Value, into, still, opening))
                    SkipOpening(character);
                else
                    AnimationSeek.Set(character, watched, into, loops: false, still);
                break;
            case Activity.Emoting when emote is not null && version is { Main: not 0 } && playing == version.Value.Main:
                Measure(watched, version.Value);
                // Held back within the opening, the game would show the loop's start, so the opening is played again.
                if (still && IntroOf(version.Value, opening) is > 0.0 and var held && into < held)
                {
                    ReplayOpening(character, direction);
                    break;
                }

                AnimationSeek.Set(
                    character,
                    watched,
                    Math.Max(into - IntroOf(version.Value, opening), 0.0),
                    emote.Loops,
                    still
                );
                break;
        }
    }

    /// <summary>The body's animation to read and move: the one that loaded after the last start, or after the game went on to another, kept while it's there; null while that's loading. A seated version's is the new one <paramref name="seatedLength"/> long, picked as <see cref="AnimationMatch.Pick"/> has it, and never the first found, which is the seat's loop beside it.</summary>
    private nint? Watched(Character* character, ushort playing, double? seatedLength)
    {
        var seated = seatedLength is not null;
        // The game may load the new animation in the update that changed the slot, so what was there before that counts as old.
        if (playing != lastPlaying && outgoing is null)
            (outgoing, body) = ((new HashSet<nint>(seen), Stopwatch.GetTimestamp()), null);
        lastPlaying = playing;
        AnimationSeek.Bodies(character, seen);

        if (outgoing is { } before && seatedLength is { } expected)
        {
            AnimationSeek.Fresh(character, before.Controls, loaded);
            loadedLengths.Clear();
            foreach (var control in loaded)
                loadedLengths.Add(AnimationSeek.Length(control));
            var waited = Stopwatch.GetElapsedTime(before.At).TotalSeconds > LoadWait;
            if (AnimationMatch.Pick(loadedLengths, expected, waited) is not { } pick)
                return null;
            (body, trusted, outgoing) = (loaded[pick.Index], pick.Trusted && !doubtful, null);
        }
        else if (outgoing is { } loading)
        {
            if (AnimationSeek.Body(character, loading.Controls) is { } found)
                (body, trusted, outgoing) = (found, !doubtful, null);
            else if (Stopwatch.GetElapsedTime(loading.At).TotalSeconds <= LoadWait)
                return null;
            else
                (body, trusted, outgoing) = (AnimationSeek.Body(character), false, null);
        }

        if (body is not { } held || !AnimationSeek.Has(character, held))
        {
            if (seated)
                return body = null;
            (body, trusted) = (AnimationSeek.Body(character), false);
        }

        return body;
    }

    /// <summary>How long a version's opening movement is: 0 when it has none, and otherwise its <paramref name="opening"/> as the schedule has it.</summary>
    private static double IntroOf(Played version, double opening) => version.Intro == 0 ? 0.0 : opening;

    /// <summary>Reports how long the version's main animation is, once that's believed.</summary>
    private void Measure(nint watched, Played version)
    {
        if (reading.Read(trusted ? AnimationSeek.Length(watched) : null, LoadedAfter, Now) is { } length)
            measured = new EmoteMeasure(version.Version, Opening: false, length);
    }

    /// <summary>True when a moment <paramref name="into"/> the emote is past its opening: held, against the schedule's opening, the same mark <see cref="ReplayOpening"/> goes back by, else against the animation's own length.</summary>
    private static bool PastOpening(nint watched, Played version, double into, bool still, double opening) =>
        still && IntroOf(version, opening) is > 0.0 and var held
            ? into >= held
            : AnimationSeek.Past(watched, into, still);

    /// <summary>Plays the opening of the version started last again, from the loop, counting the loop's animation as old; a seated one is started again whole.</summary>
    private void ReplayOpening(Character* character, ActorDirection direction)
    {
        if (played is not { } version)
            return;
        // Played by itself on a seated character, the opening makes the game end the emote two seconds later.
        if (character->Mode == CharacterModes.InPositionLoop && !version.Version.Aimed)
        {
            Start(character, direction, null);
            return;
        }

        openingSkipped = false;
        outgoing = (AnimationSeek.Bodies(character), Stopwatch.GetTimestamp());
        body = null;
        character->Timeline.TimelineSequencer.PlayTimeline(version.Intro);
        observer.Started(version.Intro);
    }

    /// <summary>Plays the main timeline of the version started last in the place of its opening, whose animation then counts as old.</summary>
    private void SkipOpening(Character* character)
    {
        if (played is not { } version)
            return;
        openingSkipped = true;
        outgoing = (AnimationSeek.Bodies(character), Stopwatch.GetTimestamp());
        body = null;
        character->Timeline.TimelineSequencer.PlayTimeline(version.Main);
        observer.Started(version.Main);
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
        PutBackPose(character, memory);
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

        // Playing an emote can change the pose the game holds, which it then plays the next time.
        PutBackPose(character, memory);

        // Leaving a looping emote's mode can reset the draw offset; the model takes it up when it's next moved.
        if ((Vector3)character->DrawOffset != memory.DrawOffset)
        {
            character->DrawOffset = memory.DrawOffset;
            character->SetPosition(memory.Position.X, memory.Position.Y, memory.Position.Z);
        }
    }

    /// <summary>Puts back the kind of pose and the pose the game held for the character, as <paramref name="memory"/> has them.</summary>
    private static void PutBackPose(Character* character, ActorMemory memory)
    {
        character->EmoteController.CurrentPoseType = memory.PoseKind;
        character->EmoteController.CPoseState = memory.PoseState;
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

    /// <summary>A version of an emote as it was started: its main and opening timelines, 0 for none, and the timeline slot it plays in.</summary>
    private readonly record struct Played(EmoteVersion Version, ushort Main, ushort Intro, int Slot);
}
