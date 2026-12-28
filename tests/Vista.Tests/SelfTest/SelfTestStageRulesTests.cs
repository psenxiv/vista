#if DEBUG
using System.Numerics;
using Vista.Core.SelfTest;
using Xunit;

namespace Vista.Tests.SelfTest;

public class SelfTestStageRulesTests
{
    private static readonly (string, float?)[] Level = [("Lead's start", 0f), ("Lead's mark 1", 0f)];

    /// <summary>A character at (1, 2, 3) facing 0.5 rad, their model on them, standing in animation 3.</summary>
    private static readonly ActorRead Standing = new(
        new Vector3(1f, 2f, 3f),
        0.5f,
        new Vector3(1f, 2f, 3f),
        0.5f,
        Vector3.Zero,
        1,
        0,
        3
    );

    /// <summary>A character at the origin facing 0, their model on them.</summary>
    private static readonly ActorRead AtOrigin = new(Vector3.Zero, 0f, Vector3.Zero, 0f, Vector3.Zero, 1, 0, 3);

    private static void Passes(string check, string detail, SelfTestResult result) =>
        Assert.Equal(new SelfTestResult(check, SelfTestOutcome.Pass, detail), result);

    private static void Fails(string check, string detail, SelfTestResult result) =>
        Assert.Equal(new SelfTestResult(check, SelfTestOutcome.Fail, detail), result);

    // The feet are at 0, so the ground's height is minus how far under the lead it is; the limit is 0.05.
    [Theory]
    [InlineData(0f, "0.00 y under the lead")]
    [InlineData(-0.05f, "0.05 y under the lead")]
    [InlineData(0.05f, "0.05 y above the lead")]
    public void GroundWithinTheLimitUnderTheLeadPasses(float ground, string detail) =>
        Passes("ground", detail, SelfTestStageRules.Ground(0f, ground, Level));

    [Theory]
    [InlineData(-0.051f, "0.051 y under the lead, expected within 0.05 y")]
    [InlineData(0.051f, "0.051 y above the lead, expected within 0.05 y")]
    // Always to the millimetre.
    [InlineData(-1.25f, "1.250 y under the lead, expected within 0.05 y")]
    public void GroundJustPastTheLimitUnderTheLeadFails(float ground, string detail) =>
        Fails("ground", detail, SelfTestStageRules.Ground(0f, ground, Level));

    [Fact]
    public void GroundAtTheLimitAtEveryPlacePasses() =>
        Passes(
            "ground",
            "0.00 y under the lead",
            SelfTestStageRules.Ground(0f, 0f, [("Lead's start", 1f), ("Lead's mark 1", -1f)])
        );

    [Fact]
    public void TheFirstPlaceTooHighOrLowIsNamed() =>
        Fails(
            "ground",
            "1.001 y under the lead at Lead's mark 1, expected within 1 y",
            SelfTestStageRules.Ground(0f, 0f, [("Lead's start", 1f), ("Lead's mark 1", -1.001f), ("Lead's mark 2", 5f)])
        );

    [Fact]
    public void PlacesAreMeasuredFromTheLeadsHeight() =>
        // 12.5 is 2.5 above feet at 10.
        Fails(
            "ground",
            "2.500 y above the lead at Lead's start, expected within 1 y",
            SelfTestStageRules.Ground(10f, 10f, [("Lead's start", 12.5f)])
        );

    [Fact]
    public void APlaceWithNoGroundIsNamed() =>
        Fails(
            "ground",
            "no ground found at Lead's mark 1",
            SelfTestStageRules.Ground(0f, 0f, [("Lead's start", 0f), ("Lead's mark 1", null)])
        );

    [Fact]
    public void MissingGroundReadingsFail()
    {
        Fails("ground", "the lead's height not read", SelfTestStageRules.Ground(null, 0f, Level));
        Fails("ground", "no ground found under the lead", SelfTestStageRules.Ground(0f, null, Level));
        Fails("ground", "starts and marks not read", SelfTestStageRules.Ground(0f, 0f, []));
    }

    [Fact]
    public void PlacingAtTheLimitsPasses() =>
        // Off by exactly the 0.01 y, 0.01 rad and 0.05 y limits, each in a place of its own.
        Passes(
            "placing",
            "3 of 3 places; actor within 0.010 y and 0.010 rad, model within 0.050 y",
            SelfTestStageRules.Placing([
                (new Vector3(0.01f, 0f, 0f), 0f, AtOrigin),
                (Vector3.Zero, 0.01f, AtOrigin),
                (Vector3.Zero, 0f, AtOrigin with { ModelPosition = new Vector3(0f, 0.05f, 0f) }),
            ])
        );

    [Fact]
    public void AnActorOffTheirPlaceFailsNamingThePlace() =>
        Fails(
            "placing",
            "place 2: actor 0.011 y off, expected within 0.01 y",
            SelfTestStageRules.Placing([
                (Vector3.Zero, 0f, AtOrigin),
                (Vector3.Zero, 0f, AtOrigin with { Position = new Vector3(0f, 0f, 0.011f) }),
            ])
        );

    [Fact]
    public void AnActorTurnedTooFarFails() =>
        Fails(
            "placing",
            "place 1: actor turned 0.011 rad off, expected within 0.01 rad",
            SelfTestStageRules.Placing([(Vector3.Zero, 0f, AtOrigin with { Rotation = -0.011f })])
        );

    [Fact]
    public void AnActorTurnedTooFarIsNamedBeforeTheirModel() =>
        Fails(
            "placing",
            "place 1: actor turned 0.011 rad off, expected within 0.01 rad",
            SelfTestStageRules.Placing([
                (Vector3.Zero, 0f, AtOrigin with { Rotation = -0.011f, ModelPosition = Vector3.UnitY }),
            ])
        );

    [Fact]
    public void FacingsEitherSideOfHalfATurnAreClose() =>
        // 3.14 and -3.14 are 2π - 6.28 = 0.0032 rad apart the short way.
        Passes(
            "placing",
            "1 of 1 places; actor within 0.000 y and 0.003 rad, model within 0.000 y",
            SelfTestStageRules.Placing([(Vector3.Zero, 3.14f, AtOrigin with { Rotation = -3.14f })])
        );

    [Fact]
    public void AModelOffItsActorFails() =>
        Fails(
            "placing",
            "place 1: model 0.051 y off, expected within 0.05 y",
            SelfTestStageRules.Placing([
                (Vector3.Zero, 0f, AtOrigin with { ModelPosition = new Vector3(0f, 0.051f, 0f) }),
            ])
        );

    [Fact]
    public void AModelIsExpectedAtItsDrawOffsetTurnedWithTheActor()
    {
        // Facing a quarter turn (π/2), an actor's forward (+Z) is +X and their +X is -Z, so an offset of
        // (1, 2, 3) draws the model at (3, 2, -1).
        var turned = AtOrigin with
        {
            Rotation = MathF.PI / 2f,
            DrawOffset = new Vector3(1f, 2f, 3f),
        };

        Passes(
            "placing",
            "1 of 1 places; actor within 0.000 y and 0.000 rad, model within 0.000 y",
            SelfTestStageRules.Placing([
                (Vector3.Zero, MathF.PI / 2f, turned with { ModelPosition = new Vector3(3f, 2f, -1f) }),
            ])
        );
        // Left on the actor it's √(1 + 4 + 9) = 3.742 away.
        Fails(
            "placing",
            "place 1: model 3.742 y off, expected within 0.05 y",
            SelfTestStageRules.Placing([(Vector3.Zero, MathF.PI / 2f, turned)])
        );
    }

    [Fact]
    public void MissingPlacingReadingsFail()
    {
        Fails(
            "placing",
            "place 2: not read",
            SelfTestStageRules.Placing([(Vector3.Zero, 0f, AtOrigin), (Vector3.Zero, 0f, null)])
        );
        Fails("placing", "not read", SelfTestStageRules.Placing([]));
    }

    [Fact]
    public void AReadingThatIsntANumberFails() =>
        Fails(
            "placing",
            "place 1: actor NaN y off, expected within 0.01 y",
            SelfTestStageRules.Placing([
                (Vector3.Zero, 0f, AtOrigin with { Position = new Vector3(float.NaN, 0f, 0f) }),
            ])
        );

    [Fact]
    public void ModelsPutBackWithinTheLimitPass() =>
        Passes(
            "model put back",
            "2 of 2 moves put back, within 0.050 y",
            SelfTestStageRules.ModelPutBack([
                (Vector3.UnitY, Vector3.Zero, new Vector3(0f, 0.05f, 0f)),
                (Vector3.UnitX, Vector3.Zero, Vector3.Zero),
            ])
        );

    [Fact]
    public void AModelNotPutBackFailsWithTheDistanceLeft() =>
        Fails(
            "model put back",
            "move 2: model 1.000 y off, expected within 0.05 y",
            SelfTestStageRules.ModelPutBack([
                (Vector3.UnitY, Vector3.Zero, Vector3.Zero),
                (Vector3.UnitX, Vector3.Zero, Vector3.UnitX),
            ])
        );

    [Fact]
    public void AModelThatNeverMovedProvesNothingAndFails() =>
        Fails(
            "model put back",
            "move 1: the model didn't move",
            SelfTestStageRules.ModelPutBack([(Vector3.Zero, Vector3.Zero, Vector3.Zero)])
        );

    [Fact]
    public void MissingModelReadingsFail()
    {
        Fails(
            "model put back",
            "move 1: not read",
            SelfTestStageRules.ModelPutBack([(null, Vector3.Zero, Vector3.Zero)])
        );
        Fails(
            "model put back",
            "move 1: not read",
            SelfTestStageRules.ModelPutBack([(Vector3.UnitY, Vector3.Zero, null)])
        );
        Fails("model put back", "not read", SelfTestStageRules.ModelPutBack([]));
        Fails("model seen", "move 1: not read", SelfTestStageRules.ModelSeen([(Vector3.UnitY, null)]));
        Fails("model seen", "not read", SelfTestStageRules.ModelSeen([]));
    }

    [Fact]
    public void ModelsSeenWithinTheLimitPass() =>
        Passes(
            "model seen",
            "2 of 2 moves seen, within 0.050 y",
            SelfTestStageRules.ModelSeen([(Vector3.Zero, new Vector3(0.05f, 0f, 0f)), (Vector3.UnitX, Vector3.UnitX)])
        );

    [Fact]
    public void AModelNotSeenFailsSayingWhatWasSeen() =>
        // The model was put a yalm above the actor at (1, 2, 3), who was seen instead.
        Fails(
            "model seen",
            "move 1: seen at (1.00, 2.00, 3.00), 1.000 y from the model at (1.00, 3.00, 3.00), expected within 0.05 y",
            SelfTestStageRules.ModelSeen([(new Vector3(1f, 3f, 3f), new Vector3(1f, 2f, 3f))])
        );

    [Fact]
    public void ALeadLeftAsTheyWerePasses() =>
        Passes(
            "letting go",
            "place, facing, model, draw offset, mode and animation as they were",
            SelfTestStageRules.LettingGo(Standing, Standing)
        );

    [Fact]
    public void LettingGoAtTheLimitsPasses() =>
        // From the origin: 0.01 y, 0.01 rad, model 0.05 y and 0.01 rad, draw offset 0.01 y.
        Passes(
            "letting go",
            "place, facing, model, draw offset, mode and animation as they were",
            SelfTestStageRules.LettingGo(
                AtOrigin,
                new ActorRead(
                    new Vector3(0.01f, 0f, 0f),
                    0.01f,
                    new Vector3(0f, 0.05f, 0f),
                    0.01f,
                    new Vector3(0f, 0f, 0.01f),
                    1,
                    0,
                    3
                )
            )
        );

    // Every field of the last reading differs from AtOrigin; each row before it puts the earlier ones right.
    public static TheoryData<ActorRead, string> Differences
    {
        get
        {
            var animation = AtOrigin with { Timeline = 13 };
            var parameter = animation with { ModeParam = 2 };
            var mode = parameter with { Mode = 11 };
            var offset = mode with { DrawOffset = new Vector3(0.011f, 0f, 0f) };
            var modelFacing = offset with { ModelFacing = 0.011f };
            var model = modelFacing with { ModelPosition = new Vector3(0f, 0.051f, 0f) };
            var facing = model with { Rotation = 0.011f };
            var place = facing with { Position = new Vector3(0f, 0f, 0.011f) };
            return new()
            {
                { animation, "animation 13, was 3" },
                { parameter, "mode 1's parameter 2, was 0" },
                { mode, "mode 11, was 1" },
                { offset, "draw offset 0.011 y off, expected within 0.01 y" },
                { modelFacing, "model turned 0.011 rad off, expected within 0.01 rad" },
                { model, "model 0.051 y off, expected within 0.05 y" },
                { facing, "actor turned 0.011 rad off, expected within 0.01 rad" },
                { place, "actor 0.011 y off, expected within 0.01 y" },
            };
        }
    }

    [Theory]
    [MemberData(nameof(Differences))]
    public void LettingGoNamesTheFirstThingThatDiffers(ActorRead after, string detail) =>
        Fails("letting go", detail, SelfTestStageRules.LettingGo(AtOrigin, after));

    [Fact]
    public void MissingLettingGoReadingsFail()
    {
        Fails("letting go", "not read before taking hold", SelfTestStageRules.LettingGo(null, Standing));
        Fails("letting go", "not read after letting go", SelfTestStageRules.LettingGo(Standing, null));
    }
}
#endif
