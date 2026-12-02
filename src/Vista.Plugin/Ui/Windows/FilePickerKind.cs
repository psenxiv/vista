namespace Vista.Plugin.Ui.Windows;

/// <summary>What the picker lists and does: scenes to switch to, presets to add under the camera, playlists or choreographies to select.</summary>
internal enum FilePickerKind
{
    Scene,
    Preset,
    Playlist,
#if DEBUG
    Choreography,
#endif
}
