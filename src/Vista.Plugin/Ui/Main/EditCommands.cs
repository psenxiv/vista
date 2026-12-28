using Vista.Core.Editing;
using Vista.Plugin.Session;
using static Vista.Plugin.Ui.Widgets.Refusal;
#if DEBUG
using Dalamud.Interface.Utility.Raii;
#endif

namespace Vista.Plugin.Ui.Main;

/// <summary>Undo, Redo, Play/Pause and Go to start as the toolbar, menus and hotkeys run them, applying the held field edit first, and deleting points, dropping it.</summary>
internal sealed class EditCommands(GameSession game, PendingEdit<float> fields)
{
    /// <summary>Applies the held field edit, before a command that may be the timeline's instead.</summary>
    public void Settle() => fields.Commit();

    public void Undo()
    {
        Settle();
        game.State.Undo();
    }

    public void Redo()
    {
        Settle();
        game.State.Redo();
    }

    public void TogglePlay()
    {
        Settle();
        game.TogglePlay();
    }

    public void GoToStart()
    {
        Settle();
        game.GoToStart();
    }

    /// <summary>Deletes points <paramref name="indices"/>, dropping the held field edit first, as its point may be going.</summary>
    public void DeletePoints(IReadOnlyCollection<int> indices)
    {
        fields.Clear();
        Report(game.State.DeletePoints(indices));
    }

    /// <summary>Drops the held field edit first, as its point may be going.</summary>
    public void DeleteSelected()
    {
        fields.Clear();
        Report(game.State.DeleteSelected());
    }

#if DEBUG
    /// <summary>Disables what's drawn inside it while a self-test runs.</summary>
    public ImRaii.DisabledDisposable SelfTestGuard() => ImRaii.Disabled(game.SelfTestRunning);
#endif
}
