using System;
using ChartForgeX.Themes;

namespace ChartForgeX.VisualArtifacts;

public sealed partial class SequenceArtifact {
    /// <summary>Gets explicit sequence role paints; unset roles use the active native theme.</summary>
    public SequenceArtifactPaint Paint { get; } = new();

    /// <summary>Gets or sets immutable optional logical allocations; null and empty retain incumbent output.</summary>
    public SequenceLayoutPolicy? Layout { get; set; }
    /// <summary>Gets or sets immutable role typography; explicit styles resolve over the active context.</summary>
    public SequenceTypography? Typography { get; set; }

    /// <summary>
    /// Gets or sets whether each participant's <see cref="SequenceArtifactParticipant.NavigationLinks"/> are drawn as a list open under its header.
    /// The entries are links in SVG and text in PNG, and messages start below the lists. The default leaves them out of the picture.
    /// </summary>
    public bool ShowNavigationLinks { get; set; }

    /// <summary>The same sequence for one preparation that leaves the open lists out. It shares every record with this one.</summary>
    internal SequenceArtifact WithoutDrawnNavigationLinks() {
        var copy = (SequenceArtifact)MemberwiseClone(); copy.ShowNavigationLinks = false; return copy;
    }

    private VisualTheme _theme = VisualTheme.Graphite();
    private ThemeMode _themeMode;

    /// <summary>Gets or sets the paired theme used by convenience SVG, PNG and HTML exports.</summary>
    /// <remarks>An explicit <see cref="Rendering.VisualRenderContext"/> supplied to <see cref="Prepare"/> takes precedence over these authored defaults.</remarks>
    public VisualTheme Theme { get => _theme; set => _theme = value ?? throw new ArgumentNullException(nameof(value)); }

    /// <summary>Gets or sets the palette mode used by convenience exports. <see cref="ThemeMode.Auto"/> renders as light.</summary>
    public ThemeMode ThemeMode {
        get => _themeMode;
        set {
            if (!Enum.IsDefined(typeof(ThemeMode), value)) throw new ArgumentOutOfRangeException(nameof(value));
            _themeMode = value;
        }
    }
}
