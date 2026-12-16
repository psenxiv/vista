using System.Numerics;
using System.Reflection;
using Storybook.Fakes;
using Vista.Core.Session;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Shapes;
using Vista.Plugin;
using Vista.Plugin.Editor;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Windows;

namespace Storybook.Stories;

/// <summary>The Shape window on a spiral, placed at the demo scene's origin.</summary>
internal sealed class ShapeSpiral : Story
{
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

    private readonly ShapeWindow window;

    public ShapeSpiral()
    {
        GameSession game = FakeGame.In(CameraMode.Editing);
        window = new ShapeWindow(game, new EditorLayer(game, new Configuration(), new PointGizmo()));
        typeof(ShapeWindow).GetField("kind", Private)!.SetValue(window, ShapeKind.Spiral);
        (Anchor, float)? placed = (Anchor.Origin, 1f);
        typeof(ShapeWindow).GetField("placed", Private)!.SetValue(window, placed);
    }

    public override string Name => "Shape/Spiral";

    public override void Draw(Vector2 origin, Vector2 size, float dt) =>
        ShowWindow(window, origin + new Vector2(40f), new Vector2(320f, 320f));
}
