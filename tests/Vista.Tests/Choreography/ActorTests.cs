using Vista.Core.Choreography;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;

namespace Vista.Tests.Choreography;

public class ActorTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    public void AMoveGoesToTheMarkNumberedByTheMovesBeforeIt(int action, int mark)
    {
        var actions = new ActorAction[] { Emote(start: 0.0), Walk(0f, 0f, 4f), Emote(), Run(0f, 0f, 8f) };

        Assert.Equal(mark, Schedule(actions).Actor.MarkOf(action));
    }
}
