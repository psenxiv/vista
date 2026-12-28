#if DEBUG
using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.SelfTest;
using Vista.Plugin.Choreography;

namespace Vista.Plugin.SelfTest;

/// <summary>Reads what the game holds for one character in GPose, and moves their model alone as another plugin would.</summary>
internal static unsafe class ActorReading
{
    /// <summary>The timeline slot the body's animation plays in.</summary>
    private const int BodySlot = 0;

    /// <summary>What the game holds for <paramref name="who"/> now, or null while they can't be read.</summary>
    public static ActorRead? Of(GposeCharacter who)
    {
        if (!GposeCharacters.TryFind(who, out var character, out _, anyMode: true))
            return null;
        var now = ActorMemory.Of(character, PuppetBody.Slots);
        return new ActorRead(
            now.Position,
            now.Rotation,
            now.ModelPosition,
            Turning.FacingOf(now.ModelRotation),
            now.DrawOffset,
            (byte)now.Mode,
            now.ModeParam,
            character->Timeline.TimelineSequencer.TimelineIds[BodySlot]
        );
    }

    /// <summary>The game object id of the target <paramref name="who"/> holds now, or null while they can't be read.</summary>
    public static ulong? Target(GposeCharacter who) =>
        GposeCharacters.TryFind(who, out var character, out _, anyMode: true) ? ActorGaze.Read(character).Target : null;

    /// <summary>Whether the face of <paramref name="who"/> plays <paramref name="expression"/> now, or null while they can't be read.</summary>
    public static bool? Shows(GposeCharacter who, GameExpression expression) =>
        GposeCharacters.TryFind(who, out var character, out _, anyMode: true)
            ? ActorFace.Shows(character, expression.Timeline)
            : null;

    /// <summary>True while <paramref name="who"/> is in GPose, even while they can't be read.</summary>
    public static bool InGpose(GposeCharacter who) =>
        GposeCharacters.TryFind(who, out _, out var refused, anyMode: true) || !refused.Gone;

    /// <summary>Puts the model of <paramref name="who"/> alone at <paramref name="place"/>, leaving the actor where they are.</summary>
    public static void MoveModel(GposeCharacter who, Vector3 place)
    {
        if (GposeCharacters.TryFind(who, out var character, out _, anyMode: true))
            character->DrawObject->Object.Position = place;
    }

    /// <summary>Puts the model of <paramref name="who"/> back on the actor when it's anywhere else.</summary>
    public static void ReturnModel(GposeCharacter who)
    {
        if (Of(who) is { } now && SeenPlace.Apart(now.ModelPosition, SelfTestStageRules.ModelOn(now)))
            MoveModel(who, SelfTestStageRules.ModelOn(now));
    }
}
#endif
