using System.Numerics;
using CsCheck;
using Vista.Core.Choreography;
using Vista.Core.Scenes;
using Vista.Core.Tracks;
using Xunit;
using static Vista.Tests.Choreography.ChoreographyFixtures;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Choreography;

public class ChoreographyPlacesTests
{
    private static readonly Anchor Turned = new(new Vector3(10f, 0f, 0f), MathF.PI / 2f);

    private static ActorEntry Entry(Vector3 start, float rotation, params ActorAction[] actions) =>
        new(1, Someone, new Actor(start, rotation, actions));

    [Fact]
    public void ToWorldTurnsAndMovesByTheAnchor()
    {
        // Turn at pi/2 maps (x, y, z) to (z, y, -x): start (0,0,1) -> (1,0,0) + (10,0,0) = (11,0,0); mark (2,0,0) -> (0,0,-2) + (10,0,0) = (10,0,-2).
        var local = Entry(
            new Vector3(0f, 0f, 1f),
            0f,
            new MoveAction(null, new Vector3(2f, 0f, 0f), Gait.Walk, MathF.PI / 2f),
            Emote(null),
            Emote(MathF.PI)
        );

        var world = ChoreographyPlaces.ToWorld(local, Turned).Actor;

        Near(new Vector3(11f, 0f, 0f), world.Position, 1e-5f);
        Assert.Equal(MathF.PI / 2f, world.Rotation, 1e-5f);
        Near(new Vector3(10f, 0f, -2f), ((MoveAction)world.Actions[0]).Mark, 1e-5f);
        Assert.Equal(MathF.PI, world.Actions[0].Rotation!.Value, 1e-5f);
        Assert.Null(world.Actions[1].Rotation);
        Assert.Equal(-MathF.PI / 2f, world.Actions[2].Rotation!.Value, 1e-5f);
    }

    [Fact]
    public void ToWorldKeepsWhatIsNotPlace()
    {
        var local = Entry(Vector3.One, 0f, Walk(1f, 2f, 3f)) with { Casting = 4, Placed = true };
        local = local with
        {
            Actor = local.Actor with
            {
                Floats = true,
                Actions = [((MoveAction)local.Actor.Actions[0]) with { Floats = true, Speed = 3f }],
            },
        };

        var world = ChoreographyPlaces.ToWorld(local, Turned);

        Assert.Equal(4, world.Casting);
        Assert.True(world.Placed);
        Assert.True(world.Actor.Floats);
        Assert.True(((MoveAction)world.Actor.Actions[0]).Floats);
        Assert.Equal(3f, ((MoveAction)world.Actor.Actions[0]).Speed);
    }

    [Fact]
    [Trait("Category", "Property")]
    public void ToLocalUndoesToWorld() =>
        Gen.Select(AnyAnchor, AnyActor, (anchor, actor) => (anchor, entry: new ActorEntry(1, Someone, actor)))
            .Sample(
                t =>
                    SameEntry(
                        t.entry,
                        ChoreographyPlaces.ToLocal(ChoreographyPlaces.ToWorld(t.entry, t.anchor), t.anchor),
                        1e-3f
                    ),
                iter: 1000,
                print: Kept<(Anchor anchor, ActorEntry entry)>(t =>
                    $"{t.anchor} {t.entry.Actor.Position} {t.entry.Actor.Rotation} {t.entry.Actor.Actions.Count} actions"
                )
            );

    [Fact]
    public void AnOriginAnchorChangesNothing()
    {
        var entry = Entry(new Vector3(3f, 1f, -2f), 1f, Walk(4f, 0f, 5f, 2f), Emote(-1f));

        SameEntry(entry, ChoreographyPlaces.ToWorld(entry, Anchor.Origin), 1e-6f);
        SameEntry(entry, ChoreographyPlaces.ToLocal(entry, Anchor.Origin), 1e-6f);
    }

    [Fact]
    public void EntriesAndWithActorsRoundTripAgainstThePlacedAnchor()
    {
        var scene = SceneEditing.New() with { Anchor = Turned, AnchorPlaced = true };
        var local = Entry(new Vector3(0f, 0f, 1f), 0f);
        scene = scene with { Choreographies = [ChoreographyEditing.Selected(scene) with { Actors = [local] }] };

        var entries = ChoreographyPlaces.Entries(scene);
        Near(new Vector3(11f, 0f, 0f), entries[0].Actor.Position, 1e-5f);

        var moved = ChoreographyPlaces.WithActors(
            scene,
            [entries[0] with { Actor = entries[0].Actor with { Position = new Vector3(10f, 0f, -2f) } }]
        );

        // World (10,0,-2) minus the anchor is (0,0,-2); turning by -pi/2 maps (x, y, z) to (-z, y, x), so (2,0,0).
        Near(new Vector3(2f, 0f, 0f), ChoreographyEditing.Selected(moved).Actors[0].Actor.Position, 1e-5f);
        Assert.Equal(scene.SelectedChoreographyId, moved.SelectedChoreographyId);
    }

    [Fact]
    public void WithCurrentTakesTheCurrentChoreographiesAndSelection()
    {
        // Restored: one choreography; current: that and "Timeline 2", which is selected.
        var restored = SceneEditing.New();
        var current = ChoreographyEditing.New(restored, "Timeline 2");

        var kept = ChoreographyPlaces.WithCurrent(restored, current);

        Assert.Same(current.Choreographies, kept.Choreographies);
        Assert.Equal(current.SelectedChoreographyId, kept.SelectedChoreographyId);
        Assert.Same(kept, ChoreographyPlaces.WithCurrent(kept, current));
    }

    [Fact]
    public void WithCurrentReanchoredKeepsTheActorsWhereTheyAreInTheWorld()
    {
        // Current: anchor at the origin, Wol at local (1, 0, 0), so world (1, 0, 0). Restored: the anchor turned at
        // (10, 0, 0). World minus the anchor is (-9, 0, 0); turning by -pi/2 maps (x, y, z) to (-z, y, x), so (0, 0, -9).
        var current = SceneEditing.New();
        current = current with
        {
            Choreographies = [ChoreographyEditing.Selected(current) with { Actors = [Entry(Vector3.UnitX, 0f)] }],
        };
        var restored = current with { Anchor = Turned, AnchorPlaced = true };

        var kept = ChoreographyPlaces.WithCurrent(restored, current, reanchored: true);

        Near(new Vector3(0f, 0f, -9f), ChoreographyEditing.Selected(kept).Actors[0].Actor.Position, 1e-5f);
        Assert.Equal(Turned, kept.Anchor);
    }
}
