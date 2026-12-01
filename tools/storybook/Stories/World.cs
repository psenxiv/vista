using System.Numerics;
using Dalamud.Bindings.ImGui;
using Vista.Core.Choreography;
using Vista.Core.Editing;
using Vista.Plugin.Choreography;
using Vista.Plugin.Editor;
using Vista.Plugin.Game;

namespace Storybook.Stories;

/// <summary>The world as the timeline draws it, from a camera that can be moved: click what can be clicked, double-click the ground to add a move, and drag the selected mark or start, or turn it while the gizmo rotates. The gizmo itself isn't drawn.</summary>
internal sealed class World(ChoreographySession session, PointGizmo gizmo)
{
    private const float Still = 4f;
    private const float Grid = 2f;
    private const float Edge = 16f;
    private const uint Ground = 0x22FFFFFF;

    private readonly ChoreographyOverlay overlay = new(session);
    private readonly DoubleClick ground = new();
    private readonly OrbitCamera camera = new();
    private EditorView view;
    private ActorRow? held;
    private int? action;
    private Vector2 press;
    private bool dragged;

    /// <summary>Draws it, taking the mouse.</summary>
    public void Draw(Vector2 origin, Vector2 size)
    {
        const ImGuiWindowFlags Flags =
            ImGuiWindowFlags.NoDecoration
            | ImGuiWindowFlags.NoMove
            | ImGuiWindowFlags.NoBringToFrontOnFocus
            | ImGuiWindowFlags.NoBackground;
        view = camera.View(origin, size);
        ImGui.SetNextWindowPos(origin);
        ImGui.SetNextWindowSize(size);
        ImGui.Begin("World", Flags);
        ImGui.SetCursorScreenPos(origin);
        const ImGuiButtonFlags Buttons =
            ImGuiButtonFlags.MouseButtonLeft | ImGuiButtonFlags.MouseButtonRight | ImGuiButtonFlags.MouseButtonMiddle;
        ImGui.InvisibleButton("world", size, Buttons);
        camera.TakeMouse(held is not null, size.Y);
        DrawGround();
        DrawCharacters();
        overlay.Draw(view);
        TakeMouse();
        ImGui.End();
    }

    /// <summary>A grid on the ground, so that its shape can be seen.</summary>
    private void DrawGround()
    {
        var list = ImGui.GetBackgroundDrawList();
        for (var x = -Edge; x <= Edge; x += Grid)
        for (var z = -Edge; z <= Edge; z += 1f)
        {
            Overlay.DrawEdge(list, view, OnGround(x, z), OnGround(x, z + 1f), Ground, 1f);
            Overlay.DrawEdge(list, view, OnGround(z, x), OnGround(z + 1f, x), Ground, 1f);
        }
    }

    /// <summary>Someone standing where each character is, and which way they face.</summary>
    private void DrawCharacters()
    {
        const uint Body = 0x90D8D0C8;
        var list = ImGui.GetBackgroundDrawList();
        foreach (var (who, feet) in session.Actors)
        {
            var at = OnGround(feet.X, feet.Z);
            var facing = GposeCharacters.Places[who.Index].Facing;
            var towards = new Vector3(MathF.Sin(facing), 0f, MathF.Cos(facing));
            Overlay.DrawEdge(list, view, at, at + (Vector3.UnitY * 1.6f), Body, 7f);
            Overlay.DrawEdge(list, view, at, at + (towards * 0.8f), Body, 2f);
        }
    }

    /// <summary>A place on the made-up ground.</summary>
    public static Vector3 OnGround(float x, float z) =>
        new(x, Vista.Plugin.Game.Ground.HeightAt(new Vector3(x, 0f, z)), z);

    /// <summary>Where the ground is under <paramref name="at"/> on screen, as if it were flat, or null above the horizon.</summary>
    private Vector3? PlaceOf(Vector2 at)
    {
        Matrix4x4.Invert(view.ViewProjection, out var back);
        var x = ((at.X - view.Origin.X) / view.Size.X * 2f) - 1f;
        var y = 1f - ((at.Y - view.Origin.Y) / view.Size.Y * 2f);
        var far = Vector4.Transform(new Vector4(x, y, 1f, 1f), back);
        var direction = (new Vector3(far.X, far.Y, far.Z) / far.W) - camera.Eye;
        if (direction.Y >= 0f)
            return null;
        var place = camera.Eye + (direction * (-camera.Eye.Y / direction.Y));
        return OnGround(place.X, place.Z);
    }

    private void TakeMouse()
    {
        var mouse = ImGui.GetMousePos();
        var left = ImGui.IsMouseDown(ImGuiMouseButton.Left) || ImGui.IsMouseReleased(ImGuiMouseButton.Left);
        if (ImGui.IsItemActivated())
            (press, dragged, held, action) = (mouse, !left, left ? Grabbed(mouse) : null, session.Rows.SelectedAction);
        dragged |= ImGui.IsItemActive() && Vector2.Distance(mouse, press) > Still;
        if (ImGui.IsItemActive() && dragged && held is { } row && PlaceOf(mouse) is { } place)
            Drag(row, place, gizmo.Mode == GizmoMode.Rotate);
        if (!ImGui.IsItemDeactivated())
            return;
        held = null;
        session.Dragging = false;
        if (!dragged && session.CanEdit)
            Click();
    }

    private ActorRow? Grabbed(Vector2 mouse) =>
        session.Rows.Selected is { Listed: true } row
        && session.CanEditRow(row.Id)
        && overlay.Nearest(mouse) is { Row: { } hit } target
        && hit == row.Id
        && target.Action == session.Rows.SelectedAction
            ? row
            : null;

    private void Drag(ActorRow row, Vector3 to, bool turns)
    {
        session.Dragging = true;
        var from = row.Schedule.Actor.Position;
        if (turns)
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
        if (overlay.Nearest(press) is { } hit)
        {
            ground.Reset();
            if (hit.Character is { } who)
                session.SelectActor(who == session.SelectedActor ? null : who);
            else if (hit is { Row: { } row, Action: { } chosen })
                session.SelectAction(row, chosen);
            else if (hit.Row is { } start)
                session.SelectRow(start);
            return;
        }

        if (!ground.Click(press, ImGui.GetTime()))
            return;
        var plain = !ImGui.GetIO().KeyCtrl && !ImGui.GetIO().KeyShift;
        if (session.SelectedActor is not null && plain && PlaceOf(press) is { } place)
            session.AddMove(place);
    }
}
