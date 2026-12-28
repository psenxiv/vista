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

/// <summary>The track editor's point table on the demo scene's first track.</summary>
internal abstract class PointsStory : Story
{
    private readonly PointList list;

    protected PointsStory(Action<SessionState> setUp)
    {
        GameSession game = FakeGame.In(CameraMode.Editing);
        setUp(game.State);
        var fields = new PendingEdit<float>(() => true);
        list = new PointList(game, fields, new EditCommands(game, fields));
    }

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        ImGui.SetNextWindowPos(origin + new Vector2(40f), ImGuiCond.Appearing);
        ImGui.SetNextWindowSize(new Vector2(520f, 360f) * ImGuiHelpers.GlobalScale, ImGuiCond.Appearing);
        if (ImGui.Begin("Points"))
            list.Draw(editing: true);
        ImGui.End();
    }
}

/// <summary>The point table with effects on its first, third and fourth points.</summary>
internal sealed class PointsWithEffects()
    : PointsStory(state =>
    {
        state.ChangeTrack(t => TrackEditing.SetEffects(t, 0, new CameraEffects(0.4f, 0f)));
        state.ChangeTrack(t => TrackEditing.SetEffects(t, 2, new CameraEffects(0.4f, 0.2f)));
        state.ChangeTrack(t => TrackEditing.SetEffects(t, 3, new CameraEffects(0f, 0f, 0.6f, 2.4f)));
    })
{
    public override string Name => "Points/Effects set";
}

/// <summary>The point table with its first point selected and the scrub head partway along the leg to its third.</summary>
internal sealed class PointsUpToALeg()
    : PointsStory(state =>
    {
        state.Selection.Select(0);
        var (start, end) = state.World.Evaluator.LegSpan(2);
        state.Transport.ScrubTo((start + end) / 2f);
    })
{
    public override string Name => "Points/Up to a leg";
}
