#if DEBUG
using Vista.Core.Choreography;
using Vista.Plugin.Game;

namespace Vista.Plugin.Choreography;

/// <summary>The rows' actors, and those whose row is gone but may return or is still being let go of: who each is in this GPose, taking hold of them and letting go. A fault with one never keeps another held.</summary>
internal sealed class ActorCast(ActorRows rows, Faults faults)
{
    /// <summary>How often, in milliseconds, rows whose actor isn't found are looked for, and taking hold of an actor who can't be yet is tried.</summary>
    private const long TryEvery = 250;

    /// <summary>Why someone an earlier row still holds isn't taken.</summary>
    public static readonly ActorRefusal StillHeld = new(
        ActorProblem.PuttingBack,
        "they're still being let go of",
        Waits: true
    );

    private readonly List<RowActor> actors = [];
    private readonly List<SeenCharacter> listed = [];
    private readonly List<RowActor> unmatched = [];
    private readonly List<(ActorCharacter Who, int LastIndex)> sought = [];
    private readonly List<ActorCandidate> candidates = [];
    private long lastLook;

    /// <summary>The actor of a row, if there's such a row.</summary>
    public RowActor? Of(int row)
    {
        foreach (var actor in actors)
            if (actor.Row == row && RowOf(actor) is not null)
                return actor;
        return null;
    }

    /// <summary>The row whose actor is <paramref name="target"/>, if any.</summary>
    public int? RowOf(GposeCharacter target)
    {
        foreach (var actor in actors)
            if (actor.Target == target && actor.Here && RowOf(actor) is not null)
                return actor.Row;
        return null;
    }

    /// <summary>Gives a row new, or given to another character, its actor, who has been found.</summary>
    public RowActor Add(int row, int casting, GposeCharacter target)
    {
        var actor = Ensure(row, casting, RowActor.WhoIs(target));
        actor.Bind(target);
        return actor;
    }

    /// <summary>The actor of a row as <paramref name="casting"/> gave it, made for <paramref name="who"/> when there's none.</summary>
    public RowActor Ensure(int row, int casting, ActorCharacter who)
    {
        if (actors.Find(a => !a.Dropped && a.Row == row && a.Casting == casting) is { } known)
            return known;
        var actor = new RowActor(row, casting, who);
        actors.Add(actor);
        return actor;
    }

    /// <summary>True when an actor other than <paramref name="actor"/> still holds <paramref name="target"/>.</summary>
    public bool HeldByAnother(RowActor actor, GposeCharacter target)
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
            var row = RowOf(actor);
            actor.Leaving = row is null;
            actor.MayReturn |= row is { Listed: true };
            try
            {
                Watch(actor, row, reason, gposing);
            }
            catch (Exception ex)
            {
                Fault("letting go of an actor", actor, ex);
            }

            if (!actor.Puppet.Busy && (actor.Target is not { } target || !HeldByAnother(actor, target)))
                actor.PutBackDone();
            if (actor is { Leaving: true, Puppet.Busy: false } && (!actor.MayReturn || actor.Dropped))
                actors.RemoveAt(i);
        }
    }

    /// <summary>Lets go of every actor no entry of <paramref name="next"/> has by its id, casting and character, so that rows of another choreography or scene are given their own.</summary>
    public void Recast(IReadOnlyList<ActorEntry> next)
    {
        foreach (var actor in actors)
        {
            if (actor.Dropped || next.Any(e => e.Id == actor.Row && e.Casting == actor.Casting && actor.Is(e.Who)))
                continue;
            (actor.Dropped, actor.Leaving, actor.Asked) = (true, true, false);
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
    public void Fault(string where, RowActor actor, Exception exception)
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
                (actor.Asked, actor.TriesAt) = (true, 0);
    }

    /// <summary>Drops every asking to take hold.</summary>
    public void AskNone()
    {
        foreach (var actor in actors)
            actor.Asked = false;
    }

    /// <summary>Takes hold of each actor that's asked for, finding who they are first in <paramref name="seen"/>, or in GPose when that's null, and tries again a little later with one that can't be yet.</summary>
    public void TakeAsked(IReadOnlyList<SeenCharacter>? seen)
    {
        var now = Environment.TickCount64;
        if (!AnyDue(now))
            return;
        Match(seen);
        foreach (var actor in actors)
        {
            if (!actor.Asked || now < actor.TriesAt)
                continue;
            actor.TriesAt = now + TryEvery;
            if (actor is { Leaving: false, Puppet.Holds: false } && RowOf(actor) is { Listed: true })
                Take(actor);
            actor.Asked = actor is { Leaving: false, Puppet.Holds: false, Here: true };
        }
    }

    /// <summary>True when an actor is asked for and taking hold of them is due.</summary>
    private bool AnyDue(long now)
    {
        foreach (var actor in actors)
            if (actor.Asked && now >= actor.TriesAt)
                return true;
        return false;
    }

    /// <summary>Looks in <paramref name="seen"/>, every character in GPose now, for the rows' actors that aren't found, every so often.</summary>
    public void Look(IReadOnlyList<SeenCharacter> seen)
    {
        var now = Environment.TickCount64;
        if (now - lastLook < TryEvery)
            return;
        lastLook = now;
        Match(seen);
    }

    /// <summary>Finds the rows' actors that haven't been in this GPose, or have gone from it and aren't held, in <paramref name="seen"/>, or in GPose when that's null: in table order, each character for one row, by name, world and kind.</summary>
    public void Match(IReadOnlyList<SeenCharacter>? seen = null)
    {
        if (!actors.Exists(IsUnmatched))
            return;
        if (seen is null)
        {
            GposeCharacters.List(listed);
            seen = listed;
        }

        unmatched.Clear();
        sought.Clear();
        candidates.Clear();
        foreach (var actor in actors)
        {
            if (!IsUnmatched(actor))
                continue;
            unmatched.Add(actor);
            sought.Add((actor.Who, actor.LastIndex));
        }

        foreach (var candidate in seen)
            candidates.Add(
                new ActorCandidate(RowActor.WhoIs(candidate.Actor), candidate.Drawn, IsTaken(candidate.Actor))
            );
        foreach (var (actor, candidate) in ActorMatching.Pair(sought, candidates))
            Bind(unmatched[actor], seen[candidate].Actor);
    }

    private void Bind(RowActor actor, GposeCharacter target)
    {
        actor.Bind(target);
        if (RowOf(actor) is { } row)
            rows.SetWho(row.Id, row.Who with { Index = target.Index });
    }

    private static void Watch(RowActor actor, ActorRow? row, string? reason, bool gposing)
    {
        if (reason is not null)
            actor.Asked = false;
        if (!gposing)
            actor.Unbind("GPose ended");
        else if (
            (reason ?? actor.LetGoReason() ?? (row is { Listed: false } ? "they have no actions" : null)) is { } why
        )
            actor.Puppet.LetGo(why);
    }

    private void Take(RowActor actor) => actor.Refuse(WhyNotTaken(actor));

    /// <summary>Takes hold of a listed row's actor now, even during a drag, unless they're held or leaving.</summary>
    public void TakeNow(int row)
    {
        if (Of(row) is { Leaving: false, Puppet.Holds: false } actor && RowOf(actor) is { Listed: true })
            Take(actor);
    }

    /// <summary>Takes hold of an actor, or says why not.</summary>
    private ActorRefusal? WhyNotTaken(RowActor actor)
    {
        if (!actor.Here)
            return new ActorRefusal(ActorProblem.AnotherArea, "their actions were made in another territory");
        if (actor.Target is not { } target)
            return new ActorRefusal(ActorProblem.Missing, "they weren't found in GPose");
        return HeldByAnother(actor, target) ? StillHeld : actor.Puppet.Take(target);
    }

    private static bool IsUnmatched(RowActor actor) =>
        actor is { Leaving: false, Here: true, Puppet.Busy: false } && (actor.Target is null || !actor.Present);

    /// <summary>True when the character is already a row's.</summary>
    private bool IsTaken(GposeCharacter target)
    {
        foreach (var actor in actors)
            if (!actor.Leaving && actor.Target == target)
                return true;
        return false;
    }

    /// <summary>The row an actor has, unless it's gone or another character's.</summary>
    private ActorRow? RowOf(RowActor actor) =>
        !actor.Dropped && rows.Find(actor.Row) is { } row && row.Casting == actor.Casting ? row : null;
}
#endif
