using System.Numerics;
using Dalamud.Bindings.ImGui;
using Vista.Core.Choreography;
using Vista.Core.Editing;
using Vista.Plugin.Choreography;
using Vista.Plugin.Editor;

namespace Storybook.Stories;

/// <summary>The world from above: click a character to select them, or double-click the ground to add a move, and drag the selected mark, or its rotation while the gizmo rotates.</summary>
internal sealed class Map(ChoreographySession session, PointGizmo gizmo)
{
    private const float Scale = 22f;
    private const float Reach = 13f;
    private const float Still = 4f;

    private readonly DoubleClick ground = new();
    private ActorRow? held;
    private int? action;
    private Vector2 press;
    private bool dragged;
    private Vector2 middle;

    /// <summary>Draws it, taking the mouse.</summary>
    public void Draw(Vector2 origin, Vector2 size)
    {
        const ImGuiWindowFlags Flags =
            ImGuiWindowFlags.NoDecoration
            | ImGuiWindowFlags.NoMove
            | ImGuiWindowFlags.NoBringToFrontOnFocus
            | ImGuiWindowFlags.NoBackground;
        ImGui.SetNextWindowPos(origin);
        ImGui.SetNextWindowSize(size);
        ImGui.Begin("World", Flags);
        middle = origin + (size / 2f) - new Vector2(0f, 140f);
        ImGui.SetCursorScreenPos(origin);
        ImGui.InvisibleButton("world", size);
        TakeMouse();
        foreach (var row in session.Rows.Rows)
            DrawRow(row);
        foreach (var (who, feet) in session.Actors)
            DrawCharacter(who, feet);
        ImGui.End();
    }

    private static Vector2 Towards(float rotation) => new(MathF.Sin(rotation), MathF.Cos(rotation));

    private Vector2 At(Vector3 place) => middle + (new Vector2(place.X, place.Z) * Scale);

    private Vector3 PlaceOf(Vector2 at) => new((at.X - middle.X) / Scale, 0f, (at.Y - middle.Y) / Scale);

    private void DrawRow(ActorRow row)
    {
        var list = ImGui.GetWindowDrawList();
        var own = ActorColours.Of(row.Id);
        var colour = ActorColours.Faded(own, row == session.Rows.Selected ? 1f : 0.4f);
        var at = row.Schedule.Actor.Position;
        var mark = 0;
        for (var i = 0; i < row.Schedule.Actor.Actions.Count; i++)
        {
            var one = row.Schedule.Actor.Actions[i];
            if (one is MoveAction move)
            {
                list.AddLine(At(at), At(move.Mark), colour, 1.5f);
                at = move.Mark;
                list.AddCircleFilled(At(at), 9f, ActionColours.MarkInside);
                list.AddCircle(At(at), 9f, colour, 0, 1.5f);
                var number = (++mark).ToString();
                list.AddText(At(at) - (ImGui.CalcTextSize(number) / 2f), colour, number);
            }

            if (one.Rotation is { } rotation)
                list.AddLine(At(at), At(at) + (Towards(rotation) * 16f), colour, 1.5f);
        }
    }

    private void DrawCharacter(GposeCharacter who, Vector3 feet)
    {
        var list = ImGui.GetWindowDrawList();
        var own = session.RowOf(who) is { } row ? ActorColours.Of(row) : 0xFFFFFFFF;
        var colour = ActorColours.Faded(own, who == session.SelectedActor ? 1f : 0.7f);
        list.AddCircleFilled(At(feet), 7f, colour);
        list.AddLine(At(feet), At(feet) + (Towards(GposeCharacters.Places[who.Index].Facing) * 15f), colour, 2.5f);
        list.AddText(At(feet) + new Vector2(10f, -20f), colour, who.Name);
    }

    private void TakeMouse()
    {
        var mouse = ImGui.GetMousePos();
        if (ImGui.IsItemActivated())
            (press, dragged, held, action) = (mouse, false, Grabbed(mouse), session.Rows.SelectedAction);
        dragged |= ImGui.IsItemActive() && Vector2.Distance(mouse, press) > Still;
        if (ImGui.IsItemActive() && dragged && held is { } row)
            Drag(row, PlaceOf(mouse));
        if (!ImGui.IsItemDeactivated())
            return;
        session.Dragging = false;
        if (!dragged && session.CanEdit)
            Click();
    }

    private ActorRow? Grabbed(Vector2 mouse) =>
        session.CanEdit
        && session.Rows.Selected is { Listed: true } row
        && Vector2.Distance(At(Handle(row)), mouse) < Reach
            ? row
            : null;

    private Vector3 Handle(ActorRow row) =>
        session.Rows.SelectedAction is { } i ? row.Schedule.Turned(i).Position : row.Schedule.Actor.Position;

    private void Drag(ActorRow row, Vector3 to)
    {
        session.Dragging = true;
        var from = row.Schedule.Actor.Position;
        if (gizmo.Mode == GizmoMode.Rotate)
        {
            var around = action is { } turned ? row.Schedule.Turned(turned).Position : from;
            var rotation = MathF.Atan2(to.X - around.X, to.Z - around.Z);
            if (action is { } i)
                session.Edit(row.Id, ActionEditing.SetRotation(row.Schedule, i, rotation));
            else
                session.MoveStart(row.Id, from, rotation);
        }
        else if (action is { } i)
            session.Edit(row.Id, ActionEditing.SetMark(row.Schedule, i, to));
        else
            session.MoveStart(row.Id, to, row.Schedule.Actor.Rotation);
    }

    private void Click()
    {
        foreach (var (who, feet) in session.Actors)
            if (Vector2.Distance(At(feet), press) < Reach)
            {
                session.SelectActor(who == session.SelectedActor ? null : who);
                return;
            }

        if (!ground.Click(press, ImGui.GetTime()))
            return;
        if (session.SelectedActor is not null && !ImGui.GetIO().KeyCtrl && !ImGui.GetIO().KeyShift)
            session.AddMove(PlaceOf(press));
    }
}
