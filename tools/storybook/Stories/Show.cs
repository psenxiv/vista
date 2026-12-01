using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.Scenes;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Aiming;

namespace Storybook.Stories;

/// <summary>Half a minute of everything at once: a soloist, a ring of eight and a ring of sixteen, shot by six tracks on a playlist.</summary>
internal static class Show
{
    public const int Inner = 8;
    public const int Outer = 16;
    public const int Everyone = 1 + Inner + Outer;

    private const float InnerRadius = 4f;
    private const float OuterRadius = 8f;

    // When each part begins.
    private const double Bows = 4.6;
    private const double Rings = 7.0;
    private const double Bloom = 14.1;
    private const double Cheers = 15.6;
    private const double Arrow = 17.4;
    private const double Claps = 20.8;
    private const double Dances = 22.6;
    private const double Away = 25.0;
    private const double Back = 26.4;
    private const double Last = 28.6;

    private const double Step = 0.875;
    private const int Steps = 8;
    private const float Sharply = 20f;

    private static readonly Vector3[] Wings = [.. Enumerable.Range(0, Everyone - 1).Select(Wing)];

    /// <summary>Where each performer waits: the soloist in front of the others, six to a row.</summary>
    public static Vector3 HomeOf(int i) =>
        i == 0 ? new Vector3(0f, 0f, -15f) : new Vector3((((i - 1) % 6) - 2.5f) * 2f, 0f, -17f - ((i - 1) / 6 * 1.8f));

    /// <summary>What performer <paramref name="i"/> does; <paramref name="emote"/> gives an emote by name, for some seconds, with a start and a way to face.</summary>
    public static ActorAction[] ActionsOf(int i, Func<string, double, double, float, EmoteAction> emote) =>
        i == 0 ? Solo(emote) : Dancer(i - 1, emote);

    /// <summary>The tracks, each as long as its part, and a playlist of them.</summary>
    public static Scene Filmed()
    {
        Track[] shots =
        [
            Shot("Entrance", Bows, new(0f, 1f, -5f), new(0f, 0.7f, 0f), new(0f, 1.8f, 8f), new(0f, 4f, 13f)),
            Shot("Bows", Rings - Bows, new(0f, 1f, 0f), new(8f, 1.5f, 9f), new(0f, 1.8f, 12f), new(-8f, 2.2f, 9f)),
            Shot(
                "Rings",
                Bloom - Rings,
                new(0f, 0f, 0f),
                new(-17f, 3f, 9f),
                new(-9f, 9f, -9f),
                new(8f, 17f, -8f),
                new(5f, 23f, 6f)
            ),
            Shot("Bloom", Arrow - Bloom, new(0f, 1f, 0f), new(0f, 23f, 9f), new(0f, 8f, 19f)),
            Shot(
                "Arrowhead",
                Dances - Arrow,
                new(0f, 1f, 0f),
                new(-13f, 3.5f, 13f),
                new(0f, 2.6f, 16f),
                new(11f, 3f, 14f)
            ),
            Shot("Finale", 31.0 - Dances, new(0f, 1f, 0f), new(0f, 1.2f, 12.5f), new(5f, 3f, 16f), new(0f, 9f, 23f)),
        ];
        var scene = SceneEditing.New();
        var playlist = PlaylistEditing.Selected(scene);
        scene = PlaylistEditing.Remove(scene, [.. playlist.Entries.Select(entry => entry.Id)]);
        return PlaylistEditing.Add(scene with { Tracks = shots }, [.. shots.Select(shot => shot.Id)]);
    }

    /// <summary>What a track of the scene looks at.</summary>
    public static Vector3 CentreOf(Scene scene, Guid track) => SceneEditing.Get(scene, track).LookAt;

    private static Track Shot(string name, double seconds, Vector3 lookAt, params Vector3[] path)
    {
        var track = path.Aggregate(
            TrackEditing.Empty(AimMode.LookAt, name),
            (made, place) => TrackEditing.Append(made, new ControlPoint(place, 0f, 0f, 0.85f))
        );
        track = track with { LookAt = lookAt, LookAtPlaced = true };
        return TrackEditing.SetDuration(track, (float)seconds);
    }

    private static ActorAction[] Solo(Func<string, double, double, float, EmoteAction> emote) =>
        [
            Goes(0.3, HomeOf(0), Vector3.Zero, Bows - 0.6, 0f),
            emote("Wave", 1.9, Bows, 0f),
            .. Enumerable.Range(0, 4).Select(i => emote("Step Dance", 1.65, Rings + (i * 1.75), Around(i, 4))),
            emote("Cheer", 1.3, Cheers, 0f),
            Goes(Arrow, Vector3.Zero, new Vector3(0f, 0f, 7.6f), Claps - 0.5, 0f),
            emote("Cheer", 1.6, Claps, 0f),
            emote("Step Dance", Away - Dances - 0.2, Dances, 0f),
            emote("Step Dance", Back - Away - 0.2, Away, MathF.PI),
            emote("Step Dance", Last - Back - 0.3, Back, 0f),
            emote("Bow", 1.8, Last, 0f),
        ];

    private static ActorAction[] Dancer(int i, Func<string, double, double, float, EmoteAction> emote)
    {
        var inner = i < Inner;
        var (k, count, radius) = inner ? (i, Inner, InnerRadius) : (i - Inner, Outer, OuterRadius);
        // The inner ring goes once round, and the outer half way the other way.
        var turn = inner ? 1 : -1;
        var place = On(k, count, radius);
        var actions = new List<ActorAction>
        {
            Goes(0.4 + (i * 0.07), HomeOf(i + 1), place, Bows - 0.3, Facing(place, Vector3.Zero)),
            emote("Bow", 1.6, Bows + (k * 1.2 / count), Facing(place, Vector3.Zero)),
        };
        for (var step = 0; step < Steps; step++)
        {
            var next = On(k + (turn * (step + 1)), count, radius);
            actions.Add(Goes(Rings + (step * Step), place, next, Rings + ((step + 1) * Step), null));
            place = next;
        }

        // Every other dancer of the outer ring goes in as the inner ring goes out, for a star.
        var outwards = inner || k % 2 == 0;
        var blooms =
            Vector3.Normalize(place)
            * (
                inner ? 6.5f
                : outwards ? 11f
                : 2.6f
            );
        actions.Add(Goes(Bloom, place, blooms, Cheers - 0.25, Facing(Vector3.Zero, blooms)));
        var angle = (MathF.Atan2(blooms.X, blooms.Z) / MathF.Tau) + 0.5f;
        actions.Add(emote("Cheer", 1.05, Cheers + (angle * 0.6), Facing(Vector3.Zero, blooms)));

        var (wing, row) = WingOf(i);
        actions.Add(Goes(Arrow, blooms, wing, Claps - 0.5, 0f));
        actions.Add(emote("Clap", Dances - Claps - 0.2, Claps, 0f));
        // Each row a little after the one in front, so that the turns and the last bow run down the arrow.
        var later = row * 0.075;
        actions.Add(emote("Step Dance", Away - Dances - 0.2, Dances + (later * 0.2), 0f));
        actions.Add(emote("Step Dance", Back - Away - 0.2, Away + later, MathF.PI));
        actions.Add(emote("Step Dance", Last - Back - 0.3, Back + later, 0f));
        actions.Add(emote("Bow", 1.6, Last + later, 0f));
        return [.. actions];
    }

    /// <summary>A move that arrives, turned, at <paramref name="until"/> whatever it's given to do in the time.</summary>
    private static MoveAction Goes(double start, Vector3 from, Vector3 to, double until, float? facing)
    {
        var speed = Math.Clamp(
            Vector3.Distance(from, to) / (float)(until - start),
            ActionEditing.MinSpeed,
            ActionEditing.MaxSpeed
        );
        return new MoveAction(start, to, speed > 2.6f ? Gait.Run : Gait.Walk, facing)
        {
            Speed = speed,
            TurnSpeed = facing is null ? null : Sharply,
        };
    }

    private static Vector3 On(int k, int count, float radius) =>
        new Vector3(MathF.Sin(Around(k, count)), 0f, MathF.Cos(Around(k, count))) * radius;

    private static float Around(int k, int count) => MathF.Tau * k / count;

    private static float Facing(Vector3 from, Vector3 to) => MathF.Atan2(to.X - from.X, to.Z - from.Z);

    /// <summary>The places of the arrowhead behind the soloist, two to a row.</summary>
    private static Vector3 Wing(int i)
    {
        var row = (i / 2) + 1;
        return new Vector3(row * 0.95f * (i % 2 == 0 ? 1f : -1f), 0f, 7.6f - (row * 1.15f));
    }

    /// <summary>The place dancer <paramref name="i"/> has in the arrowhead, given out from side to side as they are in the star, and its row.</summary>
    private static (Vector3 Place, int Row) WingOf(int i)
    {
        var across = Enumerable.Range(0, Everyone - 1).OrderBy(j => Star(j).X).ThenBy(j => Star(j).Z).ToList();
        var places = Enumerable.Range(0, Wings.Length).OrderBy(j => Wings[j].X).ToList();
        var chosen = places[across.IndexOf(i)];
        return (Wings[chosen], (chosen / 2) + 1);
    }

    /// <summary>Roughly where dancer <paramref name="i"/> is in the star.</summary>
    private static Vector3 Star(int i)
    {
        var (k, count) = i < Inner ? (i + Steps, Inner) : (i - Inner - Steps, Outer);
        return On(
            k,
            count,
            i < Inner ? 6.5f
                : (i - Inner) % 2 == 0 ? 11f
                : 2.6f
        );
    }
}
