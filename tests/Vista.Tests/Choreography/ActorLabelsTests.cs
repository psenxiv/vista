using System.Numerics;
using Vista.Core.Choreography;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;

namespace Vista.Tests.Choreography;

public class ActorLabelsTests
{
    private const string Taken = "An actor with that name exists.";

    // Three listed rows, shown as "Wol", "Lead" (Wol's copy, labelled) and "Mira Vale".
    private static (ActorRows Rows, int Wol, int Lead, int Mira) Three()
    {
        var rows = new ActorRows();
        var wol = rows.Add(Someone, Waving());
        var lead = rows.Add(Someone, Waving("Lead"));
        var mira = rows.Add(Someone with { Name = "Mira Vale" }, Waving());
        return (rows, wol, lead, mira);
    }

    private static ActorSchedule Waving(string? label = null) =>
        new(new Actor(Vector3.Zero, 0f, [Emote(start: 0.0)]) { Label = label }, Runs);

    private static string? LabelOf(ActorRows rows, int id) => rows.Find(id)!.Schedule.Actor.Label;

    [Fact]
    public void TheLabelIsShownInPlaceOfTheDefaultName()
    {
        Assert.Equal("Lead", ActorLabels.Shown("Lead", "Wol"));
        Assert.Equal("Wol", ActorLabels.Shown(null, "Wol"));
    }

    [Fact]
    public void ARowShowsItsLabelOrItsCharactersName()
    {
        var (rows, wol, lead, _) = Three();
        // A character with no name goes by their index, 201.
        var nameless = rows.Add(Someone with { Name = "" }, Waving());

        Assert.Equal("Wol", rows.Find(wol)!.ShownName);
        Assert.Equal("Lead", rows.Find(lead)!.ShownName);
        Assert.Equal("Character 201", rows.Find(nameless)!.ShownName);
    }

    [Theory]
    // Another's label, in any case and with space round it.
    [InlineData("Lead", Taken)]
    [InlineData(" lEAD ", Taken)]
    // Another's default name.
    [InlineData("mira vale", Taken)]
    // Nobody's.
    [InlineData("Partner", null)]
    // Clearing is never refused.
    [InlineData("", null)]
    [InlineData("   ", null)]
    // Whole names are compared.
    [InlineData("Lea", null)]
    public void ALabelAnotherActorShowsIsRefused(string label, string? refusal)
    {
        var (rows, wol, _, _) = Three();

        Assert.Equal(refusal, rows.LabelRefusal(wol, label));
    }

    [Fact]
    public void AnActorsOwnNamesArentRefusedThem()
    {
        var (rows, wol, lead, mira) = Three();

        Assert.Null(rows.LabelRefusal(lead, "LEAD"));
        Assert.Null(rows.LabelRefusal(mira, "Mira Vale"));
        // The labelled copy's default name is still shown for the other Wol.
        Assert.Equal(Taken, rows.LabelRefusal(lead, "Wol"));
        // And a default name a label hides isn't shown for anyone.
        rows.SetLabel(wol, "Partner");
        Assert.Null(rows.LabelRefusal(mira, "Wol"));
    }

    [Fact]
    public void ACharacterNotOnTheTimelineTakesNoLabel()
    {
        var (rows, wol, _, _) = Three();
        rows.Add(Someone with { Name = "Bard" }, Schedule([]));

        Assert.Null(rows.LabelRefusal(wol, "Bard"));
    }

    [Theory]
    // At most 32 characters, counted without the space round them.
    [InlineData(32, null)]
    [InlineData(33, "That name is too long.")]
    public void ALabelIsAtMostThirtyTwoCharacters(int length, string? refusal) =>
        Assert.Equal(refusal, ActorLabels.Refusal($" {new string('a', length)} ", []));

    [Fact]
    public void ATooLongLabelAnotherActorShowsIsRefusedForItsLength()
    {
        // A character's own name may be longer than a label can be.
        var name = new string('a', 33);

        Assert.Equal("That name is too long.", ActorLabels.Refusal(name, [name]));
    }

    [Theory]
    [InlineData("  Partner ", "Partner")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    public void ALabelIsTrimmedAndABlankOneClears(string label, string? kept)
    {
        var (rows, _, lead, _) = Three();

        Assert.Null(rows.SetLabel(lead, label));

        Assert.Equal(kept, LabelOf(rows, lead));
    }

    [Fact]
    public void ARefusedLabelChangesNothing()
    {
        var (rows, wol, _, _) = Three();
        var version = rows.Version;

        Assert.Equal(Taken, rows.SetLabel(wol, "lead"));

        Assert.Null(LabelOf(rows, wol));
        Assert.Equal(version, rows.Version);
    }

    [Fact]
    public void ALabelIsAChangeOnlyWhenItsAnother()
    {
        var (rows, _, lead, _) = Three();
        var version = rows.Version;

        rows.SetLabel(lead, "Lead ");
        Assert.Equal(version, rows.Version);

        rows.SetLabel(lead, "LEAD");
        Assert.Equal(version + 1, rows.Version);
        Assert.Equal("LEAD", LabelOf(rows, lead));
    }

    [Fact]
    public void ALabelLeavesTheSelectionAndThePlacingAlone()
    {
        var rows = new ActorRows();
        var looking = new Actor(Vector3.Zero, 0f, [])
        {
            Targets = new ChangePoints<ActorTarget>([new ChangePoint<ActorTarget>(1.0, ActorTarget.Camera)]),
        };
        // Listed by a flag alone, not placed.
        var flagged = rows.Add(Someone, new ActorSchedule(looking, Runs));
        var waving = rows.Add(Someone, Waving());
        rows.SelectFlag(flagged, new FlagAt(FlagLane.Target, 0));

        rows.SetLabel(flagged, "Lead");
        rows.SetLabel(waving, "Partner");

        Assert.Equal(flagged, rows.Selected?.Id);
        Assert.Equal(new FlagAt(FlagLane.Target, 0), rows.SelectedFlag);
        Assert.False(rows.Find(flagged)!.Placed);
    }

    [Fact]
    public void AnotherCharacterGivenTheActionsKeepsTheLabel()
    {
        var (rows, _, lead, _) = Three();

        rows.Reassign(lead, Someone with { Name = "Bard" }, Runs);

        Assert.Equal("Lead", rows.Find(lead)!.ShownName);
        rows.SetLabel(lead, "");
        Assert.Equal("Bard", rows.Find(lead)!.ShownName);
    }

    [Fact]
    public void EntriesThatOnlyDifferInTheirLabelsAreNotTheSame()
    {
        var plain = new ActorEntry(1, Someone, new Actor(Vector3.Zero, 0f, []));

        Assert.False(plain.SameActions(plain with { Actor = plain.Actor with { Label = "Lead" } }));
    }
}
