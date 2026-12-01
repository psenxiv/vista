#if DEBUG
namespace Vista.Plugin.Blocking;

/// <summary>One row's actor: what tells them, where they're found in this GPose, what holds them, and how long their emotes take.</summary>
internal sealed class BlockingActor
{
    private const string Missing = "missing";

    private readonly GposeActor known;

    /// <summary>The actor of row <paramref name="row"/>, who is <paramref name="actor"/>, in the territory the player is in.</summary>
    public BlockingActor(int row, GposeActor actor)
    {
        Row = row;
        known = actor;
        Name = actor.Name.Length > 0 ? actor.Name : $"Actor {actor.Index}";
        Territory = Plugin.ClientState.TerritoryType;
        Bind(actor);
    }

    /// <summary>The id of the row.</summary>
    public int Row { get; }

    /// <summary>The name shown for them.</summary>
    public string Name { get; }

    /// <summary>The territory their orders were made in.</summary>
    public uint Territory { get; }

    /// <summary>Who they are in this GPose, or null while they haven't been found in it.</summary>
    public GposeActor? Target { get; private set; }

    /// <summary>The table index they were last found at.</summary>
    public int LastIndex { get; private set; }

    /// <summary>What holds them.</summary>
    public ActorPuppet Puppet { get; } = new();

    /// <summary>How long their emotes take, from their first order on.</summary>
    public EmoteLengths? Lengths { get; set; }

    /// <summary>True when they're to be taken hold of at the next chance.</summary>
    public bool Asked { get; set; }

    /// <summary>True once their row is gone, until they've been let go of.</summary>
    public bool Leaving { get; set; }

    /// <summary>True once a fault with them was recorded.</summary>
    public bool Faulted { get; set; }

    /// <summary>Why they weren't taken hold of when that was last tried, or null.</summary>
    public string? Refusal { get; private set; }

    /// <summary>True in the territory their orders were made in.</summary>
    public bool Here => Plugin.ClientState.TerritoryType == Territory;

    /// <summary>True while they're in GPose, in the territory their orders were made in, whether or not they can be written to.</summary>
    public unsafe bool Present =>
        Here
        && Target is { } target
        && (GposeActors.TryFind(target, out _, out var refused, anyMode: true) || !refused.Gone);

    /// <summary>Why they aren't written to, or null when nothing's wrong.</summary>
    public unsafe string? Problem =>
        !Here || Target is not { } target ? Missing
        : GposeActors.TryFind(target, out _, out var refused) ? Puppet.Refusal ?? Refusal
        : refused.Gone ? Missing
        : refused.Why;

    /// <summary>True when <paramref name="actor"/> has their name, world and kind.</summary>
    public bool Resembles(GposeActor actor) =>
        actor.Name == known.Name && actor.WorldId == known.WorldId && actor.Kind == known.Kind;

    /// <summary>Takes <paramref name="actor"/> to be them until GPose ends.</summary>
    public void Bind(GposeActor actor)
    {
        Target = actor;
        LastIndex = actor.Index;
    }

    /// <summary>Forgets who they are and how they were, once GPose and its copies are gone.</summary>
    public void Unbind(string reason)
    {
        Target = null;
        Asked = false;
        Refusal = null;
        Puppet.Forget(reason);
    }

    /// <summary>Keeps why they weren't taken hold of, logging it as it changes.</summary>
    public void Refuse(string? why)
    {
        if (why is not null && why != Refusal)
            Plugin.Log.Information("[blocking] didn't take hold of index {Index}: {Why:l}", LastIndex, why);
        Refusal = why;
    }

    /// <summary>Why they must be let go of whatever the rest of blocking does, or null.</summary>
    public string? LetGoReason() =>
        Leaving ? "their row is gone"
        : !Here ? "the territory changed"
        : Puppet is { Busy: true, Holds: false } ? "let go of earlier"
        : null;
}
#endif
