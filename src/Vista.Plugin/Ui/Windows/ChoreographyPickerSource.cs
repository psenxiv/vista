#if DEBUG
using Vista.Core.Choreography;
using Vista.Core.Session;
using Vista.Plugin.Choreography;

namespace Vista.Plugin.Ui.Windows;

/// <summary>The picker's choreographies in the open scene: select one, or make, rename, duplicate or delete one, while the actions can be edited.</summary>
internal sealed class ChoreographyPickerSource(SessionState session, ChoreographySession choreography) : IPickerSource
{
    /// <summary>The window title, and the tooltip of the strip that opens it.</summary>
    public const string OpenChoreography = "Open choreography";

    public string Title => OpenChoreography;

    public string PrimaryLabel => "Open";

    public string EmptyText => "No choreographies match.";

    public string Noun => "choreography";

    public bool ShowsTracks => false;

    public bool ShowsModified => false;

    public bool ReadEachFrame => true;

    public IReadOnlyList<PickerRow> Rows() =>
        [.. session.Scene.Choreographies.Select(c => new PickerRow(c.Id.ToString(), c.Name, null, null))];

    public bool IsCurrent(PickerRow row) => Id(row) == session.Scene.SelectedChoreographyId;

    public bool PrimaryAllowed(CameraMode mode) => choreography.CanEdit;

    public string? Primary(PickerRow row) => choreography.SelectChoreography(Id(row));

    public bool Creates => true;

    public bool NewAllowed(CameraMode mode) => choreography.CanEdit;

    public string NewSuggestion() => ChoreographyEditing.NewSuggestion(session.Scene);

    public string? NewRefusal(string text) => ChoreographyEditing.NameRefusal(session.Scene, text);

    public string? New(string name) => choreography.NewChoreography(name);

    public bool Renames => true;

    public bool RenameAllowed(PickerRow row, CameraMode mode) => choreography.CanEdit;

    public string? RenameRefusal(PickerRow row, string text) =>
        ChoreographyEditing.NameRefusal(session.Scene, text, renaming: Id(row));

    public string? Rename(PickerRow row, string name) => choreography.RenameChoreography(Id(row), name);

    public bool Duplicates => true;

    public bool DuplicateAllowed(PickerRow row, CameraMode mode) => choreography.CanEdit;

    public string CopySuggestion(PickerRow row) => ChoreographyEditing.CopySuggestion(session.Scene, Id(row));

    public string? DuplicateRefusal(string text) => ChoreographyEditing.NameRefusal(session.Scene, text);

    public string? Duplicate(PickerRow row, string name) => choreography.DuplicateChoreography(Id(row), name);

    public bool DeleteAllowed(PickerRow row, CameraMode mode) =>
        choreography.CanEdit && ChoreographyEditing.CanDelete(session.Scene);

    public bool DeleteUndoable => true;

    public string? Delete(PickerRow row) => choreography.DeleteChoreography(Id(row));

    public string? FolderTooltip => null;

    public void OpenFolder() => throw new NotSupportedException();

    /// <summary>The choreography id a row is keyed by.</summary>
    private static Guid Id(PickerRow row) => Guid.Parse(row.Key);
}
#endif
