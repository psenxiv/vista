using System.Numerics;
using Vista.Core.Editing;
using Xunit;

namespace Vista.Tests.Editing;

public class DoubleClickTests
{
    private readonly DoubleClick clicks = new();

    [Theory]
    // Up to 0.3 s and 6 px apart.
    [InlineData(0f, 0.1, true)]
    [InlineData(6f, 0.3, true)]
    [InlineData(6.1f, 0.1, false)]
    [InlineData(0f, 0.31, false)]
    public void ASecondClickSoonAndNearIsADoubleClick(float away, double later, bool doubles)
    {
        Assert.False(clicks.Click(Vector2.Zero, 0.0));
        Assert.Equal(doubles, clicks.Click(new Vector2(0f, away), later));
    }

    [Fact]
    public void AThirdIsAFirstAgain()
    {
        clicks.Click(Vector2.Zero, 0.0);
        clicks.Click(Vector2.Zero, 0.1);

        Assert.False(clicks.Click(Vector2.Zero, 0.2));
        Assert.True(clicks.Click(Vector2.Zero, 0.3));
    }

    [Fact]
    public void OneTooLateIsAFirst()
    {
        clicks.Click(Vector2.Zero, 0.0);
        clicks.Click(Vector2.Zero, 1.0);

        Assert.True(clicks.Click(Vector2.Zero, 1.2));
    }

    [Fact]
    public void ResetForgetsTheFirst()
    {
        clicks.Click(Vector2.Zero, 0.0);
        clicks.Reset();

        Assert.False(clicks.Click(Vector2.Zero, 0.1));
    }
}
