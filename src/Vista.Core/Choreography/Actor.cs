using System.Numerics;

namespace Vista.Core.Choreography;

/// <summary>Where a character starts, in yalms and radians about Y (0 facing +Z, increasing towards +X, their left), and their actions.</summary>
public sealed record Actor(Vector3 Position, float Rotation, IReadOnlyList<ActorAction> Actions)
{
    /// <summary>True when the start is held at its height rather than stood on the ground under it.</summary>
    public bool Floats { get; init; }

    /// <summary>Who the actor looks at, changing at points in time.</summary>
    public ChangePoints<ActorTarget> Targets { get; init; } = ChangePoints<ActorTarget>.None;

    /// <summary>The actor's facial expression, changing at points in time.</summary>
    public ChangePoints<ActorExpression> Expressions { get; init; } = ChangePoints<ActorExpression>.None;

    /// <summary>Whether the actor is seated, and how, changing at points in time.</summary>
    public ChangePoints<ActorSitting> Sitting { get; init; } = ChangePoints<ActorSitting>.None;

    /// <summary>The name the user gave the actor in place of their default one, or null.</summary>
    public string? Label { get; init; }

    /// <summary>The mark a move goes to, counting the actor's from 1, or for an emote the last one before it.</summary>
    public int MarkOf(int action)
    {
        var mark = 0;
        for (var i = 0; i <= action; i++)
            mark += Actions[i] is MoveAction ? 1 : 0;
        return mark;
    }
}
