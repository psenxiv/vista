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
        // Row 3 is a second Wave, left out of searches but still found by its id.
        Assert.Equal(new Item(3, "Wave"), catalogue.Find(3));
        Assert.Null(catalogue.Find(9));
    }

    [Fact]
    public void OnlyOfferedOnesAreSearchedButAllAreFound()
    {
        // Stand Up 51 and 53 share a name and neither is offered; Wave is.
        var catalogue = new Catalogue<Item>(
            [new Item(51, "Stand Up"), new Item(53, "Stand Up"), new Item(16, "Wave")],
            i => i.Id,
            i => i.Name,
            i => i.Id == 16
        );

        Assert.Equal([new Item(16, "Wave")], catalogue.Search(""));
        Assert.Empty(catalogue.Search("Stand"));
        Assert.Equal(new Item(51, "Stand Up"), catalogue.Find(51));
        Assert.Equal(new Item(53, "Stand Up"), catalogue.Find(53));
    }

    [Fact]
    public void ANameIsKeptForTheFirstOfferedOne()
    {
        // The first Wave (1) isn't offered, so the second (3) is the Wave searched.
        var catalogue = new Catalogue<Item>(
            [new Item(1, "Wave"), new Item(3, "Wave")],
            i => i.Id,
            i => i.Name,
            i => i.Id != 1
        );

        Assert.Equal([new Item(3, "Wave")], catalogue.Search("wave"));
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
