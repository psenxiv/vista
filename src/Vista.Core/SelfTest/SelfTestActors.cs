#if DEBUG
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
}
#endif
