using Dalamud.Configuration;
using Vista.Core.Display;
using Vista.Core.Session;

namespace Vista.Plugin;

/// <summary>Vista's saved settings, kept by Dalamud in the plugin's config file.</summary>
[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    /// <summary>True once the welcome screen has been dismissed on this install.</summary>
    public bool WelcomeSeen { get; set; }

    /// <summary>The folder Vista keeps its vistaxiv folder in, or null until chosen.</summary>
    public string? SaveFolder { get; set; }

    /// <summary>The name of the scene last open, reopened on load.</summary>
    public string? LastScene { get; set; }

    /// <summary>True once the demo scene has been added to a save folder; after that only folders Vista creates get it.</summary>
    public bool DemoAdded { get; set; }

    /// <summary>The format each kind of file was last fully upgraded to; a missing entry means the first format.</summary>
    public IDictionary<string, int> Versions { get; set; } = new Dictionary<string, int>(StringComparer.Ordinal);

    /// <summary>The Hierarchy panel's width, in pixels.</summary>
    public float HierarchyWidth { get; set; } = PanelWidth.Sides.Default;

    /// <summary>The Playlist panel's width, in pixels.</summary>
    public float PlaylistWidth { get; set; } = PanelWidth.Sides.Default;

    /// <summary>The Timeline window's Inspector panel's width, in pixels.</summary>
    public float InspectorWidth { get; set; } = PanelWidth.Inspector.Default;

    /// <summary>The setting <see cref="WhenLive"/> replaced, kept only so an older config file's choice carries over.</summary>
    public bool HideUiInLive { get; set; }

    /// <summary>What playing in Live hides, or null until it is first chosen, when <see cref="HideUiInLive"/> decides.</summary>
    public LiveUi? WhenLive { get; set; }

    /// <summary>True to show track names above their anchors.</summary>
    public bool ShowTrackNames { get; set; } = true;

    /// <summary>The track names' size, as a multiple of the font size.</summary>
    public float TrackNameScale { get; set; } = TrackNameSize.Default;

    /// <summary>The depth of the camera drawn at each point, in yalms.</summary>
    public float CameraScale { get; set; } = CameraSize.Default;

    /// <summary>The shape of the active frame.</summary>
    public AspectChoice Aspect { get; set; } = AspectChoice.None;

    /// <summary>The active frame's width over its height while <see cref="Aspect"/> is the custom ratio.</summary>
    public float FrameRatio { get; set; } = ActiveFrame.DefaultRatio;

    /// <summary>The height of each bar while <see cref="Aspect"/> is the custom bars, in pixels.</summary>
    public float FrameBars { get; set; } = ActiveFrame.DefaultBars;

    /// <summary>True to show the rule of thirds.</summary>
    public bool ShowThirds { get; set; }

    /// <summary>True to show the centre crosshair.</summary>
    public bool ShowCrosshair { get; set; }

    /// <summary>True to show the action safe area.</summary>
    public bool ShowSafeArea { get; set; }

    /// <summary>How dark the masks outside the active frame are, from 0 to 1.</summary>
    public float MaskOpacity { get; set; } = FrameGuides.DefaultOpacity;

    /// <summary>The guides' colour, as ImGui ABGR.</summary>
    public uint GuideColour { get; set; } = 0xFFFFFFFF;

    /// <summary>The guides' line thickness, in pixels.</summary>
    public float GuideThickness { get; set; } = FrameGuides.DefaultThickness;

    /// <summary>True to draw a shadow under the guides.</summary>
    public bool GuideShadow { get; set; } = true;

    /// <summary>True to count in and flash before Live's playlist plays.</summary>
    public bool StartSlate { get; set; }

    /// <summary>The count-in, in seconds; 0 only flashes.</summary>
    public int SlateCountIn { get; set; } = SlateLimits.DefaultCountIn;

    /// <summary>The start flash's colour, as ImGui ABGR.</summary>
    public uint SlateStartColour { get; set; } = 0xFF00FF00;

    /// <summary>True to flash as Live's playlist finishes.</summary>
    public bool EndSlate { get; set; }

    /// <summary>The end flash's colour, as ImGui ABGR.</summary>
    public uint SlateEndColour { get; set; } = 0xFF0000FF;

    /// <summary>How long a flash lasts, in milliseconds.</summary>
    public int SlateFlash { get; set; } = SlateLimits.DefaultFlash;

    /// <summary>True to move the camera with the actors when the Timeline plays in Edit.</summary>
    public bool PlayWithCamera { get; set; }

    /// <summary>True to play a game chime with each count-in number and flash.</summary>
    public bool SlateChimes { get; set; }

    /// <summary>Writes the settings to disk.</summary>
    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
