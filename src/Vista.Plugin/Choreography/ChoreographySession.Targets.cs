using Vista.Core.Choreography;

namespace Vista.Plugin.Choreography;

/// <summary>Adding and setting actors' target flags, and naming targets.</summary>
internal sealed partial class ChoreographySession
{
    private const string CameraName = "Camera";

    /// <summary>Gives the selected actor <paramref name="target"/> from the playhead, selecting its flag.</summary>
    public void AddTarget(ActorTarget target) =>
        AddFlag(FlagLane.Target, (actor, time) => FlagEditing.AddTarget(actor, time, target));

    /// <summary>Gives a row's flag another target.</summary>
    public void SetTarget(int row, int flag, ActorTarget target) =>
        SetFlag(row, actor => FlagEditing.SetTarget(actor, flag, target));

    /// <summary>The name a target is shown by.</summary>
    public string TargetName(ActorTarget target) =>
        target switch
        {
            TargetCamera => CameraName,
            TargetRow { Row: var row } => Rows.Find(row) is null ? MissingName : NameOf(row),
            // A character who's a row's actor since is aimed at as that row.
            TargetCharacter { Who: var who } => Rows.RowOf(who)?.ShownName ?? who.Name,
            _ => NoneName,
        };
}
