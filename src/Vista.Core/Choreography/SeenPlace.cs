using System.Numerics;
using Vista.Core.Camera;

namespace Vista.Core.Choreography;

/// <summary>Where an actor is seen to stand and which way they face, when another plugin may have moved or turned only their model.</summary>
public static class SeenPlace
{
    /// <summary>How far, in yalms, the actor or its model can be from where it was just put before something else is holding it there.</summary>
    public const float Held = 0.05f;

    /// <summary>How far, in radians, a model faces from its actor when another plugin has turned it.</summary>
    private const float Turned = 0.02f;

    /// <summary>The actor's place and rotation, or the model's place or facing where that's apart from the actor's.</summary>
    public static (Vector3 Position, float Rotation) Of(
        Vector3 actor,
        float actorRotation,
        Vector3 model,
        float modelFacing
    )
    {
        var turned = MathF.Abs(Angles.Delta(modelFacing, actorRotation)) > Turned;
        return (Apart(model, actor) ? model : actor, turned ? modelFacing : actorRotation);
    }

    /// <summary>True when two places are further apart on the level than moving the actor leaves them.</summary>
    public static bool Apart(Vector3 a, Vector3 b) => CameraRotation.Sideways(a - b) > Held;
}
