using System.Numerics;
using Vista.Core.Choreography;
using Xunit;

namespace Vista.Tests.Choreography;

public class SeenPlaceTests
{
    private static readonly Vector3 Actor = new(10f, 2f, -4f);

    [Theory]
    // 0.06 y aside is past the 0.05 y an actor is left from where it's put: the model was moved.
    [InlineData(0.06f, 0f, true)]
    [InlineData(0f, -0.06f, true)]
    // 0.04 y and 0.03 y aside are within it.
    [InlineData(0.04f, 0f, false)]
    [InlineData(0f, 0.03f, false)]
    public void AModelMovedPastHeldIsWhereTheyAreSeen(float x, float z, bool model)
    {
        var moved = Actor + new Vector3(x, 0f, z);
        var (position, _) = SeenPlace.Of(Actor, 0f, moved, 0f);
        Assert.Equal(model ? moved : Actor, position);
    }

    [Fact]
    public void AModelRaisedAloneIsWhereTheyAreSeen()
    {
        // 1 y straight up is 1 y apart, past the 0.05 y held: the actor's height of 2 y and 1 y more.
        var (position, _) = SeenPlace.Of(Actor, 0f, Actor + Vector3.UnitY, 0f);
        Assert.Equal(new Vector3(10f, 3f, -4f), position);
    }

    [Theory]
    // 0.03 rad is past the 0.02 rad a model faces from its actor when it's been turned.
    [InlineData(1f, 1.03f, 1.03f)]
    [InlineData(1f, 0.97f, 0.97f)]
    // 0.01 rad is within it.
    [InlineData(1f, 1.01f, 1f)]
    // Across the wrap: π − 0.005 and −π + 0.005 are 0.01 rad apart the short way, which is within it.
    [InlineData(3.13659265f, -3.13659265f, 3.13659265f)]
    // π − 0.02 and −π + 0.02 are 0.04 rad apart the short way, which is past it.
    [InlineData(3.12159265f, -3.12159265f, -3.12159265f)]
    public void AModelTurnedPastTurnedIsTheWayTheyFace(float actor, float model, float facing)
    {
        var (_, rotation) = SeenPlace.Of(Actor, actor, Actor, model);
        Assert.Equal(facing, rotation, 0.0001f);
    }

    [Theory]
    // Along (1, 2, 2)/3, which is 1 long: 0.051 y apart, though √(0.017² + 0.034²) = 0.038 y on the level.
    [InlineData(0.017f, 0.034f, 0.034f, true)]
    // The same way down.
    [InlineData(0.017f, -0.034f, 0.034f, true)]
    // 0.048 y apart the same way.
    [InlineData(0.016f, 0.032f, 0.032f, false)]
    // Straight up alone, either side of 0.05 y.
    [InlineData(0f, 0.051f, 0f, true)]
    [InlineData(0f, 0.049f, 0f, false)]
    public void PlacesArePastHeldApartInAnyDirection(float x, float y, float z, bool apart) =>
        Assert.Equal(apart, SeenPlace.Apart(Vector3.Zero, new Vector3(x, y, z)));
}
