using Vista.Core.Choreography;
using Xunit;

namespace Vista.Tests.Choreography;

public class ChangePointsTests
{
    private const double Tolerance = 1e-9;

    private static ChangePoints<string> Of(params (double Time, string Value)[] points) =>
        new(points.Select(p => new ChangePoint<string>(p.Time, p.Value)));

    private static void AssertPoints(ChangePoints<string> actual, params (double Time, string Value)[] expected)
    {
        Assert.Equal(expected.Length, actual.Count);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i].Time, actual.Points[i].Time, Tolerance);
            Assert.Equal(expected[i].Value, actual.Points[i].Value);
        }
    }

    [Fact]
    public void IndexAtIsNullBeforeTheFirst()
    {
        Assert.Null(Of((1.0, "a"), (3.0, "b")).IndexAt(0.5));
    }

    [Fact]
    public void IndexAtCountsAPointAtItsOwnMoment()
    {
        var points = Of((1.0, "a"), (3.0, "b"));

        // 2.9995 is within 0.001 of 3.0, so b holds; 2.99 is 0.01 short, so a still does.
        Assert.Equal(1, points.IndexAt(3.0 - 0.0005));
        Assert.Equal(0, points.IndexAt(2.99));
    }

    [Fact]
    public void EndOfIsTheNextPointOrTheEnd()
    {
        var points = Of((1.0, "a"), (3.0, "b"));

        // a holds until b at 3; b, the last, holds until the timeline's end at 10.
        Assert.Equal(3.0, points.EndOf(0, 10.0), Tolerance);
        Assert.Equal(10.0, points.EndOf(1, 10.0), Tolerance);
    }

    [Fact]
    public void EndOfTheLastPastTheEndIsItsOwnTime()
    {
        // A last point at 12 on a timeline ending at 10 ends where it starts, at 12.
        Assert.Equal(12.0, Of((12.0, "a")).EndOf(0, 10.0), Tolerance);
    }

    [Fact]
    public void AddAtAMomentWithAPointReplacesIt()
    {
        var (points, index) = Of((1.0, "a")).Add(1.0005, "b");

        AssertPoints(points, (1.0, "b"));
        Assert.Equal(0, index);
    }

    [Fact]
    public void AddTheValueAlreadyHoldingChangesNothing()
    {
        var points = Of((1.0, "a"));

        var (result, index) = points.Add(2.0, "a");

        Assert.Same(points, result);
        Assert.Equal(-1, index);
    }

    [Fact]
    public void AddKeepsTimeOrder()
    {
        var (points, index) = Of((1.0, "a"), (3.0, "c")).Add(2.0, "b");

        AssertPoints(points, (1.0, "a"), (2.0, "b"), (3.0, "c"));
        Assert.Equal(1, index);
    }

    [Fact]
    public void AddClampsToTheTimeline()
    {
        var (points, index) = ChangePoints<string>.None.Add(-4.0, "a");
        var (same, none) = ChangePoints<string>.None.Add(double.NaN, "a");

        AssertPoints(points, (0.0, "a"));
        Assert.Equal(0, index);
        Assert.Same(ChangePoints<string>.None, same);
        Assert.Equal(-1, none);
    }

    [Fact]
    public void MovePastAnotherReorders()
    {
        var (points, index) = Of((1.0, "a"), (3.0, "b")).Move(0, 4.0);

        AssertPoints(points, (3.0, "b"), (4.0, "a"));
        Assert.Equal(1, index);
    }

    [Fact]
    public void MoveOntoAnotherReplacesIt()
    {
        var (points, index) = Of((1.0, "a"), (3.0, "b")).Move(0, 3.0);

        AssertPoints(points, (3.0, "a"));
        Assert.Equal(0, index);
    }

    [Fact]
    public void MoveToATimeNotFiniteChangesNothing()
    {
        var points = Of((1.0, "a"));

        var (result, index) = points.Move(0, double.PositiveInfinity);

        Assert.Same(points, result);
        Assert.Equal(0, index);
    }

    [Fact]
    public void MoveToJustBeforeAnotherReplacesIt()
    {
        var (points, index) = Of((1.0, "a"), (3.0, "b")).Move(0, 2.9995);

        AssertPoints(points, (2.9995, "a"));
        Assert.Equal(0, index);
    }

    [Fact]
    public void ConstructorKeepsTheLaterInTheInputEvenWithAnEarlierTime()
    {
        AssertPoints(Of((3.0005, "d"), (3.0, "c")), (3.0, "c"));
    }

    [Fact]
    public void SetAndDelete()
    {
        var points = Of((1.0, "a"), (3.0, "b"));

        AssertPoints(points.Set(0, "z"), (1.0, "z"), (3.0, "b"));
        AssertPoints(points.Delete(0), (3.0, "b"));
    }

    [Fact]
    public void ConstructorSortsAndKeepsTheLaterOfTheSameMoment()
    {
        var points = Of((3.0, "c"), (1.0, "a"), (3.0005, "d"), (double.NaN, "x"));

        AssertPoints(points, (1.0, "a"), (3.0005, "d"));
    }

    [Fact]
    public void EqualWhenSamePointsInOrder()
    {
        var one = Of((1.0, "a"), (3.0, "b"));
        var two = Of((1.0, "a"), (3.0, "b"));

        Assert.Equal(one, two);
        Assert.Equal(one.GetHashCode(), two.GetHashCode());
        Assert.NotEqual(one, Of((1.0, "a"), (3.0, "c")));
        Assert.NotEqual(one.GetHashCode(), Of((1.0, "a"), (3.0, "c")).GetHashCode());
    }
}
