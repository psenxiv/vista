#if DEBUG
using Dalamud.Game.ClientState.Objects.Enums;
using Vista.Core.Choreography;

namespace Vista.Plugin.Choreography;

/// <summary>One row's actor, as one character has it: what tells them, where they're found in this GPose, what holds them, and how long their emotes take.</summary>
internal sealed class RowActor
{
    private readonly ActorCharacter who;

    /// <summary>The actor of row <paramref name="row"/> given to <paramref name="who"/>, who hasn't been found yet.</summary>
    public RowActor(int row, int casting, ActorCharacter who)
    {
        (Row, Casting) = (row, casting);
        this.who = who;
        Name = who.Name.Length > 0 ? who.Name : $"Character {who.Index}";
        LastIndex = who.Index;
    }

    /// <summary>The id of the row.</summary>
    public int Row { get; }

    /// <summary>The row's <see cref="ActorRow.Casting"/> that gave it to them.</summary>
    public int Casting { get; }

    /// <summary>The name shown for them.</summary>
    public string Name { get; }

    /// <summary>The territory their actions were made in.</summary>
    public uint Territory => who.Territory;

    /// <summary>Who they are in this GPose, or null while they haven't been found in it.</summary>
    public GposeCharacter? Target { get; private set; }

    /// <summary>The table index they were last found at.</summary>
    public int LastIndex { get; private set; }

    /// <summary>What holds them.</summary>
    public ActorPuppet Puppet { get; } = new();

    /// <summary>How long their emotes take, from their first action on.</summary>
    public EmoteLengths? Lengths { get; set; }

    /// <summary>True while they're to be taken hold of as soon as they can be.</summary>
    public bool Asked { get; set; }

    /// <summary>When taking hold of them is next tried, once it couldn't be, as <see cref="Environment.TickCount64"/> counts.</summary>
    public long TriesAt { get; set; }

    /// <summary>True once their row has had actions, so that undoing can bring them back.</summary>
    public bool MayReturn { get; set; }

    /// <summary>True while their row is gone, or another character's.</summary>
    public bool Leaving { get; set; }

    /// <summary>True once another choreography or scene without them took the rows, so that no row is theirs again.</summary>
    public bool Dropped { get; set; }

    /// <summary>True once a fault with them was recorded.</summary>
    public bool Faulted { get; set; }

    /// <summary>Why they weren't taken hold of when that was last tried, or null.</summary>
    public ActorRefusal? Refusal { get; private set; }

    /// <summary>True in the territory their actions were made in.</summary>
    public bool Here => Plugin.ClientState.TerritoryType == Territory;

    /// <summary>True while they're in GPose, in the territory their actions were made in, whether or not they can be written to.</summary>
    public unsafe bool Present =>
        Here
        && Target is { } target
        && (GposeCharacters.TryFind(target, out _, out var refused, anyMode: true) || !refused.Gone);

    /// <summary>Why they aren't written to, or null when nothing's wrong.</summary>
    public unsafe string? Problem =>
        !Here ? ActorProblem.AnotherArea
        : Target is not { } target ? ActorProblem.Missing
        : GposeCharacters.TryFind(target, out _, out var refused)
            ? Puppet.Problem ?? (Refusal is { Waits: true } waits ? waits.Problem : null)
        : refused.Problem;

    /// <summary>True when they aren't in this GPose.</summary>
    public bool IsMissing => Here && !Present;

    /// <summary>True when <paramref name="actor"/> has their name, world and kind.</summary>
    public bool Resembles(GposeCharacter actor) =>
        actor.Name == who.Name && actor.WorldId == who.World && KindOf(actor) == who.Kind;

    /// <summary>True when <paramref name="character"/> is them: the same name, world, kind and territory.</summary>
    public bool Is(ActorCharacter character) =>
        character.Name == who.Name
        && character.World == who.World
        && character.Kind == who.Kind
        && character.Territory == who.Territory;

    /// <summary>Who <paramref name="actor"/> is, in the territory the player is in, with their race not known.</summary>
    public static ActorCharacter WhoIs(GposeCharacter actor) =>
        new(actor.Name, actor.WorldId, KindOf(actor), 0, actor.Index, Plugin.ClientState.TerritoryType);

    /// <summary>Takes <paramref name="actor"/> to be them until GPose ends.</summary>
    public void Bind(GposeCharacter actor)
    {
        Target = actor;
        LastIndex = actor.Index;
        Refusal = null;
    }

    /// <summary>Forgets who they are and how they were, once GPose and its copies are gone.</summary>
    public void Unbind(string reason)
    {
        Target = null;
        Asked = false;
        Refusal = null;
        Puppet.Forget(reason);
    }

    /// <summary>Forgets that they waited for someone to be put back, once that's done. Anything else that refuses them is read again each time.</summary>
    public void PutBackDone()
    {
        if (Refusal is { Waits: true })
            Refusal = null;
    }

    /// <summary>Keeps why they weren't taken hold of, logging it as it changes.</summary>
    public void Refuse(ActorRefusal? why)
    {
        if (why is { } now && why != Refusal)
            Plugin.Log.Information("[actors] didn't take hold of index {Index}: {Why:l}", LastIndex, now.Why);
        Refusal = why;
    }

    private static CharacterKind KindOf(GposeCharacter actor) =>
        actor.Kind switch
        {
            ObjectKind.Pc => CharacterKind.Player,
            ObjectKind.BattleNpc => CharacterKind.BattleNpc,
            _ => CharacterKind.EventNpc,
        };

    /// <summary>Why they must be let go of whatever the rest of the choreography does, or null.</summary>
    public string? LetGoReason() =>
        Leaving ? "their row is gone or another's"
        : !Here ? "the territory changed"
        : Puppet is { Busy: true, Holds: false } ? "let go of earlier"
        : null;
}
#endif
