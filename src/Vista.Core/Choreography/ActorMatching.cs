namespace Vista.Core.Choreography;

/// <summary>Which of GPose's characters becomes the actor of which row whose actor isn't found.</summary>
public static class ActorMatching
{
    /// <summary>Pairs each unmatched row with the first free character like them, in table order; an undrawn one is claimed but not paired.</summary>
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
                if (!unmatched[actor].Who.Resembles(candidate.Who) || candidate.Taken || !claimed.Add(c))
                    continue;
                if (candidate.Drawn)
                    pairs.Add((actor, c));
                break;
            }
        }

        return pairs;
    }
}
