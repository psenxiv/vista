using System.Numerics;
using CsCheck;
using Vista.Core.Camera;
using Vista.Core.Choreography;
using Vista.Core.Scenes;
using Vista.Core.Session;
using Vista.Core.Tracks;
using Xunit;
using static Vista.Tests.Fixtures;

namespace Vista.Tests.Choreography;

/// <summary>Actions, schedules and generators the choreography tests share.</summary>
internal static class ChoreographyFixtures
{
    internal const uint Wave = 16;
    internal const uint Sit = 50;

    /// <summary>The game's Smile expression, emote 69.</summary>
    internal static readonly ActorExpression Smile = new(69);

    /// <summary>The game's Sad expression, emote 74.</summary>
    internal static readonly ActorExpression Sad = new(74);

    /// <summary>Sitting on a chair, in the sit's own pose, at the seat.</summary>
    internal static readonly ActorSitting OnChair = new(SeatKind.Chair);

    /// <summary>Sitting on the ground, in the sit's own pose, at the seat.</summary>
    internal static readonly ActorSitting OnGround = new(SeatKind.Ground);

    /// <summary>The fixtures' actions' turn speed: a whole turn a second, so a quarter turn takes 0.25 s. It eases in and out, as 3x² − 2x³, so halfway through it is half done.</summary>
    internal const float Turn = MathF.Tau;

    /// <summary>One run of Wave takes 1.5 s. Sit opens with 0.5 s and then each run takes 2 s. Aimed at a target, any emote runs 2 s with no opening.</summary>
    internal static EmoteRun Runs(EmoteVersion version) =>
        version.Aimed ? new EmoteRun(0.0, 2.0)
        : version.Emote == Sit ? new EmoteRun(0.5, 2.0)
        : new EmoteRun(0.0, 1.5);

    /// <summary>A run of Wave as <see cref="Runs"/> has it: 1.5 s with no opening.</summary>
    internal static readonly EmoteRun WaveRun = new(0.0, 1.5);

    /// <summary>Wol, a player of race 101, last seen at index 201.</summary>
    internal static readonly ActorCharacter Someone = new("Wol", 74, CharacterKind.Player, 101, 201);

    /// <summary>The runs every actor's emotes take: <see cref="Runs"/>.</summary>
    internal static readonly Func<ActorEntry, Func<EmoteVersion, EmoteRun>> RunsOf = _ => Runs;

    /// <summary>Wol as actor 1, starting at <paramref name="at"/> facing <paramref name="rotation"/>, with <paramref name="actions"/>.</summary>
    internal static ActorEntry Wol(Vector3 at, float rotation = 0f, params ActorAction[] actions) =>
        new(1, Someone, new Actor(at, rotation, actions));

    /// <summary><paramref name="scene"/> with its selected choreography holding <paramref name="actors"/> as written, relative to the anchor.</summary>
    internal static Scene WithLocalActors(Scene scene, params IReadOnlyList<ActorEntry> actors) =>
        scene with
        {
            Choreographies = scene
                .Choreographies.Select(c => c.Id == scene.SelectedChoreographyId ? c with { Actors = actors } : c)
                .ToArray(),
        };

    /// <summary>The schedule of an actor at the origin facing +Z, or with another rotation.</summary>
    internal static ActorSchedule Schedule(ActorAction[] actions, float rotation = 0f) =>
        new(new Actor(Vector3.Zero, rotation, actions), Runs);

    /// <summary>A walk at its gait's 2 yalms a second, turning at <see cref="Turn"/>.</summary>
    internal static MoveAction Walk(float x, float y, float z, float? rotation = null, double? start = null) =>
        new(start, new Vector3(x, y, z), Gait.Walk, rotation) { TurnSpeed = Turn };

    /// <summary>A run at 4 yalms a second, turning at <see cref="Turn"/>.</summary>
    internal static MoveAction Run(float x, float y, float z, float? rotation = null, double? start = null) =>
        new(start, new Vector3(x, y, z), Gait.Run, rotation) { Speed = 4f, TurnSpeed = Turn };

    /// <summary>An emote for 3 seconds, turning at <see cref="Turn"/>; the other emotes turn at it too.</summary>
    internal static EmoteAction Emote(float? rotation = null, double? start = null) =>
        new(start, Wave, new EmoteLength.Seconds(3.0), rotation) { TurnSpeed = Turn };

    /// <summary>A number of runs of Wave, 1.5 s each.</summary>
    internal static EmoteAction Waves(int times, float? rotation = null, double? start = null) =>
        new(start, Wave, new EmoteLength.Times(times), rotation) { TurnSpeed = Turn };

    internal static EmoteAction Open(float? rotation = null, double? start = null) =>
        new(start, Wave, new EmoteLength.Open(), rotation) { TurnSpeed = Turn };

    /// <summary>One run of Wave, turning at the usual <see cref="ActorSchedule.TurnSpeed"/>.</summary>
    internal static EmoteAction Once(float? rotation = null, double? start = null) =>
        new(start, Wave, new EmoteLength.Times(1), rotation);

    /// <summary>Timeline row 2 as a target.</summary>
    internal static readonly TargetRow RowTwo = new(2);

    /// <summary>Row 2 stands at <paramref name="at"/>; nothing else has a place.</summary>
    internal static TargetPlaces RowTwoAt(Vector3 at) => (target, _) => target == RowTwo ? at : null;

    /// <summary><paramref name="actor"/> with a target flag at each of <paramref name="flags"/>.</summary>
    internal static Actor Targeting(Actor actor, params (double Time, ActorTarget Target)[] flags) =>
        actor with
        {
            Targets = new ChangePoints<ActorTarget>(flags.Select(f => new ChangePoint<ActorTarget>(f.Time, f.Target))),
        };

    /// <summary>A Live take cued on the first frame, or left there.</summary>
    internal static readonly LiveTake Start = new(true, false, true, false, false, 0.0);

    /// <summary>Played from the first frame, not moved from it yet.</summary>
    internal static readonly LiveTake Started = Start with { Paused = false };

    /// <summary>Held on the first frame by the slate.</summary>
    internal static readonly LiveTake Holding = Start with { Holding = true };

    /// <summary>Playing, 4 s in.</summary>
    internal static readonly LiveTake Moving = new(false, false, false, false, false, 4.0);

    internal static readonly LiveTake Paused = Moving with { Paused = true };
    internal static readonly LiveTake Scrubbing = Paused with { Scrubbing = true, Head = 7.0 };
    internal static readonly LiveTake Finished = Moving with { Finished = true, Head = 12.0 };

    /// <summary>Finished by a seek, which pauses.</summary>
    internal static readonly LiveTake FinishedPaused = Finished with { Paused = true };

    /// <summary>Asserts when block <paramref name="action"/> starts and ends, within a millisecond.</summary>
    internal static void BlockIs(ActorSchedule schedule, int action, double start, double end)
    {
        Assert.Equal(action, schedule.Blocks[action].ActionIndex);
        Assert.Equal(start, schedule.Blocks[action].Start, 0.001);
        Assert.Equal(end, schedule.Blocks[action].End, 0.001);
    }

    /// <summary>Asserts the starts <paramref name="actor"/>'s actions have of their own, null where joined, within a microsecond.</summary>
    internal static void StartsAre(Actor actor, params double?[] starts)
    {
        Assert.Equal(starts.Select(s => s is null), actor.Actions.Select(o => o.Start is null));
        foreach (var (start, action) in starts.Zip(actor.Actions))
            Assert.Equal(start ?? 0.0, action.Start ?? 0.0, 1e-6);
    }

    /// <summary>A start of its own, or joined.</summary>
    private static readonly Gen<double?> AnyStart = Gen.Select(
        Gen.Bool,
        Gen.Double[0.0, 60.0],
        (own, start) => own ? start : (double?)null
    );

    internal static readonly Gen<float?> AnyRotation = Gen.Select(
        Gen.Bool,
        Gen.Float[-MathF.PI, MathF.PI],
        (turns, rotation) => turns ? rotation : (float?)null
    );

    /// <summary>A move's own speed, or its gait's.</summary>
    internal static readonly Gen<float?> AnySpeed = Gen.Select(
        Gen.Bool,
        Gen.Float[0.5f, 10f],
        (own, speed) => own ? speed : (float?)null
    );

    /// <summary>An action's own turn speed, or the usual one.</summary>
    internal static readonly Gen<float?> AnyTurnSpeed = Gen.Select(
        Gen.Bool,
        Gen.Float[0.5f, 20f],
        (own, speed) => own ? speed : (float?)null
    );

    /// <summary>Any mark, or now and then one fixed mark, so that some moves have no distance or only height.</summary>
    internal static readonly Gen<Vector3> AnyMark = Gen.Frequency(
        (3, AnyPosition),
        (1, Gen.Float[-5f, 5f].Select(y => new Vector3(1f, y, 1f)))
    );

    private static readonly Gen<ActorAction> AnyMove = Gen.Select(
            AnyStart,
            AnyMark,
            Gen.Bool,
            AnyRotation,
            AnySpeed,
            AnyTurnSpeed,
            (start, mark, runs, rotation, speed, turn) =>
                new MoveAction(start, mark, runs ? Gait.Run : Gait.Walk, rotation) { Speed = speed, TurnSpeed = turn }
        )
        .Select(AnyTurnSpeed, (move, setOff) => (ActorAction)(move with { SetOffSpeed = setOff }));

    internal static readonly Gen<EmoteLength> AnyLength = Gen.OneOf(
        Gen.Int[1, 10].Select(count => (EmoteLength)new EmoteLength.Times(count)),
        Gen.Double[0.1, 20.0].Select(seconds => (EmoteLength)new EmoteLength.Seconds(seconds)),
        Gen.Const<EmoteLength>(new EmoteLength.Open())
    );

    private static readonly Gen<ActorAction> AnyEmote = Gen.Select(
            AnyStart,
            Gen.OneOfConst(Wave, Sit),
            AnyLength,
            AnyRotation,
            AnyTurnSpeed,
            (start, emote, length, rotation, turn) =>
                new EmoteAction(start, emote, length, rotation) { TurnSpeed = turn }
        )
        .Select(
            Gen.OneOf(Gen.Const(0.0), Gen.Double[0.0, 3.0]),
            (emote, skip) => (ActorAction)(emote with { Skip = skip })
        );

    /// <summary>Any move or emote, joined or not.</summary>
    internal static readonly Gen<ActorAction> AnyAction = Gen.Frequency((3, AnyMove), (2, AnyEmote));

    /// <summary>One to six actions, added one after another as the panel adds them and some dragged on, so some are joined and some start in gaps, for an actor anywhere.</summary>
    internal static readonly Gen<Actor> AnyActor = Gen.Select(
        AnyMark,
        Gen.Float[-MathF.PI, MathF.PI],
        Gen.Select(AnyAction, Gen.OneOf(Gen.Const(0.0), Gen.Double[0.0, 10.0])).Array[1, 6],
        (position, rotation, added) =>
            added.Aggregate(
                new Actor(position, rotation, []),
                (actor, next) =>
                {
                    var (with, index) = ActionEditing.Add(new ActorSchedule(actor, Runs), next.Item1);
                    return next.Item2 > 0.0 && index >= 0
                        ? ActionEditing.Drag(new ActorSchedule(with, Runs), index, next.Item2, rest: false, snap: 0.0)
                        : with;
                }
            )
    );

    internal static readonly Gen<ActorCharacter> AnyWho = Gen.Select(
        Gen.OneOfConst("", "Wol", "Y'shtola Rhul", "\"\\é\n"),
        Gen.UShort,
        Gen.OneOfConst(CharacterKind.Player, CharacterKind.BattleNpc, CharacterKind.EventNpc),
        Gen.Int[0, 1804],
        Gen.Int[201, 242],
        (name, world, kind, race, index) => new ActorCharacter(name, world, kind, race, index)
    );

    /// <summary>An anchor anywhere in <see cref="AnyPosition"/>, turned any way.</summary>
    internal static readonly Gen<Anchor> AnyAnchor = Gen.Select(
        AnyPosition,
        Gen.Float[-MathF.PI, MathF.PI],
        (position, yaw) => new Anchor(position, yaw)
    );

    /// <summary>Asserts two entries put their actor and actions in the same places, facing the same ways within <paramref name="tolerance"/>, and are otherwise the same.</summary>
    internal static void SameEntry(ActorEntry expected, ActorEntry actual, float tolerance)
    {
        Near(expected.Actor.Position, actual.Actor.Position, tolerance);
        Assert.Equal(0f, Angles.Delta(expected.Actor.Rotation, actual.Actor.Rotation), tolerance);
        Assert.Equal(expected.Actor.Floats, actual.Actor.Floats);
        Assert.Equal(expected.Actor.Actions.Count, actual.Actor.Actions.Count);
        foreach (var (e, a) in expected.Actor.Actions.Zip(actual.Actor.Actions))
        {
            Assert.Equal(e.Rotation is null, a.Rotation is null);
            if (e.Rotation is { } er)
                Assert.Equal(0f, Angles.Delta(er, a.Rotation!.Value), tolerance);
            var placed = a with { Rotation = e.Rotation };
            if (e is MoveAction em)
            {
                Near(em.Mark, ((MoveAction)a).Mark, tolerance);
                placed = ((MoveAction)placed) with { Mark = em.Mark };
            }

            Assert.Equal(e, placed);
        }
    }

    /// <summary>A session in View and the Timeline's rows, kept in step with its selected choreography by a follower, as the Timeline keeps them.</summary>
    internal sealed class FollowedTimeline
    {
        private readonly ChoreographyFollower follower = new();

        /// <summary>Starts in View with the rows read from the loaded scene.</summary>
        internal FollowedTimeline()
        {
            State.Release(CameraMode.View);
            Assert.Equal(FollowOutcome.Load, Follow());
            Reload();
        }

        internal SessionState State { get; } = EmptyPlaylistSession();

        internal ActorRows Rows { get; } = new();

        /// <summary>True when another scene was loaded or another choreography selected since the rows were last followed.</summary>
        internal bool Switched => follower.Switched(State);

        /// <summary>Writes changed rows into the scene, or says how they must be read from it.</summary>
        internal FollowOutcome Follow(bool opened = true) => follower.Follow(State, Rows, opened);

        /// <summary>Adds Wol and gives him one emote that starts at <paramref name="start"/>, as the Timeline does.</summary>
        internal int AddRow(double start = 0.0)
        {
            var row = Rows.Add(Someone, Schedule([]));
            Rows.Set(row, new Actor(Vector3.Zero, 0f, [Emote(start: start)]));
            return row;
        }

        /// <summary>Puts <paramref name="snapshot"/>, or the scene's selected choreography's actors in the world, into the rows, as the Timeline does when told to.</summary>
        internal void Reload(ChoreographySnapshot? snapshot = null)
        {
            Rows.Restore(
                snapshot ?? new ChoreographySnapshot(ChoreographyPlaces.Entries(State.Scene), null, null),
                RunsOf
            );
            follower.Followed(State, Rows);
        }
    }
}
