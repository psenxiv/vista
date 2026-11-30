using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Vista.Core.Display;
using Vista.Core.Input;
using Vista.Core.Session;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Ui.Main;

/// <summary>The Monitor menu: clean feed, and the framing guides and their style.</summary>
internal sealed class MonitorMenu(GameSession game, Configuration config)
{
    private readonly SessionState session = game.State;
    private bool unsaved;

    public void Draw()
    {
        // Dragging out over the Monitor menu closes a submenu before its slider or colour says it was let go.
        if (unsaved && !ImGui.IsAnyItemActive())
            Save();

        using var menu = ImRaii.Menu("Monitor");
        if (!menu)
            return;
        var clean = session.CleanFeed;
        if (
            Menu.Check(
                "Clean feed",
                ref clean,
                session.Mode != CameraMode.Off,
                HotkeyTable.CleanFeed.Hotkey.DisplayName
            )
        )
            session.CleanFeed = clean;

        ImGui.Separator();
        DrawAspect();
        var thirds = config.ShowThirds;
        if (Menu.Check("Rule of thirds", ref thirds))
        {
            config.ShowThirds = thirds;
            Save();
        }
        var crosshair = config.ShowCrosshair;
        if (Menu.Check("Centre crosshair", ref crosshair))
        {
            config.ShowCrosshair = crosshair;
            Save();
        }
        var safeArea = config.ShowSafeArea;
        if (Menu.Check("Action safe area", ref safeArea))
        {
            config.ShowSafeArea = safeArea;
            Save();
        }
        DrawStyle();
    }

    /// <summary>Aspect ratio's submenu: the choices, and the sizes of the custom two.</summary>
    private void DrawAspect()
    {
        using var menu = ImRaii.Menu("Aspect ratio");
        if (!menu)
            return;
        foreach (var choice in Enum.GetValues<AspectChoice>())
        {
            if (!Menu.Choice(ActiveFrame.Label(choice), choice == config.Aspect))
                continue;
            config.Aspect = choice;
            Save();
        }

        ImGui.Separator();
        var ratio = config.FrameRatio;
        var changed = Menu.Slider(
            "Ratio",
            ref ratio,
            ActiveFrame.MinRatio,
            ActiveFrame.MaxRatio,
            "%.2f",
            config.Aspect == AspectChoice.CustomRatio
        );
        if (changed)
            config.FrameRatio = ActiveFrame.ClampRatio(ratio);
        SaveWhenLetGo(changed);

        var bars = config.FrameBars;
        changed = Menu.Slider(
            "Bar height",
            ref bars,
            ActiveFrame.MinBars,
            ActiveFrame.MaxBars,
            "%.0f px",
            config.Aspect == AspectChoice.CustomBars
        );
        if (changed)
            config.FrameBars = ActiveFrame.ClampBars(bars);
        SaveWhenLetGo(changed);
    }

    /// <summary>Guide style's submenu: how dark the masks are, and how the lines look.</summary>
    private void DrawStyle()
    {
        using var menu = ImRaii.Menu("Guide style");
        if (!menu)
            return;
        var opacity = FrameGuides.Percent(config.MaskOpacity);
        var changed = Menu.Slider(
            "Mask opacity",
            ref opacity,
            FrameGuides.Percent(FrameGuides.MinOpacity),
            FrameGuides.Percent(FrameGuides.MaxOpacity),
            "%.0f%%"
        );
        if (changed)
            config.MaskOpacity = FrameGuides.FromPercent(opacity);
        SaveWhenLetGo(changed);

        var colour = config.GuideColour;
        changed = Menu.Colour("Guide colour", ref colour);
        if (changed)
            config.GuideColour = colour;
        SaveWhenLetGo(changed);

        var thickness = config.GuideThickness;
        changed = Menu.Slider(
            "Line thickness",
            ref thickness,
            FrameGuides.MinThickness,
            FrameGuides.MaxThickness,
            "%.1f px"
        );
        if (changed)
            config.GuideThickness = FrameGuides.ClampThickness(thickness);
        SaveWhenLetGo(changed);

        var shadow = config.GuideShadow;
        if (Menu.Check("Drop shadow", ref shadow))
        {
            config.GuideShadow = shadow;
            Save();
        }
    }

    /// <summary>Saves once the slider or colour just drawn is let go.</summary>
    private void SaveWhenLetGo(bool changed)
    {
        unsaved |= changed;
        if (ImGui.IsItemDeactivatedAfterEdit())
            Save();
    }

    private void Save()
    {
        config.Save();
        unsaved = false;
    }
}
