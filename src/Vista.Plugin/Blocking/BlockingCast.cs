#if DEBUG
using Vista.Core.Blocking;
using Vista.Plugin.Game;

namespace Vista.Plugin.Blocking;

/// <summary>The rows' actors, and those whose row is gone that are still being let go of: who each is in this GPose, taking hold of them and letting go. A fault with one never keeps another held.</summary>
internal sealed class BlockingCast(BlockingRows rows, Faults faults)
{
    private readonly List<BlockingActor> actors = [];
    private readonly List<SeenActor> seen = [];
    private readonly HashSet<int> claimed = [];

    /// <summary>The actor of a row, if there's such a row.</summary>
    public BlockingActor? Of(int row)
    {
        foreach (var actor in actors)
            if (actor.Row == row && HasRow(actor))
                return actor;
        return null;
    }

    /// <summary>The row whose actor is <paramref name="target"/>, if any.</summary>
    public int? RowOf(GposeActor target)
    {
        foreach (var actor in actors)
            if (actor.Target == target && actor.Here && HasRow(actor))
                return actor.Row;
        return null;
    }

    /// <summary>Gives a new row its actor.</summary>
    public void Add(int row, GposeActor target) => actors.Add(new BlockingActor(row, target));

    /// <summary>True when an actor other than <paramref name="actor"/> still holds <paramref name="target"/>.</summary>
    public bool HeldByAnother(BlockingActor actor, GposeActor target)
    {
        foreach (var other in actors)
            if (other != actor && other.Puppet.Target == target)
                return true;
        return false;
    }

    /// <summary>Lets go of every actor that must be: all of them for <paramref name="reason"/>, and any whose own row, territory or wait asks for it; forgets them all once GPose has ended.</summary>
    public void Watch(string? reason)
    {
        var gposing = Plugin.ClientState.IsGPosing;
        for (var i = actors.Count - 1; i >= 0; i--)
        {
            var actor = actors[i];
            actor.Leaving |= !HasRow(actor);
            try
            {
                Watch(actor, reason, gposing);
            }
            catch (Exception ex)
            {
                Fault("letting go of an actor", actor, ex);
            }

            if (actor is { Leaving: true, Puppet.Busy: false })
                actors.RemoveAt(i);
        }
    }

    /// <summary>Lets go of every actor, each whatever happens with the others. Records no fault, since a fault is what can call it.</summary>
    public void LetGo(string reason)
    {
        foreach (var actor in actors)
        {
            actor.Asked = false;
            Faults.Attempt("letting go of an actor", () => actor.Puppet.LetGo(reason));
        }
    }

    /// <summary>Forgets every actor still held, writing nothing.</summary>
    public void Forget(string reason)
    {
        foreach (var actor in actors)
            Faults.Attempt("forgetting an actor", () => actor.Puppet.Forget(reason));
    }

    /// <summary>Records a fault with an actor, the first time only.</summary>
    public void Fault(string where, BlockingActor actor, Exception exception)
    {
        if (!actor.Faulted)
            faults.Record(where, exception);
        actor.Faulted = true;
    }

    /// <summary>Asks for every listed row's actor to be taken hold of.</summary>
    public void AskAll()
    {
        for (var i = 0; i < rows.Rows.Count; i++)
            if (rows.Rows[i].Listed && Of(rows.Rows[i].Id) is { } actor)
                actor.Asked = true;
    }

    /// <summary>Drops every asking to take hold.</summary>
    public void AskNone()
    {
        foreach (var actor in actors)
            actor.Asked = false;
    }

    /// <summary>Tries once to take hold of each actor that's asked for, finding who they are first.</summary>
    public void TakeAsked()
    {
        if (!AnyAsked())
            return;
        Match();
        foreach (var actor in actors)
        {
            if (!actor.Asked)
                continue;
            actor.Asked = false;
            if (actor is { Leaving: false, Puppet.Holds: false })
                Take(actor);
        }
    }

    /// <summary>Finds the rows' actors that haven't been in this GPose: in table order, each character for one row, by name, world and kind.</summary>
    public void Match()
    {
        if (!actors.Exists(IsUnmatched))
            return;
        GposeActors.List(seen);
        claimed.Clear();
        // In the order they were in the table, so that two of one name aren't swapped.
        foreach (var actor in actors.Where(IsUnmatched).OrderBy(a => a.LastIndex))
        {
            foreach (var candidate in seen)
            {
                if (
                    !actor.Resembles(candidate.Actor)
                    || IsTaken(candidate.Actor)
                    || !claimed.Add(candidate.Actor.Index)
                )
                    continue;
                // One whose model isn't drawn yet is theirs all the same, and waited for.
                if (candidate.Drawn)
                    actor.Bind(candidate.Actor);
                break;
            }
        }
    }

    private static void Watch(BlockingActor actor, string? reason, bool gposing)
    {
        if (reason is not null)
            actor.Asked = false;
        if (!gposing)
            actor.Unbind("GPose ended");
        else if ((reason ?? actor.LetGoReason()) is { } why)
            actor.Puppet.LetGo(why);
    }

    private void Take(BlockingActor actor) => actor.Refuse(WhyNotTaken(actor));

    /// <summary>Takes hold of an actor, or says why not.</summary>
    private string? WhyNotTaken(BlockingActor actor)
    {
        if (!actor.Here)
            return "their orders were made in another territory";
        if (actor.Target is not { } target)
            return "they weren't found in GPose";
        return HeldByAnother(actor, target) ? "they're still being let go of" : actor.Puppet.Take(target);
    }

    private bool AnyAsked()
    {
        foreach (var actor in actors)
            if (actor.Asked)
                return true;
        return false;
    }

    private static bool IsUnmatched(BlockingActor actor) => actor is { Leaving: false, Target: null, Here: true };

    /// <summary>True when the character is already a row's.</summary>
    private bool IsTaken(GposeActor target)
    {
        foreach (var actor in actors)
            if (!actor.Leaving && actor.Target == target)
                return true;
        return false;
    }

    private bool HasRow(BlockingActor actor)
    {
        for (var i = 0; i < rows.Rows.Count; i++)
            if (rows.Rows[i].Id == actor.Row)
                return true;
        return false;
    }
}
#endif
