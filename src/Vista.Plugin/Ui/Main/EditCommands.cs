using Vista.Core.Editing;
using Vista.Core.Input;
using Vista.Plugin.Session;
using static Vista.Plugin.Ui.Widgets.Refusal;
#if DEBUG
using Dalamud.Interface.Utility.Raii;
#endif

namespace Vista.Plugin.Ui.Main;

/// <summary>Undo, Redo, Play/Pause and Go to start and deleting points as the toolbar, menus and hotkeys run them, settling the held field edit first.</summary>
internal sealed class EditCommands(GameSession game, PendingEdit<float> fields)
{
    /// <summary>Applies, drops or keeps the held field edit, as <paramref name="held"/> says.</summary>
    public void Settle(HeldEdit held)
    {
        if (held == HeldEdit.Applied)
            fields.Commit();
        else if (held == HeldEdit.Dropped)
            fields.Clear();
    }

    public void Undo()
    {
        Settle(HotkeyTable.Undo.HeldEdit);
        game.State.Undo();
    }

    public void Redo()
    {
        Settle(HotkeyTable.Redo.HeldEdit);
        game.State.Redo();
    }

    public void TogglePlay()
    {
        Settle(HotkeyTable.Play.HeldEdit);
        game.TogglePlay();
    }

    public void GoToStart()
    {
        Settle(HotkeyTable.GoToStart.HeldEdit);
        game.GoToStart();
    }

    /// <summary>Deletes points <paramref name="indices"/>, dropping the held field edit first, as its point may be going.</summary>
    public void DeletePoints(IReadOnlyCollection<int> indices)
    {
        Settle(HotkeyTable.DeleteSelectedPoints.HeldEdit);
        Report(game.State.DeletePoints(indices));
    }

    /// <summary>Drops the held field edit first, as its point may be going.</summary>
    public void DeleteSelected()
    {
        Settle(HotkeyTable.DeleteSelectedPoints.HeldEdit);
        Report(game.State.DeleteSelected());
    }

#if DEBUG
    /// <summary>Disables what's drawn inside it while a self-test runs.</summary>
    public ImRaii.DisabledDisposable SelfTestGuard() => ImRaii.Disabled(game.SelfTestRunning);
#endif
}
