#if DEBUG
using System.Numerics;
using Vista.Core.Choreography;
using Vista.Core.SelfTest;
using Vista.Core.Session;
using Vista.Plugin.Choreography;
using Vista.Plugin.Game;

namespace Vista.Plugin.SelfTest;

/// <summary>Reads what a self-test run needs: its characters, the ground the test scene would have around the lead, and the lead's namesakes.</summary>
internal static class StageReading
{
    /// <summary>Everything a run with <paramref name="lead"/> and <paramref name="partner"/> needs, as it is now.</summary>
    public static SelfTestReadings Of(SessionState state, GposeCharacter? lead, GposeCharacter? partner)
    {
        var seen = Everyone();
        Vector3? feet = seen.Find(character => character.Actor.Equals(lead)) is { Drawn: true } found
            ? found.Feet
            : null;
        var (underLead, places) = Ground(feet);
        return new SelfTestReadings(
            Plugin.ClientState.IsGPosing,
            state.Mode,
            LeadReady: feet is not null,
            PartnerReady: seen.Exists(character => character.Drawn && character.Actor.Equals(partner)),
            feet?.Y,
            underLead,
            places,
            lead is not null && feet is { } at ? Namesakes(seen, lead, partner, at) : 0,
            state.Stopped
        );
    }

    /// <summary>The ground under a lead standing at <paramref name="feet"/> and at every start and mark around them, looked for as the Timeline does; none when they aren't standing anywhere.</summary>
    public static (float? UnderLead, IReadOnlyList<(string Place, float? Height)> Places) Ground(Vector3? feet) =>
        feet is { } at
            ? (GroundAt(at), [.. SelfTestStaging.Places(at).Select(place => (place.Place, GroundAt(place.At)))])
            : (null, []);

    /// <summary>How many others in GPose a shot could take for <paramref name="lead"/>, standing at <paramref name="feet"/>.</summary>
    public static int Namesakes(GposeCharacter lead, GposeCharacter partner, Vector3 feet) =>
        Namesakes(Everyone(), lead, partner, feet);

    private static int Namesakes(List<SeenCharacter> seen, GposeCharacter lead, GposeCharacter? partner, Vector3 feet)
    {
        var characters = seen.ConvertAll(character =>
            (
                character.Actor,
                character.Actor.Name,
                CharacterTable.WorldAt(character.Actor.Index),
                // One whose model isn't drawn has no place where they're seen, only their own.
                character.Drawn
                    ? character.Feet
                    : Plugin.ObjectTable[character.Actor.Index]?.Position ?? feet
            )
        );
        return SelfTestActors.Namesakes(characters, lead, partner, feet);
    }

    private static List<SeenCharacter> Everyone()
    {
        var seen = new List<SeenCharacter>();
        GposeCharacters.List(seen);
        return seen;
    }

    private static float? GroundAt(Vector3 place) => Game.Ground.Within(place, Footing.Reach);
}
#endif
