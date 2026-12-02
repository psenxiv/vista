using System.Numerics;
using Dalamud.Bindings.ImGui;
using Vista.Core.Camera;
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
    private const uint Ground = 0x22FFFFFF;
    private const uint Figure = 0xE0E8E0D8;

    // How soon a figure's pose becomes the next one.
    private const float PoseSeconds = 0.06f;

    private readonly ChoreographyOverlay overlay = new(session);
    private readonly DoubleClick ground = new();
    private readonly OrbitCamera camera = new();
    private readonly Dictionary<int, StickFigure.Pose> poses = [];
    private EditorView view;
    private Vector3 eye;

    /// <summary>The set it's played on, or null for a grid over nothing.</summary>
    public Stage? Stage { get; init; }

    /// <summary>The colour of a row's figure, or null for what it usually has.</summary>
    public Func<int, uint?> ColourOf { get; set; } = _ => null;

    /// <summary>Whether a row's figure has a sword.</summary>
    public Func<int, bool> Armed { get; set; } = _ => false;

    /// <summary>How far the ground is drawn.</summary>
    public float Edge { get; init; } = 16f;

    /// <summary>Whether what the timeline draws is drawn, or only the characters, each in their own colour.</summary>
    public bool Overlaid { get; set; } = true;

    /// <summary>The frame to see it from, or null to see it from the camera that can be moved.</summary>
    public Func<CameraState?> Shot { get; set; } = () => null;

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
        var shot = Shot();
        view = shot is { } frame ? ViewOf(frame, origin, size) : camera.View(origin, size);
        Matrix4x4.Invert(view.GizmoView, out var placed);
        eye = placed.Translation;
        ImGui.SetNextWindowPos(origin);
        ImGui.SetNextWindowSize(size);
        ImGui.Begin("World", Flags);
        ImGui.SetCursorScreenPos(origin);
        const ImGuiButtonFlags Buttons =
            ImGuiButtonFlags.MouseButtonLeft | ImGuiButtonFlags.MouseButtonRight | ImGuiButtonFlags.MouseButtonMiddle;
        ImGui.InvisibleButton("world", size, Buttons);
        if (shot is null)
            camera.TakeMouse(held is not null, size.Y);
        var list = ImGui.GetBackgroundDrawList();
        list.PushClipRect(origin, origin + size, true);
        if (Stage is { } stage)
            stage.DrawBehind(list, view, eye, session.Playhead);
        else
            DrawGround();
        DrawCharacters();
        if (Overlaid)
            overlay.Draw(view);
        Stage?.DrawInFront(list, view, session.Playhead);
        list.PopClipRect();
        if (Overlaid && shot is null)
            TakeMouse();
        ImGui.End();
    }

    private static EditorView ViewOf(CameraState frame, Vector2 origin, Vector2 size)
    {
        const float Near = 0.1f;
        var look = Matrix4x4.CreateLookAt(frame.Position, frame.LookAt, frame.Up);
        var lens = Matrix4x4.CreatePerspectiveFieldOfView(frame.Fov, size.X / size.Y, Near, 1000f);
        return new EditorView(look * lens, look, lens, Near, origin, size);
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

    /// <summary>A figure where each character is, the furthest first, doing what the timeline has them do.</summary>
    private void DrawCharacters()
    {
        var list = ImGui.GetBackgroundDrawList();
        var share = session.Playing ? 1f - MathF.Exp(-ImGui.GetIO().DeltaTime / PoseSeconds) : 1f;
        Func<Vector3, bool>? hidden = Stage is { } stage ? place => stage.Hides(eye, place) : null;
        foreach (var (who, feet) in session.Actors.OrderByDescending(a => Vector3.DistanceSquared(a.Feet, eye)))
        {
            var row = session.RowOf(who) is { } id ? session.Rows.Find(id) : null;
            var moment = row is { Listed: true } ? row.Schedule.At(session.Playhead) : (ActorMoment?)null;
            var facing = GposeCharacters.Places[who.Index].Facing;
            var emote = moment?.Emote is { } doing ? session.Emotes.Find(doing.Emote)?.Name : null;
            var pose = StickFigure.PoseOf(moment, emote ?? string.Empty, Stage is null ? 0f : who.Index * 1.7f);
            pose = poses.TryGetValue(who.Index, out var was) ? was.Toward(pose, share) : pose;
            poses[who.Index] = pose;
            var colour =
                row is null ? Figure
                : ColourOf(row.Id) is { } given ? given
                : Overlaid ? Figure
                : ActorColours.Of(row.Id);
            var armed = row is not null && Armed(row.Id);
            StickFigure.Draw(list, view, OnGround(feet.X, feet.Z), facing, pose, colour, armed, hidden);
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
                session.MoveStart(row.Id, from, rotation, row.Schedule.Actor.Floats);
        }
        else if (action is { } i)
            session.Edit(row.Id, ActionEditing.SetMark(row.Schedule, i, to));
        else
            session.MoveStart(row.Id, to, row.Schedule.Actor.Rotation, floats: false);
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
