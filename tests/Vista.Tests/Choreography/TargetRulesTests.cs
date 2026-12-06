using System.Numerics;
using Vista.Core.Choreography;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;

namespace Vista.Tests.Choreography;

public class TargetRulesTests
{
    private static readonly TargetRow RowTwo = new(2);

    /// <summary>Row 2 stands at (3, 0, 3); nothing else has a place.</summary>
    private static Vector3? Places(ActorTarget target, double time) =>
        target == RowTwo ? new Vector3(3f, 0f, 3f) : null;

    /// <summary>An actor at the origin facing +Z with <paramref name="actions"/>, targeting <paramref name="target"/> from <paramref name="flagAt"/>.</summary>
    private static ActorSchedule Laid(ActorTarget target, double flagAt, params ActorAction[] actions) =>
        new(Targeting(new Actor(Vector3.Zero, 0f, actions), (flagAt, target)), Runs, Places);

    [Fact]
    public void AFlagExactlyTheLeadBeforeAnAimedEmoteHoldsFromThen()
    {
        // The emote starts at 0.2, and 0.2 − 0 is exactly the 0.2 s lead, so the flag already holds at 0.
        var schedule = Laid(RowTwo, 0.2, Once(start: 0.2));
        Assert.Equal(RowTwo, schedule.TargetAt(0.0));
    }

    [Fact]
    public void AnAimedEmoteAlreadyStartedLeavesTheLeadToTheNext()
    {
        var rowThree = new TargetRow(3);
        Vector3? places(ActorTarget target, double time) =>
            target == RowTwo ? new Vector3(3f, 0f, 3f)
            : target == rowThree ? new Vector3(-3f, 0f, 3f)
            : null;
        // Facing row 2 already (atan2(3, 3) = π/4): a 0.1 s Wave at row 2 from 0, then one at row 3 from 0.1.
        var actor = new Actor(
            Vector3.Zero,
            MathF.PI / 4f,
            [new EmoteAction(0.0, Wave, new EmoteLength.Seconds(0.1)), Once()]
        );
        var schedule = new ActorSchedule(Targeting(actor, (0.0, RowTwo), (0.1, rowThree)), Runs, places);

        // At 0 the first emote has started, not ahead; the second, 0.1 s ahead, is within the lead, so row 3 holds.
        Assert.Equal(rowThree, schedule.TargetAt(0.0));
    }

    [Fact]
    public void AimedEmoteTurnsToFaceTheTarget()
    {
        var schedule = Laid(RowTwo, 0.0, Once());

        // Facing (3, 0, 3) is atan2(3, 3) = π/4; at 0.75π rad/s that takes (π/4) / (0.75π) = 1/3 s, then one aimed run of 2 s.
        Assert.Equal(1.0 / 3.0, schedule.Blocks[0].Acts, 1e-4);
        Assert.Equal(2.3333, schedule.End, 1e-4);
        Assert.Equal(MathF.PI / 4f, schedule.Turned(0).Rotation, 1e-5f);
        Assert.Equal(RowTwo, schedule.AimOf(0));
    }

    [Fact]
    public void AimedEmoteReplacesItsOwnRotation()
    {
        var schedule = Laid(RowTwo, 0.0, Once(rotation: MathF.PI));

        // The turn is to π/4, facing (3, 0, 3), not to π: 1/3 s at 0.75π rad/s.
        Assert.Equal(MathF.PI / 4f, schedule.Turned(0).Rotation, 1e-5f);
        Assert.Equal(1.0 / 3.0, schedule.Blocks[0].Acts, 1e-4);
    }

    [Fact]
    public void AimFacesTheTargetFromWhereTheActorIs()
    {
        var schedule = Laid(RowTwo, 0.0, Walk(0f, 0f, 3f), Once());

        // 3 yalms at 2 a second ends at 1.5 s at (0, 0, 3), facing +Z. (3, 0, 3) is then along +X, π/2 away: (π/2) / (0.75π) = 2/3 s.
        Assert.Equal(1.5, schedule.Blocks[1].Start, 1e-4);
        Assert.Equal(1.5 + (2.0 / 3.0), schedule.Blocks[1].Acts, 1e-4);
        Assert.Equal(MathF.PI / 2f, schedule.Turned(1).Rotation, 1e-5f);
        Assert.Null(schedule.AimOf(0));
        Assert.Equal(RowTwo, schedule.AimOf(1));
    }

    [Fact]
    public void CameraTargetDoesntAim()
    {
        var schedule = Laid(ActorTarget.Camera, 0.0, Once());

        // No turn, and one unaimed run of 1.5 s.
        Assert.Equal(0.0, schedule.Blocks[0].Acts, 1e-4);
        Assert.Equal(1.5, schedule.End, 1e-4);
        Assert.Null(schedule.AimOf(0));
    }

    [Fact]
    public void NobodyTargetKeepsTheEmotesOwnRotation()
    {
        var schedule = Laid(ActorTarget.Nobody, 0.0, Once(rotation: MathF.PI / 2f));

        // Its own turn to π/2 takes (π/2) / (0.75π) = 2/3 s, then one unaimed run of 1.5 s.
        Assert.Equal(MathF.PI / 2f, schedule.Turned(0).Rotation, 1e-5f);
        Assert.Equal((2.0 / 3.0) + 1.5, schedule.End, 1e-4);
        Assert.Null(schedule.AimOf(0));
    }

    [Fact]
    public void FlagAtTheEmotesStartAims()
    {
        var schedule = Laid(RowTwo, 2.0005, Once(start: 2.0));

        // 2.0005 is within a millisecond of the start at 2.0, so it holds there: a 1/3 s turn, then an aimed run of 2 s.
        Assert.Equal(RowTwo, schedule.AimOf(0));
        Assert.Equal(2.0 + (1.0 / 3.0), schedule.Blocks[0].Acts, 1e-4);
        Assert.Equal(4.3333, schedule.End, 1e-4);
    }

    [Fact]
    public void FlagDuringTheEmoteOnlyChangesTheTarget()
    {
        var schedule = Laid(RowTwo, 0.5, Once());

        // Nobody holds at the start, so no turn and one unaimed run of 1.5 s.
        Assert.Null(schedule.AimOf(0));
        Assert.Equal(RowTwo, schedule.TargetAt(0.6));
        Assert.Equal(0.0, schedule.Blocks[0].Acts, 1e-4);
        Assert.Equal(1.5, schedule.End, 1e-4);
    }

    [Fact]
    public void FlagDuringTheOpeningTurnOnlyChangesTheTarget()
    {
        var schedule = Laid(RowTwo, 0.3, Once(rotation: MathF.PI / 2f));

        // Its own turn to π/2 takes 2/3 s, so the flag at 0.3 is inside it; then one unaimed run of 1.5 s.
        Assert.Null(schedule.AimOf(0));
        Assert.Equal(MathF.PI / 2f, schedule.Turned(0).Rotation, 1e-5f);
        Assert.Equal((2.0 / 3.0) + 1.5, schedule.End, 1e-4);
        Assert.Equal(RowTwo, schedule.TargetAt(0.4));
    }

    [Fact]
    public void TargetAtLeadsAnAimedEmote()
    {
        var schedule = Laid(RowTwo, 2.0, Once(start: 2.0));

        // 1.85 is 0.15 s before the start, within the 0.2 s lead; 1.7 is 0.3 s before, so nobody yet.
        Assert.Equal(RowTwo, schedule.TargetAt(1.85));
        Assert.Equal(ActorTarget.Nobody, schedule.TargetAt(1.7));
        Assert.Equal(RowTwo, schedule.TargetAt(2.5));
    }

    [Fact]
    public void TargetAtDoesntLeadAnUnaimedEmote()
    {
        var schedule = Laid(ActorTarget.Camera, 2.0, Once(start: 2.0));

        // The camera doesn't aim, so 0.15 s before its flag nobody holds.
        Assert.Equal(ActorTarget.Nobody, schedule.TargetAt(1.85));
        Assert.Equal(ActorTarget.Camera, schedule.TargetAt(2.0));
    }

    [Fact]
    public void NoFlagsTargetAtIsNull()
    {
        var schedule = new ActorSchedule(new Actor(Vector3.Zero, 0f, [Once()]), Runs, Places);

        Assert.Null(schedule.TargetAt(0.0));
        Assert.Null(schedule.TargetAt(1.0));
        Assert.Null(schedule.AimOf(0));
    }

    [Fact]
    public void MissingCharacterDoesntAim()
    {
        var schedule = Laid(new TargetCharacter(Someone), 0.0, Once());

        // The places don't know Wol: no turn, one unaimed run of 1.5 s.
        Assert.Null(schedule.AimOf(0));
        Assert.Equal(0.0, schedule.Blocks[0].Acts, 1e-4);
        Assert.Equal(1.5, schedule.End, 1e-4);
    }

    [Fact]
    public void TargetOnTheActorsSpotDoesntAim()
    {
        var schedule = new ActorSchedule(
            Targeting(new Actor(Vector3.Zero, 0f, [Once()]), (0.0, RowTwo)),
            Runs,
            (_, _) => new Vector3(0f, 2f, 0f)
        );

        // Straight above the actor, so there's no way to face: one unaimed run of 1.5 s.
        Assert.Null(schedule.AimOf(0));
        Assert.Equal(1.5, schedule.End, 1e-4);
    }

    [Fact]
    public void GoneRowDoesntAim()
    {
        var rows = new ActorRows();
        var id = rows.Add(Someone, Schedule([]));

        rows.Set(id, Targeting(new Actor(Vector3.Zero, 0f, [Once()]), (0.0, new TargetRow(9))));

        // There's no row 9: one unaimed run of 1.5 s.
        Assert.Null(rows.Find(id)!.Schedule.AimOf(0));
        Assert.Equal(1.5, rows.Find(id)!.Schedule.End, 1e-4);
    }

    [Fact]
    public void PlainIsLaidOutWithoutTargets()
    {
        var schedule = Laid(RowTwo, 0.0, Once());

        // No turn and one unaimed run of 1.5 s.
        Assert.Empty(schedule.Plain.Actor.Targets.Points);
        Assert.Null(schedule.Plain.AimOf(0));
        Assert.Equal(1.5, schedule.Plain.End, 1e-4);
        Assert.Same(schedule.Plain, schedule.Plain);
    }

    [Fact]
    public void PlainOfAnActorWithNoFlagsIsItself()
    {
        var schedule = Schedule([Once()]);

        Assert.Same(schedule, schedule.Plain);
    }
}
