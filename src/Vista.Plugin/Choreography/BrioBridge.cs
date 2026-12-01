#if DEBUG
using System.Numerics;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Plugin.Ipc;

namespace Vista.Plugin.Choreography;

/// <summary>Brio's own call for moving an actor, which keeps its idea of where the actor is in step with ours.</summary>
internal sealed class BrioBridge
{
    private readonly ICallGateSubscriber<IGameObject, Vector3?, Quaternion?, Vector3?, bool, bool> move =
        Plugin.PluginInterface.GetIpcSubscriber<IGameObject, Vector3?, Quaternion?, Vector3?, bool, bool>(
            "Brio.SetModelTransform.V3"
        );

    private bool failed;

    /// <summary>Lets Brio be asked again after its call has failed.</summary>
    public void Retry() => failed = false;

    /// <summary>Has Brio put the model of the actor at <paramref name="index"/> there, keeping its scale. False when Brio isn't there or wouldn't.</summary>
    public bool Move(int index, Vector3 position, Quaternion rotation)
    {
        if (failed)
            return false;
        try
        {
            return move.HasFunction
                && Plugin.ObjectTable[index] is { } obj
                && move.InvokeFunc(obj, position, rotation, null, false);
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, "[actors] Brio's call failed");
            failed = true;
            return false;
        }
    }
}
#endif
