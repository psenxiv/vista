using Vista.Core.Session;
using Xunit;

namespace Vista.Tests.Session;

public class EditOrderTests
{
    [Theory]
    [InlineData(5L, 4L, true)]
    [InlineData(4L, 5L, false)]
    [InlineData(5L, null, true)]
    [InlineData(null, 5L, false)]
    [InlineData(null, null, false)]
    public void TheHistoryWithTheLaterStepGoesFirst(long? stamp, long? other, bool first) =>
        Assert.Equal(first, EditOrder.GoesFirst(stamp, other));
}
