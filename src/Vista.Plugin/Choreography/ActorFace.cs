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

    /// <summary>The longest, in seconds, a face animation is to be an expression's pose, which is a single frame of 0.033 s.</summary>
    private const float PoseLength = 0.05f;

    /// <summary>True when the facial slot plays <paramref name="timeline"/>.</summary>
    public static bool Shows(Character* character, ushort timeline) =>
        HasFace(character) && character->Timeline.TimelineSequencer.TimelineIds[Slot] == timeline;

    /// <summary>Plays <paramref name="timeline"/>, an expression's, in the facial slot.</summary>
    public static void Show(Character* character, ushort timeline)
    {
        if (HasFace(character))
            character->Timeline.TimelineSequencer.PlayTimeline(timeline);
    }

    /// <summary>Sets the facial slot playing and puts each expression's pose on the face at its end, so the game goes on to its own face at its next update.</summary>
    public static void Release(Character* character)
    {
        if (AnimationSeek.SkeletonOf(character) is not { } skeleton || AnimationSeek.Parts(skeleton) <= FirstFacePart)
            return;
        character->Timeline.TimelineSequencer.SetSlotSpeed(Slot, 1f);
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

    /// <summary>True when the character has a drawn skeleton with a part besides the body.</summary>
    private static bool HasFace(Character* character) =>
        AnimationSeek.SkeletonOf(character) is { } skeleton && AnimationSeek.Parts(skeleton) > FirstFacePart;
}
