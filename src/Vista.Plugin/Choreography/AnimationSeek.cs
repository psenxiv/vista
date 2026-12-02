#if DEBUG
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.Havok.Animation.Playback.Control.Default;

namespace Vista.Plugin.Choreography;

/// <summary>Puts the animation a character is playing at a moment, by moving the game's own animation on; no bone is posed.</summary>
internal static unsafe class AnimationSeek
{
    /// <summary>How far, in seconds, a playing animation may be from its moment before it's moved. An animation takes a frame or two to load after it's started.</summary>
    private const float Slack = 0.1f;

    /// <summary>How close, in seconds, another part's animation must be in length to the body's to be the same one.</summary>
    private const float SameLength = 0.05f;

    /// <summary>How long one of the body's animations is.</summary>
    public static float Length(nint body) => Duration((hkaDefaultAnimationControl*)body);

    /// <summary>The body's first animation that isn't on its way out, or null while none plays.</summary>
    public static nint? Body(Character* character) => Body(character, null);

    /// <summary>The body's first animation that isn't on its way out and isn't one of <paramref name="old"/>, or null.</summary>
    public static nint? Body(Character* character, IReadOnlySet<nint>? old)
    {
        if (Skeletons(character) is not { } skeleton)
            return null;
        for (var index = 0; index < Count(skeleton, 0); index++)
        {
            if (
                Control(skeleton, 0, index) is { } control
                && Duration((hkaDefaultAnimationControl*)control) > 0f
                && old?.Contains(control) != true
            )
                return control;
        }

        return null;
    }

    /// <summary>True while <paramref name="body"/> is one of the body's animations and isn't on its way out.</summary>
    public static bool Has(Character* character, nint body)
    {
        if (Skeletons(character) is not { } skeleton)
            return false;
        for (var index = 0; index < Count(skeleton, 0); index++)
        {
            if (Control(skeleton, 0, index) == body)
                return true;
        }

        return false;
    }

    /// <summary>Puts <paramref name="body"/>, and each other part's animation as long as it, at <paramref name="seconds"/>, going round when <paramref name="loops"/> and otherwise stopping at the end; while it plays, only once it's far from there.</summary>
    public static void Set(Character* character, nint body, double seconds, bool loops, bool still)
    {
        if (Skeletons(character) is not { } found)
            return;
        var length = Length(body);
        var skeleton = (FFXIVClientStructs.FFXIV.Client.Graphics.Render.Skeleton*)found;
        if (!still && !loops && seconds >= length)
            return;

        for (var part = 0; part < skeleton->PartialSkeletonCount; part++)
        for (var index = 0; index < Count(found, part); index++)
        {
            if (Control(found, part, index) is not { } at || (part == 0 && at != body))
                continue;
            var control = (hkaDefaultAnimationControl*)at;
            var duration = Duration(control);
            if (duration <= 0f || MathF.Abs(duration - length) > SameLength)
                continue;
            var moment = (float)(loops ? seconds % duration : Math.Min(seconds, duration - 0.001));
            var off = MathF.Abs(control->hkaAnimationControl.LocalTime - moment);
            if (loops)
                off = MathF.Min(off, duration - off);
            if (still || off > Slack)
                control->hkaAnimationControl.LocalTime = moment;
        }
    }

    /// <summary>Every animation the body has, including those on their way out.</summary>
    public static HashSet<nint> Bodies(Character* character) => Bodies(character, []);

    /// <summary>Fills <paramref name="found"/> with every animation the body has, including those on their way out.</summary>
    public static HashSet<nint> Bodies(Character* character, HashSet<nint> found)
    {
        found.Clear();
        if (Skeletons(character) is not { } skeleton)
            return found;
        var animated = ((FFXIVClientStructs.FFXIV.Client.Graphics.Render.Skeleton*)skeleton)
            ->PartialSkeletons[0]
            .GetHavokAnimatedSkeleton(0);
        for (var index = 0; index < Count(skeleton, 0); index++)
        {
            if (animated->AnimationControls[index].Value is var control && control != null)
                found.Add((nint)control);
        }

        return found;
    }

    private static nint? Skeletons(Character* character)
    {
        var drawn = character->DrawObject;
        if (drawn == null || drawn->Object.GetObjectType() != ObjectType.CharacterBase)
            return null;
        var skeleton = ((CharacterBase*)drawn)->Skeleton;
        return skeleton == null || skeleton->PartialSkeletons == null || skeleton->PartialSkeletonCount == 0
            ? null
            : (nint)skeleton;
    }

    private static int Count(nint skeleton, int part)
    {
        var animated = ((FFXIVClientStructs.FFXIV.Client.Graphics.Render.Skeleton*)skeleton)
            ->PartialSkeletons[part]
            .GetHavokAnimatedSkeleton(0);
        return animated == null || animated->AnimationControls.Data == null ? 0 : animated->AnimationControls.Length;
    }

    /// <summary>A part's animation that isn't on its way out, or null.</summary>
    private static nint? Control(nint skeleton, int part, int index)
    {
        if (index >= Count(skeleton, part))
            return null;
        var animated = ((FFXIVClientStructs.FFXIV.Client.Graphics.Render.Skeleton*)skeleton)
            ->PartialSkeletons[part]
            .GetHavokAnimatedSkeleton(0);
        var control = animated->AnimationControls[index].Value;
        if (
            control == null
            || control->EaseStatus
                is hkaDefaultAnimationControl.EaseStatusEnum.EasingOut
                    or hkaDefaultAnimationControl.EaseStatusEnum.EasedOut
            || control->hkaAnimationControl.Binding.ptr == null
            || control->hkaAnimationControl.Binding.ptr->Animation.ptr == null
        )
            return null;
        return (nint)control;
    }

    private static float Duration(hkaDefaultAnimationControl* control) =>
        control->hkaAnimationControl.Binding.ptr->Animation.ptr->Duration;
}
#endif
