using Dalamud.Bindings.ImGui;
using Vista.Core.Session;

namespace Vista.Plugin.Ui.Widgets;

/// <summary>Runs a drag field as a live edit: begun on grab, previewed on each change, one undo step on release.</summary>
internal static class LiveDrag
{
    /// <summary>Draws a field showing <paramref name="value"/> with <paramref name="field"/> and runs it as a live edit, previewing each new value.</summary>
    public static void Field(
        SessionState session,
        float value,
        FieldDraw<float> field,
        Action<float> preview,
        ref uint? held
    )
    {
        var edited = value;
        var changed = field(ref edited);
        Handle(session, changed, () => preview(edited), ref held);
    }

    /// <summary>Handles the item just drawn; <paramref name="held"/> is its id until it lets go, so a closing window can end it.</summary>
    private static void Handle(SessionState session, bool changed, Action preview, ref uint? held)
    {
        var id = ImGuiP.GetItemID();
        if (ImGui.IsItemActivated())
        {
            session.BeginFieldEdit(id);
            held = id;
        }

        if (changed)
            preview();
        if (!ImGui.IsItemDeactivated())
            return;
        // A field drawn earlier may have been picked up this frame, and it's the one held now.
        if (held == id)
            held = null;
        session.EndFieldEdit(id);
    }

    /// <summary>Ends a drag a closed window never saw let go.</summary>
    public static void End(SessionState session, ref uint? held)
    {
        if (held is not { } id)
            return;
        held = null;
        session.EndFieldEdit(id);
    }
}
