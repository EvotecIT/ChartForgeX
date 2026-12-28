using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

// Captures the completed renderer map for host gestures. It does not enable native viewport re-preparation.
internal sealed class ChartDataProjection {
    private ChartDataProjection(ChartRect plot, ChartDataAxisProjection x, ChartDataAxisProjection? y = null, bool horizontal = false,
        IReadOnlyList<ChartAxisLabel>? categoryLabels = null, bool includeX = true) {
        Plot = plot; X = x; Y = y; Horizontal = horizontal; HasX = includeX;
        CategoryLabels = categoryLabels == null ? null : System.Array.AsReadOnly(categoryLabels.ToArray());
    }

    internal static ChartDataProjection? TryCreate(ChartRect plot, ChartRange range, ChartAxis x, ChartAxis y, bool horizontal, bool includeY = true, bool includeX = true) {
        var projectedX = ChartDataAxisProjection.TryCreate(range.MinX, range.MaxX, x);
        if (!UsablePlot(plot) || projectedX == null) return null;
        var projectedY = includeY ? ChartDataAxisProjection.TryCreate(range.MinY, range.MaxY, horizontal
            ? y.Scale == ChartScaleKind.Time ? y.Clone() : new ChartAxis { Reversed = y.Reversed, PreparedViewportWindow = y.PreparedViewportWindow }.CopyBreaks(y) : y) : null;
        return new ChartDataProjection(plot, projectedX, projectedY, horizontal, includeX: includeX);
    }

    internal static ChartDataProjection? TryCreate(ChartRect plot, double minimum, double maximum, ChartAxis x, bool linearOnly = false) {
        var projectedX = ChartDataAxisProjection.TryCreate(minimum, maximum, linearOnly
            ? x.Scale == ChartScaleKind.Time ? x.Clone() : new ChartAxis { Reversed = x.Reversed, PreparedViewportWindow = x.PreparedViewportWindow } : x);
        return !UsablePlot(plot) || projectedX == null ? null : new ChartDataProjection(plot, projectedX);
    }

    private static bool UsablePlot(ChartRect plot) => ChartMath.IsFinite(plot.Left) && ChartMath.IsFinite(plot.Top)
        && ChartMath.IsFinite(plot.Right) && ChartMath.IsFinite(plot.Bottom) && plot.Width > 0 && plot.Height > 0;
    internal ChartRect Plot { get; }
    internal ChartDataAxisProjection X { get; }
    internal bool HasX { get; }
    internal ChartDataAxisProjection? Y { get; }
    internal bool Horizontal { get; }
    internal IReadOnlyList<ChartAxisLabel>? CategoryLabels { get; }
    internal ChartDataProjection WithDisplayTicks(IReadOnlyList<ChartAxisLabel> x, IReadOnlyList<ChartAxisLabel>? y = null,
        System.Func<double, string>? formatX = null, System.Func<double, string>? formatY = null,
        IReadOnlyList<ChartAxisLabel>? categoryLabels = null, double? xLabelGap = null, double? yLabelGap = null) =>
        new(Plot, X.WithDisplayTicks(x, formatX, xLabelGap), Y == null ? null : Y.WithDisplayTicks(y ?? System.Array.Empty<ChartAxisLabel>(), formatY, yLabelGap),
            Horizontal, categoryLabels, HasX);
}

/// <summary>Captures one axis caption and its precise ordered-time identity independently of browser date support.</summary>
internal sealed class ChartDataAxisCaption {
    internal ChartDataAxisCaption(double value, string text, string? instant) { Value = value; Text = text; Instant = instant; }
    internal double Value { get; }
    internal string Text { get; }
    internal string? Instant { get; }
}

internal sealed class ChartDataAxisProjection {
    private ChartDataAxisProjection(double minimum, double maximum, ChartAxis axis, double transformedMinimum, double transformedMaximum) {
        Minimum = minimum; Maximum = maximum; MaximumInclusive = ChartScaleTransform.MaximumInclusive(axis, maximum); Scale = axis.Scale;
        Threshold = axis.SymmetricLogarithmThreshold; Reversed = axis.Reversed;
        LogarithmBase = axis.LogarithmBase; LogarithmicDomain = axis.LogarithmicDomain;
        TimeSessions = axis.TimeSessions; TimeDomain = axis.PreparedTimeDomain;
        TransformedMinimum = transformedMinimum; TransformedMaximum = transformedMaximum;
        BreakMap = axis.HasBreaks ? ChartAxisBreakMap.For(axis) : null;
        IntegerTicks = axis.IntegerTicks; TickFacts = ChartAxisTickFacts.Capture(axis);
        // Browser re-ticking can reproduce only the default invariant compact captions.
        DefaultCaptions = axis.LabelFormatter == null && axis.Labels.Count == 0 && axis.Scale != ChartScaleKind.Time;
        // ...and the automatic calendar on an unrotated, automatically counted time axis, in UTC or a display zone whose
        // offsets are captured, with invariant captions or a culture whose patterns and names are captured.
        var calendar = axis.Scale == ChartScaleKind.Time && axis.LabelFormatter == null && axis.Labels.Count == 0 && axis.ValueFormat == null
            && axis.TimeSessions == null && axis.TimeSpacing == null && axis.PreparedTimeDomain == null
            && !axis.HasBreaks && !axis.HasExplicitTickCount && !axis.HasTickPolicy && axis.LabelDensity == ChartLabelDensity.Auto && axis.LabelAngle == 0;
        if (calendar && axis.TimeZone != null && axis.TimeZone != System.TimeZoneInfo.Utc) {
            TimeZone = ChartTimeZoneFacts.TryCapture(axis.TimeZone, minimum, maximum);
            calendar = TimeZone != null;
        }
        if (calendar && axis.Culture != null) {
            TimeCulture = ChartTimeCultureFacts.TryCapture(axis);
            calendar = TimeCulture != null;
        }
        CalendarCaptions = calendar;
    }
    internal ChartTimeZoneFacts? TimeZone { get; }
    internal ChartTimeCultureFacts? TimeCulture { get; }
    internal bool IntegerTicks { get; }
    internal ChartAxisTickFacts? TickFacts { get; }
    internal bool DefaultCaptions { get; }
    internal bool CalendarCaptions { get; }
    /// <summary>The ordinary gap the tick fitter keeps between captions, captured with the display ticks.</summary>
    internal double? LabelGap { get; private set; }

    internal static ChartDataAxisProjection? TryCreate(double minimum, double maximum, ChartAxis axis) {
        if (!ChartMath.IsFinite(minimum) || !ChartMath.IsFinite(maximum) || maximum <= minimum) return null;
        var transformedMinimum = ChartScaleTransform.Bound(minimum, axis, false);
        var transformedMaximum = ChartScaleTransform.Bound(maximum, axis, true);
        return ChartMath.IsFinite(transformedMinimum) && ChartMath.IsFinite(transformedMaximum) && transformedMaximum > transformedMinimum
            ? new ChartDataAxisProjection(minimum, maximum, axis, transformedMinimum, transformedMaximum) : null;
    }
    internal double Minimum { get; }
    internal double Maximum { get; }
    internal bool MaximumInclusive { get; }
    internal double TransformedMinimum { get; }
    internal double TransformedMaximum { get; }
    internal ChartScaleKind Scale { get; }
    internal double Threshold { get; }
    internal double LogarithmBase { get; }
    internal ChartLogarithmicDomain LogarithmicDomain { get; }
    internal ChartTimeSessionDomain? TimeSessions { get; }
    internal ChartTimeSpacingDomain? TimeDomain { get; }
    internal bool Reversed { get; }
    internal ChartAxisBreakMap? BreakMap { get; }
    internal IReadOnlyList<ChartDataAxisCaption> DisplayTicks { get; private set; } = System.Array.Empty<ChartDataAxisCaption>();
    internal IReadOnlyList<ChartDataAxisCaption> DisplayBounds { get; private set; } = System.Array.Empty<ChartDataAxisCaption>();
    internal ChartDataAxisProjection WithDisplayTicks(IReadOnlyList<ChartAxisLabel> ticks, System.Func<double, string>? format, double? labelGap = null) {
        var copy = (ChartDataAxisProjection)MemberwiseClone();
        copy.LabelGap = labelGap;
        ChartDataAxisCaption Caption(ChartAxisLabel label) => new(label.Value, label.Text,
            Scale == ChartScaleKind.Time && Minimum >= 0 && ChartDateTime.TryFromOrderedOaDate(label.Value, out var instant)
                ? instant.ToString("O", CultureInfo.InvariantCulture) : null);
        copy.DisplayTicks = System.Array.AsReadOnly(ticks.Select(Caption).ToArray());
        // The plot may end between ticks. Reuse painted captions before evaluating the
        // canonical formatter for the at most two otherwise unrepresented boundaries.
        if (format != null) {
            ChartDataAxisCaption Boundary(double value) {
                foreach (var tick in copy.DisplayTicks) if (tick.Value == value) return tick;
                return Caption(new ChartAxisLabel(value, format(value)));
            }
            copy.DisplayBounds = System.Array.AsReadOnly(new[] { Boundary(Minimum), Boundary(Maximum) });
        }
        return copy;
    }
}
