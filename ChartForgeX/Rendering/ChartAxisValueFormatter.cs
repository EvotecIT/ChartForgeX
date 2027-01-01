using System;
using System.Collections.Generic;
using ChartForgeX.Core;

namespace ChartForgeX.Rendering;

/// <summary>Formats renderer-neutral axis values using explicit labels, configured formatters, and scale-aware defaults.</summary>
internal static class ChartAxisValueFormatter {
    /// <summary>How far a value may lie from an explicit label that still names it.</summary>
    internal const double LabelTolerance = 0.000001;

    /// <summary>Retains one result per axis/value while a scene's labels, layout and semantic facts are prepared.</summary>
    internal sealed class Cache {
        private readonly Dictionary<ChartAxis, Dictionary<double, string>> _labels = new();
        internal void Set(ChartAxis axis, double value, string text) {
            if (!_labels.TryGetValue(axis, out var labels)) _labels.Add(axis, labels = new Dictionary<double, string>());
            labels[value] = text;
        }
        internal IReadOnlyDictionary<double, string> Capture(ChartAxis axis) => new System.Collections.ObjectModel.ReadOnlyDictionary<double, string>(
            _labels.TryGetValue(axis, out var rows) ? new Dictionary<double, string>(rows) : new Dictionary<double, string>());
        internal string Format(ChartAxis axis, double value, Func<double, string> formatter, bool retainResult = true) {
            if (!_labels.TryGetValue(axis, out var labels)) _labels.Add(axis, labels = new Dictionary<double, string>());
            if (labels.TryGetValue(value, out var text)) return text;
            text = formatter(value);
            if (retainResult) labels.Add(value, text);
            return text;
        }
    }

    // Exact mappings take precedence over tolerance matches, especially for closely spaced time values.
    internal static string? FindExplicitLabel(IReadOnlyList<ChartAxisLabel> labels, double value) => FindExplicitMapping(labels, value)?.Text;

    /// <summary>The format that writes a value of this axis, or null where the caller's own label does.</summary>
    internal static ChartValueFormat? WrittenBy(ChartAxis axis, double value, ChartValueFormat chartFormat) =>
        FindExplicitLabel(axis.Labels, value) != null ? null : axis.ValueFormat ?? chartFormat;

    /// <summary>Resolves the same complete mapping for caption and group context, preserving exact-first matching.</summary>
    internal static ChartAxisLabel? FindExplicitMapping(IReadOnlyList<ChartAxisLabel> labels, double value, bool rejectAmbiguous = false) {
        if (labels is ChartPreparedAxisLabels prepared) return prepared.Index.FindMapping(value, rejectAmbiguous);
        foreach (var label in labels) if (label.Value == value) return label;
        ChartAxisLabel? found = null;
        foreach (var label in labels) {
            if (!(Math.Abs(label.Value - value) < LabelTolerance)) continue;
            if (!found.HasValue) found = label;
            else if (rejectAmbiguous) RequireSameMeaning(found.Value, label);
            if (!rejectAmbiguous) break;
        }
        return found;
    }

    internal static void RequireSameMeaning(ChartAxisLabel left, ChartAxisLabel right) {
        if (!SameMeaning(left, right)) throw new InvalidOperationException("A grouped category coordinate has ambiguous explicit label mappings.");
    }

    private static bool SameMeaning(ChartAxisLabel left, ChartAxisLabel right) {
        if (!string.Equals(left.Text, right.Text, StringComparison.Ordinal) || left.Groups.Count != right.Groups.Count) return false;
        for (var index = 0; index < left.Groups.Count; index++)
            if (!string.Equals(left.Groups[index], right.Groups[index], StringComparison.Ordinal)) return false;
        return true;
    }

    public static string Format(ChartAxis axis, double value, Func<double, string>? fallbackFormatter = null, IReadOnlyList<double>? ticks = null,
        bool retainTimeDateContext = false) {
        if (axis == null) throw new ArgumentNullException(nameof(axis));
        return FindExplicitLabel(axis.Labels, value) ?? FormatUnlabelled(axis, value, fallbackFormatter, ticks, retainTimeDateContext);
    }

    private static string FormatUnlabelled(ChartAxis axis, double value, Func<double, string>? fallbackFormatter, IReadOnlyList<double>? ticks, bool retainTimeDateContext) {
        var formatter = axis.LabelFormatter ?? fallbackFormatter;
        if (formatter != null) return formatter(value) ?? string.Empty;
        if (axis.Scale == ChartScaleKind.Time && ticks != null && ChartTicks.IsNumericTimeFallback(ticks)) return value.ToString("G17", System.Globalization.CultureInfo.InvariantCulture);
        if (axis.Scale == ChartScaleKind.Time) return ChartTimeScale.FormatTick(axis, value, ticks, retainTimeDateContext);
        return ChartNumericFormatter.FormatCompactAxisValue(value);
    }

    /// <summary>Resolves one automatic caption set per preparation while keeping authored formatters lazy.</summary>
    internal static Func<double, string> Create(ChartAxis axis, IReadOnlyList<double> ticks,
        Func<double, string>? fallbackFormatter = null, ChartOptions? valueDefaults = null, bool retainTimeDateContext = false) {
        if (axis == null) throw new ArgumentNullException(nameof(axis));
        if (ticks == null) throw new ArgumentNullException(nameof(ticks));
        // One index serves every tick; reading all labels for each of them would multiply the two counts.
        ChartAxisLabelIndex? labels = null;
        string? Explicit(double value) => axis.Labels.Count == 0 ? null : (labels ??= ChartAxisLabelIndex.For(axis.Labels)).Find(value);
        if (axis.LabelFormatter != null || fallbackFormatter != null || axis.Scale == ChartScaleKind.Time)
            return value => Explicit(value) ?? FormatUnlabelled(axis, value, fallbackFormatter, ticks, retainTimeDateContext);
        // Schedule axes retain their existing value notation; other numeric axes use compact notation.
        var captions = valueDefaults == null ? ChartNumericFormatter.FormatCompactScaleValues(ticks)
            : ChartNumericFormatter.FormatScaleValues(valueDefaults.ValueFormat, ticks, ticks);
        var defaults = new Dictionary<double, string>();
        for (var index = 0; index < ticks.Count; index++) defaults[ticks[index]] = captions[index];
        return value => Explicit(value) ?? (defaults.TryGetValue(value, out var text) ? text
            : valueDefaults == null ? ChartValueFormat.ExistingValue.Format(value)
            : ChartNumericFormatter.FormatScaleValues(valueDefaults, new[] { value })[0]);
    }
}
