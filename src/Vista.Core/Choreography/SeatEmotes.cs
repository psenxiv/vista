namespace Vista.Core.Choreography;

/// <summary>A kind of seat's own emotes: its sit, its stand-up, and its alternate poses in number order, pose n at index n − 1.</summary>
public sealed record SeatEmotes(uint Sit, uint StandUp, IReadOnlyList<uint> Poses)
{
    /// <summary>The emote that holds <paramref name="pose"/>: its alternate's, or the sit's for 0 or a pose the game doesn't have.</summary>
    public uint EmoteFor(int pose) => pose >= 1 && pose <= Poses.Count ? Poses[pose - 1] : Sit;
}
