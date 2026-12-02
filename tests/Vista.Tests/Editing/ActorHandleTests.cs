using System.Numerics;
using Vista.Core.Editing;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Editing;

public class ActorHandleTests
{
    private const float Tolerance = 1e-5f;

    private static void Is(Vector3 position, float rotation, bool moves, ActorHandle handle)
    {
        Near(position, handle.Position, Tolerance);
        Assert.Equal(rotation, handle.Rotation, Tolerance);
        Assert.Equal(moves, handle.Moves);
    }

    [Fact]
    public void WithNoActionItIsOnTheStartWithArrows() =>
        // The actor starts at the origin, turned 0.5.
        Is(Vector3.Zero, 0.5f, true, ActorHandle.Of(Schedule([Walk(0f, 0f, 4f)], rotation: 0.5f), null));

    [Fact]
    public void OnAMoveItIsOnTheMarkWithArrows() =>
        Is(new Vector3(2f, 0f, 4f), 1f, true, ActorHandle.Of(Schedule([Walk(2f, 0f, 4f, rotation: 1f)]), 0));

    [Fact]
    public void OnAnEmoteItIsWhereTheEmoteIsDoneWithoutArrows() =>
        // Walked to (0, 0, 4) first, and turned there to the emote's own 1 before it's done.
        Is(new Vector3(0f, 0f, 4f), 1f, false, ActorHandle.Of(Schedule([Walk(0f, 0f, 4f), Emote(rotation: 1f)]), 1));

    [Fact]
    public void AnEmoteWithNoRotationShowsTheWayTheActorFaces() =>
        // Nothing turns them from their start, 0.5.
        Is(Vector3.Zero, 0.5f, false, ActorHandle.Of(Schedule([Emote()], rotation: 0.5f), 0));
}
