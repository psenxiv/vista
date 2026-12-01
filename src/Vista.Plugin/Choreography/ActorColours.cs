#if DEBUG
namespace Vista.Plugin.Choreography;

/// <summary>The colour each actor has on the timeline and in the world, as ImGui ABGR.</summary>
internal static class ActorColours
{
    // As bright as each other, and arranged so that neighbours are far apart in hue.
    private static readonly uint[] All =
    [
        0xFF7C92E8, // Coral
        0xFFE0B76D, // Sky
        0xFF5BB6D9, // Amber
        0xFFD895CF, // Orchid
        0xFF6CC4A9, // Lime
        0xFFEEA59A, // Periwinkle
        0xFFA1C76C, // Mint
        0xFFB08FE7, // Rose
    ];

    /// <summary>The colour of the actor of row <paramref name="row"/>, the same for as long as the row lasts.</summary>
    public static uint Of(int row) => All[(row - 1) % All.Length];

    /// <summary><paramref name="colour"/> at <paramref name="share"/> of its opacity.</summary>
    public static uint Faded(uint colour, float share) =>
        (colour & 0x00FFFFFF) | ((uint)((colour >> 24) * share) << 24);
}
#endif
