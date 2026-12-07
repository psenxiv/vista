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

    /// <summary>How long, in seconds, a released expression takes to fade from the face.</summary>
    private const float FadeSeconds = 0.3f;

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

    /// <summary>Fades each expression's pose from the face, which the game otherwise leaves there once its timeline is stopped.</summary>
    public static void Release(Character* character)
    {
        if (FaceOf(character) is not { } skeleton)
            return;
        foreach (var pose in Poses(skeleton))
        {
            var control = (hkaDefaultAnimationControl*)pose;
            control->EaseStatus = hkaDefaultAnimationControl.EaseStatusEnum.EasingOut;
            control->EaseT = 0f;
            control->EaseInvDuration = 1f / FadeSeconds;
        }
    }

    /// <summary>The expression poses on the face that aren't on their way out.</summary>
    private static List<nint> Poses(nint skeleton)
    {
        var found = new List<nint>();
        for (var part = FirstFacePart; part < AnimationSeek.Parts(skeleton); part++)
        {
            for (var layer = 0; layer < Layers; layer++)
            {
                var animated = AnimationSeek.Animated(skeleton, part, layer);
                for (var index = 0; index < AnimationSeek.Count(animated); index++)
                {
                    if (
                        AnimationSeek.Control(animated, index) is { } at
                        && AnimationSeek.Length(at) is > 0f and <= PoseLength
                    )
                        found.Add(at);
                }
            }
        }

        return found;
    }

    /// <summary>The character's drawn skeleton when it has a part besides the body, or null.</summary>
    private static nint? FaceOf(Character* character) =>
        AnimationSeek.SkeletonOf(character) is { } skeleton && AnimationSeek.Parts(skeleton) > FirstFacePart
            ? skeleton
            : null;
}
