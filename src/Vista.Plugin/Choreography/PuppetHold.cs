using System.Numerics;
using Vista.Core.Choreography;

namespace Vista.Plugin.Choreography;

/// <summary>Everything about holding one actor, made when it's taken and dropped when it's let go or forgotten.</summary>
internal sealed class PuppetHold(GposeCharacter target, ActorMemory memory)
{
    /// <summary>The actor held.</summary>
    public GposeCharacter Target { get; } = target;

    /// <summary>How the actor was before the first write.</summary>
    public ActorMemory Memory { get; set; } = memory;

    /// <summary>Why letting go waits, while it does.</summary>
    public string? Leaving { get; set; }

    /// <summary>Why the actor wasn't written to this frame, or null.</summary>
    public ActorRefusal? Refusal { get; set; }

    /// <summary>What the game made of what was written.</summary>
    public ActorObserver Observer { get; } = new(target.Index);

    public LengthReading Reading { get; } = new();

    // The body's animations when one was last started, by Vista or by the game going on to an emote's loop, which it shows for a frame or more until the new one loads.
    public (HashSet<nint> Controls, long At)? Outgoing { get; set; }

    // The body's animation read and moved, and whether it's known to be the one started last rather than the first found.
    public nint? Body { get; set; }
    public bool Trusted { get; set; }

    // The timeline slot 0 played when last looked at, and the body's animations then.
    public ushort LastPlaying { get; set; }
    public HashSet<nint> Seen { get; } = [];

    // The body's animations when it was last held still, which are frozen as it plays on, and whether one the game froze while it played was logged.
    public HashSet<nint> HeldStill { get; } = [];
    public bool FrozenLogged { get; set; }

    // The body's animations seen stopped last frame while playing, which are frozen if they still are.
    public HashSet<nint> Stopped { get; } = [];
    public bool Overridden { get; set; }
    public bool ThroughBrio { get; set; }
    public AnimationKey? Shown { get; set; }
    public int? ShownAction { get; set; }

    // When an emote played once that the game ended is started again.
    public EndReplay Replay { get; } = new();

    // True while the head and eyes are pointed at a point.
    public bool LookingAtPoint { get; set; }

    // True once the targets or look-at have been written since the last put-back.
    public bool Gazing { get; set; }

    // Whether the emote started last plays its aimed version.
    public bool AimedPlayed { get; set; }

    // True once the emote started last was moved on from its opening, which is done once a start so the game and Vista don't switch it back and forth.
    public bool OpeningSkipped { get; set; }

    // True while an expression is shown, from its first frame until the face is handed back.
    public bool FaceShown { get; set; }

    // True when the next expression wanted is played afresh: on taking hold, and once one has been faded, since the facial slot still names it.
    public bool FaceFaded { get; set; } = true;

    // Where the ground was last looked for, and what was found.
    public (Vector3 At, float? Height)? Ground { get; set; }
}
