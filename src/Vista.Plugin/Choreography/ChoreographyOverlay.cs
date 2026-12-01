#if DEBUG
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Vista.Core.Choreography;
using Vista.Core.Display;
using Vista.Core.Tracks;
using Vista.Plugin.Editor;

namespace Vista.Plugin.Choreography;

/// <summary>Draws the actors' markers and their rows' paths and marks, and finds the marker under the mouse.</summary>
internal sealed class ChoreographyOverlay(ChoreographySession choreography)
{
    private const float MarkRadius = 0.3f;
    private const float MarkArrow = 0.7f;

    // Twenty actors' marks add up, so those that aren't selected are rougher.
    private const int SelectedSides = 24;
    private const int OtherSides = 8;

    private const uint SelectedActor = 0xFFFFFFFF;
    private const uint OtherActor = 0x90FFFFFF;
    private const uint SelectedRow = 0xF0C8C040;
    private const uint OtherRow = 0x60C8C040;

    private readonly List<(GposeCharacter Actor, Vector2? Feet)> markers = [];

    /// <summary>Draws every listed row, the selected one over the rest, and every actor's marker.</summary>
    public void Draw(EditorView view)
    {
        var list = ImGui.GetBackgroundDrawList();
        var selected = choreography.Rows.Selected;
        foreach (var row in choreography.Rows.Rows)
            if (row != selected && choreography.IsHere(row.Id))
                DrawRow(list, view, row, null, OtherRow, Overlay.LineThickness, OtherSides);
        if (selected is not null && choreography.IsHere(selected.Id))
            DrawRow(
                list,
                view,
                selected,
                choreography.Rows.SelectedAction,
                SelectedRow,
                Overlay.SelectedLineThickness,
                SelectedSides
            );
        DrawActors(list, view);
    }

    /// <summary>The actor whose marker, as last drawn, is nearest <paramref name="cursor"/> within a marker's reach; of those as near, the later.</summary>
    public GposeCharacter? Nearest(Vector2 cursor) =>
        MarkerHitTest.Nearest(markers, m => m.Feet, cursor, EditorLayer.HitRadius, laterWinsTie: true) is { } index
            ? markers[index].Actor
            : null;

    private void DrawActors(ImDrawListPtr list, EditorView view)
    {
        markers.Clear();
        var selected = choreography.SelectedActor;
        foreach (var (actor, feet) in choreography.Actors)
        {
            var at = view.ToScreenBeyondNear(feet);
            markers.Add((actor, at));
            if (at is not { } centre)
                continue;
            var picked = actor == selected;
            list.AddCircle(
                centre,
                Overlay.MarkerRadius,
                picked ? SelectedActor : OtherActor,
                0,
                picked ? Overlay.SelectedLineThickness : Overlay.LineThickness
            );
        }
    }

    /// <summary>A row's path from its start through its marks, a ring at each mark and an arrow for each rotation, with those of <paramref name="action"/> in the selection's colour.</summary>
    private static void DrawRow(
        ImDrawListPtr list,
        EditorView view,
        ActorRow row,
        int? action,
        uint colour,
        float thickness,
        int sides
    )
    {
        var actions = row.Schedule.Actor.Actions;
        var at = row.Schedule.Actor.Position;
        for (var i = 0; i < actions.Count; i++)
        {
            var markColour = i == action ? EditorColours.Selected : colour;
            if (actions[i] is MoveAction move)
            {
                Overlay.DrawEdge(list, view, at, move.Mark, colour, thickness);
                at = move.Mark;
                Overlay.DrawRing(list, view, at, MarkRadius, markColour, thickness, sides);
            }

            if (actions[i].Rotation is { } rotation)
                Overlay.DrawArrow(
                    list,
                    view,
                    new Anchor(at, ActionGizmo.YawOf(rotation)),
                    MarkArrow,
                    markColour,
                    thickness
                );
        }
    }
}
#endif
