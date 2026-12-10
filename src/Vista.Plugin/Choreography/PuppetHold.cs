namespace Vista.Plugin.Choreography;

/// <summary>Everything about holding one actor, made when it's taken and dropped when it's let go or forgotten.</summary>
internal sealed class PuppetHold
{
    public PuppetHold(GposeCharacter target, ActorMemory memory, BrioBridge brio)
    {
        Target = target;
        Memory = memory;
        Observer = new ActorObserver(target.Index);
        Place = new PuppetPlace(target, Observer, brio);
        Gaze = new PuppetGaze(target);
        Body = new PuppetBody(target, Observer);
    }

    /// <summary>The actor held.</summary>
    public GposeCharacter Target { get; }

    /// <summary>How the actor was before the first write.</summary>
    public ActorMemory Memory { get; }

    /// <summary>Why letting go waits, while it does.</summary>
    public string? Leaving { get; set; }

    /// <summary>Why the actor wasn't written to this frame, or null.</summary>
    public ActorRefusal? Refusal { get; set; }

    /// <summary>What the game made of what was written.</summary>
    public ActorObserver Observer { get; }

    /// <summary>Where the actor stands.</summary>
    public PuppetPlace Place { get; }

    /// <summary>Where the actor looks.</summary>
    public PuppetGaze Gaze { get; }

    /// <summary>The actor's expression.</summary>
    public PuppetFace Face { get; } = new();

    /// <summary>The actor's body animation.</summary>
    public PuppetBody Body { get; }
}
