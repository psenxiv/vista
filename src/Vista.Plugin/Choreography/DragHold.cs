#if DEBUG
using Dalamud.Plugin.Services;

namespace Vista.Plugin.Choreography;

/// <summary>Holds the choreography as being dragged until the drag ends, or whatever draws it stops being drawn, since nothing then reports the mouse letting go.</summary>
internal sealed class DragHold(ChoreographySession choreography)
{
    /// <summary>How many framework updates in a row may pass undrawn before whatever the mouse holds counts as let go.</summary>
    private const int MostUndrawn = 10;

    private bool held;
    private bool lost;
    private int undrawn;

    /// <summary>True when something else, or being undrawn, has ended the drag this began.</summary>
    public bool Lost => held && (lost || !choreography.Dragging);

    /// <summary>Begins the drag, if it hasn't.</summary>
    public void Begin()
    {
        if (held)
            return;
        held = choreography.Dragging = true;
        undrawn = 0;
        Plugin.Framework.Update += EndUndrawn;
    }

    /// <summary>Notes that what's dragged is still drawn. Call each frame.</summary>
    public void Drawn() => undrawn = 0;

    /// <summary>Ends the drag, if it began.</summary>
    public void End()
    {
        if (!held)
            return;
        if (!lost)
        {
            Plugin.Framework.Update -= EndUndrawn;
            choreography.Dragging = false;
        }

        held = lost = false;
    }

    private void EndUndrawn(IFramework framework)
    {
        if (++undrawn <= MostUndrawn)
            return;
        Plugin.Framework.Update -= EndUndrawn;
        lost = true;
        choreography.Dragging = false;
    }
}
#endif
