using System.Linq;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;

namespace ChartForgeX.Core;

public sealed partial class ChartSeries {
    /// <summary>Gets the theme's bar corner radius for this kind, captured with the preparation view.</summary>
    internal double? ThemeCornerRadius { get; private set; }

    /// <summary>
    /// Resolves the theme's defaults for this kind into a preparation view. Every authored series value wins; chart-level
    /// data-label styling sits between the series and the kind default. The style of the palette slot at
    /// <paramref name="index"/> sits between the series and the kind default too. The authored series is never changed.
    /// </summary>
    internal ChartSeries WithThemeDefaults(VisualTheme theme, ChartOptions options, int index = -1) {
        var defaults = theme.SeriesDefaultsSnapshot(Kind);
        var partToWhole = ChartSeriesKindTraits.IsPieLikeKind(Kind);
        if (defaults == null && !partToWhole && (index < 0 || theme.SeriesStyles.Count == 0)) return this;
        var view = (ChartSeries)MemberwiseClone();
        if (partToWhole) view.Categories = new ChartCategoryPalette(this);
        if (defaults != null) ApplyKindDefaults(view, defaults, options);
        if (index >= 0) ApplySlotStyle(view, theme, index);
        return view;
    }

    private void ApplySlotStyle(ChartSeries view, VisualTheme theme, int index) {
        if (ChartSeriesKindTraits.IsPieLikeKind(Kind)) {
            // Slices take one slot each, so every slice takes the style of its own slot.
            if (HasExplicitFillPattern || theme.SeriesStyles.Count == 0) return;
            view.PointFillPatterns = Enumerable.Range(0, RenderPoints.Count).Select(point =>
                (point < PointFillPatterns.Count ? PointFillPatterns[point] : null) ?? theme.SeriesStyle(ChartSeriesColours.SlotOrdinal(view, point))?.FillPattern).ToList();
            return;
        }
        var style = theme.SeriesStyle(ChartSeriesColours.PaletteIndex(this, index, theme.Resolve(ThemeMode.Light).Palette.Count));
        if (style == null) return;
        if (!HasExplicitFillPattern) view._fillPattern = style.FillPattern;
        if (style.Marker is { } shape && ChartSeriesKindTraits.SupportsMarkers(Kind)) {
            var marker = new ChartMarkerOptions { Shape = shape };
            view.Markers = view.Markers.Overlay(marker).Overlay(Markers);
        }
        if (style.Dash is { } dash && StrokeStyle?.Dash == null && ChartSeriesKindTraits.SupportsInterpolation(Kind))
            view.StrokeStyle = new ChartStrokeStyle(StrokeStyle?.Color, StrokeStyle?.Width, StrokeStyle?.Opacity ?? 1, dash);
    }

    private void ApplyKindDefaults(ChartSeries view, VisualSeriesDefaults defaults, ChartOptions options) {
        if (defaults.StrokeWidth is { } width && !HasExplicitStrokeWidth) { view._strokeWidth = width; view.HasExplicitStrokeWidth = true; }
        if (defaults.Dash is { } dash && StrokeStyle?.Dash == null)
            view.StrokeStyle = new ChartStrokeStyle(StrokeStyle?.Color, StrokeStyle?.Width, StrokeStyle?.Opacity ?? 1, dash);
        if (defaults.Markers.IsConfigured) view.Markers = defaults.Markers.Overlay(Markers);
        // An authored step position is a curve choice too, so it keeps the family interpolation.
        if (defaults.Interpolation is { } curve && !HasExplicitInterpolation && StepPosition == ChartStepPosition.End) view._interpolation = curve;
        if (defaults.DataLabelStyle.HasOverrides) view.DataLabelStyle = defaults.DataLabelStyle.Overlay(options.DataLabelStyle).Overlay(DataLabelStyle);
        view.ThemeCornerRadius = defaults.CornerRadius;
    }
}
