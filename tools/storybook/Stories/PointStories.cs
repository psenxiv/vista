using System.Numerics;
using Storybook.Fakes;
using Vista.Core.Editing;
using Vista.Core.Session;
using Vista.Plugin.Editor;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Main;
using Vista.Plugin.Ui.Windows;

namespace Storybook.Stories;

/// <summary>The Point window on the demo scene's second point.</summary>
internal sealed class PointSelected : Story
{
    private readonly PointWindow window;

    public PointSelected()
    {
        GameSession game = FakeGame.In(CameraMode.Editing);
        game.State.Selection.Select(1);
        window = new PointWindow(game, new EditCommands(game, new PendingEdit<float>(() => true)), new PointGizmo());
    }

    public override string Name => "Point/Selected";

    public override void Draw(Vector2 origin, Vector2 size, float dt) =>
        ShowWindow(window, origin + new Vector2(40f), new Vector2(420f, 420f));
}
