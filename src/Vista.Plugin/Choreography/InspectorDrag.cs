using Vista.Core.Choreography;

namespace Vista.Plugin.Choreography;

/// <summary>An Inspector field dragged by the mouse, changing what it's for from its first new value until it's let go, as one step to undo.</summary>
internal sealed class InspectorDrag(ChoreographySession choreography)
{
    private readonly DragHold hold = new(choreography);

    // The field the mouse has hold of, kept once its drag can't go on so that no other begins before it's let go.
    private string? field;
    private FieldDrag? drag;
    private bool missing;
    private bool drawn;

    /// <summary>The time the field being dragged adds its flag at, or null.</summary>
    public double? Time => drag?.Time;

    /// <summary>Gives field <paramref name="id"/>'s next value to what it's for, which <paramref name="begin"/> says as its drag begins.</summary>
    public void To(string id, float value, Func<FieldDrag?> begin)
    {
        if (field != id)
        {
            End();
            field = id;
            drag = begin();
            if (drag is null)
                return;
            missing = choreography.IsMissing(drag.Row);
            hold.Begin();
        }

        if (drag is not { } now)
            return;
        if (CanGoOn(now))
            choreography.MoveField(now, value);
        else
            Stop();
    }

    /// <summary>Notes that field <paramref name="id"/> is drawn this frame, ending its drag once it's let go or can't go on.</summary>
    public void Settle(string id, bool active, bool enabled)
    {
        if (field != id)
            return;
        drawn = true;
        hold.Drawn();
        if (!active)
            End();
        else if (drag is { } now && !(enabled && CanGoOn(now)))
            Stop();
    }

    /// <summary>Ends the drag if its field wasn't drawn since the last call. Call at the end of each frame.</summary>
    public void SettleUndrawn()
    {
        if (!drawn)
            End();
        drawn = false;
    }

    /// <summary>Ends the drag, keeping what it changed.</summary>
    public void End()
    {
        Stop();
        field = null;
    }

    private void Stop()
    {
        if (drag is not { } done)
            return;
        drag = null;
        choreography.EndField(done);
        hold.End();
    }

    /// <summary>True while the actions can be changed, the actor hasn't gone or come back, and nothing else has changed them or the selection.</summary>
    private bool CanGoOn(FieldDrag now) =>
        choreography.CanEdit
        && !hold.Lost
        && choreography.IsMissing(now.Row) == missing
        && now.CanGoOn(choreography.Rows);
}
