using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using Vista.Core.Camera;
using Vista.Core.Choreography;

namespace Vista.Plugin.Choreography;

/// <summary>Takes hold of one actor, puts it where it's told each frame, and lets go of it. Everything is written from the framework update, through a pointer found and checked afresh each time.</summary>
internal sealed unsafe class ActorPuppet
{
    private readonly BrioBridge brio = new();
    private PuppetHold? hold;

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
        var was = ActorMemory.Of(character, PuppetBody.Slots);
        Plugin.Log.Information("[actors] it was: {State:l}", was.Text);
        hold = new PuppetHold(target, was, brio);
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
        var (moment, emote) = (direction.Moment, direction.Emote);
        var aimed = direction.Aim is not null;
        Measured = null;
        if (hold is not { Leaving: null } held)
            return;
        if (!GposeCharacters.TryFind(held.Target, out var character, out var refused))
        {
            // Whatever is there when it's back starts afresh.
            held.Body.Lose();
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
        held.Place.Put(character, moment, first: !held.Body.Shown);

        var aim = aimed ? aimAt : null;
        var starts = held.Body.Starts(character, direction, still, dragging, restart);
        // An aimed emote about to start holds the game target on its own target, which a later flag may have changed.
        var aimsNow = starts && moment.Activity == Activity.Emoting && emote is not null && aim is not null;
        held.Gaze.Look(character, aimsNow ? new GazeOrder(aim, null) : gaze);
        if (starts)
            held.Body.Start(character, direction, aim);

        held.Face.Show(character, face);
        Measured = held.Body.Animate(character, direction, still, held.Face.Held, held.Memory);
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
        // Forgotten first, so a fault while putting it back isn't repeated every frame.
        Clear();
        try
        {
            held.Gaze.PutBack(character);
            PutBack(character, was);
            held.Place.PutBack(character, was);
        }
        finally
        {
            // Whatever else failed, so the actor is never left standing still.
            // A slot at the overall speed goes to what that is now, which another plugin may have changed since.
            for (var slot = 0; slot < PuppetBody.Slots; slot++)
            {
                var remembered = was.SlotSpeeds[slot];
                var overall = character->Timeline.OverallSpeed;
                var speed = remembered == was.OverallSpeed ? overall : remembered;
                character->Timeline.TimelineSequencer.SetSlotSpeed((uint)slot, speed);
            }

            held.Face.Release(character);
        }

        Plugin.Log.Information("[actors] let go of index {Index}: {Reason:l}", target.Index, why);
        Plugin.Log.Information("[actors] it is now: {State:l}", ActorMemory.Of(character, PuppetBody.Slots).Text);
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

    /// <summary>Puts the character back as <paramref name="memory"/> has it but for its speeds, or to idle where that can't be done exactly.</summary>
    private static void PutBack(Character* character, ActorMemory memory)
    {
        PuppetPlace.Move(character, memory.Position, memory.Rotation, memory.DefaultPosition, memory.DefaultRotation);
        character->Timeline.IsWeaponDrawn = memory.WeaponDrawn;
        if (!GposeCharacters.Allowed(character->Mode))
        {
            // Left in place it would play again once the mode ends.
            character->Timeline.BaseOverride = memory.BaseOverride;
            Plugin.Log.Information("[actors] left its animation alone: it's in mode {Mode}", character->Mode);
            return;
        }

        PuppetBody.StandNormally(character, memory.BaseOverride);
        // An idle pose chosen with /cpose is an emote too, in the normal mode, whose pose isn't always set.
        var looped = memory.Mode is CharacterModes.EmoteLoop or CharacterModes.InPositionLoop or CharacterModes.Normal;
        var replayed = looped && memory.Emote != 0 && PuppetBody.PlayEmote(character, memory.Emote);
        if (!replayed)
        {
            // Again, since an emote that was refused can have changed the mode.
            PuppetBody.StandNormally(character, memory.BaseOverride);
            if (memory.Mode == CharacterModes.AnimLock)
                character->SetMode(CharacterModes.AnimLock, memory.ModeParam);
            character->Timeline.TimelineSequencer.PlayTimeline(
                memory.BaseOverride == 0 ? PuppetBody.Idle : memory.BaseOverride
            );
        }

        // Leaving a looping emote's mode can reset the draw offset; the model takes it up when it's next moved.
        if ((Vector3)character->DrawOffset != memory.DrawOffset)
        {
            character->DrawOffset = memory.DrawOffset;
            character->SetPosition(memory.Position.X, memory.Position.Y, memory.Position.Z);
        }
    }
}
