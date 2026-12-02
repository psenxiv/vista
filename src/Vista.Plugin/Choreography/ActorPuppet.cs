#if DEBUG
using Stopwatch = System.Diagnostics.Stopwatch;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using Vista.Core.Choreography;
using Vista.Core.Camera;
using Vista.Plugin.Game;
using GameObject = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;

namespace Vista.Plugin.Choreography;

/// <summary>Takes hold of one actor, puts it where it's told each frame, and lets go of it. Everything is written from the framework update, through a pointer found and checked afresh each time.</summary>
internal sealed unsafe class ActorPuppet
{
    private const ushort Idle = 3;

    // How near, in seconds, an emote played once gets to its animation's end before it's held there: a few frames.
    private const double EndHeld = 0.06;

    // The game's own drawing and sheathing of the weapon.
    private const ushort DrawTimeline = 1;
    private const ushort SheatheTimeline = 2;
    private const ushort TurnLeft = 7;
    private const ushort TurnRight = 8;
    private const ushort Walk = 13;
    private const ushort Run = 22;

    /// <summary>How far, in yalms, the actor or its model can be from where it was just put before something else is holding it there.</summary>
    private const float Held = 0.05f;

    /// <summary>How long, in seconds, an animation is given to load before its length is read.</summary>
    private const double LoadedAfter = 0.5;

    /// <summary>The same for an emote's opening movement, which can be over sooner.</summary>
    private const double OpeningLoadedAfter = 0.1;

    /// <summary>How far, in yalms, the actor has to move before the ground is looked for again.</summary>
    private const float GroundMoved = 0.001f;

    /// <summary>How far, in radians, a model faces from its actor when another plugin has turned it.</summary>
    private const float Turned = 0.02f;

    /// <summary>How many animation slots are held still: base, upper body, facial and add.</summary>
    private const int Slots = 4;

    private GposeCharacter? actor;
    private ActorMemory? before;
    private readonly BrioBridge brio = new();

    // How long each emote's opening movement is, by emote, as seen.
    private readonly Dictionary<uint, float> intros = [];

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
    private (Activity Activity, EmoteAction? Emote, double Began)? shown;
    private int? shownAction;
    private ActorRefusal? refusal;

    // Where the ground was last looked for, and what was found.
    private (Vector3 At, float? Height)? ground;

    /// <summary>The actor held, until it's been let go.</summary>
    public GposeCharacter? Target => actor;

    /// <summary>True while an actor is held, from its first write until it's been let go.</summary>
    public bool Busy => before is not null;

    /// <summary>True while an actor is held and is written to.</summary>
    public bool Holds => Busy && leaving is null;

    /// <summary>Why the held actor wasn't written to this frame, or null.</summary>
    public string? Problem => refusal?.Problem;

    /// <summary>How long an emote's animation was seen to be as of the last placing, when that's newly known.</summary>
    public EmoteMeasure? Measured { get; private set; }

    /// <summary>Where <paramref name="target"/> is and which way it faces; null with why when it can't be moved.</summary>
    public static (Vector3 Position, float Rotation)? Where(GposeCharacter target, out ActorRefusal? refusal)
    {
        var found = GposeCharacters.TryFind(target, out var character, out var refused);
        refusal = found ? null : refused;
        return found ? Shown(character) : null;
    }

    /// <summary>Where the actor is seen to be and which way it faces, which is its model's place when another plugin moved only that. The model must be drawn.</summary>
    public static (Vector3 Position, float Rotation) Shown(Character* character)
    {
        var model = character->DrawObject->Object;
        var position = (Vector3)model.Position - (Vector3)character->DrawOffset;
        var rotation = (Quaternion)model.Rotation;
        var facing = Angles.Wrap(2f * MathF.Atan2(rotation.Y, rotation.W));
        var turned = MathF.Abs(Angles.Delta(facing, character->Rotation)) > Turned;
        return (
            Apart(position, character->Position) ? position : character->Position,
            turned ? facing : character->Rotation
        );
    }

    /// <summary>True when two places are further apart on the level than moving the actor leaves them.</summary>
    private static bool Apart(Vector3 a, Vector3 b) => CameraRotation.Sideways(a - b) > Held;

    /// <summary>Takes hold of <paramref name="target"/>, remembering how it was. Writes nothing yet. Returns why it was refused, or null.</summary>
    public ActorRefusal? Take(GposeCharacter target)
    {
        if (Busy)
            return new ActorRefusal(ActorProblem.PuttingBack, "an actor is still being let go", Waits: true);
        if (!GposeCharacters.TryFind(target, out var character, out var refused))
            return refused;

        Plugin.Log.Information(
            "[actors] taking hold of index {Index}, kind {Kind}, base id {Base}: entity id {Entity:X}, local player {Local}",
            target.Index,
            target.Kind,
            target.BaseId,
            character->EntityId,
            GposeCharacters.IsLocalPlayer((GameObject*)character)
        );
        var memory = ActorMemory.Of(character, Slots);
        Plugin.Log.Information("[actors] it was: {State:l}", memory.Text);
        actor = target;
        before = memory;
        leaving = null;
        observer = new ActorObserver(target.Index);
        shown = null;
        ground = null;
        brio.Retry();
        Refuse(null);
        return null;
    }

    /// <summary>Puts the held actor where <paramref name="moment"/> has it, its animation started afresh when that changed or on <paramref name="restart"/>, and held while <paramref name="still"/>; while <paramref name="dragging"/> it's started only as the action changes.</summary>
    public void Place(ActorMoment moment, GameEmote? emote, bool? weapon, bool still, bool dragging, bool restart)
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

        var now = (moment.Activity, moment.Emote, moment.Began);
        var changed = dragging ? moment.ActionIndex != shownAction : shown != now;
        if (restart || shown is null || changed)
        {
            Start(character, moment, emote);
            shown = now;
        }

        shownAction = moment.ActionIndex;
        // One played once that's at its end while its block goes on stays on its last frame, so the game never ends it.
        var ends = AtEnd(character, moment, emote);
        SetSpeeds(character, moment, still || ends);
        Seek(character, moment, emote, still || ends);
        HoldWeapon(character, moment, weapon ?? before?.WeaponDrawn, still);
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
        if (actor is not { } target || before is not { } memory)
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
        var (wasOverridden, wasThroughBrio) = (overridden, throughBrio);
        // Forgotten first, so a fault while putting it back isn't repeated every frame.
        Clear();
        try
        {
            PutBack(character, memory);
            if (wasOverridden)
            {
                character->Position = memory.Position;
                character->Rotation = memory.Rotation;
                SetModel(target, character, memory.ModelPosition, memory.ModelRotation, wasThroughBrio);
            }
        }
        finally
        {
            // Last and whatever else failed, so the actor is never left standing still.
            // A slot at the overall speed goes to what that is now, which GPose's slow motion may have changed since.
            for (var slot = 0; slot < Slots; slot++)
            {
                var remembered = memory.SlotSpeeds[slot];
                var overall = character->Timeline.OverallSpeed;
                var speed = remembered == memory.OverallSpeed ? overall : remembered;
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
        before = null;
        leaving = null;
        shown = null;
        ground = null;
        overridden = false;
        throughBrio = false;
        refusal = null;
        Measured = null;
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
        var refused = Vector3.Distance(character->Position, position) > Held;
        if (throughBrio && !refused)
        {
            Plugin.Log.Information("[actors] Brio no longer holds index {Index}", target.Index);
            (overridden, throughBrio) = (false, false);
        }

        if (!refused && !overridden && !Apart(character->DrawObject->Object.Position, expected))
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
        SetModel(target, character, expected, Quaternion.CreateFromAxisAngle(Vector3.UnitY, rotation), throughBrio);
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

    /// <summary>Starts the moment's animation at its first frame, interrupting whatever plays.</summary>
    private void Start(Character* character, ActorMoment moment, GameEmote? emote)
    {
        reading.Restart();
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
                StartBase(character, emote.Main);
                break;
            case Activity.Emoting when emote is not null:
                StandNormally(character, 0);
                var earlier = character->EmoteController.EmoteId;
                var played = PlayEmote(character, emote.Id);
                var now = character->EmoteController.EmoteId;
                // The game may play another in its place, but one refused leaves what was there.
                if (now == 0 || (!played && now == earlier))
                    StartIdle(character);
                else
                    observer.Started(emote.Main, emote.Intro);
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

    /// <summary>Puts the animation as far through as the moment is into it, when the game plays what was started. An emote that begins with a movement of its own is only known past that once the movement has been seen.</summary>
    private void Seek(Character* character, ActorMoment moment, GameEmote? emote, bool still)
    {
        var into = moment.Into;
        var playing = character->Timeline.TimelineSequencer.TimelineIds[0];
        reading.See(playing);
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
                if (trusted)
                    intros[emote.Id] = AnimationSeek.Length(watched);
                Measure(watched, emote, opening: true, OpeningLoadedAfter);
                AnimationSeek.Set(character, watched, into, loops: false, still);
                break;
            case Activity.Emoting when emote is not null && moment.Emote is { } action && playing == emote.Main:
                Measure(watched, emote, opening: false, LoadedAfter);
                var intro = emote.Intro == 0 ? 0f : intros.GetValueOrDefault(emote.Id, float.NaN);
                if (!float.IsNaN(intro))
                    AnimationSeek.Set(
                        character,
                        watched,
                        Math.Max(into - intro, 0.0),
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
            else if (Stopwatch.GetElapsedTime(before.At).TotalSeconds <= LoadedAfter)
                return null;
            else
                (body, trusted, outgoing) = (AnimationSeek.Body(character), false, null);
        }

        if (body is not { } held || !AnimationSeek.Has(character, held))
            (body, trusted) = (AnimationSeek.Body(character), false);
        return body;
    }

    /// <summary>True when an emote played once is within a few frames of the end of the animation the game plays for it.</summary>
    private bool AtEnd(Character* character, ActorMoment moment, GameEmote? emote)
    {
        if (
            moment is not { Activity: Activity.Emoting, Emote.Repeats: false }
            || emote is not { Loops: false } played
            || character->Timeline.TimelineSequencer.TimelineIds[0] != played.Main
            || Watched(character) is not { } watched
        )
            return false;
        var length = AnimationSeek.Length(watched);
        var intro = played.Intro == 0 ? 0f : intros.GetValueOrDefault(played.Id, float.NaN);
        return !float.IsNaN(intro) && moment.Into - intro >= length - EndHeld;
    }

    /// <summary>Reports how long the animation started last is, once that's believed.</summary>
    private void Measure(nint watched, GameEmote emote, bool opening, double after)
    {
        if (reading.Read(trusted ? AnimationSeek.Length(watched) : null, after) is { } length)
            Measured = new EmoteMeasure(emote.Id, opening, length);
    }

    /// <summary>Plays the idle timeline, also interrupting the ending emote that leaving a looping emote's mode plays.</summary>
    private void StartIdle(Character* character)
    {
        character->Timeline.TimelineSequencer.PlayTimeline(Idle);
        observer.Started(Idle);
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

    /// <summary>Plays an emote with no log message and no target. True when the game took it; its own return value doesn't say.</summary>
    private static bool PlayEmote(Character* character, uint emote)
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
            TargetId = GposeCharacters.NoEntity,
            Flags = 1,
        };
        character->EmoteController.PlayEmote(emote, &options);
        var now = character->EmoteController.EmoteId;
        Plugin.Log.Information(
            now == emote
                ? "[actors] emote {Emote} played: emote now {Now}, mode {Mode}"
                : "[actors] emote {Emote} refused: emote now {Now}, mode {Mode}",
            emote,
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
#endif
