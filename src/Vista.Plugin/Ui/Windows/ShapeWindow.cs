using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Vista.Core.Display;
using Vista.Core.Scenes;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Shapes;
using Vista.Plugin.Editor;
using Vista.Plugin.Game;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Widgets;
using static Vista.Plugin.Ui.Widgets.Refusal;

namespace Vista.Plugin.Ui.Windows;

/// <summary>Picks a shape, its size, points, aim and height, previews it in the world and adds it as a track.</summary>
internal sealed class ShapeWindow : Window
{
    private const float LengthSpeed = 0.1f;
    private const float TurnsSpeed = 0.01f;

    /// <summary>How far above or below the spot ahead of the camera the ground is looked for first, in yalms.</summary>
    private const float GroundReach = 10f;

    private static readonly ShapeKind[] Kinds = Enum.GetValues<ShapeKind>();

    private static readonly ShapeAim[] Aims = Enum.GetValues<ShapeAim>();

    private const string ShapeLabel = "Shape";
    private const string AimLabel = "Aim";
    private const string LookAtLabel = "Look At";
    private const string RadiusLabel = "Radius";
    private const string StartRadiusLabel = "Start radius";
    private const string EndRadiusLabel = "End radius";
    private const string RiseLabel = "Rise";
    private const string TurnsLabel = "Turns";
    private const string WidthLabel = "Width";
    private const string DepthLabel = "Depth";
    private const string RunLengthLabel = "Run length";
    private const string PointsLabel = "Points";
    private const string PerTurnLabel = "Points per turn";
    private const string PerSideLabel = "Points per side";
    private const string HeightLabel = "Height";

    private static readonly string[] Labels =
    [
        ShapeLabel,
        AimLabel,
        LookAtLabel,
        RadiusLabel,
        StartRadiusLabel,
        EndRadiusLabel,
        RiseLabel,
        TurnsLabel,
        WidthLabel,
        DepthLabel,
        RunLengthLabel,
        PointsLabel,
        PerTurnLabel,
        PerSideLabel,
        HeightLabel,
    ];

    private readonly GameSession game;
    private readonly EditorLayer layer;
    private readonly ShapeSettings[] settings = Kinds.Select(ShapeSettings.Default).ToArray();

    // Each kind's Look At spot, local to its anchor once moved; null follows the shape's centre.
    private readonly Vector3?[] spots = new Vector3?[Kinds.Length];
    private ShapeKind kind = ShapeKind.Circle;
    private (Anchor Anchor, float Fov)? placed;
    private uint placedArea;
    private (ShapeSettings Settings, Anchor Anchor, float Fov, Vector3? Spot, Scene Scene, Track Track)? shown;
    private float labelWidth;

    public ShapeWindow(GameSession game, EditorLayer layer)
        : base("Add shape###vista-shape", ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse)
    {
        this.game = game;
        this.layer = layer;
        RespectCloseHotkey = false;
    }

    /// <summary>Opens the window in front.</summary>
    public void Open()
    {
        IsOpen = true;
        BringToFront();
    }

    public override void OnOpen() => PlaceAhead();

    public override void OnClose() => layer.ShapePreview = null;

    public override void Draw()
    {
        using var style = WindowStyle.Push();
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        labelWidth = Labels.Max(label => ImGui.CalcTextSize(label).X) + spacing;
        var controlWidth = MathF.Max(
            Layout.FieldWidth * 2f,
            Aims.Select(AimName).Concat(Kinds.Select(ShapeTrack.Name)).Max(name => ImGui.CalcTextSize(name).X)
                + ImGui.GetFrameHeight()
                + (ImGui.GetStyle().FramePadding.X * 2f)
        );

        var allowed = SceneActions.Allowed(SceneAction.AddShape, targetsOpenScene: false, game.State.Mode);
        // A place in another area means nothing here.
        if (allowed && (placed is null || placedArea != Plugin.ClientState.TerritoryType))
            PlaceAhead();
        if (layer.TakeShapeDrag() is { } drag && placed is { } held)
        {
            if (drag.Anchor is { } moved)
                placed = held with { Anchor = moved };
            if (drag.Spot is { } world)
                spots[(int)kind] = held.Anchor.ToLocal(world);
        }

        DrawKind(controlWidth);
        var s = DrawSettings(settings[(int)kind], controlWidth);
        settings[(int)kind] = s;

        layer.ShapePreview = allowed && placed is { } at ? Preview(s, at.Anchor, at.Fov, spots[(int)kind]) : null;

        ImGui.Separator();
        var width = (labelWidth + controlWidth - spacing) / 2f;
        ImGui.BeginDisabled(!allowed || placed is null);
        if (ImGui.Button("Create", new Vector2(width, 0f)) && placed is { } target)
        {
            var refusal = game.AddShape(ShapeTrack.Build(s, target.Fov, spots[(int)kind]), target.Anchor);
            Report(refusal);
            if (refusal is null)
                IsOpen = false;
        }

        ImGui.EndDisabled();
        ImGui.SameLine();
        if (ImGui.Button("Cancel", new Vector2(width, 0f)))
            IsOpen = false;
    }

    /// <summary>Places the shape ahead of the camera as it is now, or holds no place when the camera can't be read.</summary>
    private void PlaceAhead()
    {
        placedArea = Plugin.ClientState.TerritoryType;
        placed = game.CameraPoint() is { } camera
            ? (
                ShapeTrack.Place(
                    settings[(int)kind],
                    camera.Position,
                    camera.Yaw,
                    spot => Ground.Near(spot, GroundReach)
                ),
                camera.Fov
            )
            : null;
    }

    /// <summary>The shape in the world with its anchor, and its Look At spot when the aim shows it; the track is built again only when what it's built from changes.</summary>
    private PreviewedShape Preview(ShapeSettings s, Anchor anchor, float fov, Vector3? spot)
    {
        var scene = game.State.Scene;
        if (
            shown is not { } last
            || last.Settings != s
            || last.Anchor != anchor
            || last.Fov != fov
            || last.Spot != spot
            || !ReferenceEquals(last.Scene, scene)
        )
            shown = (s, anchor, fov, spot, scene, ShapeTrack.Preview(scene, ShapeTrack.Build(s, fov, spot), anchor));
        var track = shown.Value.Track;
        return new PreviewedShape(track, anchor, ShapeTrack.ShowsSpot(s.Aim) ? track.LookAt : null);
    }

    /// <summary>The shape drop-down.</summary>
    private void DrawKind(float width)
    {
        Label(ShapeLabel);
        ImGui.SetNextItemWidth(width);
        if (!ImGui.BeginCombo("##shape", ShapeTrack.Name(kind)))
            return;
        foreach (var k in Kinds)
        {
            if (ImGui.Selectable(ShapeTrack.Name(k), k == kind))
                kind = k;
        }

        ImGui.EndCombo();
    }

    /// <summary>The aim drop-down, the kind's size fields, its points and the height.</summary>
    private ShapeSettings DrawSettings(ShapeSettings s, float width)
    {
        s = s with { Aim = DrawAim(s.Aim, width) };
        if (ShapeTrack.ShowsSpot(s.Aim))
            DrawRecentre(width);
        s = s.Kind switch
        {
            ShapeKind.Circle => s with
            {
                Radius = Length(RadiusLabel, s.Radius, ShapeLimits.MinRadius, ShapeLimits.MaxRadius, width),
            },
            ShapeKind.Spiral => s with
            {
                Radius = Length(StartRadiusLabel, s.Radius, ShapeLimits.MinRadius, ShapeLimits.MaxRadius, width),
                EndRadius = Length(
                    EndRadiusLabel,
                    s.EndRadius,
                    ShapeLimits.MinEndRadius,
                    ShapeLimits.MaxEndRadius,
                    width
                ),
                Rise = Length(RiseLabel, s.Rise, ShapeLimits.MinRise, ShapeLimits.MaxRise, width),
                Turns = Turns(s.Turns, width),
            },
            ShapeKind.Loop => s with
            {
                Radius = Length(RadiusLabel, s.Radius, ShapeLimits.MinRadius, ShapeLimits.MaxRadius, width),
                RunLength = Length(
                    RunLengthLabel,
                    s.RunLength,
                    ShapeLimits.MinRunLength,
                    ShapeLimits.MaxRunLength,
                    width
                ),
            },
            _ => s with
            {
                Width = Length(WidthLabel, s.Width, ShapeLimits.MinSide, ShapeLimits.MaxSide, width),
                Depth = Length(DepthLabel, s.Depth, ShapeLimits.MinSide, ShapeLimits.MaxSide, width),
            },
        };
        return s with
        {
            Points = Points(s, width),
            Height = Length(HeightLabel, s.Height, ShapeLimits.MinHeight, ShapeLimits.MaxHeight, width),
        };
    }

    private ShapeAim DrawAim(ShapeAim aim, float width)
    {
        Label(AimLabel);
        ImGui.SetNextItemWidth(width);
        if (!ImGui.BeginCombo("##aim", AimName(aim)))
            return aim;
        foreach (var choice in Aims)
        {
            if (ImGui.Selectable(AimName(choice), choice == aim))
                aim = choice;
        }

        ImGui.EndCombo();
        return aim;
    }

    /// <summary>The button that puts a moved Look At spot back in the middle of the shape, where it follows the shape's size again.</summary>
    private void DrawRecentre(float width)
    {
        Label(LookAtLabel);
        ImGui.BeginDisabled(spots[(int)kind] is null);
        if (ImGui.Button("Re-centre", new Vector2(width, 0f)))
            spots[(int)kind] = null;
        ImGui.EndDisabled();
    }

    /// <summary>What an aim choice is called: the name of the track aim it gives.</summary>
    private static string AimName(ShapeAim aim) => AimNames.Name(ShapeTrack.Aim(aim));

    /// <summary>A labelled length field in yalms, held between <paramref name="min"/> and <paramref name="max"/>.</summary>
    private float Length(string label, float value, float min, float max, float width)
    {
        Label(label);
        ImGui.SetNextItemWidth(width);
        ImGui.DragFloat(
            $"##{label}",
            ref value,
            LengthSpeed,
            min,
            max,
            Units.YalmsUnitField,
            ImGuiSliderFlags.AlwaysClamp
        );
        return value;
    }

    private float Turns(float value, float width)
    {
        Label(TurnsLabel);
        ImGui.SetNextItemWidth(width);
        ImGui.DragFloat(
            "##turns",
            ref value,
            TurnsSpeed,
            ShapeLimits.MinTurns,
            ShapeLimits.MaxTurns,
            Units.TurnsField,
            ImGuiSliderFlags.AlwaysClamp
        );
        return value;
    }

    /// <summary>The points slider, counted per turn for a spiral and per side for a square.</summary>
    private int Points(ShapeSettings s, float width)
    {
        Label(
            s.Kind switch
            {
                ShapeKind.Spiral => PerTurnLabel,
                ShapeKind.Square => PerSideLabel,
                _ => PointsLabel,
            }
        );
        var (min, max, _) = ShapeLimits.PointRange(s.Kind);
        var points = s.Points;
        ImGui.SetNextItemWidth(width);
        ImGui.SliderInt("##points", ref points, min, max, "%d", ImGuiSliderFlags.AlwaysClamp);
        return points;
    }

    /// <summary>A field's label, with the field following past the widest label.</summary>
    private void Label(string text)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(text);
        ImGui.SameLine(labelWidth + ImGui.GetStyle().WindowPadding.X);
    }
}
