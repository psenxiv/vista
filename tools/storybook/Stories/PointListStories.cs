using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Storybook.Fakes;
using Vista.Core.Editing;
using Vista.Core.Session;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Effects;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Main;

namespace Storybook.Stories;

/// <summary>The track editor's point table on the demo scene's first track, with effects on its first, third and fourth points.</summary>
internal sealed class PointsWithEffects : Story
{
    private readonly PointList list;

    public PointsWithEffects()
    {
        GameSession game = FakeGame.In(CameraMode.Editing);
        game.State.ChangeTrack(t => TrackEditing.SetEffects(t, 0, new CameraEffects(0.4f, 0f)));
        game.State.ChangeTrack(t => TrackEditing.SetEffects(t, 2, new CameraEffects(0.4f, 0.2f)));
        game.State.ChangeTrack(t => TrackEditing.SetEffects(t, 3, new CameraEffects(0f, 0f, 0.6f, 2.4f)));
        list = new PointList(game, new PendingEdit<float>(() => true));
    }

    public override string Name => "Points/Effects set";

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        ImGui.SetNextWindowPos(origin + new Vector2(40f), ImGuiCond.Appearing);
        ImGui.SetNextWindowSize(new Vector2(520f, 360f) * ImGuiHelpers.GlobalScale, ImGuiCond.Appearing);
        if (ImGui.Begin("Points"))
            list.Draw(editing: true);
        ImGui.End();
    }
}
