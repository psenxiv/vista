#if DEBUG
using System.Globalization;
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

    // A character with no actions, and how strongly the paths and rings of actors that aren't selected are drawn.
    private const uint NobodysRing = 0x90FFFFFF;
    private const float OtherPath = 0.4f;
    private const float OtherRing = 0.7f;

    private readonly List<(GposeCharacter Actor, Vector2? Feet)> markers = [];

    /// <summary>Draws every listed row, the selected one over the rest, and every actor's marker.</summary>
    public void Draw(EditorView view)
    {
        var list = ImGui.GetBackgroundDrawList();
        var selected = choreography.Rows.Selected;
        foreach (var row in choreography.Rows.Rows)
            if (row != selected && choreography.IsHere(row.Id))
                DrawRow(
                    list,
                    view,
                    row,
                    null,
                    ActorColours.Faded(ActorColours.Of(row.Id), OtherPath),
                    Overlay.LineThickness,
                    OtherSides
                );
        if (selected is not null && choreography.IsHere(selected.Id))
            DrawRow(
                list,
                view,
                selected,
                choreography.Rows.SelectedAction,
                ActorColours.Of(selected.Id),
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
                RingOf(actor, picked),
                0,
                picked ? Overlay.SelectedLineThickness : Overlay.LineThickness
            );
        }
    }

    private uint RingOf(GposeCharacter actor, bool picked)
    {
        if (choreography.RowOf(actor) is not { } row || choreography.Rows.Find(row) is not { Listed: true })
            return picked ? ActorColours.Faded(uint.MaxValue, 1f) : NobodysRing;
        return ActorColours.Faded(ActorColours.Of(row), picked ? 1f : OtherRing);
    }

    /// <summary>A row's path from its start through its marks, a numbered ring at each mark and an arrow for each rotation, with those of <paramref name="action"/> in the selection's colour.</summary>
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
        var mark = 0;
        for (var i = 0; i < actions.Count; i++)
        {
            var markColour = i == action ? EditorColours.Selected : colour;
            if (actions[i] is MoveAction move)
            {
                Overlay.DrawEdge(list, view, at, move.Mark, colour, thickness);
                at = move.Mark;
                Overlay.DrawRing(list, view, at, MarkRadius, markColour, thickness, sides);
                DrawNumber(list, view, at, ++mark, markColour);
            }

            if (actions[i].Rotation is { } rotation)
                Overlay.DrawArrow(
                    list,
                    view,
                    new Anchor(at, Turning.YawOf(rotation)),
                    MarkArrow,
                    markColour,
                    thickness
                );
        }
    }

    private static void DrawNumber(ImDrawListPtr list, EditorView view, Vector3 at, int number, uint colour)
    {
        if (view.ToScreenBeyondNear(at) is not { } place)
            return;
        var text = number.ToString(CultureInfo.InvariantCulture);
        list.AddText(place - (ImGui.CalcTextSize(text) / 2f), colour, text);
    }
}
#endif
