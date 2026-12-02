using Vista.Core.Scenes;
using Xunit;

namespace Vista.Tests.Scenes;

public class SceneNamesTests
{
    private const string Unusable = "That name can't be used as a file name.";

    [Theory]
    [InlineData("Scene 1")]
    [InlineData("  Scene 1  ")]
    [InlineData("Scene.x")]
    [InlineData("COM10")]
    [InlineData("CONSOLE")]
    public void ValidNamesHaveNoRefusal(string name) => Assert.Null(SceneNames.Refusal(name));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AnEmptyNameAsksForOne(string name) => Assert.Equal("Enter a name.", SceneNames.Refusal(name));

    [Fact]
    public void LengthIsCountedAfterTrimming()
    {
        Assert.Null(SceneNames.Refusal(new string('a', 100)));
        Assert.Null(SceneNames.Refusal($"  {new string('a', 100)}  "));
        Assert.Equal("That name is too long.", SceneNames.Refusal(new string('a', 101)));
    }

    [Theory]
    [InlineData("a<b")]
    [InlineData("a>b")]
    [InlineData("a:b")]
    [InlineData("a\"b")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("a|b")]
    [InlineData("a?b")]
    [InlineData("a*b")]
    [InlineData("a\tb")]
    [InlineData("a\u0001b")]
    [InlineData("Scene.")]
    [InlineData("Scene. ")]
    [InlineData("CON")]
    [InlineData("prn")]
    [InlineData("Aux")]
    [InlineData("nul")]
    [InlineData("com1")]
    [InlineData("COM9")]
    [InlineData("lpt1")]
    [InlineData("LPT9")]
    [InlineData(" CON ")]
    public void FileNameUnsafeNamesAreRefused(string name) => Assert.Equal(Unusable, SceneNames.Refusal(name));

    [Theory]
    [InlineData("##")]
    [InlineData("Take ##2")]
    [InlineData("a##b")]
    public void NamesContainingADoubleHashAreRefused(string name) =>
        Assert.Equal("That name can't contain ##.", SceneNames.Refusal(name));

    [Fact]
    public void TakenIgnoresCaseAndSurroundingSpace()
    {
        string[] existing = ["Scene 1", "Dolly"];

        Assert.True(SceneNames.Taken("scene 1", existing));
        Assert.True(SceneNames.Taken(" DOLLY ", existing));
        Assert.False(SceneNames.Taken("Scene 2", existing));
    }

    [Fact]
    public void NextFreeTakesTheFirstUnusedNumberFromOne()
    {
        Assert.Equal("Scene 1", SceneNames.NextFree("Scene", []));
        Assert.Equal("Scene 1", SceneNames.NextFree("Scene", ["Scene 2"]));
        Assert.Equal("Scene 3", SceneNames.NextFree("Scene", ["Scene 1", "scene 2"]));
    }

    [Fact]
    public void NumberedKeepsAFreeNameAndOtherwiseNumbersFromTwo()
    {
        // Free: kept as it is.
        Assert.Equal("Crane", SceneNames.Numbered("Crane", ["Dolly"]));
        // Taken: "Crane 2" is the first number tried.
        Assert.Equal("Crane 2", SceneNames.Numbered("Crane", ["Crane"]));
        // Taken ignoring case, both the name and "Crane 2".
        Assert.Equal("Crane 3", SceneNames.Numbered("Crane", ["CRANE", "crane 2"]));
        // Several taken in a row.
        Assert.Equal("Crane 4", SceneNames.Numbered("Crane", ["Crane", "Crane 2", "Crane 3"]));
        // A gap: "Crane 2" is free though "Crane 3" is taken.
        Assert.Equal("Crane 2", SceneNames.Numbered("Crane", ["Crane", "Crane 3"]));
        // Only a numbered name taken: the plain name is still free.
        Assert.Equal("Crane", SceneNames.Numbered("Crane", ["Crane 2"]));
    }

    [Fact]
    public void CopyOfAddsCopyThenNumbersFromTwo()
    {
        Assert.Equal("Dolly copy", SceneNames.CopyOf("Dolly", ["Dolly"]));
        Assert.Equal("Dolly copy 2", SceneNames.CopyOf("Dolly", ["Dolly", "Dolly copy"]));
        Assert.Equal("Dolly copy 3", SceneNames.CopyOf("Dolly", ["dolly COPY", "Dolly copy 2"]));
    }

    // A preset name is checked by the name rules alone, and replaces a taken one (trimmed, ignoring case) only when usable.

    [Fact]
    public void APresetNameReplacesATakenOneOnlyWhenUsable()
    {
        Assert.Equal((null, true), SceneNames.PresetCheck("Dusk ", ["dusk"]));
        Assert.Equal((null, false), SceneNames.PresetCheck("Dawn", ["Dusk"]));
        Assert.Equal(("Enter a name.", false), SceneNames.PresetCheck("  ", ["Dusk"]));
        Assert.Equal((Unusable, false), SceneNames.PresetCheck("a/b", ["a/b"]));
    }

    [Fact]
    public void ATooLongNameIsRefusedForItsLengthBeforeItBeingTaken()
    {
        var name = new string('a', 101);
        Assert.Equal("That name is too long.", SceneNames.ListRefusal(name, [name], null, "Taken."));
        Assert.Equal("Taken.", SceneNames.ListRefusal("Dusk", ["dusk"], null, "Taken."));
    }
}
