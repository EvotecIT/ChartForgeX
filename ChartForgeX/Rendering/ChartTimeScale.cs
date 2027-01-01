using System;
using System.Collections.Generic;
using System.Globalization;
using ChartForgeX.Core;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

/// <summary>
/// Generates calendar-aligned ticks and default labels for <see cref="ChartScaleKind.Time"/> axes.
/// Axis values are OLE Automation dates holding UTC instants; alignment and labels use the axis display zone.
/// </summary>
internal static partial class ChartTimeScale {
    internal const int MaximumTicks = 2_000;
    private const int MaximumSteps = 100_000;
    private const double MinimumOaDate = -657434.0;
    private const double MaximumOaDate = 2958465.0;
    private const double DaysPerSecond = 1.0 / 86400.0;
    private const int MinimumYear = 100;

    private static readonly TimeInterval[] Intervals = {
        new(TimeUnit.Second, 1), new(TimeUnit.Second, 5), new(TimeUnit.Second, 15), new(TimeUnit.Second, 30),
        new(TimeUnit.Minute, 1), new(TimeUnit.Minute, 2), new(TimeUnit.Minute, 5), new(TimeUnit.Minute, 10), new(TimeUnit.Minute, 15), new(TimeUnit.Minute, 30),
        new(TimeUnit.Hour, 1), new(TimeUnit.Hour, 2), new(TimeUnit.Hour, 3), new(TimeUnit.Hour, 6), new(TimeUnit.Hour, 12),
        new(TimeUnit.Day, 1), new(TimeUnit.Day, 2), new(TimeUnit.Day, 3), new(TimeUnit.Day, 4), new(TimeUnit.Week, 1), new(TimeUnit.Week, 2),
        new(TimeUnit.Month, 1), new(TimeUnit.Month, 3), new(TimeUnit.Month, 6),
        new(TimeUnit.Year, 1)
    };

    /// <summary>Returns calendar-aligned ticks, or null when the range cannot be represented as dates.</summary>
    public static IReadOnlyList<double>? Generate(ChartAxis axis, double min, double max, bool inside) {
        if (axis == null) throw new ArgumentNullException(nameof(axis));
        if (axis.PreparedTimeDomain is { } domain) return domain.Ticks(min, max, axis.TickCount, ChartScaleTransform.MaximumInclusive(axis, max));
        if (min > max) (min, max) = (max, min);
        // OLE dates before 1899-12-30 store the time of day with an inverted sign, so they are not ordered within a day.
        if (min < 0 || !IsRepresentable(max) || max - min < DaysPerSecond) return null;
        var desiredCount = Math.Max(2, axis.TickCount);
        var interval = ChooseInterval(VisibleTimeSpan(axis, min, max) / (desiredCount - 1));
        try {
            for (var attempt = 0; attempt < 32; attempt++) {
                var ticks = GenerateInterval(axis, min, max, inside, interval);
                if (ticks.Count <= desiredCount) {
                    if (inside && ticks.Count < 2) {
                        // A nominally adequate month/year step may contain only one
                        // boundary. Try the preceding real intervals before accepting
                        // that sparse result; padded range ends are not calendar ticks.
                        for (var index = Intervals.Length - 1; index >= 0; index--) {
                            if (Intervals[index].ApproximateDays >= interval.ApproximateDays) continue;
                            var finer = GenerateInterval(axis, min, max, true, Intervals[index]);
                            if (finer.Count > desiredCount) break;
                            if (finer.Count >= 2) return finer;
                        }
                        if (ticks.Count == 0) return CalendarEndpoints(axis, min, max, interval);
                    }
                    return ticks;
                }
                // Month boundaries, repeated hours and outer alignment can add
                // ticks beyond a nominal duration estimate. Recheck the actual set.
                interval = ChooseInterval(interval.ApproximateDays * 1.01);
            }
            return inside ? CalendarEndpoints(axis, min, max, interval) : new[] { min, max };
        } catch (Exception exception) when (exception is ArgumentException || exception is OverflowException) {
            return null;
        }
    }

    private static IReadOnlyList<double> GenerateContinuousInterval(ChartAxis axis, double min, double max, bool inside, TimeInterval interval) {
            var zone = axis.TimeZone ?? TimeZoneInfo.Utc;
            var localMin = ToLocal(min, zone);
            var localMax = ToLocal(max, zone);
            // A repeated wall-clock hour at either end hides instants on the other side of the bound, so walk past it.
            var walkMin = localMin - RepeatedHourWidth(localMin, zone);
            var walkMax = localMax + RepeatedHourWidth(localMax, zone);
            var start = Floor(walkMin, interval);
            // Outer ticks start one interval early so a skipped daylight-saving floor still leaves a tick at or before min.
            if (!inside && start.Year > MinimumYear) start = Floor(start.AddTicks(-1), interval);
            var windowMin = min - interval.ApproximateDays * 1.5;
            var windowMax = max + interval.ApproximateDays * 1.5;
            var candidates = new List<double>();
            var instants = new List<DateTime>(2);
            var latest = double.NegativeInfinity;
            for (var (local, steps) = (start, 0); candidates.Count < MaximumTicks && steps < MaximumSteps; local = Next(local, interval), steps++) {
                if (local > walkMax && (inside || latest >= max)) break;
                ResolveInstants(local, zone, interval, instants);
                foreach (var instant in instants) {
                    var value = instant.ToOADate();
                    if (value < windowMin || value > windowMax) continue;
                    candidates.Add(value);
                    latest = Math.Max(latest, value);
                }

                if (local.Ticks > DateTime.MaxValue.Ticks - IntervalTicksUpperBound(interval)) break;
            }

            // Repeated daylight-saving hours interleave instants from consecutive wall-clock steps, so order them by instant.
            candidates.Sort();
            var ticks = new List<double>(candidates.Count);
            foreach (var value in candidates) {
                if (ticks.Count > 0 && value <= ticks[ticks.Count - 1]) continue;
                if (!inside || (value >= min && value <= max)) ticks.Add(value);
            }

            if (inside) return ticks;
            while (ticks.Count > 1 && ticks[1] <= min) ticks.RemoveAt(0);
            while (ticks.Count > 1 && ticks[ticks.Count - 2] >= max) ticks.RemoveAt(ticks.Count - 1);
            if (ticks.Count == 0 || ticks[0] > min) ticks.Insert(0, min);
            if (ticks[ticks.Count - 1] < max) ticks.Add(max);
            return ticks;
    }

    /// <summary>Formats a time-axis value, preserving milliseconds when the tick interval requires them.</summary>
    public static string Format(ChartAxis axis, double value, bool milliseconds = false) {
        if (axis == null) throw new ArgumentNullException(nameof(axis));
        if (ToDisplayTime(axis, value, roundToSeconds: !milliseconds) is not { } rounded) return ChartNumericFormatter.FormatCompact(value);
        if (milliseconds) return rounded.ToString(axis.Culture == null ? "yyyy-MM-dd HH:mm:ss.fff" : FractionalDateTimePattern(axis, "fff"), LabelCulture(axis));
        if (rounded.TimeOfDay == TimeSpan.Zero) return rounded.ToString(axis.Culture == null ? "yyyy-MM-dd" : DayPattern(axis, rounded.Month == 1 && rounded.Day == 1), LabelCulture(axis));
        return rounded.ToString(TimePattern(axis, rounded.Second != 0), LabelCulture(axis));
    }

    /// <summary>Formats a full instant with subsecond precision and disambiguates repeated local hours.</summary>
    public static string FormatInstant(ChartAxis axis, double value) {
        if (value < 0) return value.ToString("G17", CultureInfo.InvariantCulture);
        var local = ToDisplayTime(axis, value, roundToSeconds: false);
        if (!local.HasValue) return value.ToString("G17", CultureInfo.InvariantCulture);
        long fractionalTicks = local.Value.Ticks % TimeSpan.TicksPerSecond;
        var fraction = Fraction(local.Value);
        var format = fractionalTicks == 0 ? DateTimePattern(axis, local.Value.Second != 0)
            : axis.Culture == null ? "yyyy-MM-dd HH:mm:ss." + fraction : FractionalDateTimePattern(axis, fraction);
        var text = local.Value.ToString(format, LabelCulture(axis));
        if (!axis.CaptionNamesTimeZone) text += " " + ZoneDesignator(axis);
        var zone = axis.TimeZone ?? TimeZoneInfo.Utc;
        if (zone.IsAmbiguousTime(local.Value)) text += OffsetSuffix(zone, value);
        return text;
    }

    private static string Fraction(DateTime local) => local.Ticks % TimeSpan.TicksPerMillisecond == 0 ? "fff" : "ffff";

    private static string OffsetSuffix(TimeZoneInfo zone, double value) {
        var offset = zone.GetUtcOffset(ChartDateTime.FromOrderedOaDate(value));
        return " " + (offset < TimeSpan.Zero ? "-" : "+") + offset.Duration().ToString(@"hh\:mm", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Formats a tick so that it reads apart from the others: with parts of a second where authored ticks are less than a second apart,
    /// and with the offset where the clocks go back and two ticks show the same time.
    /// </summary>
    internal static string FormatAmongTicks(ChartAxis axis, double value, IReadOnlyList<double>? ticks, bool milliseconds = false) {
        var text = !milliseconds && ShowsFractions(axis, ticks) && ToDisplayTime(axis, value, roundToSeconds: false) is { } local && local.TimeOfDay != TimeSpan.Zero
            ? local.ToString(FractionalTimePattern(axis, Fraction(local)), LabelCulture(axis)) : Format(axis, value, milliseconds);
        return axis.TimeZone != null && ticks != null && RepeatsLocalTime(axis, value, ticks) ? text + OffsetSuffix(axis.TimeZone, value) : text;
    }

    private static bool ShowsFractions(ChartAxis axis, IReadOnlyList<double>? ticks) {
        if (!axis.HasFixedTicks || ticks == null) return false;
        // OLE dates before 1899-12-30 count their time of day backwards, which only the whole-second path reads.
        foreach (var tick in ticks) if (tick < 0) return false;
        for (var index = 1; index < ticks.Count; index++) if (Math.Abs(ticks[index] - ticks[index - 1]) < DaysPerSecond * .999) return true;
        return false;
    }

    private static bool RepeatsLocalTime(ChartAxis axis, double value, IReadOnlyList<double> ticks) {
        if (ToDisplayTime(axis, value) is not { } local || !axis.TimeZone!.IsAmbiguousTime(local)) return false;
        foreach (var tick in ticks) if (Math.Abs(tick - value) > DaysPerSecond && ToDisplayTime(axis, tick) == local) return true;
        return false;
    }

    /// <summary>Returns the axis title with the time-zone designator appended when the axis requests it.</summary>
    public static string DecorateTitle(Chart chart) {
        // Classic schedules store wall-clock dates and do not apply the instant-axis display zone.
        foreach (var series in chart.Series) {
            if (series.Kind == ChartSeriesKind.Timeline || series.Kind == ChartSeriesKind.Gantt) return chart.Options.XAxis.Title;
        }
        return DecorateTitle(chart.Options.XAxis, chart.Options.XAxis.Title);
    }

    /// <summary>Preserves numeric time-tick fallbacks, including sub-second and out-of-range values.</summary>
    public static string? FormatFallbackTick(Chart chart, IReadOnlyList<double> ticks, double value, bool valueAxisOnly) {
        if (!ChartTicks.IsNumericTimeFallback(ticks) || chart.Options.XAxis.LabelFormatter != null) return null;
        if (!valueAxisOnly) {
            if (ChartAxisValueFormatter.FindExplicitLabel(chart.Options.XAxis.Labels, value) is { } label) return label;
        }
        return value.ToString("G17", CultureInfo.InvariantCulture);
    }

    /// <summary>Returns the axis title with the time-zone designator appended when the axis requests it.</summary>
    public static string DecorateTitle(ChartAxis axis, string title) {
        if (axis == null) throw new ArgumentNullException(nameof(axis));
        if (axis.Scale != ChartScaleKind.Time || !axis.ShowTimeZone) return title ?? string.Empty;
        var label = ZoneDesignator(axis);
        return string.IsNullOrWhiteSpace(title) ? label : title + " (" + label + ")";
    }

    /// <summary>Returns the time-zone designator for an axis: the explicit label, <c>UTC</c>, or the zone identifier.</summary>
    public static string ZoneDesignator(ChartAxis axis) {
        if (axis == null) throw new ArgumentNullException(nameof(axis));
        return !string.IsNullOrWhiteSpace(axis.TimeZoneLabel) ? axis.TimeZoneLabel!.Trim() : axis.TimeZone == null ? "UTC" : axis.TimeZone.Id;
    }

    /// <summary>Converts an axis value to wall-clock time in the display zone, optionally rounded to whole seconds, or null when not a date.</summary>
    public static DateTime? ToDisplayTime(ChartAxis axis, double value, bool roundToSeconds = true) {
        if (axis == null) throw new ArgumentNullException(nameof(axis));
        if (!IsRepresentable(value)) return null;
        var zone = axis.TimeZone ?? TimeZoneInfo.Utc;
        if (!roundToSeconds) {
            try {
                return DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(
                    ChartDateTime.FromOrderedOaDate(value), zone), DateTimeKind.Unspecified);
            } catch (Exception exception) when (exception is ArgumentOutOfRangeException || exception is OverflowException) {
                return null;
            }
        }
        var local = ToLocal(value, zone);
        return new DateTime((local.Ticks + TimeSpan.TicksPerSecond / 2) / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond);
    }

    private static void ResolveInstants(DateTime local, TimeZoneInfo zone, TimeInterval interval, List<DateTime> instants) {
        instants.Clear();
        if (local.Year < MinimumYear) return;
        if (zone.IsInvalidTime(local)) {
            if (interval.Unit <= TimeUnit.Hour) return;
            local = NormalizeCalendarBoundary(local, zone);
        }
        if (!zone.IsAmbiguousTime(local)) {
            instants.Add(TimeZoneInfo.ConvertTimeToUtc(local, zone));
            return;
        }

        // A repeated wall-clock time maps to two instants; sub-day ticks keep both so the repeated hour is not left empty.
        var offsets = zone.GetAmbiguousTimeOffsets(local);
        Array.Sort(offsets);
        for (var i = offsets.Length - 1; i >= 0; i--) {
            instants.Add(DateTime.SpecifyKind(local - offsets[i], DateTimeKind.Utc));
            if (interval.Unit > TimeUnit.Hour) break;
        }
    }

    private static TimeSpan RepeatedHourWidth(DateTime local, TimeZoneInfo zone) {
        if (!zone.IsAmbiguousTime(local)) return TimeSpan.Zero;
        var offsets = zone.GetAmbiguousTimeOffsets(local);
        Array.Sort(offsets);
        return offsets[offsets.Length - 1] - offsets[0];
    }

    private static bool IsRepresentable(double value) => value > MinimumOaDate && value <= MaximumOaDate;

    private static DateTime ToLocal(double value, TimeZoneInfo zone) {
        var utc = DateTime.SpecifyKind(DateTime.FromOADate(value), DateTimeKind.Utc);
        return DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(utc, zone), DateTimeKind.Unspecified);
    }

    private static TimeInterval ChooseInterval(double targetDays) {
        foreach (var candidate in Intervals) {
            if (candidate.ApproximateDays >= targetDays) return candidate;
        }
        return new TimeInterval(TimeUnit.Year, NiceYearStep(targetDays / 365.25));
    }

    private static int NiceYearStep(double years) {
        if (years <= 1) return 1;
        return (int)Math.Min(10_000, Math.Ceiling(ChartNiceNumbers.Step(years)));
    }

    private static DateTime Floor(DateTime value, TimeInterval interval) {
        var step = interval.Step;
        switch (interval.Unit) {
            case TimeUnit.Second: return new DateTime(value.Year, value.Month, value.Day, value.Hour, value.Minute, value.Second / step * step);
            case TimeUnit.Minute: return new DateTime(value.Year, value.Month, value.Day, value.Hour, value.Minute / step * step, 0);
            case TimeUnit.Hour: return new DateTime(value.Year, value.Month, value.Day, value.Hour / step * step, 0, 0);
            case TimeUnit.Day:
                // Keep automatic multi-day ticks on one display-calendar phase.
                // Restarting at the first of each month shifts overlapping windows.
                var days = value.Date.Ticks / TimeSpan.TicksPerDay;
                return value.Date.AddDays(-PositiveRemainder(days, step));
            case TimeUnit.Week:
                var monday = value.Date.AddDays(-(((int)value.DayOfWeek + 6) % 7));
                // All multi-week ticks share one calendar phase across months and windows.
                var epochMonday = new DateTime(1970, 1, 5);
                var weeks = (monday.Ticks - epochMonday.Ticks) / (TimeSpan.TicksPerDay * 7);
                return monday.AddDays(-PositiveRemainder(weeks, step) * 7);
            case TimeUnit.Month: return new DateTime(value.Year, (value.Month - 1) / step * step + 1, 1);
            default: return new DateTime(Math.Max(1, value.Year / step * step), 1, 1);
        }
    }

    private static DateTime Next(DateTime value, TimeInterval interval) {
        var step = interval.Step;
        switch (interval.Unit) {
            case TimeUnit.Second: return value.AddSeconds(step);
            case TimeUnit.Minute: return value.AddMinutes(step);
            case TimeUnit.Hour: return value.AddHours(step);
            case TimeUnit.Day: return value.AddDays(step);
            case TimeUnit.Week: return value.AddDays(step * 7);
            case TimeUnit.Month: return value.AddMonths(step);
            default: return value.AddYears(step);
        }
    }

    private static long IntervalTicksUpperBound(TimeInterval interval) => (long)Math.Ceiling(interval.ApproximateDays * 1.1 * TimeSpan.TicksPerDay);

    private enum TimeUnit {
        Second,
        Minute,
        Hour,
        Day,
        Week,
        Month,
        Year
    }

    private readonly struct TimeInterval {
        public TimeInterval(TimeUnit unit, int step) {
            Unit = unit;
            Step = step;
        }

        public TimeUnit Unit { get; }

        public int Step { get; }

        public double ApproximateDays => Step * (Unit switch {
            TimeUnit.Second => DaysPerSecond,
            TimeUnit.Minute => 1.0 / 1440.0,
            TimeUnit.Hour => 1.0 / 24.0,
            TimeUnit.Day => 1.0,
            TimeUnit.Week => 7.0,
            TimeUnit.Month => 30.44,
            _ => 365.25
        });
    }
}
