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
    // 0.04 y is within it, and so is any height alone.
    [InlineData(0.04f, 0f, false)]
    [InlineData(0f, 0.03f, false)]
    public void AModelMovedPastHeldIsWhereTheyAreSeen(float x, float z, bool model)
    {
        var moved = Actor + new Vector3(x, 0f, z);
        var (position, _) = SeenPlace.Of(Actor, 0f, moved, 0f);
        Assert.Equal(model ? moved : Actor, position);
    }

    [Fact]
    public void AModelRaisedAloneIsntApart()
    {
        // Only how far apart on the level counts: 1 y straight up is 0 y aside.
        var (position, _) = SeenPlace.Of(Actor, 0f, Actor + Vector3.UnitY, 0f);
        Assert.Equal(Actor, position);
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
    [InlineData(0.051f, true)]
    [InlineData(0.049f, false)]
    public void PlacesArePastHeldApartOnTheLevel(float aside, bool apart) =>
        // Along x and z at once: √(a² + a²) = a·√2, so a = aside/√2 puts them aside apart.
        Assert.Equal(
            apart,
            SeenPlace.Apart(Vector3.Zero, new Vector3(aside / MathF.Sqrt(2f), 5f, aside / MathF.Sqrt(2f)))
        );
}
