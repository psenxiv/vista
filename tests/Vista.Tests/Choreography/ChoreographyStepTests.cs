using Vista.Core.Choreography;
using Vista.Core.Scenes;
using Xunit;

namespace Vista.Tests.Choreography;

public class ChoreographyStepTests
{
    private static ChoreographyStep Step(Scene scene) =>
        new(scene.Choreographies, scene.SelectedChoreographyId, null, null);

    private static Scene Two() => ChoreographyEditing.New(SceneEditing.New(), "Second");

    [Fact]
    public void StepsOfTheSameChoreographiesAndSelectionAreTheSame()
    {
        var scene = Two();
        Assert.True(Step(scene).SameAs(Step(scene)));
    }

    [Fact]
    public void AnotherSelectionIsNotTheSame()
    {
        var scene = Two();
        var other = ChoreographyEditing.Select(scene, scene.Choreographies[0].Id);
        Assert.False(Step(scene).SameAs(Step(other)));
    }

    [Fact]
    public void AnExtraChoreographyIsNotTheSame()
    {
        var scene = SceneEditing.New();
        var more = scene with
        {
            Choreographies = [.. scene.Choreographies, new SceneChoreography(Guid.NewGuid(), "Extra", null, [])],
        };
        Assert.False(Step(scene).SameAs(Step(more)));
        Assert.False(Step(more).SameAs(Step(scene)));
    }
}
