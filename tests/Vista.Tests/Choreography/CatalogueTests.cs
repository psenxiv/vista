using Vista.Core.Choreography;
using Xunit;

namespace Vista.Tests.Choreography;

public class CatalogueTests
{
    private sealed record Item(uint Id, string Name);

    // Given in row order: Wave (1), Dance (2), a second Wave (3), Bow (4).
    private static Catalogue<Item> Four() =>
        new(
            [new Item(1, "Wave"), new Item(2, "Dance"), new Item(3, "Wave"), new Item(4, "Bow")],
            i => i.Id,
            i => i.Name
        );

    [Fact]
    public void TheFirstOfEachNameIsKeptInNameOrder() =>
        // The second Wave (3) goes; the rest sort Bow, Dance, Wave.
        Assert.Equal([new Item(4, "Bow"), new Item(2, "Dance"), new Item(1, "Wave")], Four().Search(""));

    [Fact]
    public void FindGivesTheOneWithTheId()
    {
        var catalogue = Four();

        Assert.Equal(new Item(2, "Dance"), catalogue.Find(2));
        // Row 3 was a second Wave, so it wasn't kept.
        Assert.Null(catalogue.Find(3));
        Assert.Null(catalogue.Find(9));
    }

    [Fact]
    public void SearchFindsByName()
    {
        var catalogue = Four();

        Assert.Equal([new Item(2, "Dance")], catalogue.Search("anc"));
        Assert.Equal([new Item(1, "Wave")], catalogue.Search("WAVE"));
        Assert.Equal(3, catalogue.Search("").Count);
    }
}
