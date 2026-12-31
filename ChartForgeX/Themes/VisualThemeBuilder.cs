using System;
using System.Collections.Generic;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Typography;

namespace ChartForgeX.Themes;

/// <summary>Builds one immutable paired theme. Mutable values are never retained by the resulting theme.</summary>
public sealed class VisualThemeBuilder {
    /// <summary>Creates a builder from the canonical theme.</summary>
    public VisualThemeBuilder() : this(VisualTheme.Graphite()) { }

    /// <summary>Creates an independent editable copy of an existing theme.</summary>
    public VisualThemeBuilder(VisualTheme theme) {
        if (theme == null) throw new ArgumentNullException(nameof(theme));
        Light = theme.Resolve(ThemeMode.Light).ToTokens(); Dark = theme.Resolve(ThemeMode.Dark).ToTokens();
        Typography = theme.Typography; Spacing = theme.Spacing; SeriesStrokeWidth = theme.SeriesStrokeWidth;
        MarkerRadius = theme.MarkerRadius; AreaOpacity = theme.AreaOpacity; BarRadius = theme.BarRadius;
        GridStrokeWidth = theme.GridStrokeWidth; AxisStrokeWidth = theme.AxisStrokeWidth; CardRadius = theme.CardRadius;
        PlotRadius = theme.PlotRadius; CardShadowOpacity = theme.CardShadowOpacity; CardShadowColor = theme.CardShadowColor;
        GaugeStrokeWidth = theme.GaugeStrokeWidth; GaugeBandWidth = theme.GaugeBandWidth;
        MaximumBarWidth = theme.MaximumBarWidth;
        LightEffects = theme.ResolveEffects(ThemeMode.Light); DarkEffects = theme.ResolveEffects(ThemeMode.Dark);
        BarStyle = theme.BarStyle; SeriesStyles = theme.SeriesStyles;
        TitleAlignment = theme.TitleAlignment; LegendPosition = theme.LegendPosition; DonutInnerRadiusRatio = theme.DonutInnerRadiusRatio;
        foreach (var pair in theme.CopySeriesDefaults()) _series[pair.Key] = pair.Value;
    }

    private readonly Dictionary<ChartSeriesKind, VisualSeriesDefaults> _series = new();

    /// <summary>Configures the defaults for one series kind, such as the width and markers of every line.</summary>
    /// <param name="kind">The series kind.</param>
    /// <param name="configure">Edits the kind's defaults; settings that do not apply to the kind fail in <see cref="Build"/>.</param>
    /// <returns>The current builder.</returns>
    public VisualThemeBuilder Series(ChartSeriesKind kind, Action<VisualSeriesDefaults> configure) {
        if (!Enum.IsDefined(typeof(ChartSeriesKind), kind)) throw new ArgumentOutOfRangeException(nameof(kind));
        if (configure == null) throw new ArgumentNullException(nameof(configure));
        var defaults = _series.TryGetValue(kind, out var current) ? current.Clone() : new VisualSeriesDefaults();
        configure(defaults);
        _series[kind] = defaults;
        return this;
    }

    /// <summary>Removes the defaults for one series kind, restoring the global theme values for it.</summary>
    /// <param name="kind">The series kind.</param>
    /// <returns>The current builder.</returns>
    public VisualThemeBuilder ClearSeries(ChartSeriesKind kind) { _series.Remove(kind); return this; }

    /// <summary>Gets the independently editable light color palette.</summary>
    public VisualDesignTokens Light { get; }
    /// <summary>Gets the independently editable dark color palette.</summary>
    public VisualDesignTokens Dark { get; }
    /// <summary>Gets or sets the complete shared font scale.</summary>
    public VisualTypography Typography { get; set; }
    /// <summary>Gets or sets the standard layout gap.</summary>
    public double Spacing { get; set; }
    /// <summary>Gets or sets the data-line width.</summary>
    public double SeriesStrokeWidth { get; set; }
    /// <summary>Gets or sets the point radius.</summary>
    public double MarkerRadius { get; set; }
    /// <summary>Gets or sets the area fill opacity.</summary>
    public double AreaOpacity { get; set; }
    /// <summary>Gets or sets the bar corner radius.</summary>
    public double BarRadius { get; set; }
    /// <summary>Gets or sets the maximum regular bar thickness in drawing pixels, default 64.</summary>
    public double MaximumBarWidth { get; set; }
    /// <summary>Gets or sets the surface of bars, flat by default.</summary>
    public ChartBarStyle BarStyle { get; set; }
    /// <summary>Gets or sets the texture, marker shape and dash of each palette slot; the list repeats. Empty by default.</summary>
    public IReadOnlyList<VisualSeriesStyle> SeriesStyles { get; set; }
    /// <summary>Gets or sets where chart and grid titles stand, left by default. A chart can override it.</summary>
    public TextAlignment TitleAlignment { get; set; }
    /// <summary>Gets or sets where charts place their legend. Null, the default, lets each chart choose.</summary>
    public ChartLegendPosition? LegendPosition { get; set; }
    /// <summary>Gets or sets the ratio of the donut hole radius to the outer radius, 0.62 by default. A chart can override it.</summary>
    public double DonutInnerRadiusRatio { get; set; }
    /// <summary>Gets or sets the plot-guide width.</summary>
    public double GridStrokeWidth { get; set; }
    /// <summary>Gets or sets the axis width.</summary>
    public double AxisStrokeWidth { get; set; }
    /// <summary>Gets or sets the outer card corner radius.</summary>
    public double CardRadius { get; set; }
    /// <summary>Gets or sets the plot surface corner radius.</summary>
    public double PlotRadius { get; set; }
    /// <summary>Gets or sets the card shadow opacity.</summary>
    public double CardShadowOpacity { get; set; }
    /// <summary>Gets or sets the card shadow color, retaining alpha.</summary>
    public ChartColor CardShadowColor { get; set; }
    /// <summary>Gets or sets the gauge value and track width.</summary>
    public double GaugeStrokeWidth { get; set; }
    /// <summary>Gets or sets the gauge threshold band width.</summary>
    public double GaugeBandWidth { get; set; }

    /// <summary>Gets or sets the effect slots drawn in light mode; empty by default.</summary>
    public VisualThemeEffects LightEffects { get; set; }
    /// <summary>Gets or sets the effect slots drawn in dark mode; empty by default.</summary>
    public VisualThemeEffects DarkEffects { get; set; }

    /// <summary>Gets the editable palette for a mode. <see cref="ThemeMode.Auto"/> edits the light palette, which static output paints for it.</summary>
    public VisualDesignTokens Colors(ThemeMode mode) => mode switch {
        ThemeMode.Auto or ThemeMode.Light => Light, ThemeMode.Dark => Dark,
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };

    /// <summary>Validates and snapshots all colors, typography, geometry, effects and per-kind series defaults.</summary>
    public VisualTheme Build() => new VisualTheme(Light, Dark, Typography ?? throw new ArgumentNullException(nameof(Typography)),
        Spacing, SeriesStrokeWidth, MarkerRadius, AreaOpacity, BarRadius, GridStrokeWidth, AxisStrokeWidth,
        CardRadius, CardShadowOpacity, CardShadowColor, GaugeStrokeWidth, GaugeBandWidth, PlotRadius, MaximumBarWidth)
        .AttachSeriesDefaults(_series)
        .AttachEffects(LightEffects ?? throw new ArgumentNullException(nameof(LightEffects)), DarkEffects ?? throw new ArgumentNullException(nameof(DarkEffects)))
        .AttachCharacter(BarStyle, SeriesStyles ?? throw new ArgumentNullException(nameof(SeriesStyles)))
        .AttachLayout(TitleAlignment, LegendPosition, DonutInnerRadiusRatio);
}
