using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Vista.Core.Display;
using Vista.Core.Input;
using Vista.Core.Session;
using Vista.Plugin.Session;
using Vista.Plugin.Ui.Widgets;

namespace Vista.Plugin.Ui.Main;

/// <summary>The Monitor menu: clean feed, the framing guides and their style, and the slate.</summary>
internal sealed class MonitorMenu(GameSession game, Configuration config)
{
    private readonly SessionState session = game.State;
    private bool unsaved;

    // True when a field or colour drawn this frame is being dragged.
    private bool dragging;

    public void Draw()
    {
        // A menu that closes while a field or colour is held never says it was let go.
        if (unsaved && !ImGui.IsAnyItemActive())
            Save();

        dragging = false;
        using var menu = ImRaii.Menu("Monitor");
        if (!menu)
            return;
        var clean = session.CleanFeed;
        if (
            Menu.Check(
                "Clean feed",
                ref clean,
                session.Mode != CameraMode.Off,
                HotkeyTable.CleanFeed.Hotkey.DisplayName,
                keepOpen: true
            )
        )
            session.CleanFeed = clean;

        ImGui.Separator();
        DrawAspect();
        Tick("Rule of thirds", config.ShowThirds, on => config.ShowThirds = on);
        Tick("Centre crosshair", config.ShowCrosshair, on => config.ShowCrosshair = on);
        Tick("Action safe area", config.ShowSafeArea, on => config.ShowSafeArea = on);
        DrawStyle();

        ImGui.Separator();
        DrawSlate();
        if (dragging)
            Menu.IgnoreMouse();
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
        var changed = Menu.Field(
            "Ratio",
            ref ratio,
            new(0.01f, ActiveFrame.MinRatio, ActiveFrame.MaxRatio),
            "%.2f",
            config.Aspect == AspectChoice.CustomRatio
        );
        if (changed)
            config.FrameRatio = ActiveFrame.ClampRatio(ratio);
        SaveWhenLetGo(changed);

        var bars = config.FrameBars;
        changed = Menu.Field(
            "Bar height",
            ref bars,
            new(1f, ActiveFrame.MinBars, ActiveFrame.MaxBars),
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
        var changed = Menu.Field(
            "Mask opacity",
            ref opacity,
            new(0.5f, FrameGuides.Percent(FrameGuides.MinOpacity), FrameGuides.Percent(FrameGuides.MaxOpacity)),
            Units.PercentField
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
        changed = Menu.Field(
            "Line thickness",
            ref thickness,
            new(0.02f, FrameGuides.MinThickness, FrameGuides.MaxThickness),
            "%.1f px"
        );
        if (changed)
            config.GuideThickness = FrameGuides.ClampThickness(thickness);
        SaveWhenLetGo(changed);

        Tick("Drop shadow", config.GuideShadow, on => config.GuideShadow = on);
    }

    /// <summary>Slate's submenu: the start slate, the end slate, and what they share.</summary>
    private void DrawSlate()
    {
        using var menu = ImRaii.Menu("Slate");
        if (!menu)
            return;
        Tick("Start slate", config.StartSlate, on => config.StartSlate = on);

        float countIn = SlateLimits.ClampCountIn(config.SlateCountIn);
        var changed = Menu.Field(
            "Count-in",
            ref countIn,
            new(0.05f, SlateLimits.MinCountIn, SlateLimits.MaxCountIn),
            "%.0f s"
        );
        if (changed)
            config.SlateCountIn = SlateLimits.CountInFrom(countIn);
        SaveWhenLetGo(changed);

        var startColour = config.SlateStartColour;
        changed = Menu.Colour("Start colour", ref startColour);
        if (changed)
            config.SlateStartColour = startColour;
        SaveWhenLetGo(changed);

        ImGui.Separator();
        Tick("End slate", config.EndSlate, on => config.EndSlate = on);

        var endColour = config.SlateEndColour;
        changed = Menu.Colour("End colour", ref endColour);
        if (changed)
            config.SlateEndColour = endColour;
        SaveWhenLetGo(changed);

        ImGui.Separator();
        float flash = SlateLimits.ClampFlash(config.SlateFlash);
        changed = Menu.Field("Flash length", ref flash, new(1f, SlateLimits.MinFlash, SlateLimits.MaxFlash), "%.0f ms");
        if (changed)
            config.SlateFlash = SlateLimits.FlashFrom(flash);
        SaveWhenLetGo(changed);

        Tick("Chimes", config.SlateChimes, on => config.SlateChimes = on);
    }

    /// <summary>A setting's ticked item, set and saved when chosen.</summary>
    private void Tick(string label, bool on, Action<bool> set)
    {
        if (!Menu.Check(label, ref on, keepOpen: true))
            return;
        set(on);
        Save();
    }

    /// <summary>Notes whether the field or colour just drawn is being dragged, and saves once it's let go.</summary>
    private void SaveWhenLetGo(bool changed)
    {
        unsaved |= changed;
        dragging |= ImGui.IsItemActive() && ImGui.IsMouseDown(ImGuiMouseButton.Left);
        if (ImGui.IsItemDeactivatedAfterEdit())
            Save();
    }

    private void Save()
    {
        config.Save();
        unsaved = false;
    }
}
