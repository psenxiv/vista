using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Graphics.Animation;
using FFXIVClientStructs.Havok.Animation.Playback.Control.Default;
using RenderSkeleton = FFXIVClientStructs.FFXIV.Client.Graphics.Render.Skeleton;

namespace Vista.Plugin.Choreography;

/// <summary>Plays a facial expression on a character and hands the face back to the game.</summary>
internal static unsafe class ActorFace
{
    /// <summary>The facial animation slot.</summary>
    public const int Slot = 2;

    /// <summary>The first part of the skeleton that isn't the body.</summary>
    private const int FirstFacePart = 1;

    /// <summary>Animations this short or shorter, in seconds, are an expression's single-frame pose.</summary>
    private const float PoseLength = 0.05f;

    /// <summary>How long, in seconds, an expression takes to blend onto the face, as long as the game's own blend.</summary>
    private const float BlendSeconds = 0.17f;

    /// <summary>The weight from which a new pose counts as shown in full at once.</summary>
    private const float FullWeight = 0.99f;

    /// <summary>How long, in seconds, a released expression takes to fade from the face.</summary>
    private const float FadeSeconds = 0.3f;

    /// <summary>True when the facial slot plays <paramref name="timeline"/>.</summary>
    public static bool Shows(Character* character, ushort timeline) =>
        FaceOf(character) is not null && character->Timeline.TimelineSequencer.TimelineIds[Slot] == timeline;

    /// <summary>True when the character has a face to show expressions on.</summary>
    public static bool Has(Character* character) => FaceOf(character) is not null;

    /// <summary>Plays <paramref name="timeline"/>, an expression's, in the facial slot, blending it onto the face.</summary>
    public static void Show(Character* character, ushort timeline)
    {
        if (FaceOf(character) is not { } skeleton)
            return;
        var before = Poses(skeleton);
        character->Timeline.TimelineSequencer.PlayTimeline(timeline);
        if (before.Any(pose => Weight(pose) >= FullWeight))
            return;
        // The game shows the expression the facial slot played last at full weight at once, rather than blending it in.
        foreach (var pose in Poses(skeleton))
        {
            if (before.Contains(pose) || Weight(pose) < FullWeight)
                continue;
            var control = ((AnimationController*)pose)->HavokAnimationControl;
            control->EaseStatus = hkaDefaultAnimationControl.EaseStatusEnum.EasingIn;
            control->EaseT = 0f;
            control->EaseInvDuration = 1f / BlendSeconds;
        }
    }

    /// <summary>Fades each expression's pose from the face, which the game otherwise leaves there once its timeline is stopped.</summary>
    public static void Release(Character* character)
    {
        if (FaceOf(character) is not { } skeleton)
            return;
        foreach (var pose in Poses(skeleton))
            ((AnimationController*)pose)->EaseOut(FadeSeconds);
    }

    /// <summary>The animation controllers of the expression poses on the face that aren't on their way out.</summary>
    private static HashSet<nint> Poses(nint skeleton)
    {
        var found = new HashSet<nint>();
        for (var part = FirstFacePart; part < AnimationSeek.Parts(skeleton); part++)
        {
            foreach (var pointer in ((RenderSkeleton*)skeleton)->PartialSkeletons[part].AnimationControllersFixed)
            {
                AnimationController* controller = pointer.Value;
                if (
                    controller != null
                    && AnimationSeek.Control(controller->HavokAnimationControl) is { } at
                    && AnimationSeek.Length(at) is > 0f and <= PoseLength
                )
                    found.Add((nint)controller);
            }
        }

        return found;
    }

    /// <summary>How strongly the pose under <paramref name="controller"/> shows, from 0 to 1.</summary>
    private static float Weight(nint controller) =>
        ((AnimationController*)controller)->HavokAnimationControl->MasterWeight;

    /// <summary>The character's drawn skeleton when it has a part besides the body, or null.</summary>
    private static nint? FaceOf(Character* character) =>
        AnimationSeek.SkeletonOf(character) is { } skeleton && AnimationSeek.Parts(skeleton) > FirstFacePart
            ? skeleton
            : null;
}
