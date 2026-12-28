using System.Numerics;
using Vista.Core.Editing;
using Xunit;

namespace Vista.Tests.Editing;

public class ShapeSelectionTests
{
    private static readonly Vector3 Anchor = new(1f, 2f, 3f);
    private static readonly Vector3 Spot = new(4f, 5f, 6f);

    [Fact]
    public void AShapeStartsWithItsAnchorSelectedAndItsLookAtPointToClick()
    {
        var selection = new ShapeSelection();

        Assert.False(selection.LookAt);
        Assert.Equal(Spot, selection.Other(Anchor, Spot));
    }

    [Fact]
    public void SwitchingSelectsTheOtherAndBack()
    {
        var selection = new ShapeSelection();

        selection.Switch();
        Assert.True(selection.LookAt);
        Assert.Equal(Anchor, selection.Other(Anchor, Spot));

        selection.Switch();
        Assert.False(selection.LookAt);
    }

    [Fact]
    public void AnAnchorAloneLeavesNothingElseToClick() => Assert.Null(new ShapeSelection().Other(Anchor, spot: null));

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void TheLookAtPointStaysSelectedOnlyWhileItShows(bool shown, bool selected)
    {
        var selection = new ShapeSelection();
        selection.Switch();

        selection.Keep(shown);

        Assert.Equal(selected, selection.LookAt);
    }

    [Fact]
    public void AShownLookAtPointIsNotSelectedByItself()
    {
        var selection = new ShapeSelection();

        selection.Keep(lookAtShown: true);

        Assert.False(selection.LookAt);
    }
}
