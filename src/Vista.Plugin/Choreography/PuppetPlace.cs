using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using Vista.Core.Choreography;
using Vista.Plugin.Game;

namespace Vista.Plugin.Choreography;

/// <summary>Where a held actor stands: the ground under it, its position and rotation, put there against another plugin holding it, and where its body is drawn in a seat.</summary>
internal sealed unsafe class PuppetPlace(GposeCharacter target, ActorObserver observer, BrioBridge brio)
{
    /// <summary>How far, in yalms, the actor has to move before the ground is looked for again.</summary>
    private const float GroundMoved = 0.001f;

    private bool overridden;
    private bool throughBrio;

    // Where the ground was last looked for, and what was found.
    private (Vector3 At, float? Height)? ground;

    // Where the actor was last put, and whether Vista draws its body shifted from there for a seat.
    private Vector3 put;
    private bool shifted;

    /// <summary>Puts the actor where <paramref name="moment"/> has it, from a step above while Brio holds it or when <paramref name="first"/>.</summary>
    public void Put(Character* character, ActorMoment moment, bool first)
    {
        var position = moment.Grounded ? OnGround(moment.Position) : moment.Position;
        // A plugin holding the actor throws SetPosition away, which shows only when there's somewhere to move from.
        if (throughBrio || first)
            character->Position = position + Vector3.UnitY;
        Move(character, position, moment.Rotation, position, moment.Rotation);
        Insist(character, position, moment.Rotation);
        observer.Wrote(position);
        put = position;
    }

    /// <summary>Draws the body as far from where the actor was put as <paramref name="seat"/> has it, in the place of the game's own shift; with no seat, takes Vista's shift off and leaves the game's.</summary>
    public void Shift(Character* character, ActorSitting? seat, float rotation)
    {
        if (seat is null && !shifted)
            return;
        var offset = seat is null ? Vector3.Zero : SeatPlace.BodyOffset(seat);
        character->DrawOffset = offset;
        SetModel(character, put + Turning.DrawOffset(offset, rotation), Turning.ModelRotation(rotation), throughBrio);
        shifted = seat is not null;
    }

    /// <summary>Puts the actor and its model back as <paramref name="was"/> has them, when another plugin held them.</summary>
    public void PutBack(Character* character, ActorMemory was)
    {
        if (!overridden)
            return;
        character->Position = was.Position;
        character->Rotation = was.Rotation;
        SetModel(character, was.ModelPosition, was.ModelRotation, throughBrio);
    }

    /// <summary>The position on the ground under it, looked for again only once it has moved, or while none was found.</summary>
    private Vector3 OnGround(Vector3 position)
    {
        if (ground is not { Height: not null } known || Vector3.Distance(known.At, position) > GroundMoved)
            ground = known = (position, Ground.Within(position, Footing.Reach));
        return position with { Y = Footing.Height(position.Y, known.Height) };
    }

    /// <summary>Writes a position and rotation, and the ones GPose puts the actor back to.</summary>
    internal static void Move(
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
    private void Insist(Character* character, Vector3 position, float rotation)
    {
        var expected = position + Turning.DrawOffset(character->DrawOffset, rotation);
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
        SetModel(character, expected, Turning.ModelRotation(rotation), throughBrio);
    }

    /// <summary>Puts the model there, through Brio when asked and it's there, so that it doesn't put the model back.</summary>
    private void SetModel(Character* character, Vector3 position, Quaternion rotation, bool asksBrio)
    {
        if (asksBrio && brio.Move(target.Index, position, rotation))
            return;
        character->DrawObject->Object.Position = position;
        character->DrawObject->Object.Rotation = rotation;
    }
}
