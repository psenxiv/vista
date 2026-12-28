using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Vista.Core.Display;
using Vista.Core.Editing;
using Vista.Core.Input;
using Vista.Core.Scenes;
using Vista.Core.Session;
using Vista.Core.Tracks;
using Vista.Plugin.Editor;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Widgets;
using Vista.Plugin.Ui.Windows;
using static Vista.Plugin.Ui.Widgets.Refusal;

namespace Vista.Plugin.Ui.Main;

/// <summary>The Vista window's menu bar: Scene, Edit, View, Preview, Monitor and Help.</summary>
internal sealed class MainMenu
{
    private readonly GameSession game;
    private readonly SessionState session;
    private readonly Configuration config;
    private readonly PendingEdit<float> fields;
    private readonly EditCommands commands;
    private readonly SceneFiles files;
    private readonly EditorLayer layer;
    private readonly TimingWindow timing;
    private readonly CameraWindow camera;
    private readonly SwitchboardWindow switchboard;
    private readonly GuideWindow guide;
    private readonly SetupWindow setup;
    private readonly FilePickerWindow picker;
    private readonly ShapeWindow shapes;
    private readonly PresetSave presetSave;
    private readonly MenuSave save;
    private readonly MonitorMenu monitor;
    private readonly NamePrompt namePrompt = new("scene");
    private readonly DeleteConfirm deleteConfirm = new("scene");

    public MainMenu(
        GameSession game,
        Configuration config,
        PendingEdit<float> fields,
        EditCommands commands,
        SceneFiles files,
        EditorLayer layer,
        TimingWindow timing,
        CameraWindow camera,
        SwitchboardWindow switchboard,
        GuideWindow guide,
        SetupWindow setup,
        FilePickerWindow picker,
        ShapeWindow shapes,
        PresetSave presetSave
    )
    {
        this.game = game;
        session = game.State;
        this.config = config;
        this.fields = fields;
        this.commands = commands;
        this.files = files;
        this.layer = layer;
        this.timing = timing;
        this.camera = camera;
        this.switchboard = switchboard;
        this.guide = guide;
        this.setup = setup;
        this.picker = picker;
        this.shapes = shapes;
        this.presetSave = presetSave;
        save = new MenuSave(config);
        monitor = new MonitorMenu(game, config, save);
    }

    /// <summary>Draws the menu bar; View's Hierarchy and Playlist items flip <paramref name="showHierarchy"/> and <paramref name="showPlaylist"/>.</summary>
    public void Draw(ref bool showHierarchy, ref bool showPlaylist)
    {
        using (var bar = ImRaii.MenuBar())
        {
            if (bar)
            {
                save.CatchUp();
                var editing = session.Mode == CameraMode.Editing;
#if DEBUG
                using (commands.SelfTestGuard())
#endif
                {
                    DrawScene(editing);
                    DrawEdit(editing);
                    DrawView(editing, ref showHierarchy, ref showPlaylist);
                    DrawPreview(editing);
                    monitor.Draw();
                    DrawHelp();
                }
#if DEBUG
                DrawDebug();
#endif
            }
        }

        // Drawn outside the menu bar's own popup scope, so opening one of these doesn't close with it.
        namePrompt.Draw();
        deleteConfirm.Draw();
        presetSave.Draw();
    }

    private void DrawScene(bool editing)
    {
        using var menu = ImRaii.Menu("Scene");
        if (!menu)
            return;
        var mode = session.Mode;
        if (
            Menu.Item(ScenePickerSource.OpenScene, SceneActions.Allowed(SceneAction.Open, targetsOpenScene: true, mode))
        )
            picker.Show(FilePickerKind.Scene);
        if (Menu.Item("New scene", SceneActions.Allowed(SceneAction.New, targetsOpenScene: true, mode)))
            namePrompt.Ask(
                "New scene",
                files.NewSuggestion(),
                text => (files.NameRefusal(text), null),
                name => Report(files.New(name))
            );
        if (Menu.Item("Rename scene", SceneActions.Allowed(SceneAction.Rename, targetsOpenScene: true, mode)))
            namePrompt.Ask(
                "Rename scene",
                files.CurrentName,
                text => (files.NameRefusal(text, renaming: files.CurrentName), null),
                name => Report(files.Rename(name))
            );
        if (Menu.Item("Duplicate scene", SceneActions.Allowed(SceneAction.Duplicate, targetsOpenScene: true, mode)))
            namePrompt.Ask(
                "Duplicate scene",
                files.CopySuggestion(),
                text => (files.NameRefusal(text), null),
                name => Report(files.Duplicate(name))
            );
        if (Menu.Item("Delete scene", SceneActions.Allowed(SceneAction.Delete, targetsOpenScene: true, mode)))
            deleteConfirm.Ask(files.CurrentName, undoable: false, () => Report(files.Delete()));
        ImGui.Separator();
        if (Menu.Item("Add preset", SceneActions.Allowed(SceneAction.AddPreset, targetsOpenScene: false, mode)))
            picker.Show(FilePickerKind.Preset);
        if (Menu.Item("Add shape", SceneActions.Allowed(SceneAction.AddShape, targetsOpenScene: false, mode)))
            shapes.Open();
        if (Menu.Item("Save as preset", editing && Presets.CanSave(session.Track)))
            presetSave.Ask(session.Track);
        if (Menu.Item("Open presets folder", files.Ready))
            files.OpenFolder(presets: true);
        ImGui.Separator();
        if (Menu.Item("Select scene anchor", editing && session.Scene.AnchorPlaced))
            Report(session.Selection.SelectSceneAnchor());
        DrawMoveAnchorToMe();
        ImGui.Separator();
        // A new folder loads a scene, which Live refuses.
        if (Menu.Item("Select save folder", mode != CameraMode.Live))
            Show(setup);
        if (Menu.Item("Open save folder", files.Ready))
            files.OpenFolder(presets: false);
    }

    /// <summary>Move anchor to me's submenu: the selected scene or track anchor to the camera, with its points or on its own.</summary>
    private void DrawMoveAnchorToMe()
    {
        using var menu = ImRaii.Menu("Move anchor to me", session.CanMoveAnchor);
        if (!menu)
            return;
        if (Menu.Item("With its points"))
            Report(game.MoveAnchorToCamera(carry: true));
        if (Menu.Item("Anchor only"))
            Report(game.MoveAnchorToCamera(carry: false));
    }

    private void DrawEdit(bool editing)
    {
        using var menu = ImRaii.Menu("Edit");
        if (!menu)
            return;
        if (Menu.Item("Undo", session.CanUndo, HotkeyTable.Undo.Hotkey.DisplayName))
            commands.Undo();
        if (Menu.Item("Redo", session.CanRedo, HotkeyTable.Redo.Hotkey.DisplayName))
            commands.Redo();

        ImGui.Separator();
        DrawAddPoint(editing);
        var points = session.Selection.Points;
        if (Menu.Item("Duplicate point", editing && points.Count > 0 && TrackEditing.CanDuplicate(session.Track)))
        {
            fields.Commit();
            Report(session.DuplicatePoints(points));
        }
        if (
            Menu.Item(
                "Delete selected points",
                editing && points.Count > 0,
                HotkeyTable.DeleteSelectedPoints.Hotkey.DisplayName
            )
        )
            commands.DeleteSelected();

        ImGui.Separator();
        if (Menu.Item("Level camera roll", editing, HotkeyTable.LevelRoll.Hotkey.DisplayName))
            game.LevelCameraRoll();
    }

    /// <summary>Add point's submenu: the camera's pose at the end, after the selected point, or in its place.</summary>
    private void DrawAddPoint(bool editing)
    {
        using var menu = ImRaii.Menu("Add point", editing);
        if (!menu)
            return;
        AddPointItems.Draw(game);
    }

    /// <summary>The Timeline window, once there is one.</summary>
    public Window? Timeline { get; set; }

    private void DrawView(bool editing, ref bool showHierarchy, ref bool showPlaylist)
    {
        using var menu = ImRaii.Menu("View");
        if (!menu)
            return;
        Menu.Check("Hierarchy", ref showHierarchy);
        Menu.Check("Playlist", ref showPlaylist);
        ImGui.Separator();
        WindowCheck("Timing", timing, enabled: true);
        WindowCheck("Camera", camera, editing);
        WindowCheck("Switchboard", switchboard, enabled: true);
        if (Timeline is { } timeline)
            WindowCheck("Timeline", timeline, enabled: true);

        ImGui.Separator();
        var names = config.ShowTrackNames;
        if (Menu.Check("Track names", ref names))
        {
            config.ShowTrackNames = names;
            config.Save();
        }
        var percent = TrackNameSize.Percent(config.TrackNameScale);
        var changed = Menu.Slider(
            "Track name size",
            ref percent,
            TrackNameSize.Percent(TrackNameSize.Min),
            TrackNameSize.Percent(TrackNameSize.Max),
            Units.PercentField
        );
        if (changed)
            config.TrackNameScale = TrackNameSize.FromPercent(percent);
        save.WhenLetGo(changed);
        var cameraPercent = CameraSize.Percent(config.CameraScale);
        changed = Menu.Slider(
            "Camera size",
            ref cameraPercent,
            CameraSize.Percent(CameraSize.Min),
            CameraSize.Percent(CameraSize.Max),
            Units.PercentField
        );
        if (changed)
            config.CameraScale = CameraSize.FromPercent(cameraPercent);
        save.WhenLetGo(changed);

        ImGui.Separator();
        var heat = layer.Heat;
        if (
            Menu.Check(
                "Colour path by turn speed",
                ref heat,
                session.OverlayShown,
                HotkeyTable.ColourByTurnSpeed.Hotkey.DisplayName
            )
        )
            layer.Heat = heat;

        ImGui.Separator();
        LiveUiMenu.Draw(game);
    }

    private void DrawPreview(bool editing)
    {
        using var menu = ImRaii.Menu("Preview");
        if (!menu)
            return;
        DrawTransport();
        ImGui.Separator();
        var transport = session.Transport;
        var ghost = transport.Ghost;
        if (Menu.Check("Ghost camera", ref ghost, editing))
            Report(transport.SetGhost(ghost));
        DrawPlaybackSpeed(transport, editing);
    }

    /// <summary>Play / Pause and Go to start.</summary>
    private void DrawTransport()
    {
        if (Menu.Item("Play / Pause", session.CanStart, HotkeyTable.Play.Hotkey.DisplayName))
            commands.TogglePlay();
        if (Menu.Item("Go to start", session.CanGoToStart, HotkeyTable.GoToStart.Hotkey.DisplayName))
            commands.GoToStart();
    }

    /// <summary>The Edit preview's speed: a drag moves in steps, a typed value is taken as it is.</summary>
    private static void DrawPlaybackSpeed(Transport transport, bool editing)
    {
        var rate = transport.PlaybackRate;
        if (
            !Menu.Slider(
                "Playback speed",
                ref rate,
                Transport.MinPlaybackRate,
                Transport.MaxPlaybackRate,
                "%.2fx",
                editing
            )
        )
            return;
        var dragged =
            ImGui.IsItemActive()
            && ImGui.IsMouseDown(ImGuiMouseButton.Left)
            && !ImGuiP.TempInputIsActive(ImGuiP.GetItemID());
        Report(transport.SetPlaybackRate(dragged ? Transport.SnapPlaybackRate(rate) : rate));
    }

    private void DrawHelp()
    {
        using var menu = ImRaii.Menu("Help");
        if (!menu)
            return;
        if (Menu.Item("User Guide"))
            Show(guide);
        if (Menu.Item("Hotkeys"))
            guide.Show(GuideWindow.HotkeysPage);
        if (Menu.Item(Feedback.Label))
            Feedback.Open();
    }

#if DEBUG
    /// <summary>The Self-test window, once there is one.</summary>
    public Window? SelfTest { get; set; }

    private void DrawDebug()
    {
        using var menu = ImRaii.Menu("Debug");
        if (!menu)
            return;
        if (Menu.Item("Run self-test", SelfTest is not null) && SelfTest is { } window)
            Show(window);
    }
#endif

    /// <summary>A ticked item that opens or closes <paramref name="window"/>.</summary>
    private static void WindowCheck(string label, Window window, bool enabled)
    {
        var open = window.IsOpen;
        if (Menu.Check(label, ref open, enabled))
            window.IsOpen = open;
    }

    /// <summary>Opens <paramref name="window"/> in front.</summary>
    private static void Show(Window window)
    {
        window.IsOpen = true;
        window.BringToFront();
    }
}
