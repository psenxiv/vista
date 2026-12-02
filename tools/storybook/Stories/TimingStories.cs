using System.Numerics;
using Storybook.Fakes;
using Vista.Core.Session;
using Vista.Plugin.Ui.Windows;

namespace Storybook.Stories;

/// <summary>The Timing window on the demo scene's first track.</summary>
internal abstract class TimingStory(CameraMode mode) : Story
{
    private readonly TimingWindow window = new(FakeGame.In(mode));

    public override void Draw(Vector2 origin, Vector2 size, float dt) =>
        ShowWindow(window, origin + new Vector2(40f), new Vector2(760f, 420f));
}

internal sealed class TimingInEdit() : TimingStory(CameraMode.Editing)
{
    public override string Name => "Timing/In Edit";
}

internal sealed class TimingInView() : TimingStory(CameraMode.View)
{
    public override string Name => "Timing/In View";
}
