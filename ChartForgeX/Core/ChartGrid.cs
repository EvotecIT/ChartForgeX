using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using ChartForgeX.Typography;
using PowerForge.Fluent;

namespace ChartForgeX.Core;

/// <summary>
/// Describes a dependency-free small-multiple report made from multiple charts.
/// </summary>
[Fluent]
public sealed partial class ChartGrid {
    private readonly List<Chart> _charts = new();
    private readonly List<ChartGridPanelSpan> _panelSpans = new();
    private string _title = string.Empty;
    private string _subtitle = string.Empty;
    private int _columns = 2;
    private int _gap = 16;
    private int _padding = 24;
    private int _pngOutputScale = 1;
    private ChartSize? _panelSize;
    private VisualPanelFit _panelFit = VisualPanelFit.Contain;
    private VisualTheme _theme = VisualTheme.Graphite();
    private ThemeMode _themeMode;
    private ResolvedVisualTheme? _resolvedTheme;

    /// <summary>
    /// Gets or sets the report title.
    /// </summary>
    public string Title {
        get => _title;
        set => _title = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// Gets or sets the report subtitle.
    /// </summary>
    public string Subtitle {
        get => _subtitle;
        set => _subtitle = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// Gets or sets the preferred number of columns on wide viewports.
    /// </summary>
    public int Columns {
        get => _columns;
        set {
            ChartPrimitiveGuards.Positive(value, nameof(value));
            _columns = value;
        }
    }

    /// <summary>Gets or sets whether composed SVG and PNG exports retain columns without charts.</summary>
    /// <remarks>Pagination enables this to keep the last page's columns and panel spans consistent.</remarks>
    public bool PreserveEmptyColumns { get; set; }

    /// <summary>
    /// Gets or sets the gap between charts in pixels.
    /// </summary>
    public int Gap {
        get => _gap;
        set {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(value), value, "Value must be greater than or equal to zero.");
            _gap = value;
        }
    }

    /// <summary>
    /// Gets or sets the outer padding around exported grid content in pixels.
    /// </summary>
    public int Padding {
        get => _padding;
        set {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(value), value, "Value must be greater than or equal to zero.");
            _padding = value;
        }
    }

    /// <summary>
    /// Gets or sets the output pixel multiplier used by composed PNG grid exports.
    /// </summary>
    public int RasterScale {
        get => _pngOutputScale;
        set {
            if (value < 1 || value > 4) throw new ArgumentOutOfRangeException(nameof(value), value, "PNG output scale must be between one and four.");
            _pngOutputScale = value;
        }
    }

    /// <summary>
    /// Gets or sets the optional fixed panel size used by composed SVG and PNG grid exports.
    /// </summary>
    public ChartSize? PanelSize {
        get => _panelSize;
        set {
            if (value.HasValue && (value.Value.Width <= 0 || value.Value.Height <= 0)) throw new ArgumentOutOfRangeException(nameof(value), "Grid panel size must have positive dimensions.");
            _panelSize = value;
        }
    }

    /// <summary>
    /// Gets or sets how charts fit inside fixed-size grid panels.
    /// </summary>
    public VisualPanelFit PanelFit {
        get => _panelFit;
        set {
            if (!Enum.IsDefined(typeof(VisualPanelFit), value)) throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown chart grid panel fit.");
            _panelFit = value;
        }
    }

    /// <summary>
    /// Gets or sets the paired theme for the grid frame and, by default, every panel.
    /// </summary>
    public VisualTheme Theme {
        get => _theme;
        set { _theme = value ?? throw new ArgumentNullException(nameof(value)); _resolvedTheme = null; }
    }

    /// <summary>Gets or sets the explicit palette mode for the grid frame and shared panels.</summary>
    public ThemeMode ThemeMode {
        get => _themeMode;
        set { if (!Enum.IsDefined(typeof(ThemeMode), value)) throw new ArgumentOutOfRangeException(nameof(value)); _themeMode = value; _resolvedTheme = null; }
    }
    internal ResolvedVisualTheme ResolvedTheme => _resolvedTheme ??= Theme.ResolvePresentation(ThemeMode);

    /// <summary>Gets or sets whether each panel retains its chart's authored theme, mode and font request.</summary>
    /// <remarks>False shares the grid render context's presentation across panels. True reserves that context's
    /// theme and font for the outer frame; panel visibility and legend limits still follow the common frame.</remarks>
    public bool PanelThemes { get; set; }

    /// <summary>Gets or sets whether the grid draws one legend for all its panels. The default is false.</summary>
    /// <remarks>Entries that read the same (name, colour, key and line style) appear once, and panels no longer repeat them.
    /// Panels that hide their legend stay out of it. A legend with its own values or a colour scale stays in its panel.</remarks>
    public bool SharedLegend { get; set; }

    /// <summary>Gets or sets where <see cref="SharedLegend"/> is drawn: above or below the panels. The default is the top left.</summary>
    public ChartLegendPosition SharedLegendPosition {
        get => _sharedLegendPosition;
        set {
            if (!Enum.IsDefined(typeof(ChartLegendPosition), value)) throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown legend position.");
            if (value is ChartLegendPosition.Left or ChartLegendPosition.Right)
                throw new ArgumentOutOfRangeException(nameof(value), value, "A shared legend goes above or below the panels.");
            _sharedLegendPosition = value;
        }
    }
    private ChartLegendPosition _sharedLegendPosition = ChartLegendPosition.TopLeft;

    /// <summary>
    /// Gets the text style used for the grid title.
    /// </summary>
    public TextStyleOverride TitleStyle {
        get => _titleStyle;
        set => _titleStyle = value ?? throw new ArgumentNullException(nameof(value));
    }
    private TextStyleOverride _titleStyle = new();
    private TextAlignment? _titleAlignment;

    /// <summary>Gets or sets where the title and subtitle stand. Null, the default, takes the alignment of the theme.</summary>
    public TextAlignment? TitleAlignment {
        get => _titleAlignment;
        set { ValidateTitleAlignment(value); _titleAlignment = value; }
    }

    internal static void ValidateTitleAlignment(TextAlignment? value) {
        if (value is { } alignment && !Enum.IsDefined(typeof(TextAlignment), alignment)) throw new ArgumentOutOfRangeException(nameof(value), value, "Unknown title alignment.");
    }

    /// <summary>
    /// Gets the text style used for the grid subtitle.
    /// </summary>
    public TextStyleOverride SubtitleStyle {
        get => _subtitleStyle;
        set => _subtitleStyle = value ?? throw new ArgumentNullException(nameof(value));
    }
    private TextStyleOverride _subtitleStyle = new();

    /// <summary>
    /// Gets the charts included in the grid.
    /// </summary>
    public IReadOnlyList<Chart> Charts => _charts;

    /// <summary>
    /// Gets the panel spans for charts included in the grid.
    /// </summary>
    public IReadOnlyList<ChartGridPanelSpan> PanelSpans => _panelSpans;

    /// <summary>
    /// Sets a fixed panel size for composed SVG and PNG grid exports.
    /// </summary>
    /// <param name="width">The panel width in pixels.</param>
    /// <param name="height">The panel height in pixels.</param>
    /// <returns>The current chart grid.</returns>
    internal ChartGrid SetPanelSize(int width, int height) { PanelSize = new ChartSize(width, height); return this; }

    /// <summary>
    /// Adds a chart to the grid.
    /// </summary>
    /// <param name="chart">The chart to add.</param>
    /// <returns>The current chart grid.</returns>
    public ChartGrid Add(Chart chart) => Add(chart, 1, 1);

    /// <summary>
    /// Adds a chart to the grid with a panel span.
    /// </summary>
    /// <param name="chart">The chart to add.</param>
    /// <param name="columnSpan">The number of columns occupied by the chart panel.</param>
    /// <param name="rowSpan">The number of rows occupied by the chart panel.</param>
    /// <returns>The current chart grid.</returns>
    public ChartGrid Add(Chart chart, int columnSpan, int rowSpan = 1) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        var span = new ChartGridPanelSpan(columnSpan, rowSpan);
        _charts.Add(chart);
        _panelSpans.Add(span);
        return this;
    }

    /// <summary>
    /// Sets the panel span for an existing chart in the grid.
    /// </summary>
    /// <param name="chartIndex">The zero-based chart index.</param>
    /// <param name="columnSpan">The number of columns occupied by the chart panel.</param>
    /// <param name="rowSpan">The number of rows occupied by the chart panel.</param>
    /// <returns>The current chart grid.</returns>
    public ChartGrid PanelSpan(int chartIndex, int columnSpan, int rowSpan = 1) {
        if (chartIndex < 0 || chartIndex >= _charts.Count) throw new ArgumentOutOfRangeException(nameof(chartIndex), chartIndex, "Chart index must reference an existing grid chart.");
        _panelSpans[chartIndex] = new ChartGridPanelSpan(columnSpan, rowSpan);
        return this;
    }

    /// <summary>
    /// Applies one shared cartesian y-axis range to all compatible charts in the grid.
    /// </summary>
    /// <returns>The current chart grid.</returns>
    public ChartGrid ShareYAxis() {
        if (_charts.Count == 0) throw new InvalidOperationException("Chart grids must contain at least one chart before sharing y-axis bounds.");

        var primaryMinimum = double.PositiveInfinity;
        var primaryMaximum = double.NegativeInfinity;
        var secondaryMinimum = double.PositiveInfinity;
        var secondaryMaximum = double.NegativeInfinity;
        var primaryCompatible = new List<Chart>();
        var secondaryCompatible = new List<Chart>();
        foreach (var chart in _charts) {
            ChartGuards.RenderCompatibility(chart, preparing: true);
            if (UsesPrimaryCartesianYAxis(chart)) {
                var range = ChartRange.FromChart(chart, false);
                if (range.MinY < primaryMinimum) primaryMinimum = range.MinY;
                if (range.MaxY > primaryMaximum) primaryMaximum = range.MaxY;
                primaryCompatible.Add(chart);
            }

            if (UsesSecondaryCartesianYAxis(chart)) {
                var primaryRange = ChartRange.FromChart(chart, false);
                var secondaryRange = ChartRange.FromSecondaryValueAxis(chart, primaryRange, false);
                if (secondaryRange.MinY < secondaryMinimum) secondaryMinimum = secondaryRange.MinY;
                if (secondaryRange.MaxY > secondaryMaximum) secondaryMaximum = secondaryRange.MaxY;
                secondaryCompatible.Add(chart);
            }
        }

        if (primaryCompatible.Count == 0 && secondaryCompatible.Count == 0) throw new InvalidOperationException("Shared y-axis bounds require at least one cartesian chart.");
        if (primaryCompatible.Count > 0) {
            if (Math.Abs(primaryMaximum - primaryMinimum) < double.Epsilon) primaryMaximum = primaryMinimum + 1;
            foreach (var chart in primaryCompatible) chart.YAxis(y => y.Bounds(primaryMinimum, primaryMaximum));
        }

        if (secondaryCompatible.Count > 0) {
            if (Math.Abs(secondaryMaximum - secondaryMinimum) < double.Epsilon) secondaryMaximum = secondaryMinimum + 1;
            foreach (var chart in secondaryCompatible) chart.SecondaryYAxis(s => s.Bounds(secondaryMinimum, secondaryMaximum));
        }

        return this;
    }

    /// <summary>
    /// Applies one shared cartesian x-axis range to all compatible charts in the grid.
    /// </summary>
    /// <returns>The current chart grid.</returns>
    public ChartGrid ShareXAxis() {
        if (_charts.Count == 0) throw new InvalidOperationException("Chart grids must contain at least one chart before sharing x-axis bounds.");

        var minimum = double.PositiveInfinity;
        var maximum = double.NegativeInfinity;
        var compatible = new List<Chart>();
        var secondary = new List<Chart>(); var secondaryMinimum = double.PositiveInfinity; var secondaryMaximum = double.NegativeInfinity;
        foreach (var chart in _charts) {
            ChartGuards.RenderCompatibility(chart, preparing: true);
            if (!ChartSeriesKindTraits.UsesCartesianXAxis(chart)) continue;
            var range = ChartRange.FromChart(chart, false);
            if (range.MinX < minimum) minimum = range.MinX;
            if (range.MaxX > maximum) maximum = range.MaxX;
            compatible.Add(chart);
            if (ChartCartesianOrientation.IsHorizontal(chart) && chart.Series.Any(series => series.ValueAxis == ChartAxisSide.Secondary)) {
                var value = ChartRange.FromSecondaryValueAxis(chart, range, false);
                secondaryMinimum = Math.Min(secondaryMinimum, value.MinX); secondaryMaximum = Math.Max(secondaryMaximum, value.MaxX);
                secondary.Add(chart);
            }
        }

        if (compatible.Count == 0) throw new InvalidOperationException("Shared x-axis bounds require at least one cartesian chart.");
        if (Math.Abs(maximum - minimum) < double.Epsilon) maximum = minimum + 1;
        foreach (var chart in compatible) chart.XAxis(x => x.Bounds(minimum, maximum));
        foreach (var chart in secondary) chart.SecondaryXAxis(s => s.Bounds(secondaryMinimum, secondaryMaximum));
        return this;
    }

    /// <summary>
    /// Applies shared cartesian x-axis and y-axis ranges to all compatible charts in the grid.
    /// </summary>
    /// <returns>The current chart grid.</returns>
    public ChartGrid ShareAxes() {
        ShareXAxis();
        ShareYAxis();
        return this;
    }

    private static bool UsesPrimaryCartesianYAxis(Chart chart) {
        if (ChartCartesianOrientation.IsHorizontal(chart)) return chart.Series.Count > 0;
        foreach (var series in chart.Series) {
            if (series.ValueAxis == ChartAxisSide.Primary && ChartSeriesKindTraits.UsesCartesianYAxis(series)) return true;
        }

        return false;
    }

    private static bool UsesSecondaryCartesianYAxis(Chart chart) {
        if (ChartCartesianOrientation.IsHorizontal(chart)) return false;
        foreach (var series in chart.Series) {
            if (series.ValueAxis == ChartAxisSide.Secondary && ChartSeriesKindTraits.UsesCartesianYAxis(series)) return true;
        }

        return false;
    }

}
