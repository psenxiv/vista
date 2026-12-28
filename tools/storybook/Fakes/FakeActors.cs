using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using Vista.Core.Choreography;

namespace Vista.Plugin.Choreography;

/// <summary>Made-up characters in the place of GPose's.</summary>
internal static unsafe class GposeCharacters
{
    /// <summary>The entity id of no target, as the game's.</summary>
    public const uint NoEntity = 0xE0000000;

    /// <summary>Everyone there is.</summary>
    public static readonly List<GposeCharacter> Everyone = [];

    /// <summary>Where each stands and which way they face, by table index.</summary>
    public static readonly Dictionary<int, (Vector3 At, float Facing)> Places = [];

    public static bool Allowed(CharacterModes mode) => true;

    public static void List(List<SeenCharacter> into)
    {
        into.Clear();
        if (Plugin.ClientState.IsGPosing)
            into.AddRange(Everyone.Select(who => new SeenCharacter(who, true, Places[who.Index].At)));
    }

    public static (Vector3 Position, float Rotation)? Where(GposeCharacter target, out ActorRefusal? refusal)
    {
        refusal = null;
        return Places[target.Index];
    }

    public static bool IsHuman(GposeCharacter actor) => Everyone.Contains(actor);

    public static bool TryFind(
        GposeCharacter actor,
        out Character* character,
        out ActorRefusal refusal,
        bool anyMode = false
    )
    {
        character = null;
        refusal = default;
        // Someone who's there has nothing to point at, and nothing wrong with them.
        if (!Plugin.ClientState.IsGPosing || !Everyone.Contains(actor))
            refusal = new ActorRefusal(ActorProblem.Missing, "they've gone", Gone: true);
        return false;
    }
}

/// <summary>Puts a made-up character where it's told, and lets go of it.</summary>
internal sealed class ActorPuppet
{
    private (Vector3 At, float Facing) before;

    public GposeCharacter? Target { get; private set; }

    public bool Busy => Target is not null;

    public bool Holds => Busy;

    public string? Problem => null;

    public EmoteMeasure? Measured => null;

    public ActorRefusal? Take(GposeCharacter target)
    {
        Target = target;
        before = GposeCharacters.Places[target.Index];
        return null;
    }

    public void Place(
        ActorDirection direction,
        GazeOrder? gaze,
        GameExpression? face,
        ulong? aimAt,
        bool still,
        bool dragging,
        bool restart
    )
    {
        if (Target is { } target)
            GposeCharacters.Places[target.Index] = (direction.Moment.Position, direction.Moment.Rotation);
    }

    public void LetGo(string reason)
    {
        if (Target is { } target)
            GposeCharacters.Places[target.Index] = before;
        Target = null;
    }

    public void Forget(string reason) => Target = null;
}
