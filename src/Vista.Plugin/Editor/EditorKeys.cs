using Dalamud.Game.ClientState.Keys;
using Vista.Core.Input;
using Vista.Plugin.Game;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Main;
using Vista.Plugin.Ui.Widgets;
using static Vista.Plugin.Ui.Widgets.Refusal;

namespace Vista.Plugin.Editor;

/// <summary>Vista's once-per-press keys, read from physical key state, acted on and hidden from the game as Core resolves them.</summary>
internal sealed class EditorKeys
{
    private readonly record struct WatchedKey(Key Key, VirtualKey Virtual);

    private static readonly WatchedKey[] Watched = HotkeyResolver
        .Presses.Where(entry => entry != HotkeyTable.RestoreGameUi)
        .SelectMany(entry =>
            entry.Hotkey.Alternate is { } alternate ? new[] { entry.Hotkey.Key, alternate } : new[] { entry.Hotkey.Key }
        )
        .Distinct()
        .Select(key => new WatchedKey(key, HotkeyKeys.Virtual(key)))
        .ToArray();

    private readonly PressEdge[] edges = [.. Watched.Select(_ => new PressEdge())];

    /// <summary>Reads the keys, acts on new presses and hides ours from the game. Call from Framework.Update.</summary>
    public void Update(GameSession game, EditCommands commands, PointGizmo gizmo, EditorLayer layer)
    {
        var typing = PhysicalKeys.IsTyping();
        var modifiers = HotkeyKeys.HeldModifiers();
        var context = HotkeyContext.Of(game.State);
        context = context with
        {
            GizmoTarget = context.GizmoTarget || layer.TurnsShape,
            Timeline = layer.Actors?.Keys ?? default,
        };
        var acting = context with { PromptOpen = PromptDialog.IsOpen };

        for (var i = 0; i < Watched.Length; i++)
        {
            var watched = Watched[i];
            var down = PhysicalKeys.IsDown(watched.Virtual);
            var pressed = edges[i].Read(down, listening: !typing);
            if (!down || typing)
                continue;

            // Behind a prompt our keys do nothing, but still don't reach the game.
            if (HotkeyResolver.Resolve(watched.Key, modifiers, context) is { Hidden: true })
                PhysicalKeys.Hide(watched.Virtual);
            if (!pressed || HotkeyResolver.Resolve(watched.Key, modifiers, acting) is not { Acts: true } press)
                continue;
            // Settled before the timeline's offered the press, since a field edit applied now is what Undo should undo.
            if (Settles(press.Entry))
                commands.Settle();
            if (layer.Actors?.Press(press) != true && !press.ForTimeline)
                Act(game, commands, gizmo, layer, press.Entry);
        }
    }

    private static bool Settles(HotkeyEntry entry) =>
        entry == HotkeyTable.Undo
        || entry == HotkeyTable.Redo
        || entry == HotkeyTable.Play
        || entry == HotkeyTable.GoToStart;

    private static void Act(
        GameSession game,
        EditCommands commands,
        PointGizmo gizmo,
        EditorLayer layer,
        HotkeyEntry entry
    )
    {
        var session = game.State;
        if (entry == HotkeyTable.Undo)
            commands.Undo();
        else if (entry == HotkeyTable.Redo)
            commands.Redo();
        else if (entry == HotkeyTable.Play)
            commands.TogglePlay();
        else if (entry == HotkeyTable.GoToStart)
            commands.GoToStart();
        else if (entry == HotkeyTable.AddToEnd)
            Report(game.AddToEnd());
        else if (entry == HotkeyTable.AddAfterSelected)
            Report(game.AddAfterSelected());
        else if (entry == HotkeyTable.OverwriteSelected)
            Report(game.OverwriteSelected());
        else if (entry == HotkeyTable.LevelRoll)
            game.LevelCameraRoll();
        else if (entry == HotkeyTable.GizmoToggle)
            gizmo.Toggle();
        else if (entry == HotkeyTable.ColourByTurnSpeed)
            layer.Heat = !layer.Heat;
        else if (entry == HotkeyTable.CleanFeed)
            session.CleanFeed = !session.CleanFeed;
        else if (entry == HotkeyTable.DeleteSelectedPoints)
            commands.DeleteSelected();
    }
}
