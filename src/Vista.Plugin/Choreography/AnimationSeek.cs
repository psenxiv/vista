using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using FFXIVClientStructs.Havok.Animation.Playback;
using FFXIVClientStructs.Havok.Animation.Playback.Control.Default;
using Vista.Core.Choreography;
using RenderSkeleton = FFXIVClientStructs.FFXIV.Client.Graphics.Render.Skeleton;

namespace Vista.Plugin.Choreography;

/// <summary>Puts the animation a character is playing at a moment, by moving the game's own animation on; no bone is posed.</summary>
internal static unsafe class AnimationSeek
{
    /// <summary>How far, in seconds, a playing animation may be from its moment before it's moved, so that the seek doesn't fight the game's own playing.</summary>
    private const float Slack = 0.1f;

    /// <summary>The body's animations found stopped this frame, kept between calls so as not to allocate.</summary>
    private static readonly List<nint> Stopped = [];

    /// <summary>How long one of the body's animations is.</summary>
    public static float Length(nint body) => Duration((hkaDefaultAnimationControl*)body);

    /// <summary>How far through one of the body's animations is, in seconds.</summary>
    public static float Time(nint body) => ((hkaDefaultAnimationControl*)body)->hkaAnimationControl.LocalTime;

    /// <summary>The body's first animation that isn't on its way out, or null while none plays.</summary>
    public static nint? Body(Character* character) => Body(character, null);

    /// <summary>The body's first animation that isn't on its way out and isn't one of <paramref name="old"/>, or null.</summary>
    public static nint? Body(Character* character, IReadOnlySet<nint>? old)
    {
        if (SkeletonOf(character) is not { } skeleton)
            return null;
        var animated = Animated(skeleton, 0);
        for (var index = 0; index < Count(animated); index++)
        {
            if (
                Control(animated, index) is { } control
                && Duration((hkaDefaultAnimationControl*)control) > 0f
                && old?.Contains(control) != true
            )
                return control;
        }

        return null;
    }

    /// <summary>Fills <paramref name="found"/> with the body's animations that aren't on their way out and aren't among <paramref name="old"/>, in the body's order.</summary>
    public static List<nint> Fresh(Character* character, IReadOnlySet<nint> old, List<nint> found)
    {
        found.Clear();
        if (SkeletonOf(character) is not { } skeleton)
            return found;
        var animated = Animated(skeleton, 0);
        for (var index = 0; index < Count(animated); index++)
        {
            if (
                Control(animated, index) is { } control
                && Duration((hkaDefaultAnimationControl*)control) > 0f
                && !old.Contains(control)
            )
                found.Add(control);
        }

        return found;
    }

    /// <summary>True while <paramref name="body"/> is one of the body's animations and isn't on its way out.</summary>
    public static bool Has(Character* character, nint body)
    {
        if (SkeletonOf(character) is not { } skeleton)
            return false;
        var animated = Animated(skeleton, 0);
        for (var index = 0; index < Count(animated); index++)
        {
            if (Control(animated, index) == body)
                return true;
        }

        return false;
    }

    /// <summary>True when <paramref name="seconds"/> is past the end of <paramref name="body"/> played once: at all while it's held <paramref name="still"/>, and while it plays, by more than the seek lets it drift, so one about to end by itself is left to.</summary>
    public static bool Past(nint body, double seconds, bool still) => seconds >= Length(body) + (still ? 0f : Slack);

    /// <summary>Puts <paramref name="body"/>, and each other part's animation as long as it, at <paramref name="seconds"/>, going round when <paramref name="loops"/> and otherwise stopping at the end; while it plays, only once it's far from there.</summary>
    public static void Set(Character* character, nint body, double seconds, bool loops, bool still)
    {
        if (SkeletonOf(character) is not { } found)
            return;
        var length = Length(body);
        var skeleton = (RenderSkeleton*)found;
        if (!still && !loops && seconds >= length)
            return;

        for (var part = 0; part < skeleton->PartialSkeletonCount; part++)
        {
            var animated = Animated(found, part);
            for (var index = 0; index < Count(animated); index++)
            {
                if (Control(animated, index) is not { } at || (part == 0 && at != body))
                    continue;
                var control = (hkaDefaultAnimationControl*)at;
                var duration = Duration(control);
                if (duration <= 0f || MathF.Abs(duration - length) > AnimationMatch.SameLength)
                    continue;
                var moment = (float)(loops ? seconds % duration : Math.Min(seconds, duration - 0.001));
                var off = MathF.Abs(control->hkaAnimationControl.LocalTime - moment);
                if (loops)
                    off = MathF.Min(off, duration - off);
                if (still || off > Slack)
                    control->hkaAnimationControl.LocalTime = moment;
            }
        }
    }

    /// <summary>Sets playing at <paramref name="speed"/> each body animation stopped two frames running, as <paramref name="frozen"/> keeps them; true when one wasn't among <paramref name="heldStill"/>.</summary>
    /// <remarks>The game starts every animation stopped and gives it its speed a frame later, so only one still stopped after that is frozen.</remarks>
    public static bool Unfreeze(Character* character, float speed, IReadOnlySet<nint> heldStill, HashSet<nint> frozen)
    {
        Stopped.Clear();
        var unexpected = false;
        if (SkeletonOf(character) is { } skeleton)
        {
            var animated = Animated(skeleton, 0);
            for (var index = 0; index < Count(animated); index++)
            {
                if (Control(animated, index) is not { } at)
                    continue;
                var control = (hkaDefaultAnimationControl*)at;
                if (control->PlaybackSpeed != 0f)
                    continue;
                if (!frozen.Contains(at))
                {
                    Stopped.Add(at);
                    continue;
                }

                control->PlaybackSpeed = speed;
                // Kept, so one the game stops again is set playing again the next frame.
                Stopped.Add(at);
                unexpected |= !heldStill.Contains(at);
            }
        }

        frozen.Clear();
        frozen.UnionWith(Stopped);
        return unexpected;
    }

    /// <summary>Every animation the body has, including those on their way out.</summary>
    public static HashSet<nint> Bodies(Character* character) => Bodies(character, []);

    /// <summary>Fills <paramref name="found"/> with every animation the body has, including those on their way out.</summary>
    public static HashSet<nint> Bodies(Character* character, HashSet<nint> found)
    {
        found.Clear();
        if (SkeletonOf(character) is not { } skeleton)
            return found;
        var animated = Animated(skeleton, 0);
        for (var index = 0; index < Count(animated); index++)
        {
            if (animated->AnimationControls[index].Value is var control && control != null)
                found.Add((nint)control);
        }

        return found;
    }

    /// <summary>The character's drawn skeleton, or null when it has none.</summary>
    public static nint? SkeletonOf(Character* character)
    {
        var drawn = character->DrawObject;
        if (drawn == null || drawn->Object.GetObjectType() != ObjectType.CharacterBase)
            return null;
        var skeleton = ((CharacterBase*)drawn)->Skeleton;
        return skeleton == null || skeleton->PartialSkeletons == null || skeleton->PartialSkeletonCount == 0
            ? null
            : (nint)skeleton;
    }

    /// <summary>How many parts the skeleton has, the body being part 0.</summary>
    public static int Parts(nint skeleton) => ((RenderSkeleton*)skeleton)->PartialSkeletonCount;

    /// <summary>A part's animated skeleton, or null.</summary>
    private static hkaAnimatedSkeleton* Animated(nint skeleton, int part) =>
        ((RenderSkeleton*)skeleton)->PartialSkeletons[part].GetHavokAnimatedSkeleton(0);

    /// <summary>How many animations an animated skeleton has, 0 when it's null.</summary>
    private static int Count(hkaAnimatedSkeleton* animated) =>
        animated == null || animated->AnimationControls.Data == null ? 0 : animated->AnimationControls.Length;

    /// <summary>A part's animation that isn't on its way out, or null.</summary>
    private static nint? Control(hkaAnimatedSkeleton* animated, int index) =>
        index < Count(animated) ? Control(animated->AnimationControls[index].Value) : null;

    /// <summary><paramref name="control"/> when it has an animation and isn't on its way out, or null.</summary>
    public static nint? Control(hkaDefaultAnimationControl* control)
    {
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
