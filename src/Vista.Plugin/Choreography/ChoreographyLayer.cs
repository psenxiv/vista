#if DEBUG
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Vista.Core.Editing;
using Vista.Core.Input;
using Vista.Plugin.Editor;
using Vista.Plugin.Game;
using Vista.Plugin.Session;

namespace Vista.Plugin.Choreography;

/// <summary>What the timeline adds to the editor layer while it's open: its drawings, its gizmo, and clicks on actors and the ground.</summary>
internal sealed class ChoreographyLayer(GameSession game, ChoreographySession choreography, PointGizmo points)
{
    /// <summary>The marker of a click on anything of an actor's, told from a track marker's by being below 0.</summary>
    private const int ActorMarker = -1;

    private readonly ChoreographyOverlay overlay = new(choreography);
    private readonly ActionGizmo gizmo = new(choreography, points);
    private readonly DoubleClick ground = new();
    private ActorTarget? aimed;

    // The game's own window that was under the mouse as the button went down.
    private string? pressedOn;
    private bool wasDown;
    private bool wasEditing;
    private int undrawn;

    /// <summary>True while the actors and their paths are drawn: whenever the tracks are, with the timeline open.</summary>
    private bool Shown => choreography.PanelOpen && game.State.OverlayShown;

    /// <summary>True while clicks in the world are the panel's first.</summary>
    public bool Takes { get; private set; }

    /// <summary>True on the frame the panel begins to take clicks, or Edit does or stops while it does: a press from before that is nobody's.</summary>
    public bool Switched { get; private set; }

    /// <summary>True when the cursor was over the gizmo, or dragging it, at the last draw.</summary>
    public bool GizmoHot => gizmo.Hot;

    /// <summary>What the timeline offers keys now; nothing while it's closed or actions can't be edited.</summary>
    public TimelineKeys Keys =>
        choreography is { PanelOpen: true, CanEdit: true }
            ? new TimelineKeys(
                Open: true,
                CanDelete: choreography.Rows.SelectedAction is not null
                    || choreography.Rows.Selected is { Placed: true, Schedule.Actor.Actions.Count: 0 },
                GizmoShown: Shown
                    && choreography.Rows.Selected is { } row
                    && choreography.CanPlace(row)
                    && choreography.IsHere(row.Id)
            )
            : default;

    /// <summary>Acts on a key press that's the timeline's, or an undo or redo whose last step was made here, and takes a redo that's out of date. False when it's the editor's.</summary>
    public bool Press(HotkeyPress press)
    {
        if (!Keys.Open)
            return false;
        var entry = press.Entry;
        if (entry == HotkeyTable.Undo && (press.ForTimeline || choreography.UndoesFirst))
            choreography.Undo();
        else if (entry == HotkeyTable.Redo && (press.ForTimeline || choreography.RedoesFirst))
            choreography.Redo();
        else if (!press.ForTimeline)
            return entry == HotkeyTable.Redo && choreography.NothingToRedo;
        else if (entry == HotkeyTable.Play)
            choreography.TogglePlay();
        else if (entry == HotkeyTable.Restart)
            choreography.Restart();
        else if (entry == HotkeyTable.PlayTogether)
            choreography.PlayTogether();
        else if (entry == HotkeyTable.GizmoToggle)
            points.Toggle();
        else if (entry == HotkeyTable.DeleteSelectedPoints)
            choreography.DeleteSelected();
        return true;
    }

    /// <summary>Reads whether clicks are taken this frame. Call first thing each draw.</summary>
    public void Update(bool editing)
    {
        var takes = Shown && choreography.CanEdit;
        Switched = takes && (!Takes || editing != wasEditing);
        Takes = takes;
        wasEditing = editing;

        var down = takes && PhysicalKeys.IsDown(VirtualKey.LBUTTON);
        if (down && !wasDown)
            pressedOn = GameWindowUnderMouse();
        wasDown = down;
    }

    /// <summary>Draws the actors' markers, paths and marks while they're shown.</summary>
    public void Draw(EditorView view)
    {
        if (Shown)
            overlay.Draw(view);
    }

    /// <summary>Draws the gizmo into the current window. Call inside the editor window.</summary>
    public void DrawGizmo(EditorView view)
    {
        undrawn = 0;
        gizmo.Draw(view);
    }

    /// <summary>Ends a drag of the gizmo, for when it isn't drawn. Call while drawing.</summary>
    public void CancelGizmo()
    {
        undrawn = 0;
        gizmo.Cancel();
    }

    /// <summary>Ends a drag of the gizmo once nothing has been drawn for a while. Call each framework update.</summary>
    public void NoticeUndrawn()
    {
        if (undrawn++ < ChoreographySession.MostUndrawn)
            return;
        undrawn = ChoreographySession.MostUndrawn;
        Takes = false;
        gizmo.Abandon();
    }

    /// <summary>The marker of what's an actor's under <paramref name="cursor"/>, if anything; while a marker is <paramref name="held"/>, a click stays with what it was pressed on.</summary>
    public int? Hover(Vector2 cursor, bool held)
    {
        if (!Takes)
            return null;
        var hovered = overlay.Nearest(cursor);
        if (!held)
            aimed = hovered;
        return hovered is null ? null : ActorMarker;
    }

    /// <summary>Acts on a click on an actor, a mark, an emote or a start, or a double click on the ground with an actor selected. False when it's the editor's, as the first of the two is.</summary>
    public bool Take(ClickOutcome outcome, Vector2 cursor)
    {
        if (outcome is { Kind: ClickKind.Select, Index: ActorMarker })
        {
            ground.Reset();
            SelectAimed();
            return true;
        }

        if (outcome.Kind == ClickKind.Select)
            ground.Reset();
        if (!Takes || outcome.Kind != ClickKind.Deselect || choreography.SelectedActor is null)
            return false;
        if (!ground.Click(cursor, ImGui.GetTime()))
            return false;
        AddMove(cursor);
        return true;
    }

    /// <summary>Selects what was pressed on while it's still there: the character, or nobody when they were selected, or a row and the action of it.</summary>
    private void SelectAimed()
    {
        if (!Takes || aimed is not { } pressed)
            return;
        if (pressed.Row is { } row)
        {
            if (pressed.Action is { } action)
                choreography.SelectAction(row, action);
            else
                choreography.SelectRow(row);
        }
        else if (pressed.Character is { } character && IsThere(character))
        {
            choreography.SelectActor(character == choreography.SelectedActor ? null : character);
        }
    }

    private bool IsThere(GposeCharacter actor)
    {
        foreach (var (there, _) in choreography.Actors)
            if (there == actor)
                return true;
        return false;
    }

    /// <summary>Gives the selected actor a move to the ground under <paramref name="cursor"/>, unless Ctrl or Shift is held.</summary>
    private void AddMove(Vector2 cursor)
    {
        if (PhysicalKeys.IsDown(HotkeyKeys.Ctrl) || PhysicalKeys.IsDown(HotkeyKeys.Shift))
            return;
        if (pressedOn is { } window)
            Plugin.Log.Information("[actors] no mark placed: pressed on the game's {Window:l}", window);
        else if (Plugin.GameGui.ScreenToWorld(cursor, out var mark))
            choreography.AddMove(mark);
    }

    /// <summary>The name of the game's own window under the mouse, or null over the world.</summary>
    private static unsafe string? GameWindowUnderMouse()
    {
        var stage = AtkStage.Instance();
        if (stage == null || stage->AtkCollisionManager == null)
            return null;
        var window = stage->AtkCollisionManager->IntersectingAddon;
        return window == null ? null : window->NameString;
    }
}
#endif
