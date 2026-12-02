namespace Vista.Core.Choreography;

/// <summary>Which of GPose's characters becomes the actor of which row whose actor isn't found.</summary>
public static class ActorMatching
{
    /// <summary>Each of <paramref name="unmatched"/>, by the table index they were last at, paired with the first candidate with their name, world and kind that no row has or was given; one whose model isn't drawn is theirs all the same, so it's given to no other, but isn't paired yet. Pairs are positions in the two lists.</summary>
    public static IReadOnlyList<(int Actor, int Candidate)> Pair(
        IReadOnlyList<(ActorCharacter Who, int LastIndex)> unmatched,
        IReadOnlyList<ActorCandidate> candidates
    )
    {
        var pairs = new List<(int Actor, int Candidate)>();
        var claimed = new HashSet<int>();
        // In the order they were in the table, so that two of one name aren't swapped.
        foreach (var actor in Enumerable.Range(0, unmatched.Count).OrderBy(i => unmatched[i].LastIndex))
        {
            for (var c = 0; c < candidates.Count; c++)
            {
                var candidate = candidates[c];
                if (!Resembles(unmatched[actor].Who, candidate.Who) || candidate.Taken || !claimed.Add(c))
                    continue;
                if (candidate.Drawn)
                    pairs.Add((actor, c));
                break;
            }
        }

        return pairs;
    }

    /// <summary>True when two characters have the same name, world and kind.</summary>
    private static bool Resembles(ActorCharacter a, ActorCharacter b) =>
        a.Name == b.Name && a.World == b.World && a.Kind == b.Kind;
}
