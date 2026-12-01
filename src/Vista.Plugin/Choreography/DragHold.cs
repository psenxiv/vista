#if DEBUG
using Dalamud.Plugin.Services;

namespace Vista.Plugin.Choreography;

/// <summary>Holds the choreography as being dragged until the drag ends, or whatever draws it stops being drawn, since nothing then reports the mouse letting go.</summary>
internal sealed class DragHold(ChoreographySession choreography)
{
    private bool held;
    private int undrawn;

    /// <summary>True when something else has ended the drag this began.</summary>
    public bool Lost => held && !choreography.Dragging;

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
        Plugin.Framework.Update -= EndUndrawn;
        held = choreography.Dragging = false;
    }

    private void EndUndrawn(IFramework framework)
    {
        if (++undrawn > ChoreographySession.MostUndrawn)
            choreography.Dragging = false;
    }
}
#endif
