using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Typography;
using ChartForgeX.VisualArtifacts;

namespace ChartForgeX.Themes;

public sealed partial class VisualTheme {
    private const int MaximumSeriesStyles = 256;
    private static readonly IReadOnlyList<VisualSeriesStyle> NoSeriesStyles = Array.Empty<VisualSeriesStyle>();
    private ChartBarStyle _barStyle = ChartBarStyle.Flat;
    private IReadOnlyList<VisualSeriesStyle> _seriesStyles = NoSeriesStyles;
    private TextAlignment _titleAlignment;
    private ChartLegendPosition? _legendPosition;
    private double _donutInnerRadiusRatio = ChartPieOptions.DefaultInnerRadiusRatio;

    /// <summary>Gets the surface of bars in this theme, such as flat, shaded or capped segments. A chart that sets its own bar style keeps it.</summary>
    public ChartBarStyle BarStyle => _barStyle;

    /// <summary>
    /// Gets the texture, marker shape and dash of each palette slot. The list repeats, so three styles with an
    /// eight-colour palette give twenty-four combinations. Empty by default.
    /// </summary>
    /// <remarks>A setting on the series wins over its slot, and the slot wins over <see cref="SeriesDefaults"/> for the kind.</remarks>
    public IReadOnlyList<VisualSeriesStyle> SeriesStyles => _seriesStyles;

    /// <summary>Gets where chart and grid titles and subtitles stand. A chart that sets its own title alignment keeps it.</summary>
    public TextAlignment TitleAlignment => _titleAlignment;

    /// <summary>Gets where charts place their legend, or null to let each chart choose. A chart that sets its own legend position keeps it.</summary>
    public ChartLegendPosition? LegendPosition => _legendPosition;

    /// <summary>Gets the ratio of the donut hole radius to the outer radius, 0.62 by default. A chart that sets its own ratio keeps it.</summary>
    public double DonutInnerRadiusRatio => _donutInnerRadiusRatio;

    /// <summary>Validates the layout defaults onto a theme that has not been published yet.</summary>
    internal VisualTheme AttachLayout(TextAlignment titleAlignment, ChartLegendPosition? legendPosition, double donutInnerRadiusRatio) {
        if (!Enum.IsDefined(typeof(TextAlignment), titleAlignment)) throw new ArgumentOutOfRangeException(nameof(titleAlignment), titleAlignment, "Unknown title alignment.");
        if (legendPosition is { } position && !Enum.IsDefined(typeof(ChartLegendPosition), position)) throw new ArgumentOutOfRangeException(nameof(legendPosition), legendPosition, "Unknown legend position.");
        ChartPieOptions.ValidateInnerRadiusRatio(donutInnerRadiusRatio, nameof(donutInnerRadiusRatio));
        _titleAlignment = titleAlignment; _legendPosition = legendPosition; _donutInnerRadiusRatio = donutInnerRadiusRatio;
        return this;
    }

    internal VisualSeriesStyle? SeriesStyle(int slot) => SeriesStyles.Count == 0 || slot < 0 ? null : SeriesStyles[slot % SeriesStyles.Count];

    /// <summary>Validates and snapshots the bar surface and slot styles onto a theme that has not been published yet.</summary>
    internal VisualTheme AttachCharacter(ChartBarStyle barStyle, IEnumerable<VisualSeriesStyle> styles) {
        if (!Enum.IsDefined(typeof(ChartBarStyle), barStyle)) throw new ArgumentOutOfRangeException(nameof(barStyle), barStyle, "Unknown bar style.");
        var snapshot = (styles ?? throw new ArgumentNullException(nameof(styles))).ToArray();
        if (snapshot.Length > MaximumSeriesStyles) throw new ArgumentException("A theme supports at most " + MaximumSeriesStyles + " series styles.", nameof(styles));
        if (snapshot.Contains(null!)) throw new ArgumentException("Series styles cannot contain null.", nameof(styles));
        _barStyle = barStyle;
        _seriesStyles = snapshot.Length == 0 ? NoSeriesStyles : Array.AsReadOnly(snapshot);
        return this;
    }

    private VisualTheme ReadCharacter(Dictionary<string, GeoJsonValue> root) {
        var bar = root.TryGetValue("barStyle", out var barValue) && !barValue.IsNull ? ParseName<ChartBarStyle>(barValue.AsString("barStyle"), "bar style") : ChartBarStyle.Flat;
        var styles = new List<VisualSeriesStyle>();
        if (root.TryGetValue("seriesStyles", out var value) && !value.IsNull) {
            foreach (var item in value.AsArray("seriesStyles")) {
                var source = item.AsObject("seriesStyles");
                styles.Add(new VisualSeriesStyle(
                    source.TryGetValue("fillPattern", out var pattern) ? ParseName<ChartFillPattern>(pattern.AsString("seriesStyles.fillPattern"), "fill pattern") : ChartFillPattern.None,
                    source.TryGetValue("marker", out var marker) ? ParseName<ChartMarkerShape>(marker.AsString("seriesStyles.marker"), "marker shape") : null,
                    source.TryGetValue("dash", out var dash) ? dash.AsArray("seriesStyles.dash").Select(length => length.AsNumber("seriesStyles.dash")).ToArray() : null));
            }
        }
        return AttachCharacter(bar, styles).AttachLayout(
            root.TryGetValue("titleAlignment", out var alignment) && !alignment.IsNull ? ParseName<TextAlignment>(alignment.AsString("titleAlignment"), "title alignment") : TextAlignment.Left,
            root.TryGetValue("legendPosition", out var position) && !position.IsNull ? ParseName<ChartLegendPosition>(position.AsString("legendPosition"), "legend position") : null,
            root.TryGetValue("donutInnerRadiusRatio", out var ratio) && !ratio.IsNull ? ratio.AsNumber("donutInnerRadiusRatio") : ChartPieOptions.DefaultInnerRadiusRatio);
    }

    private void WriteCharacter(VisualArtifactInterchangeJsonWriter writer) {
        // Written only when changed, so documents with the defaults stay as they were.
        if (BarStyle != ChartBarStyle.Flat) { writer.Property("barStyle"); writer.String(CamelCase(BarStyle.ToString())); }
        if (TitleAlignment != TextAlignment.Left) { writer.Property("titleAlignment"); writer.String(CamelCase(TitleAlignment.ToString())); }
        if (LegendPosition is { } position) { writer.Property("legendPosition"); writer.String(CamelCase(position.ToString())); }
        if (!DonutInnerRadiusRatio.Equals(ChartPieOptions.DefaultInnerRadiusRatio)) { writer.Property("donutInnerRadiusRatio"); writer.Number(DonutInnerRadiusRatio); }
        if (SeriesStyles.Count == 0) return;
        writer.Property("seriesStyles"); writer.StartArray();
        foreach (var style in SeriesStyles) {
            writer.StartObject();
            if (style.FillPattern != ChartFillPattern.None) { writer.Property("fillPattern"); writer.String(CamelCase(style.FillPattern.ToString())); }
            if (style.Marker is { } marker) { writer.Property("marker"); writer.String(CamelCase(marker.ToString())); }
            if (style.Dash is { } dash) { writer.Property("dash"); writer.StartArray(); foreach (var length in dash) writer.Number(length); writer.EndArray(); }
            writer.EndObject();
        }
        writer.EndArray();
    }
}
