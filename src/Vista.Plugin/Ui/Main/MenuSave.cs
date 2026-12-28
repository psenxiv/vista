using Dalamud.Bindings.ImGui;

namespace Vista.Plugin.Ui.Main;

/// <summary>Saves the settings the menus' fields change once each is let go, even when its menu closes first.</summary>
internal sealed class MenuSave(Configuration config)
{
    private bool unsaved;

    /// <summary>Saves what a closed menu's field left unsaved; called every frame before the menus are drawn.</summary>
    public void CatchUp()
    {
        // A menu that closes while a field or colour is held never says it was let go.
        if (unsaved && !ImGui.IsAnyItemActive())
            Now();
    }

    /// <summary>Saves once the field just drawn is let go; <paramref name="changed"/> when it set a new value this frame.</summary>
    public void WhenLetGo(bool changed)
    {
        unsaved |= changed;
        if (ImGui.IsItemDeactivatedAfterEdit())
            Now();
    }

    public void Now()
    {
        config.Save();
        unsaved = false;
    }
}
