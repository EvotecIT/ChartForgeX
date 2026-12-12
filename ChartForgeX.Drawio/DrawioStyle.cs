using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChartForgeX.Primitives;

namespace ChartForgeX.Drawio;

/// <summary>Resolves the documented local draw.io style subset, tracking anything the projection did not apply.</summary>
internal sealed class DrawioStyle {
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);
    private readonly List<string> _unsupported = new();
    private readonly Action<string, string> _report;

    internal DrawioStyle(string? source, Action<string, string> report) {
        _report = report;
        if (string.IsNullOrEmpty(source)) return;
        if (source![0] == ';') _unsupported.Add("suppress default styles");
        // Style names and declarations are ordered. A later shape token or assignment wins.
        foreach (var item in source!.Split(';')) {
            if (item.Length == 0) continue;
            var separator = item.IndexOf('=');
            if (separator <= 0) {
                if (IsNamedShape(item)) _values["shape"] = item;
                else if (item is not ("defaultVertex" or "defaultEdge")) _unsupported.Add(item);
                continue;
            }
            var key = item.Substring(0, separator);
            var value = item.Substring(separator + 1);
            _values[key] = value;
        }
    }

    internal string? Get(string key) {
        if (!_values.TryGetValue(key, out var value)) return null;
        _values.Remove(key);
        return value;
    }

    internal string? Peek(string key) => _values.TryGetValue(key, out var value) ? value : null;

    private static bool IsNamedShape(string name) =>
        name is "group" or "swimlane" or "text" or "rectangle" or "ellipse" or "rhombus" or "line" or "cloud" or "cylinder" or "edgeLabel";

    internal static bool IsBuiltInShape(string name) =>
        IsNamedShape(name) || name is "triangle" or "hexagon" or "parallelogram" or "document" or "cylinder3" or "process" or "process2" or "umlDestroy";

    internal bool Flag(string key, bool fallback = false) {
        var value = Get(key);
        if (value is "0" or "1") return value == "1";
        if (value != null) UnsupportedValue(key);
        return fallback;
    }

    internal double? Number(string key, double minimum, double maximum) {
        var value = Get(key);
        if (value == null) return null;
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            && number >= minimum && number <= maximum) return number;
        UnsupportedValue(key);
        return null;
    }

    internal ChartColor Color(string key, ChartColor fallback, string? opacityKey = null) {
        var value = Get(key);
        var opacity = opacityKey == null ? null : Number(opacityKey, 0, 100);
        var color = fallback;
        if (value == "none") color = ChartColor.Transparent;
        else if (value is not (null or "default") && !ChartColor.TryParse(value, out color)) {
            UnsupportedValue(key);
            color = fallback;
        }
        return opacity.HasValue ? color.WithOpacity(color.A / 255d * opacity.Value / 100) : color;
    }

    internal void Default(string key, string acceptable) {
        var value = Get(key);
        if (value != null && !string.Equals(value, acceptable, StringComparison.Ordinal)) UnsupportedValue(key);
    }

    internal void UnsupportedValue(string key) => _report("UnsupportedStyleValue", "The draw.io style value for '" + key + "' could not be preserved.");

    internal void ReportUnused() {
        if (_unsupported.Count == 0 && _values.Count == 0) return;
        // Keep future declarations visible without placing arbitrary embedded asset URLs in diagnostics.
        var keys = _values.Keys.Concat(_unsupported.Select(_ => "named style")).Distinct(StringComparer.Ordinal).OrderBy(key => key, StringComparer.Ordinal).Take(12);
        var summary = string.Join(", ", keys.Select(key => key.Length <= 40 ? key : key.Substring(0, 40)));
        _report("UnsupportedStyle", "Some draw.io style declarations were omitted: " + summary + ".");
    }
}
