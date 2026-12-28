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
using Vista.Plugin.Game;
using Vista.Plugin.SelfTest;
using Vista.Plugin.Session;

namespace Storybook.Stories;

/// <summary>The Self-test window with lines put straight into its runner, which never runs here.</summary>
internal abstract class SelfTestStory : Story
{
    private const string Player = "Rowan Ashdown";

    private static readonly DateTime Started = new(2026, 12, 29, 0, 41, 0);

    private readonly GameSession game = FakeGame.In(CameraMode.Off);
    private readonly SelfTestRunner runner;
    private readonly SelfTestWindow window;

    protected SelfTestStory()
    {
        var player = Fake.Of<IPlayerCharacter>(
            ("get_Name", _ => new SeString(new TextPayload(Player))),
            ("get_ObjectKind", _ => ObjectKind.Pc)
        );
        Services.Set(Fake.Of<IObjectTable>(("get_LocalPlayer", _ => player)));
        GposeCharacters.Everyone.Clear();
        Join(201, "Merle Tolk");
        Join(202, Player);
        Join(203, Player);
        runner = new SelfTestRunner(game, () => [], null!, null!, null!);
        window = new SelfTestWindow(runner);
    }

    /// <summary>Whether the game is in GPose.</summary>
    protected virtual bool InGpose => true;

    /// <summary>The window's size.</summary>
    protected virtual Vector2 Size => new(860f, 480f);

    /// <summary>The lines of a run that has given <paramref name="results"/> so far.</summary>
    protected void Show(params SelfTestResult[] results)
    {
        runner.Lines.Add(SelfTestReport.WindowStartLine("0.18.0.1", Started));
        runner.Lines.AddRange(results.Select(result => result.WindowLine));
    }

    /// <summary>Adds what ends a run with <paramref name="results"/>.</summary>
    protected void End(params SelfTestResult[] results) => runner.Lines.Add(SelfTestReport.Summary(results));

    /// <summary>Adds what ends a run cut short with <paramref name="results"/>.</summary>
    protected void EndCutShort(params SelfTestResult[] results)
    {
        End(results);
        runner.Lines.Add(SelfTestReport.CutShort);
    }

    /// <summary>Has the player's other copy play the partner, on flat ground.</summary>
    protected void MeetEverything()
    {
        Ground.Shape = _ => 0f;
        window.Partner = GposeCharacters.Everyone[^1];
    }

    /// <summary>Has the window take a run to be going.</summary>
    protected void SetRunning() => game.SelfTestRunning = true;

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        Services.InGpose = InGpose;
        ShowWindow(window, origin + new Vector2(20f, 10f), Size);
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

/// <summary>Nobody chosen as the partner, on a hill, after a run cut short.</summary>
internal class SelfTestMixedLights : SelfTestStory
{
    public SelfTestMixedLights()
    {
        Ground.Shape = Ground.Hill;
        SelfTestResult[] results =
        [
            SelfTestResult.Pass("touch points", "9 of 9 installed"),
            SelfTestResult.Fail("camera round trip", "the hook read back 2 of 3 frames"),
            SelfTestResult.Fail("run", "the partner left GPose"),
        ];
        Show(results);
        EndCutShort(results);
    }

    public override string Name => "Self-test/Mixed lights";
}

internal sealed class SelfTestNarrow : SelfTestMixedLights
{
    public override string Name => "Self-test/Narrowest";

    protected override Vector2 Size => new(320f, 480f);
}

internal sealed class SelfTestAllGreen : SelfTestStory
{
    public SelfTestAllGreen() => MeetEverything();

    public override string Name => "Self-test/All green";
}

/// <summary>A run going, with the lights as they were when it started.</summary>
internal sealed class SelfTestMidRun : SelfTestStory
{
    public SelfTestMidRun()
    {
        MeetEverything();
        Show(
            SelfTestResult.Pass("touch points", "9 of 9 installed"),
            SelfTestResult.Pass("movement lock", "counter 0 then 1 then 0"),
            SelfTestResult.Pass(SelfTestChecks.Ground, "0.00 y under the lead")
        );
    }

    public override string Name => "Self-test/Mid-run";

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        base.Draw(origin, size, dt);
        SetRunning();
    }
}

internal sealed class SelfTestOutsideGpose : SelfTestStory
{
    protected override bool InGpose => false;

    public override string Name => "Self-test/Outside GPose";
}

/// <summary>A run that finished, with more lines than the window has room for, and one wider than it.</summary>
internal sealed class SelfTestFinished : SelfTestStory
{
    public SelfTestFinished()
    {
        MeetEverything();
        SelfTestResult[] results =
        [
            SelfTestResult.Pass("touch points", "9 of 9 installed"),
            SelfTestResult.Pass("movement lock", "counter 0 then 1 then 0"),
            SelfTestResult.Pass(SelfTestChecks.Ground, "0.00 y under the lead"),
            SelfTestResult.Pass("Gentle curve: smooth throughout", "26 frames read back exactly; 0 snaps, 0 declared"),
            SelfTestResult.Fail("Hairpin: turns smoothly", "1 snap, 0 declared; facing turns 12.5° at 3.0156 s"),
            SelfTestResult.Pass(
                "Field of view recorded at 3° and 143°: zooms from 5° to 120° and back, no pop",
                "42 frames read back exactly; 0 snaps, 0 declared"
            ),
            SelfTestResult.Pass(
                "Watch Target played twice (pick your character as its target): cuts back once, level straight away",
                "24 frames read back exactly; 2 snaps, 2 declared"
            ),
            .. Enumerable
                .Range(8, 40)
                .Select(i =>
                    SelfTestResult.Pass($"Case {i}: smooth", "30 frames read back exactly; 0 snaps, 0 declared")
                ),
        ];
        Show(results);
        End(results);
    }

    public override string Name => "Self-test/Finished run";
}
