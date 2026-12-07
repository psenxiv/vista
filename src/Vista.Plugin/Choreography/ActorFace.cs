using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.Havok.Animation.Playback.Control.Default;

namespace Vista.Plugin.Choreography;

/// <summary>Plays a facial expression on a character and hands the face back to the game.</summary>
internal static unsafe class ActorFace
{
    /// <summary>The facial animation slot.</summary>
    public const int Slot = 2;

    /// <summary>The first part of the skeleton that isn't the body.</summary>
    private const int FirstFacePart = 1;

    /// <summary>How many animated layers a part has.</summary>
    private const int Layers = 2;

    /// <summary>Animations this short or shorter, in seconds, are an expression's single-frame pose.</summary>
    private const float PoseLength = 0.05f;

    /// <summary>True when the facial slot plays <paramref name="timeline"/>.</summary>
    public static bool Shows(Character* character, ushort timeline) =>
        FaceOf(character) is not null && character->Timeline.TimelineSequencer.TimelineIds[Slot] == timeline;

    /// <summary>Plays <paramref name="timeline"/>, an expression's, in the facial slot.</summary>
    public static void Show(Character* character, ushort timeline)
    {
        if (FaceOf(character) is not null)
            character->Timeline.TimelineSequencer.PlayTimeline(timeline);
    }

    /// <summary>Holds the facial slot still. True when the character has a face to hold.</summary>
    public static bool Hold(Character* character)
    {
        if (FaceOf(character) is null)
            return false;
        // The game plays an expression for 5 s, then goes back to its own face.
        character->Timeline.TimelineSequencer.SetSlotSpeed(Slot, 0f);
        return true;
    }

    /// <summary>Puts each expression's pose on the face at its end, so the game goes on to its own face at its next update while the facial slot plays.</summary>
    public static void Release(Character* character)
    {
        if (FaceOf(character) is not { } skeleton)
            return;
        for (var part = FirstFacePart; part < AnimationSeek.Parts(skeleton); part++)
        {
            for (var layer = 0; layer < Layers; layer++)
            {
                var animated = AnimationSeek.Animated(skeleton, part, layer);
                for (var index = 0; index < AnimationSeek.Count(animated); index++)
                {
                    if (AnimationSeek.Control(animated, index) is not { } at)
                        continue;
                    var length = AnimationSeek.Length(at);
                    if (length is > 0f and <= PoseLength)
                        ((hkaDefaultAnimationControl*)at)->hkaAnimationControl.LocalTime = length;
                }
            }
        }
    }

    /// <summary>The character's drawn skeleton when it has a part besides the body, or null.</summary>
    private static nint? FaceOf(Character* character) =>
        AnimationSeek.SkeletonOf(character) is { } skeleton && AnimationSeek.Parts(skeleton) > FirstFacePart
            ? skeleton
            : null;
}
