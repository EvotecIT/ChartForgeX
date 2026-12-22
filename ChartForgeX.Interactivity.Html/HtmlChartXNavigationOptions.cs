using System;
using System.Collections.Generic;
using ChartForgeX.Core;
using ChartForgeX.Rendering;
using PowerForge.Fluent;

namespace ChartForgeX.Interactivity.Html;

/// <summary>Optional source-domain controls for a connected native X viewport.</summary>
/// <remarks>The controls remain hidden until a native viewport connection is installed. They retain the
/// full-data Y domain. A navigator uses the ordinary native full-domain preparation, adding one preparation
/// when rendering a windowed section; it does not implement a separate chart projection.</remarks>
[Fluent]
public sealed class HtmlChartXNavigationOptions {
    /// <summary>Gets or sets whether supported connected charts show native X navigation. The default is false.</summary>
    public bool Enabled { get; set; }
    /// <summary>Gets or sets whether the controls include a full-domain native overview. The default is true.</summary>
    public bool IncludeNavigator { get; set; } = true;
    /// <summary>Gets or sets whether a position scrollbar moves the current projected span. The default is true.</summary>
    /// <remarks>Compressed time domains retain included-time width while the elapsed wall-clock span may change.</remarks>
    public bool IncludeScrollbar { get; set; } = true;
    /// <summary>Gets the named trailing ranges, measured from the resolved full-domain maximum.</summary>
    public IList<HtmlChartXRangePreset> RangePresets { get; } = new List<HtmlChartXRangePreset>();
}

/// <summary>A named range that ends at the full-domain maximum: a fixed span, or a calendar period on a time axis.</summary>
/// <remarks>Fixed spans use source coordinates, which are OLE Automation days on a time axis. Calendar ranges follow the
/// axis's display time zone, so months keep their own lengths and a day that changes the clocks counts as one day.
/// A range covering the full domain selects all of it. Business days and trading sessions aren't represented.</remarks>
public sealed class HtmlChartXRangePreset {
    /// <summary>Creates a numeric source-coordinate range preset.</summary>
    /// <param name="label">The visible and accessible control label.</param>
    /// <param name="span">A finite positive source-coordinate span; time axes use days.</param>
    /// <exception cref="ArgumentException">The label is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The span is nonpositive or nonfinite.</exception>
    public HtmlChartXRangePreset(string label, double span) {
        if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("A range preset requires a label.", nameof(label));
        if (double.IsNaN(span) || double.IsInfinity(span) || span <= 0)
            throw new ArgumentOutOfRangeException(nameof(span), span, "A range preset requires a finite positive span.");
        Label = label.Trim(); Span = span;
    }

    private HtmlChartXRangePreset(string label, HtmlChartCalendarUnit unit, int count) {
        if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("A range preset requires a label.", nameof(label));
        if (!Enum.IsDefined(typeof(HtmlChartCalendarUnit), unit)) throw new ArgumentOutOfRangeException(nameof(unit), unit, "Unknown calendar unit.");
        Label = label.Trim(); Unit = unit; Count = count;
    }
    /// <summary>Gets the visible and accessible control label.</summary>
    public string Label { get; }
    /// <summary>Gets the fixed source-coordinate span, or zero for a calendar range.</summary>
    public double Span { get; }
    /// <summary>Gets the calendar period, or null for a fixed span.</summary>
    public HtmlChartCalendarUnit? Unit { get; }
    /// <summary>Gets how many calendar periods the range covers. Zero means the period so far.</summary>
    public int Count { get; }

    /// <summary>Creates a fixed-duration time-axis preset without requiring OLE Automation unit conversion.</summary>
    /// <param name="label">The visible and accessible control label.</param>
    /// <param name="duration">A positive elapsed duration, independent of display time zone and calendar.</param>
    /// <returns>A preset whose source-coordinate span is the duration in days.</returns>
    /// <exception cref="ArgumentException">The label is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The duration is nonpositive.</exception>
    public static HtmlChartXRangePreset FromDuration(string label, TimeSpan duration) => new HtmlChartXRangePreset(label, duration.TotalDays);

    /// <summary>Creates a time-axis preset for the latest calendar periods, such as the last three months.</summary>
    /// <param name="label">The visible and accessible control label.</param>
    /// <param name="unit">The calendar period.</param>
    /// <param name="count">How many periods to include, at least one.</param>
    /// <returns>A preset that starts on the same day and time, that many periods before the last instant. A day the
    /// earlier month doesn't have becomes its last day.</returns>
    /// <exception cref="ArgumentException">The label is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The unit is unknown or the count isn't positive.</exception>
    public static HtmlChartXRangePreset Last(string label, HtmlChartCalendarUnit unit, int count = 1) {
        if (count < 1) throw new ArgumentOutOfRangeException(nameof(count), count, "A calendar range covers at least one period.");
        return new HtmlChartXRangePreset(label, unit, count);
    }

    /// <summary>Creates a time-axis preset for the current calendar period so far, such as year to date.</summary>
    /// <param name="label">The visible and accessible control label.</param>
    /// <param name="unit">The calendar period that contains the last instant.</param>
    /// <returns>A preset that starts when that period starts.</returns>
    /// <exception cref="ArgumentException">The label is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The unit is unknown.</exception>
    public static HtmlChartXRangePreset ToDate(string label, HtmlChartCalendarUnit unit) => new HtmlChartXRangePreset(label, unit, 0);

    /// <summary>Resolves the span that ends at the full-domain maximum of the axis.</summary>
    internal double SpanBefore(double minimum, double maximum, ChartAxis axis) {
        if (Unit == null) return Span;
        if (axis.Scale != ChartScaleKind.Time)
            throw new InvalidOperationException("The calendar range \"" + Label + "\" requires a time X axis.");
        var start = ChartTimeScale.CalendarStart(maximum, axis.TimeZone, local => Start(local, Unit.Value, Count));
        return start <= minimum ? maximum - minimum : Math.Max(0, maximum - start);
    }

    private static DateTime Start(DateTime local, HtmlChartCalendarUnit unit, int count) {
        if (count == 0) return unit switch {
            HtmlChartCalendarUnit.Day => local.Date,
            HtmlChartCalendarUnit.Week => local.Date.AddDays(-(((int)local.DayOfWeek + 6) % 7)),
            HtmlChartCalendarUnit.Month => new DateTime(local.Year, local.Month, 1),
            HtmlChartCalendarUnit.Quarter => new DateTime(local.Year, (local.Month - 1) / 3 * 3 + 1, 1),
            _ => new DateTime(local.Year, 1, 1)
        };
        return unit switch {
            HtmlChartCalendarUnit.Day => local.AddDays(-(double)count),
            HtmlChartCalendarUnit.Week => local.AddDays(-7d * count),
            HtmlChartCalendarUnit.Month => local.AddMonths(-count),
            HtmlChartCalendarUnit.Quarter => local.AddMonths(checked(-3 * count)),
            _ => local.AddYears(-count)
        };
    }
}
