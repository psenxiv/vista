#if DEBUG
using System.Numerics;

namespace Vista.Core.SelfTest;

/// <summary>Which characters play a self-test's parts, from those in GPose and the ones chosen.</summary>
public static class SelfTestActors
{
    /// <summary>The lead: the one <paramref name="chosen"/> while they're in GPose, otherwise the first there who <paramref name="isPlayer"/>, or null.</summary>
    public static T? Lead<T>(IReadOnlyList<T> inGpose, T? chosen, Func<T, bool> isPlayer)
        where T : class => chosen is not null && inGpose.Contains(chosen) ? chosen : inGpose.FirstOrDefault(isPlayer);

    /// <summary>The partner: the one <paramref name="chosen"/> while they're in GPose and aren't the <paramref name="lead"/>, otherwise null for none.</summary>
    public static T? Partner<T>(IReadOnlyList<T> inGpose, T? chosen, T? lead)
        where T : class => chosen is not null && inGpose.Contains(chosen) && !chosen.Equals(lead) ? chosen : null;

    /// <summary>How many characters in the scene's layout around <paramref name="anchor"/> a shot could take for the lead: those with their name and world, or their name alone when the lead has no world, as shots match them. The lead and the partner don't count.</summary>
    public static int Namesakes<T>(
        IReadOnlyList<(T Who, string Name, string? World, Vector3 Feet)> inGpose,
        T lead,
        T partner,
        Vector3 anchor
    )
        where T : class
    {
        var (_, name, world, _) = inGpose.FirstOrDefault(character => character.Who.Equals(lead));
        return inGpose.Count(character =>
            !character.Who.Equals(lead)
            && !character.Who.Equals(partner)
            && character.Name == name
            && (world is null || character.World == world)
            && Vector3.Distance(character.Feet, anchor) <= SelfTestChecks.LayoutReach
        );
    }
}
#endif
