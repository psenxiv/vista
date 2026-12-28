#if DEBUG
using System.Text.Json;
using Vista.Core.Scenes;
using Vista.Core.SelfTest;
using Vista.Tests.Regression;
using Xunit;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.SelfTest;

public class SelfTestCaseTests
{
    [Fact]
    public void ACaseIsReadWithItsNameAndSnaps() =>
        Assert.Equal(
            [new SelfTestCase("Pan at 3°", 0), new SelfTestCase("Whip", 2)],
            SelfTestCase.Read("""[{"name": "Pan at 3\u00B0", "snaps": 0}, {"name": "Whip", "snaps": 2}]""")
        );

    [Fact]
    public void AListThatLacksANumberIsRefused() =>
        Assert.Throws<JsonException>(() => SelfTestCase.Read("""[{"name": "Whip"}]"""));

    [Fact]
    public void AnEmptyFileIsRefusedSayingSo() =>
        Assert.Equal("The file is empty.", Assert.Throws<JsonException>(() => SelfTestCase.Read("null")).Message);

    [Fact]
    public void TheCasesFileMatchesTheScenesPlaylistEntryForEntry()
    {
        var scene = SceneJson.Read(File.ReadAllText(RegressionScene.FilePath()));
        var cases = SelfTestCase.Read(File.ReadAllText(RegressionScene.CasesFilePath()));

        Assert.Equal(Entries(scene).Select(e => SceneEditing.Get(scene, e.TrackId).Name), cases.Select(c => c.Name));
        // The two straight doublebacks and the hairpin crossing itself turn round once each; the Watch Target repeat cuts its place and its facing.
        Assert.Equal(
            [(11, 1), (12, 1), (20, 1), (27, 2)],
            cases.Select((c, i) => (i, c.Snaps)).Where(x => x.Snaps != 0)
        );
    }
}
#endif
