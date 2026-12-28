using System.Numerics;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Plugin.Services;
using Storybook.Fakes;
using Vista.Core.SelfTest;
using Vista.Core.Session;
using Vista.Plugin.Choreography;
using Vista.Plugin.SelfTest;

namespace Storybook.Stories;

/// <summary>The Self-test window with lines put straight into its runner, which never runs here.</summary>
internal abstract class SelfTestStory : Story
{
    private const string Player = "Rowan Ashdown";

    private readonly bool inGpose;
    private readonly SelfTestWindow window;

    protected SelfTestStory(bool inGpose)
    {
        this.inGpose = inGpose;
        var player = Fake.Of<IPlayerCharacter>(
            ("get_Name", _ => new SeString(new TextPayload(Player))),
            ("get_ObjectKind", _ => ObjectKind.Pc)
        );
        Services.Set(Fake.Of<IObjectTable>(("get_LocalPlayer", _ => player)));
        GposeCharacters.Everyone.Clear();
        Join(201, "Merle Tolk");
        Join(202, Player);
        Join(203, Player);
        window = new SelfTestWindow(Runner);
    }

    protected SelfTestRunner Runner { get; } = new(FakeGame.In(CameraMode.Off), () => [], null!, null!);

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        Services.InGpose = inGpose;
        ShowWindow(window, origin + new Vector2(20f, 10f), new Vector2(620f, 540f));
        Services.InGpose = true;
    }

    private static void Join(int index, string name)
    {
        GposeCharacters.Everyone.Add(
            new GposeCharacter(index, name, ObjectKind.Pc, (ulong)index, 0) { NameBytes = [], WorldId = 0 }
        );
        GposeCharacters.Places[index] = default;
    }
}

internal sealed class SelfTestFinished : SelfTestStory
{
    public SelfTestFinished()
        : base(inGpose: true)
    {
        SelfTestResult[] results =
        [
            SelfTestResult.Pass("touch points", "9 of 9 installed"),
            SelfTestResult.Fail("camera round trip", "2 of 3 frames read back"),
            SelfTestResult.Pass("movement lock", "counter 0 then 1 then 0"),
            .. SelfTestChecks.InGpose.Select(check => SelfTestResult.Skip(check, "not built yet")),
        ];
        Runner.Lines.Add(SelfTestReport.WindowStartLine("0.18.0.1", new DateTime(2026, 12, 29, 0, 41, 0)));
        Runner.Lines.AddRange(results.Select(result => result.WindowLine));
        Runner.Lines.Add(SelfTestReport.Summary(results));
        Runner.Lines.Add(SelfTestRules.Stopped);
    }

    public override string Name => "Self-test/Finished run";
}

internal sealed class SelfTestOutsideGpose() : SelfTestStory(inGpose: false)
{
    public override string Name => "Self-test/Outside GPose";
}
