namespace Vista.Core.Choreography;

/// <summary>An emote as the game has it: its id, its name in the client's language, main and intro timelines (0 for none), whether the game loops it, and what it does to the weapon.</summary>
public sealed record GameEmote(
    uint Id,
    string Name,
    ushort Main,
    ushort Intro,
    bool Loops,
    WeaponChange Weapon = WeaponChange.None
)
{
    /// <summary>The emote row the game is asked to play, which for an emote with a version for no target is that version's.</summary>
    public uint Plays { get; init; } = Id;

    /// <summary>The main timeline of the version aimed at a target, whose row is <see cref="Id"/>.</summary>
    public ushort AimedMain { get; init; } = Main;

    /// <summary>False for an emote known but not offered to pick, such as a seat's own.</summary>
    public bool Offered { get; init; } = true;

    /// <summary>The main timeline of the chair version of the version for no target, 0 for none.</summary>
    public ushort ChairMain { get; init; }

    /// <summary>The main timeline of the ground version of the version for no target, 0 for none.</summary>
    public ushort GroundMain { get; init; }

    /// <summary>The main timeline of the chair version of the version aimed at a target, 0 for none.</summary>
    public ushort AimedChairMain { get; init; }

    /// <summary>The main timeline of the ground version of the version aimed at a target, 0 for none.</summary>
    public ushort AimedGroundMain { get; init; }

    /// <summary>The main timeline of the version seated on <paramref name="kind"/>, aimed at a target or not, 0 for none.</summary>
    public ushort SeatedMain(SeatKind kind, bool aimed) =>
        (kind, aimed) switch
        {
            (SeatKind.Chair, false) => ChairMain,
            (SeatKind.Chair, true) => AimedChairMain,
            (_, false) => GroundMain,
            _ => AimedGroundMain,
        };

    /// <summary>True when the emote has a seated version, on a chair or the ground, aimed at a target or not.</summary>
    public bool HasSeated => ChairMain != 0 || GroundMain != 0 || AimedChairMain != 0 || AimedGroundMain != 0;

    /// <summary>The row and main timeline of the version aimed at a target, or of the version for no target.</summary>
    public (uint Row, ushort Main) Version(bool aimed) => aimed ? (Id, AimedMain) : (Plays, Main);

    /// <summary>The row the game is asked to play for <paramref name="version"/>, its main timeline, and its opening's, 0 for none; a seated version has no opening.</summary>
    public (uint Row, ushort Main, ushort Intro) Timelines(EmoteVersion version)
    {
        var (row, main) = Version(version.Aimed);
        return version.Seat is { } kind ? (row, SeatedMain(kind, version.Aimed), (ushort)0) : (row, main, Intro);
    }
}
