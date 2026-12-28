using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Game.Command;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Vista.Core.Editing;
using Vista.Core.Input;
using Vista.Core.Session;
using Vista.Plugin.Choreography;
using Vista.Plugin.Editor;
using Vista.Plugin.Game;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Main;
using Vista.Plugin.Ui.Widgets;
using Vista.Plugin.Ui.Windows;
#if DEBUG
using Vista.Plugin.SelfTest;
#endif

namespace Vista.Plugin;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/vista";

    /// <summary>The title of every notification Vista shows.</summary>
    internal const string NoticeTitle = "Vista";

    [PluginService]
    internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;

    [PluginService]
    internal static IPluginLog Log { get; private set; } = null!;

    [PluginService]
    internal static IFramework Framework { get; private set; } = null!;

    [PluginService]
    internal static ICommandManager CommandManager { get; private set; } = null!;

    [PluginService]
    internal static IGameInteropProvider Hooks { get; private set; } = null!;

    [PluginService]
    internal static IClientState ClientState { get; private set; } = null!;

    [PluginService]
    internal static IObjectTable ObjectTable { get; private set; } = null!;

    [PluginService]
    internal static IKeyState KeyState { get; private set; } = null!;

    [PluginService]
    internal static ICondition Condition { get; private set; } = null!;

    [PluginService]
    internal static ISigScanner SigScanner { get; private set; } = null!;

    [PluginService]
    internal static INotificationManager Notifications { get; private set; } = null!;

    [PluginService]
    internal static IDataManager Data { get; private set; } = null!;

    /// <summary>True while the game moves the player between areas.</summary>
    internal static bool BetweenAreas =>
        Condition[ConditionFlag.BetweenAreas] || Condition[ConditionFlag.BetweenAreas51];

    /// <summary>This build's version.</summary>
    internal static string Build => typeof(Plugin).Assembly.GetName().Version?.ToString() ?? "unknown";

    internal static CameraController Camera { get; private set; } = null!;
    internal static InputBlocker Input { get; private set; } = null!;
    internal static MovementLock Movement { get; private set; } = null!;

    private readonly GameSession game;
    private readonly Faults faults;
    private readonly SceneFiles sceneFiles;
    private readonly PendingEdit<float> fields;
    private readonly EditCommands commands;
    private readonly EditorKeys editorKeys = new();
    private readonly PointGizmo pointGizmo = new();
    private readonly EditorLayer editorLayer;
    private readonly GuideOverlay guides;
    private readonly SlateOverlay slate;

    private readonly WindowSystem windows = new("Vista");
    private readonly SetupWindow setupWindow;
    private readonly TrackEditorWindow trackEditor;
    private readonly PointWindow pointWindow;
    private readonly TimingWindow timingWindow;
    private readonly CameraWindow cameraWindow;
    private readonly SwitchboardWindow switchboardWindow;
    private readonly GuideWindow guideWindow;
    private readonly WatchTargetWindow watchTargetWindow;
    private readonly FollowTargetWindow followTargetWindow;
    private readonly FilePickerWindow filePickerWindow;
    private readonly ShapeWindow shapeWindow;
    private readonly ChoreographySession choreography;
    private readonly ChoreographyLayer choreographyLayer;
    private readonly TimelineWindow timelineWindow;
#if DEBUG
    private readonly SelfTestRunner selfTest;
#endif

    private static readonly VirtualKey EscapeKey = HotkeyKeys.Virtual(HotkeyTable.RestoreGameUi.Hotkey.Key);

    private readonly WheelSteps wheel = new();
    private readonly PressEdge escapeEdge = new();

    // True when the last frame drawn had a text field or a popup open, whose Escape is its own.
    private bool escapeIsUis;
    private bool cameraHookChecked;
    private static bool blockEscape;

    public Plugin()
    {
        var config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        Movement = new MovementLock();
        game = new GameSession(config, Movement);
        faults = new Faults(() => game.State.Mode);
        Input = new InputBlocker(() => game.LocksInput, () => blockEscape, faults);
        sceneFiles = new SceneFiles(config, game);
        fields = new PendingEdit<float>(() => game.State.Mode == CameraMode.Editing);
        commands = new EditCommands(game, fields);
        editorLayer = new EditorLayer(game, config, pointGizmo);
        guides = new GuideOverlay(config);
        slate = new SlateOverlay(game.State.Slate, config, PluginInterface.UiBuilder.FontAtlas);

        setupWindow = new SetupWindow(sceneFiles, OpenTrackEditor);
        pointWindow = new PointWindow(game, commands, pointGizmo);
        timingWindow = new TimingWindow(game);
        cameraWindow = new CameraWindow(game);
        switchboardWindow = new SwitchboardWindow(game, fields, PluginInterface.UiBuilder.FontAtlas);
        guideWindow = new GuideWindow(PluginInterface.UiBuilder.FontAtlas);
        watchTargetWindow = new WatchTargetWindow(game.State, game.Characters);
        followTargetWindow = new FollowTargetWindow(game.State, game.Characters);
        filePickerWindow = new FilePickerWindow(game, sceneFiles);
        shapeWindow = new ShapeWindow(game, editorLayer);
        trackEditor = new TrackEditorWindow(
            game,
            config,
            fields,
            timingWindow,
            cameraWindow,
            switchboardWindow,
            guideWindow,
            watchTargetWindow,
            followTargetWindow,
            sceneFiles,
            setupWindow,
            filePickerWindow,
            shapeWindow,
            editorLayer
        );

        windows.AddWindow(trackEditor);
        windows.AddWindow(pointWindow);
        windows.AddWindow(timingWindow);
        windows.AddWindow(cameraWindow);
        windows.AddWindow(switchboardWindow);
        windows.AddWindow(guideWindow);
        windows.AddWindow(watchTargetWindow);
        windows.AddWindow(followTargetWindow);
        windows.AddWindow(filePickerWindow);
        windows.AddWindow(shapeWindow);
        windows.AddWindow(new WelcomeWindow(config, OpenTrackEditor));
        windows.AddWindow(setupWindow);

        choreography = new ChoreographySession(game, faults, config);
        filePickerWindow.AddChoreographies(new ChoreographyPickerSource(game.State, choreography));
        timelineWindow = new TimelineWindow(game, config, choreography, pointGizmo, filePickerWindow, guideWindow);
        choreographyLayer = new ChoreographyLayer(game, choreography, pointGizmo);
        editorLayer.Actors = choreographyLayer;
        windows.AddWindow(timelineWindow);
        trackEditor.Timeline = timelineWindow;
        game.FrameMoved = choreography.MoveOn;

        sceneFiles.SetupNeeded += (_, _) => setupWindow.IsOpen = true;
        if (sceneFiles.Lost)
            setupWindow.IsOpen = true;

        Camera = new CameraController(() => game.Frame(FrameTime.Seconds), faults);
        CheckTouchPointsAtLoad();
        CheckCameraHook();
#if DEBUG
        selfTest = new SelfTestRunner(
            game,
            () => [.. LoadTouchPoints(), (CameraController.Name, Camera.Hooked == true)],
            choreography,
            new SelfTestStage(game, sceneFiles, choreography, timelineWindow),
            new TimelineChecks(game, choreography, timelineWindow)
        );
        setupWindow.SelfTestRunning = () => game.SelfTestRunning;
        var selfTestWindow = new SelfTestWindow(selfTest);
        windows.AddWindow(selfTestWindow);
        trackEditor.SelfTest = selfTestWindow;
#endif

        PluginInterface.UiBuilder.DisableGposeUiHide = true;
        PluginInterface.UiBuilder.Draw += OnDraw;
        PluginInterface.UiBuilder.OpenMainUi += OpenTrackEditor;
        Framework.Update += OnFrameworkUpdate;
        ClientState.Logout += OnLogout;
        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand) { HelpMessage = "/vista opens the editor" });

        Log.Information("Vista loaded. Build {Build}.", Build);
    }

    private void OnCommand(string command, string args) => faults.Guard("the /vista command", () => RunCommand(args));

    private void RunCommand(string args)
    {
        var verb = args.Trim().Split(' ', 2)[0].ToLowerInvariant();
        switch (verb)
        {
            case "":
                OpenTrackEditor();
                break;
            case "release":
#if DEBUG
                if (selfTest.Refuses())
                    break;
#endif
                game.Release("command");
                break;
            case "timeline":
#if DEBUG
                if (selfTest.Refuses())
                    break;
#endif
                timelineWindow.Toggle();
                break;
            default:
                Log.Information("unknown verb '{Verb}'.", verb);
                break;
        }
    }

    /// <summary>The safety steps first, each on its own, so a fault in one never skips another; then everything else.</summary>
    private void OnFrameworkUpdate(IFramework framework)
    {
        faults.Guard("stopping after a fault", StopAfterFaults);
        faults.Guard("releasing on an area transition", ReleaseBetweenAreas);
#if DEBUG
        // Before anything of the Timeline's writes to an actor, so that what's read is what the game made of the last frame.
        faults.Guard("the self-test's reading", selfTest.Read);
#endif
        faults.Guard("letting go of the actors", choreography.Watch);
        faults.Guard("syncing the input hooks", Input.SyncHookState);
        faults.Guard("watching the movement counter", NoticeCounterCleared);
        faults.Guard("the framework update", UpdateFeatures);
#if DEBUG
        faults.Guard("the self-test", selfTest.Tick);
#endif
    }

    /// <summary>Releases the camera and stops Vista for every fault waiting, telling the player the first time Vista stops.</summary>
    private void StopAfterFaults()
    {
        while (faults.TryTake(out var fault))
        {
            Faults.Attempt("letting go of the actors", () => choreography.LetGo(SessionState.FaultReason(fault.Where)));
#if DEBUG
            Faults.Attempt(
                "letting go of the self-test's actor",
                () => selfTest.LetGo(SessionState.FaultReason(fault.Where))
            );
#endif
            game.Release(SessionState.FaultReason(fault.Where));
            if (game.State.ReportFault(fault.Where))
                AnnounceStop(fault.Notifies);
        }
    }

    /// <summary>The touch points checked at load, each with whether it resolved and installed.</summary>
    private static (string Name, bool Passed)[] LoadTouchPoints() =>
        [
            ("input query hooks", Input.QueriesHooked),
            ("mouse wheel hook", Input.WheelHooked),
            ("movement lock", Movement.Available),
        ];

    /// <summary>Logs each touch point checked at load, and stops Vista if any failed.</summary>
    private void CheckTouchPointsAtLoad()
    {
        var checks = LoadTouchPoints();
        Log.Information(
            "touch points: {Results}",
            string.Join(", ", checks.Select(c => $"{c.Name} {Result(c.Passed)}"))
        );
        foreach (var (name, passed) in checks)
            CheckTouchPoint(name, passed);
    }

    /// <summary>Once the camera hook has been tried, logs whether it installed, and stops Vista if not.</summary>
    private void CheckCameraHook()
    {
        if (cameraHookChecked || Camera.Hooked is not { } hooked)
            return;
        cameraHookChecked = true;
        Log.Information("touch points: {Name:l} {Result}", CameraController.Name, Result(hooked));
        CheckTouchPoint(CameraController.Name, hooked);
    }

    private static string Result(bool passed) => passed ? "ok" : "unavailable";

    /// <summary>Reports a touch point's check to the session, releasing and telling the player if it stops Vista.</summary>
    private void CheckTouchPoint(string name, bool passed)
    {
        if (!game.State.ReportTouchPoint(name, passed))
            return;
        game.Release($"{name} unavailable");
        AnnounceStop(notify: true);
    }

    /// <summary>Logs why Vista stopped and, unless Dalamud already tells the player, shows the stop message.</summary>
    private void AnnounceStop(bool notify)
    {
        Log.Error("stopped: {Reason}", game.State.StopReason ?? "unknown");
        if (!notify)
            return;
        Notifications.AddNotification(
            new Notification
            {
                Title = NoticeTitle,
                Content = SessionState.StopMessage,
                Type = NotificationType.Error,
            }
        );
#if DEBUG
        selfTest.NoteStopNotified();
#endif
    }

    /// <summary>Covers every transition: a teleport, an aethernet hop, a cutscene, a duty starting.</summary>
    private void ReleaseBetweenAreas()
    {
        if (game.OwnsCamera && BetweenAreas)
            game.Release("area transition");
    }

    /// <summary>Stops tracking our movement hold once someone else reset the shared counter, but keeps flying.</summary>
    private void NoticeCounterCleared()
    {
        if (game.OwnsCamera && Movement.Held && Movement.Count == 0)
            Movement.Forget();
    }

    private void UpdateFeatures()
    {
        Camera.TryInstallHook();
        CheckCameraHook();
        sceneFiles.Tick();
        editorKeys.Update(game, commands, pointGizmo, editorLayer);
        faults.Guard("placing the actors", choreography.Place);
        game.RefreshCharacters();
        if (game.State.Slate.TakeCue() is { } cue)
            Faults.Attempt("playing a slate chime", () => Chimes.Play(cue));

        // Escape while live brings back a UI we hid, so nobody needs a Toggle UI key bound.
        // The game's own Escape handling is held off while we hide its UI or a prompt is open, and
        // until that Escape is released, so it does not also open the system menu.
        // Read physically too, since a text field keeps the press from KeyState but not a held key's repeats.
        var escape = PhysicalKeys.IsDown(EscapeKey) || KeyState[EscapeKey];
        var restore =
            HotkeyResolver.Resolve(
                HotkeyTable.RestoreGameUi.Hotkey.Key,
                HotkeyKeys.HeldModifiers(),
                HotkeyContext.Of(game.State) with
                {
                    PromptOpen = PromptDialog.IsOpen,
                }
            )
                is { Entry: var entry, Acts: true }
            && entry == HotkeyTable.RestoreGameUi;
#if DEBUG
        restore &= !game.SelfTestRunning;
#endif
        GameUi.NoticeShown();
        if (escapeEdge.Read(escape, listening: !escapeIsUis) && restore)
            GameUi.Restore();
        escapeIsUis = false;
        blockEscape = GameUi.HiddenByUs || PromptDialog.IsOpen || (blockEscape && escape);
        // Dalamud stops drawing a plugin while the game UI is hidden unless the plugin says otherwise.
        PluginInterface.UiBuilder.DisableUserUiHide = game.KeepsDrawing;
    }

    /// <summary>Opens the Vista window, or Setup in its place while there is no save folder.</summary>
    private void OpenTrackEditor()
    {
        if (sceneFiles.Ready)
            trackEditor.IsOpen = true;
        else
            setupWindow.IsOpen = true;
    }

    /// <summary>Draws, recording a fault and passing it on so Dalamud still shows its own error window.</summary>
    private void OnDraw()
    {
        try
        {
            Draw();
        }
        catch (Exception ex)
        {
            faults.Record("drawing", ex, notifies: false);
            throw;
        }
    }

    /// <summary>Draws Vista's windows unless they're hidden, then the slate over them.</summary>
    private void Draw()
    {
        if (game.DrawsWindows)
            DrawWindows();
        else
            // A scrub bar that has stopped drawing can't end its own scrub, which would cancel each count-in.
            game.State.LivePlaylist?.EndScrub();
        slate.Draw();
    }

    /// <summary>Steps fly speed with the scroll wheel while editing, then draws the track drawings, the guides and the windows.</summary>
    private void DrawWindows()
    {
        var io = ImGui.GetIO();
        escapeIsUis = io.WantTextInput || ImGui.IsPopupOpen(string.Empty, ImGuiPopupFlags.AnyPopup);
        if (game.State.Mode == CameraMode.Editing && !io.WantCaptureMouse)
        {
            var steps = wheel.Take(io.MouseWheel);
            if (steps != 0)
            {
                game.State.Transport.StopPreview();
                game.Speed.Step(steps);
            }
        }
        else
        {
            wheel.Reset();
        }

        editorLayer.Draw();
        if (game.State.GuidesShown)
            guides.Draw();
        windows.Draw();
    }

    private void OnLogout(int type, int code) => faults.Guard("logout", () => game.Release("logout"));

    public void Dispose()
    {
        Faults.Attempt(
            "unsubscribing",
            () =>
            {
                PluginInterface.UiBuilder.Draw -= OnDraw;
                PluginInterface.UiBuilder.OpenMainUi -= OpenTrackEditor;
                Framework.Update -= OnFrameworkUpdate;
                ClientState.Logout -= OnLogout;
            }
        );
#if DEBUG
        Faults.Attempt("ending the self-test", () => selfTest?.Unload());
#endif
        Faults.Attempt("letting go of the actors", () => choreography?.Unload());
        Faults.Attempt("closing the windows", windows.RemoveAllWindows);
        Faults.Attempt("disposing the User Guide", guideWindow.Dispose);
        Faults.Attempt("disposing the Switchboard", switchboardWindow.Dispose);
        Faults.Attempt("disposing the slate", slate.Dispose);
        Faults.Attempt("releasing", () => game?.Release("plugin unload"));
        Faults.Attempt("saving", () => sceneFiles?.SaveBeforeUnload());
        Faults.Attempt("disposing the movement lock", () => Movement?.Dispose());
        Faults.Attempt("disposing the input hooks", () => Input?.Dispose());
        Faults.Attempt("disposing the camera hook", () => Camera?.Dispose());
        Faults.Attempt("removing the command", () => CommandManager.RemoveHandler(CommandName));
        Log.Information("Vista unloaded.");
    }
}
