using System.Numerics;
using Vista.Core.Camera;
using Vista.Core.Choreography;
using Vista.Core.Scenes;
using Vista.Core.Tracks;
using Vista.Core.Tracks.Aiming;
using Vista.Core.Tracks.Timing;

namespace Storybook.Stories;

/// <summary>A film of forty: one waits on a field, an army comes over the ridge, friends arrive, they fight, and it isn't what it seemed.</summary>
internal static class LastStand
{
    public const int Everyone = 40;
    private const int Friends = 7;
    private const int Captain = Friends + 1;

    /// <summary>When the marks and the timeline are shown.</summary>
    public const double Reveal = 94.0;
    private const double Arms = 36.5;
    private const double Peace = 77.2;
    private const double Strike = 67.0;

    // The places and times the parts share.
    private const float Front = -19.3f;
    private const double Charge = 44.0;
    private const double Clash = 47.8;
    private const double Spin = 53.9;
    private const double SpinStep = 0.2;
    private const double Dances = 81.4;
    private const double Parts = 86.3;
    private const double Formed = 90.6;
    private const double End = 102.0;
    private const float Pi = MathF.PI;

    private static readonly Vector2 DuelAt = new(0f, -26f);
    private const float DuelRadius = 2.2f;
    private const double DuelFrom = 58.6;
    private const int DuelSteps = 24;
    private const double DuelStep = 0.25;

    // The friends, in the order they arrive: where each stands, from where, when they set off and get there, and what they do then.
    private static readonly (
        string Name,
        float X,
        Vector2 From,
        double Off,
        double Here,
        string Then,
        double Until
    )[] Came =
    [
        ("Tomas", 1.6f, new(12f, 6f), 21.5, 25.2, "Salute", 26.4),
        ("Pip", 6.4f, new(-38f, 40f), 20.1, 26.5, "Backflip", 27.6),
        ("Oona", 4.8f, new(-40f, 40f), 20.6, 27.2, "Flex", 29.0),
        ("Bram", 3.2f, new(-41f, 42f), 21.4, 28.0, "Stretch", 30.2),
        ("Lina", -1.6f, new(-38f, 44f), 24.2, 30.0, "Fist Pump", 31.6),
        ("Sir Odd", -3.2f, new(-40f, 42f), 25.0, 30.8, "Salute", 32.4),
        ("Late Nils", -4.8f, new(-38f, 52f), 28.9, 35.4, "Winded", 36.7),
    ];

    // When each of them falls.
    private static readonly double[] Falls = [53.6, 50.8, 53.0, 52.0, 52.6, 50.2, 51.4];

    private static readonly string[] Letters =
    [
        "X.X X XXX XXX .X.",
        "X.X X X.. .X. X.X",
        "X.X X .X. .X. XXX",
        "X.X X ..X .X. X.X",
        ".X. X XXX .X. X.X",
    ];

    private static readonly Vector2 LettersAt = new(0f, -17f);
    private static readonly Vector2 LetterGap = new(1.75f, 3f);

    public static string NameOf(int i) =>
        i == 0 ? "Wren"
        : i <= Friends ? Came[i - 1].Name
        : i == Captain ? "The Captain"
        : $"Soldier {i - Captain}";

    /// <summary>Where each waits out of sight.</summary>
    public static Vector3 HomeOf(int i)
    {
        var at =
            i == 0 ? Vector2.Zero
            : i <= Friends ? Came[i - 1].From
            : i == Captain ? new Vector2(0f, -54f)
            : new Vector2(LineX(i - Captain - 1), -54f);
        return new Vector3(at.X, Stage.HeightAt(at), at.Y);
    }

    /// <summary>Whether someone has their sword out.</summary>
    public static bool Armed(int i, double time) => time < Peace && (i >= Captain || time > Arms);

    /// <summary>The army's colours, and everyone else's own.</summary>
    public static uint? ColourOf(int i) =>
        i == Captain ? 0xFF5050FF
        : i > Captain ? 0xFF5A50C4
        : null;

    public static ActorAction[] ActionsOf(int i, Func<string, EmoteLength, EmoteAction> emote)
    {
        var home = HomeOf(i);
        var part = new Part(NameOf(i), new Vector2(home.X, home.Z), emote);
        if (i == 0)
            Hero(part);
        else if (i <= Friends)
            Friend(part, i - 1);
        else if (i == Captain)
            TheCaptain(part);
        else
            Soldier(part, i - Captain - 1);
        EndOf(part, i);
        return part.Actions;
    }

    private static void Hero(Part part)
    {
        part.Do("Sit on Ground", 0.0, 4.7, Pi)
            .Do("Lookout", 6.8, 9.6, Pi)
            .Do("Shocked", 20.1, 21.9, Pi)
            .Do("Salute", 25.3, 26.5, Pi / 2f)
            .Do("Battle Stance", 36.9, 41.6, Pi)
            .Do("Rally", 42.2, 43.8, Pi)
            .Go(Charge, new Vector2(0f, Front), Clash, Pi, Gait.Run)
            .DoAround("Box", Clash, 53.4, Pi, Pi - 0.6f, Pi + 0.7f, Pi + 0.2f, Pi - 0.9f, Pi + 0.9f, Pi - 0.2f, Pi);
        for (var j = 0; j < 10; j++)
            part.Do("Box", Spin + (j * SpinStep), Spin + ((j + 1) * SpinStep), SpinAngle(j), turns: 0.05);
        part.Do("Battle Stance", 56.0, 56.7, Pi);
        part.Go(56.7, DuelPlace(0f), 58.4, Pi);
        Duel(part, 0f, Pi);
        part.Go(Strike - 0.25, new Vector2(0.45f, -29.4f), Strike + 0.12, gait: Gait.Run)
            .Do("Zantetsuken", Strike + 0.12, 70.4)
            .Go(72.4, new Vector2(-0.4f, -24.9f), 75.0, 0f)
            .Do("Hand Over", 75.2, 77.2, 0f)
            .Do("Bow", 77.5, 79.2, 0f)
            .Do("Cheer", 80.0, 81.2, 0f);
    }

    private static void Friend(Part part, int f)
    {
        var (_, x, _, off, here, then, until) = Came[f];
        part.Go(off, new Vector2(x, 0f), here, Pi);
        part.Do(then, here, until, then == "Salute" && f == 0 ? -Pi / 2f : Pi);
        var apart = MathF.Abs(x);
        part.Do("Battle Stance", 36.9 + (apart * 0.12), 41.6, Pi);
        part.Do("Rally", 42.6 + (apart * 0.06), 43.8, Pi);
        part.Go(Charge + (apart * 0.06), new Vector2(x * 1.15f, Front - 0.2f), Clash, Pi, Gait.Run);
        var down = Falls[f];
        part.DoAround("Box", Clash, down, Pi, Pi + 0.5f, Pi - 0.5f, Pi);
        part.Do("Play Dead", down, Rise(part));
    }

    private static void TheCaptain(Part part)
    {
        part.Go(9.4, new Vector2(0f, Stage.Crest + 0.5f), 13.0, 0f)
            .Do("Point", 40.3, 41.8, 0f)
            .Go(50.5, DuelPlace(Pi), 57.8, 0f);
        Duel(part, Pi, 0f);
        part.Go(Strike - 0.25, new Vector2(-0.45f, -22.6f), Strike + 0.12, gait: Gait.Run)
            .Do("Zantetsuken", Strike + 0.12, 68.6)
            .Do("Stagger", 68.6, 69.2)
            .Do("Play Dead", 69.2, 77.2)
            .Do("Bow", 77.5, 79.2, Pi)
            .Do("Cheer", 80.0, 81.2, 0f);
    }

    private static void Soldier(Part part, int e)
    {
        var line = LineOf(e);
        var crests = 14.6 + (Math.Abs(line) * 0.2);
        part.Go(crests - 3.0, new Vector2(LineX(e), Stage.Crest + 0.5f), crests, 0f);
        var runs = 42.9 + (Math.Abs(line) % 3 * 0.15);
        double down;
        if (e < 11)
        {
            part.Go(runs, new Vector2(Across(e, 11) * 1.35f, Front - 1.4f), Clash, 0f, Gait.Run);
            down = 48.5 + (e * 4 % 11 * 0.22);
            part.DoAround("Box", Clash, down, 0f, 0.4f);
        }
        else if (e < 21)
        {
            var x = Across(e - 11, 10) * 1.5f;
            part.Go(runs, new Vector2(x * 1.6f, -25.5f), Clash, 0f, Gait.Run);
            part.Go(50.0, new Vector2(x, Front - 1.5f), 51.0, 0f, Gait.Run);
            down = 51.7 + ((e - 11) * 3 % 10 * 0.17);
            part.Do("Box", 51.0, down);
        }
        else
        {
            var j = e - 21;
            var angle = SpinAngle(j);
            var at = new Vector2(0f, Front) + (new Vector2(MathF.Sin(angle), MathF.Cos(angle)) * 2.3f);
            part.Go(runs, new Vector2(Across(j, 10) * 3f, -29f), Clash, 0f, Gait.Run);
            part.Go(51.7, at, 53.3, angle + Pi, Gait.Run);
            down = Spin + (j * SpinStep) + 0.1;
            part.Do("Box", 53.3, down);
        }

        part.Do("Play Dead", down, Rise(part));
    }

    /// <summary>Circles the other, a whole round, from <paramref name="angle"/>, and waits facing <paramref name="facing"/>.</summary>
    private static void Duel(Part part, float angle, float facing)
    {
        for (var i = 0; i < DuelSteps; i++)
        {
            var start = DuelFrom + (i * DuelStep);
            var to = DuelPlace(angle + (MathF.Tau * (i + 1) / DuelSteps));
            part.Go(start, to, start + DuelStep, gait: Gait.Walk);
        }

        part.Do("Battle Stance", 64.7, Strike - 0.25, facing);
    }

    /// <summary>The dance, the letters and the last bow, which everyone shares.</summary>
    private static void EndOf(Part part, int i)
    {
        var apart = Vector2.Distance(part.Place, new Vector2(0f, -24f));
        if (i != 0 && i != Captain)
            part.Do("Cheer", Rise(part) + 0.1, Rise(part) + 1.1, 0f);
        part.Do("Step Dance", Dances + (apart * 0.05), Parts - 0.1, 0f);

        var (to, across) = LetterOf(i);
        part.Go(Parts + (i * 7 % 10 * 0.06), to, Formed, 0f);
        part.Do("Cheer", 91.4 + (across * 1.4), 92.6 + (across * 1.4));
        part.Do("Bow", 97.4, 99.2);
        part.Do("Wave", 99.6, End - 0.2);
    }

    /// <summary>When someone who's fallen is up again: those near the two first.</summary>
    private static double Rise(Part part) =>
        78.9 + (Math.Min(Vector2.Distance(part.Place, new Vector2(0f, -24f)), 12f) * 0.1);

    private static float Across(int i, int count) => i - ((count - 1) / 2f);

    /// <summary>A soldier's place in the line, from the middle out, one side and then the other.</summary>
    private static int LineOf(int e) => ((e / 2) + 1) * (e % 2 == 0 ? 1 : -1);

    private static float LineX(int e) => LineOf(e) * 2.1f;

    private static float SpinAngle(int j) => Pi + (MathF.Tau * j / 10f);

    private static Vector2 DuelPlace(float angle) =>
        DuelAt + (new Vector2(MathF.Sin(angle), MathF.Cos(angle)) * DuelRadius);

    /// <summary>The place someone has in the letters, given out from side to side as they come, and how far across it is.</summary>
    private static (Vector2 Place, float Across) LetterOf(int i)
    {
        var order = Enumerable.Range(0, Everyone).OrderBy(LastX).ThenBy(j => j).ToList();
        var k = order.IndexOf(i);
        var dots = Dots();
        var across = (dots[k].X - dots[0].X) / (dots[^1].X - dots[0].X);
        return (dots[k], across);
    }

    /// <summary>Roughly where someone is before the letters.</summary>
    private static float LastX(int i)
    {
        if (i == 0 || i == Captain)
            return -0.4f;
        if (i <= Friends)
            return Came[i - 1].X * 1.15f;
        var e = i - Captain - 1;
        return e < 11 ? Across(e, 11) * 1.35f
            : e < 21 ? Across(e - 11, 10) * 1.5f
            : MathF.Sin(SpinAngle(e - 21)) * 2.3f;
    }

    private static List<Vector2> Dots()
    {
        var width = Letters[0].Length;
        return
        [
            .. Enumerable
                .Range(0, width)
                .SelectMany(x =>
                    Enumerable
                        .Range(0, Letters.Length)
                        .Where(y => Letters[y][x] == 'X')
                        .Select(y => LettersAt + (new Vector2(Across(x, width), Across(y, Letters.Length)) * LetterGap))
                ),
        ];
    }

    /// <summary>The light, the bars and the fades.</summary>
    public static Stage Set() =>
        new()
        {
            Light =
            [
                (0.0, Rgb(0x0B1020), Rgb(0x2E3A5C), Rgb(0x11161E)),
                (9.5, Rgb(0x10142A), Rgb(0x4A3F60), Rgb(0x13171F)),
                (20.0, Rgb(0x1A1126), Rgb(0x7A3C3C), Rgb(0x17151B)),
                (37.0, Rgb(0x1C1226), Rgb(0x8A4632), Rgb(0x18151A)),
                (47.8, Rgb(0x240E16), Rgb(0xB0401F), Rgb(0x1B1216)),
                (58.0, Rgb(0x170810), Rgb(0xA8321A), Rgb(0x160E12)),
                (66.9, Rgb(0x0A0408), Rgb(0xD8401A), Rgb(0x0E090C)),
                (70.5, Rgb(0x11101E), Rgb(0x5C3A48), Rgb(0x13141A)),
                (75.0, Rgb(0x1E2440), Rgb(0x9C6A5A), Rgb(0x1A1D22)),
                (80.0, Rgb(0x35507E), Rgb(0xE8A868), Rgb(0x242A2C)),
                (87.0, Rgb(0x3A619C), Rgb(0xF0C890), Rgb(0x2A3232)),
                (Reveal - 1.0, Rgb(0x2C4A74), Rgb(0xB0A088), Rgb(0x263034)),
                (Reveal + 1.0, Rgb(0x1A222C), Rgb(0x38424C), Rgb(0x1E242A)),
            ],
            Bars = time => 0.09f * (1f - Smooth(Since(time, Reveal, 0.7))),
            Fade = time =>
                time < 2.0 ? (Vector3.Zero, 1f - Since(time, 0.2, 1.8))
                : time >= Strike && time < Strike + 0.5 ? (Vector3.One, 0.95f * (1f - Since(time, Strike, 0.5)))
                : (Vector3.Zero, 0f),
        };

    /// <summary>How far the timeline has come up.</summary>
    public static float Shown(double time) => Smooth(Since(time, Reveal + 0.5, 0.9));

    private static float Since(double time, double start, double seconds) =>
        Fraction.Clamp((float)((time - start) / seconds));

    private static float Smooth(float share) => share * share * (3f - (2f * share));

    private static Vector3 Rgb(uint colour) =>
        new Vector3((colour >> 16) & 0xFF, (colour >> 8) & 0xFF, colour & 0xFF) / 255f;

    public static Scene Filmed()
    {
        var hero = new Vector3(0f, 1.2f, 0f);
        var fight = new Vector3(0f, 0.8f, Front - 0.8f);
        var duel = new Vector3(DuelAt.X, 1f, DuelAt.Y);
        Track[] shots =
        [
            Look("Alone", 6.5, 0.5f, hero, Easing.EaseOut, new(-10f, 2.4f, 21f), new(-2.6f, 1.5f, 7.5f)),
            Look(
                "What's that",
                3.0,
                0.75f,
                new(0f, 1.4f, 0f),
                Easing.Linear,
                new(-0.7f, 1.35f, -2.6f),
                new(-0.4f, 1.5f, -1.9f)
            ),
            Look(
                "The ridge",
                4.2,
                0.36f,
                new(0f, 6f, Stage.Crest),
                Easing.Linear,
                new(0.85f, 1.6f, 4.8f),
                new(0.72f, 1.6f, 4.2f)
            ),
            Dolly("Over the hill", 6.3),
            Look(
                "Oh no",
                2.0,
                0.5f,
                new(0f, 1.35f, 0f),
                Easing.EaseOut,
                new(-0.5f, 1.3f, -4.4f),
                new(-0.35f, 1.4f, -2.8f)
            ),
            Look(
                "Not alone",
                4.3,
                0.8f,
                new(0.9f, 1.1f, 0.2f),
                Easing.Linear,
                new(-3.4f, 0.8f, -3.2f),
                new(-2.5f, 1.1f, -3.4f)
            ),
            Along("All of them", 6.4, new Vector3(7.5f, 1.15f, -4.4f), new Vector3(-6.4f, 1.15f, -4.4f)),
            Watch("Almost all", 3.5, 0.6f, NameOf(Friends), new(-2.2f, 0.7f, -3.4f), new(-3.4f, 1.1f, -4.2f)),
            Look(
                "Eight",
                3.8,
                0.75f,
                new(0.8f, 1.2f, 0f),
                Easing.EaseInOut,
                new(0.8f, 0.35f, -5.6f),
                new(0.8f, 2.6f, -12f)
            ),
            Look(
                "The signal",
                2.0,
                0.6f,
                new(0f, 3.5f, -12f),
                Easing.Linear,
                new(2f, 9f, -49f),
                new(1.7f, 8.8f, -48.4f)
            ),
            Look(
                "The answer",
                2.0,
                0.62f,
                new(0f, 1.5f, 0f),
                Easing.EaseOut,
                new(1.6f, 0.5f, -4.6f),
                new(1.1f, 0.5f, -3.2f)
            ),
            Follow("Alongside", 1.8, 0.85f, NameOf(0), new(-3.2f, 0.8f, 2.2f)),
            Look(
                "Head on",
                1.1,
                0.8f,
                new(0f, 1.2f, -40f),
                Easing.Linear,
                new(0.7f, 0.3f, -25f),
                new(0.5f, 0.4f, -24f)
            ),
            Look(
                "Two lines",
                1.4,
                0.8f,
                new(0f, 0f, Front - 1f),
                Easing.Linear,
                new(0f, 21f, Front + 3f),
                new(0f, 15f, Front + 2f)
            ),
            Orbit("The clash", 5.3, 0.75f, fight, 9.5f, 1.6f, 4.2f, 0.4f, 3.5f),
            Orbit("The spin", 2.9, 0.7f, new(0f, 0.6f, Front), 7.5f, 5.5f, 3.2f, 0.5f, -0.7f),
            Look(
                "Two left",
                2.0,
                0.55f,
                new(0f, 1.4f, -30f),
                Easing.Linear,
                new(1.3f, 0.45f, -15.6f),
                new(1.1f, 0.5f, -16.8f)
            ),
            Orbit("The circle", 6.0, 0.7f, duel, 6.5f, 2.2f, 1.2f, 1.9f, -0.9f),
            Look(
                "The pause",
                2.7,
                0.5f,
                new(0f, 1.1f, -26f),
                Easing.Linear,
                new(13f, 1.1f, -25.7f),
                new(11f, 1.1f, -26f)
            ),
            Look(
                "Back to back",
                3.2,
                0.62f,
                new(0.1f, 1.3f, -26.5f),
                Easing.Linear,
                new(1.4f, 2.0f, -32.6f),
                new(1.1f, 2.0f, -33.2f)
            ),
            Look("After", 3.5, 0.75f, new(0f, 0.6f, -24f), Easing.EaseInOut, new(9f, 11f, -35f), new(6f, 3.4f, -31f)),
            Look(
                "The hand",
                4.2,
                0.6f,
                new(-0.4f, 0.75f, -23.8f),
                Easing.EaseOut,
                new(5.4f, 1.2f, -24.8f),
                new(4f, 0.9f, -23.9f)
            ),
            Look(
                "Not what it seemed",
                3.4,
                0.8f,
                new(0f, 0.9f, -22f),
                Easing.EaseInOut,
                new(0f, 1.2f, -13.5f),
                new(0f, 5f, -8f)
            ),
            Orbit("The dance", 5.1, 0.85f, new(0f, 0.9f, -22f), 11f, 1.4f, 4.5f, -0.3f, 2.6f),
            Crane("Look again", End - 86.6),
        ];
        return Film.Of(shots);
    }

    private static Track Look(string name, double seconds, float fov, Vector3 at, Easing easing, params Vector3[] path)
    {
        var track = Path(name, AimMode.LookAt, path.Select(place => new ControlPoint(place, 0f, 0f, fov)));
        track = LegEasing.Set(TrackEditing.SetLookAt(track, at), 1, easing);
        return TrackEditing.SetDuration(track, (float)seconds);
    }

    /// <summary>Goes round <paramref name="at"/> from one angle to another, and from one height to another.</summary>
    private static Track Orbit(
        string name,
        double seconds,
        float fov,
        Vector3 at,
        float radius,
        float low,
        float high,
        float from,
        float to
    )
    {
        const int Points = 9;
        var path = Enumerable
            .Range(0, Points)
            .Select(i => i / (Points - 1f))
            .Select(share =>
            {
                var angle = float.Lerp(from, to, share);
                var away = new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle)) * radius;
                return at + away with { Y = float.Lerp(low, high, share) };
            });
        return Look(name, seconds, fov, at, Easing.Smooth, [.. path]);
    }

    /// <summary>Backs away from the hero while the lens closes in, so that they stay as big and the ridge behind them grows.</summary>
    private static Track Dolly(string name, double seconds)
    {
        const float Size = 3f;
        const float Side = 1f;
        float[] back = [3.6f, 4.4f, 5.4f, 7f, 9f, 12f, 16f, 21f];
        var path = back.Select(d => new ControlPoint(new Vector3(Side, 2.2f, d), 0f, 0f, 2f * MathF.Atan(Size / d)));
        var track = TrackEditing.SetLookAt(Path(name, AimMode.LookAt, path), new Vector3(Side, 2.2f, 0f));
        track = LegEasing.Set(LegEasing.Set(track, 1, Easing.EaseIn), back.Length - 1, Easing.EaseOut);
        return TrackEditing.SetDuration(track, (float)seconds);
    }

    /// <summary>Goes along the line of them, looking straight at each.</summary>
    private static Track Along(string name, double seconds, Vector3 from, Vector3 to)
    {
        var (yaw, pitch) = CameraRotation.YawPitch(new Vector3(0f, -0.02f, 1f));
        var path = new[] { from, to }.Select(place => new ControlPoint(place, yaw, pitch, 0.8f));
        var track = LegEasing.Set(Path(name, AimMode.AimKeys, path), 1, Easing.Linear);
        return TrackEditing.SetDuration(track, (float)seconds);
    }

    private static Track Watch(string name, double seconds, float fov, string who, params Vector3[] path)
    {
        var track = Path(name, AimMode.WatchTarget, path.Select(place => new ControlPoint(place, 0f, 0f, fov)));
        track = TrackEditing.SetAimHeight(TrackEditing.SetTarget(track, who, null), 1.1f);
        return TrackEditing.SetDuration(TrackEditing.SetSmoothing(track, 0.1f), (float)seconds);
    }

    private static Track Follow(string name, double seconds, float fov, string who, Vector3 from)
    {
        var track = Path(name, AimMode.FollowTarget, [new ControlPoint(from, 0f, 0f, fov)]);
        track = TrackEditing.SetAimHeight(TrackEditing.SetTarget(track, who, null), 1.1f);
        track = TrackEditing.SetFollowTurns(TrackEditing.SetSmoothing(track, 0f), false);
        return TrackEditing.SetHold(track, 0, (float)seconds);
    }

    /// <summary>Goes up over everyone, and stays there.</summary>
    private static Track Crane(string name, double seconds)
    {
        Vector3[] path = [new(0f, 2.6f, 4f), new(0f, 13f, 8f), new(0f, 26f, 3f)];
        var track = Path(name, AimMode.LookAt, path.Select(place => new ControlPoint(place, 0f, 0f, 0.85f)));
        track = TrackEditing.SetLookAt(track, new Vector3(0f, 0f, -9f));
        track = LegEasing.Set(LegEasing.Set(track, 1, Easing.EaseIn), 2, Easing.EaseOut);
        track = TrackEditing.SetHold(track, path.Length - 1, (float)(seconds - 5.6));
        return TrackEditing.SetDuration(track, (float)seconds);
    }

    private static Track Path(string name, AimMode aim, IEnumerable<ControlPoint> points) =>
        points.Aggregate(TrackEditing.Empty(aim, name), TrackEditing.Append);
}

internal class TheLastStand()
    : Film(
        LastStand.Everyone,
        (story, i) => LastStand.ActionsOf(i, (name, length) => ((TheLastStand)story).Does(name, length)),
        new Staging(LastStand.HomeOf, LastStand.NameOf, Stage.HeightAt, 0f, LastStand.Set()),
        LastStand.Filmed()
    )
{
    private double before;

    public override string Name => "Last stand/The film";

    protected override bool ShowsWindow => Shown > 0f;

    protected override float PanelShare => 0.42f;

    /// <summary>How far the timeline has come up from under the picture.</summary>
    protected virtual float Shown => LastStand.Shown(Session.Playhead);

    protected override float? PanelDrop => 1f - Shown;

    public override void Draw(Vector2 origin, Vector2 size, float dt)
    {
        World.ColourOf = row => LastStand.ColourOf(row - 1);
        World.Armed = row => LastStand.Armed(row - 1, Session.Playhead);
        // The marks come on at the end, and go off again at the start.
        var now = Session.Playhead;
        if (before < LastStand.Reveal != now < LastStand.Reveal)
            World.Overlaid = now >= LastStand.Reveal;
        before = now;
        base.Draw(origin, size, dt);
    }
}

internal sealed class TheLastStandWithItsTimeline : TheLastStand
{
    public override string Name => "Last stand/With its timeline";

    protected override float Shown => 1f;
}
