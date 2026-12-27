using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ChartForgeX.Core;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

/// <summary>
/// Writes a chart's data as one compact, inert JSON text for the block reader (<c>cfx-chart-data.js</c>). The format is an
/// internal contract between the two; its version changes when the reader must change. <c>docs/dom-contract.md</c> lists the fields.
/// </summary>
internal sealed partial class ChartDataBlock {
    /// <summary>The version of blocks an earlier reader still reads, and of those with decimal category coordinates packed as whole numbers.</summary>
    internal const int Version = 1, PackedVersion = 2;
    private readonly Chart _chart;
    private readonly ChartDataSource _source;
    private readonly ChartDataTexts _texts;
    private readonly int? _maxRows;
    private ChartDataTimeRule? _time;
    private bool _seconds;
    private bool _packed;

    internal ChartDataBlock(Chart chart, int? maxRows) {
        _chart = chart;
        _maxRows = maxRows;
        _source = new ChartDataSource(chart);
        _texts = new ChartDataTexts(chart.Options.ValueFormat.Culture);
    }

    /// <summary>Gets whether the chart has lines over a horizontal category axis, so readers can step through its samples.</summary>
    internal bool SupportsHover => _source.Kind == ChartDataTableKind.Series && !ChartCartesianOrientation.IsHorizontal(_chart)
        && _source.Series.Any(series => ChartDataSource.IsLineLike(series.Source.Kind));

    /// <summary>Returns the JSON text. Every <c>&lt;</c> is escaped, so it cannot end the element that holds it.</summary>
    /// <param name="drawings">The prepared drawings readers can point at, widest first, or none.</param>
    /// <param name="paints">The CSS paint of each series by its ordinal, for the tooltip keys.</param>
    internal string ToJson(IReadOnlyList<(int Width, PreparedVisual Prepared)> drawings, IReadOnlyDictionary<int, string>? paints) {
        var body = new Json();
        var total = 0;
        var kept = 0;
        if (_source.Kind == ChartDataTableKind.Series) {
            var keys = _source.Keys();
            var (start, count) = _source.Window(keys.Length, _maxRows);
            total = keys.Length; kept = count;
            var window = new ArraySegment<ChartDataKey>(keys, start, count);
            WriteSeries(body, window, paints);
            if (_source.Series.Any(series => series.Breaks.Contains(true) || series.Y.Contains(null))) body.Name("gap").Text(_chart.Options.Labels.NoData);
            if (drawings.Count > 0 && SupportsHover) WriteDrawings(body, window, drawings);
        } else if (_source.Kind == ChartDataTableKind.Periods) {
            var (periods, all) = _source.Periods(_maxRows, null);
            total = all; kept = periods.Count;
            WritePeriods(body, periods);
        }
        // The drawing adds its texts to the dictionary, which is written before it.
        var drawing = Drawing == null ? null : WriteDrawing(Drawing);
        var json = new Json().Open('{').Name("v").Number(_packed ? PackedVersion : Version).Name("k").Text(_source.Kind.ToString().ToLowerInvariant()).Name("n").Text(_source.Name).Name("total").Number(total);
        if (total > kept) json.Name("omitted").Number(total - kept);
        json.Name("x").Open('{').Name("kind").Text(_source.IsTime ? "time" : "category");
        if (_source.CategoryTitle.Length > 0) json.Name("title").Text(_source.CategoryTitle);
        if (_source.Zone != null) json.Name("zone").Text(_source.Zone);
        if (_time != null) {
            json.Name("p").Open('[');
            foreach (var pattern in _time.Patterns(_seconds)) json.Text(pattern);
            json.Close(']');
            if (_time.Offsets.Count > 0) {
                json.Name("o").Open('[');
                foreach (var (from, minutes) in _time.Offsets) json.Open('[').Number(from).Number(minutes).Close(']');
                json.Close(']');
            }
        }
        json.Close('}');
        if (_texts.Rules.Count > 0) {
            json.Name("f").Open('[');
            foreach (var rule in _texts.Rules) WriteRule(json, rule);
            json.Close(']');
        }
        if (_texts.Texts.Count > 0) {
            json.Name("t").Open('[');
            foreach (var text in _texts.Texts) json.Text(text);
            json.Close(']');
        }
        json.Append(body);
        if (drawing != null) json.Append(drawing);
        // A heatmap's rows are its drawing, so they aren't listed again as series without a table.
        if (_source.Unsupported.Count > 0 && Drawing?.Type != "heatmap") {
            json.Name("u").Open('[');
            foreach (var series in _source.Unsupported) json.Open('[').Text(series.Key).Text(series.Name).Text(series.Kind.ToString()).Close(']');
            json.Close(']');
        }
        return json.Close('}').ToString();
    }

    private static void WriteRule(Json json, ChartDataNumberRule rule) {
        json.Open('[').Text(rule.Prefix).Text(rule.Suffix).Number(rule.Decimals);
        var extra = rule.Group.Length > 0 || rule.Mark != ".";
        if (rule.Shift != 0 || rule.Trim || extra) json.Number(rule.Shift);
        if (rule.Trim || extra) json.Number(rule.Trim ? 1 : 0);
        if (extra) json.Text(rule.Mark).Text(rule.Group);
        json.Close(']');
    }

    private void WriteSeries(Json body, ArraySegment<ChartDataKey> window, IReadOnlyDictionary<int, string>? paints) {
        if (_source.IsTime && window.Count > 0) _time = TimeRule(window.Array![window.Offset].X, window.Array[window.Offset + window.Count - 1].X);
        var vectors = new List<double[]>();
        var columns = new Json().Name("s").Open('[');
        foreach (var series in _source.Series) {
            var first = window.Count == 0 ? 0 : series.LowerBound(window.Array![window.Offset]);
            var end = window.Count == 0 ? 0 : window.Offset + window.Count < window.Array!.Length ? series.LowerBound(window.Array[window.Offset + window.Count]) : series.X.Length;
            var x = new ArraySegment<double>(series.X, first, end - first).ToArray();
            var y = new ArraySegment<double?>(series.Y, first, end - first).ToArray();
            var vector = vectors.FindIndex(candidate => candidate.SequenceEqual(x));
            if (vector < 0) { vector = vectors.Count; vectors.Add(x); }
            columns.Open('{').Name("key").Text(series.Source.Id.Value).Name("name").Text(series.Source.Name);
            if (series.Source.Kind != ChartSeriesKind.Line) columns.Name("kind").Text(series.Source.Kind.ToString());
            var title = _source.AxisTitle(series.Source);
            if (title.Length > 0) columns.Name("axis").Number(_texts.Entry(title));
            if (series.Source.SourcePointCount > series.Count) columns.Name("source").Number(series.Source.SourcePointCount);
            if (paints != null && paints.TryGetValue(series.Ordinal, out var paint)) columns.Name("c").Text(paint);
            if (vector > 0) columns.Name("x").Number(vector);
            WriteValues(columns, y);
            // A retained row can lie inside a break even when a bounding sample was omitted.
            var breaks = Enumerable.Range(first, window.Count == 0 ? 0 : end - first + 1)
                .Where(series.BreaksAt).Select(index => (long?)(index - first)).ToArray();
            if (breaks.Length > 0) columns.Name("b").Run(breaks);
            var format = _source.CellText(series.Source);
            var values = y.Where(value => value.HasValue).Select(value => value!.Value).ToArray();
            if (values.Length != series.Count) columns.Name("count").Number(series.Count);
            WriteReferences(columns, "t", _texts.Numbers(values, values.Select(format).ToArray()));
            if (Drawing?.Scatter != null) WritePoints(columns, series, first, end);
            columns.Close('}');
        }
        body.Name("xs").Open('[');
        foreach (var vector in vectors) {
            body.Open('{');
            if (_source.IsTime) {
                WriteInstants(body, vector.Select(ChartDataTimeRule.Unix).ToArray());
                WriteReferences(body, "t", vector.Select(InstantReference).ToArray());
            } else {
                WriteCoordinates(body, vector);
                WriteReferences(body, "t", _texts.Numbers(vector, vector.Select(_source.CategoryText).ToArray()));
            }
            body.Close('}');
        }
        body.Close(']').Append(columns.Close(']'));
    }

    private void WriteDrawings(Json body, ArraySegment<ChartDataKey> window, IReadOnlyList<(int Width, PreparedVisual Prepared)> drawings) {
        var positions = window.Select(key => key.X).Distinct().ToArray();
        if (positions.Length == 0) return;
        body.Name("h").Open('[');
        foreach (var (width, prepared) in drawings) {
            if (prepared.XProjection is not { } axis) continue;
            var plot = axis.PlotBounds;
            var pixels = positions.Select(value => HoverPosition(axis, value)).ToArray();
            if (pixels.All(pixel => !pixel.HasValue)) continue;
            body.Open('[').Number(width).Number(Pixel(plot.X)).Number(Pixel(plot.Y)).Number(Pixel(plot.Width)).Number(Pixel(plot.Height)).Open('[');
            var first = positions[0];
            var span = positions[positions.Length - 1] - first;
            var left = pixels[0];
            var right = pixels[pixels.Length - 1];
            // A linear axis needs its two ends; logarithmic and session axes list every sample.
            var linear = pixels.Length > 2 && left.HasValue && right.HasValue && Enumerable.Range(0, pixels.Length).All(index =>
                pixels[index] is { } pixel && Math.Abs(left.Value + (right.Value - left.Value) * ((positions[index] - first) / span) - pixel) < .25);
            foreach (var pixel in linear ? new[] { left, right } : pixels)
                if (pixel.HasValue) body.Number(Pixel(pixel.Value)); else body.Null();
            body.Close(']').Close(']');
        }
        body.Close(']');
    }

    private static double? HoverPosition(ChartAxisProjection axis, double value) {
        if (value < axis.Minimum || value > axis.Maximum || value == axis.Maximum && !axis.MaximumInclusive
            || axis.TimeSessions?.Includes(value) == false) return null;
        var projected = axis.Project(value);
        var plot = axis.PlotBounds;
        return projected >= plot.Left - .25 && projected <= plot.Right + .25 ? projected : null;
    }

    private static double Pixel(double value) => Math.Round(value, 1);

    private void WritePeriods(Json body, List<(ChartDataLaneSource Lane, ChartDataPeriodSource Period)> selected) {
        if (selected.Count > 0) _time = TimeRule(selected.Min(entry => entry.Period.Start), selected.Max(entry => entry.Period.End ?? entry.Period.Start));
        var kept = new HashSet<ChartDataPeriodSource>(selected.Select(entry => entry.Period));
        var states = new List<ChartDataState>();
        var lanes = new Json().Name("lanes").Open('[');
        foreach (var lane in _source.Lanes) {
            var periods = lane.Periods.Where(kept.Contains).ToArray();
            lanes.Open('{').Name("key").Text(lane.Key).Name("name").Text(lane.Name);
            if (lane.GroupKey != null) lanes.Name("group").Number(_texts.Entry(lane.GroupKey)).Name("path").Number(_texts.Entry(lane.Group!));
            // Starts are gaps after the previous end, which are zero in an unbroken lane.
            var starts = periods.Select(period => ChartDataTimeRule.Unix(period.Start)).ToArray();
            var lengths = periods.Select((period, index) => period.End.HasValue ? ChartDataTimeRule.Unix(period.End.Value) - starts[index] : (long?)null).ToArray();
            var gaps = new long[periods.Length];
            for (var index = 1; index < gaps.Length; index++) gaps[index] = starts[index] - starts[index - 1] - (lengths[index - 1] ?? 0);
            var unit = Unit(gaps.Concat(lengths.Where(length => length.HasValue).Select(length => length!.Value)));
            if (periods.Length > 0) lanes.Name("s").Number(starts[0] / 10d).Name("u").Number(unit / 10d);
            lanes.Name("g").Run(gaps.Skip(1).Select(gap => (long?)(gap / unit))).Name("d").Run(lengths.Select(length => length / unit));
            if (periods.Any(period => !period.End.HasValue && period.Duration.HasValue)) {
                var elapsed = periods.Where(period => !period.End.HasValue).Select(period => period.Duration?.Ticks / 1000);
                lanes.Name("elapsed").Run(elapsed);
            }
            lanes.Name("k").Run(periods.Select(period => (long?)StateIndex(states, period.State)));
            WriteReferences(lanes, "st", periods.Select(period => InstantReference(period.Start)).ToArray());
            WriteReferences(lanes, "et", periods.Select(period => period.End.HasValue ? InstantReference(period.End.Value) : _texts.Entry(_source.OpenText)).ToArray());
            WriteOptional(lanes, "dt", periods, _source.DurationText);
            WriteOptional(lanes, "l", periods, period => period.Label);
            WriteOptional(lanes, "i", periods, period => period.Detail);
            WriteOptional(lanes, "h", periods, period => period.Href);
            lanes.Close('}');
        }
        body.Name("states").Open('[');
        foreach (var state in states) body.Open('[').Text(state.Key).Text(state.Text).Number(state.IsQuiet ? 1 : 0).Close(']');
        body.Close(']').Append(lanes.Close(']'));
    }

    private static int StateIndex(List<ChartDataState> states, ChartDataState state) {
        var index = states.IndexOf(state);
        if (index >= 0) return index;
        states.Add(state);
        return states.Count - 1;
    }

    private void WriteOptional(Json json, string name, IReadOnlyList<ChartDataPeriodSource> periods, Func<ChartDataPeriodSource, string?> text) {
        var entries = periods.Select(period => text(period) is { Length: > 0 } value ? _texts.Entry(value) : -1).ToArray();
        WriteReferences(json, name, entries);
    }

    private int InstantReference(double value) {
        var text = _source.InstantText(value);
        if (_time == null || _time.Write(ChartDataTimeRule.Unix(value), out var seconds) != text) return _texts.Entry(text);
        _seconds |= seconds;
        return -1;
    }

    // References that are all -1 (the first rule, the time rule or no text) are the default.
    private static void WriteReferences(Json json, string name, IReadOnlyList<int> references) {
        if (references.Any(reference => reference != -1)) json.Name(name).Run(references.Select(reference => (long?)reference));
    }

    private static void WriteInstants(Json json, IReadOnlyList<long> tenths) {
        if (tenths.Count == 0) return;
        var steps = new long[tenths.Count - 1];
        for (var index = 0; index < steps.Length; index++) steps[index] = tenths[index + 1] - tenths[index];
        var unit = Unit(steps);
        json.Name("s").Number(tenths[0] / 10d).Name("u").Number(unit / 10d).Name("d").Run(steps.Select(step => (long?)(step / unit)));
    }

    // Category coordinates are usually 1, 2, 3; other numbers are listed as they are.
    // Those of a scatter with a few decimals are packed as whole numbers with a power of ten.
    private void WriteCoordinates(Json json, double[] values) {
        var decimals = _source.IsScatter && values.Length > 2 ? Decimals(values) : 0;
        if (values.Length > 0 && values.All(value => value == Math.Floor(value) && Math.Abs(value) < 1e12)) {
            json.Name("s").Number(values[0]).Name("u").Number(1).Name("d").Run(values.Skip(1).Select((value, index) => (long?)(value - values[index])));
        } else if (decimals is > 0 and <= 9 && Whole(values, decimals) is { } whole) {
            json.Name("e").Number(decimals).Name("s").Number(whole[0]).Name("u").Number(1).Name("d").Run(whole.Skip(1).Select((value, index) => (long?)(value - whole[index])));
            _packed = true;
        } else {
            json.Name("a").Open('[');
            foreach (var value in values) json.Number(value);
            json.Close(']');
        }
    }

    // The values as whole numbers of a power of ten, or null when a step between two is one the browser can't hold exactly.
    private static long[]? Whole(double[] values, int decimals) {
        var whole = values.Select(value => (long)Math.Round(value * ChartDataNumberRule.Power(decimals))).ToArray();
        for (var index = 1; index < whole.Length; index++) if (Math.Abs(whole[index] - whole[index - 1]) > (1L << 53) - 1) return null;
        return whole;
    }

    // The decimals that write every value exactly, or ten when more than nine would be needed.
    private static int Decimals(IEnumerable<double> values) {
        var numbers = values as double[] ?? values.ToArray();
        var decimals = 0;
        foreach (var value in numbers) {
            while (decimals <= 9 && !IsWhole(value, decimals)) decimals++;
            if (decimals > 9) return decimals;
        }
        return numbers.All(value => IsWhole(value, decimals)) ? decimals : 10;
    }

    private static void WriteValues(Json json, double?[] values) {
        var decimals = Decimals(values.Where(value => value.HasValue).Select(value => value!.Value));
        if (decimals > 9) {
            json.Name("y").Run(values.Select(value => value.HasValue ? Json.Format(value.Value) : "null"));
            return;
        }
        // 7.9 is written as 79 with one decimal: shorter, and the division restores the same number.
        if (decimals > 0) json.Name("e").Number(decimals);
        json.Name("y").Run(values.Select(value => value.HasValue ? (long?)Math.Round(value.Value * ChartDataNumberRule.Power(decimals)) : null));
    }

    private static bool IsWhole(double value, int decimals) {
        var power = ChartDataNumberRule.Power(decimals);
        var whole = Math.Round(value * power);
        return Math.Abs(whole) < 9e15 && whole / power == value && !(value == 0 && 1 / value < 0);
    }

    private static long Unit(IEnumerable<long> values) {
        var unit = 0L;
        foreach (var value in values) for (var rest = Math.Abs(value); rest != 0;) (unit, rest) = (rest, unit % rest);
        return unit == 0 ? 1 : unit;
    }

    /// <summary>Builds JSON text with the separators in place.</summary>
    private sealed class Json {
        private readonly StringBuilder _text = new();
        private bool _comma;

        internal Json Open(char bracket) { Separate(); _text.Append(bracket); _comma = false; return this; }
        internal Json Close(char bracket) { _text.Append(bracket); _comma = true; return this; }
        internal Json Name(string name) { Separate(); _text.Append('"').Append(name).Append("\":"); _comma = false; return this; }
        internal Json Number(double value) => Raw(Format(value));
        internal Json Null() => Raw("null");
        internal Json Append(Json other) => other._text.Length == 0 ? this : Raw(other._text.ToString());

        /// <summary>Writes whole numbers as the shorter of a list with repetitions and a packed text of their differences.</summary>
        internal Json Run(IEnumerable<long?> values) {
            var numbers = values.ToArray();
            var list = new Json().Run(numbers.Select(value => value?.ToString(CultureInfo.InvariantCulture) ?? "null")).ToString();
            return Pack(numbers) is { } packed && packed.Length + 2 < list.Length ? Text(packed) : Raw(list);
        }

        // Differences as base 45 digits, low digit first: one character for -22 to 22, two up to 1,012. The upper half of the
        // alphabet marks a digit that another one follows, and "!" is a gap. Quote, backslash and "<" aren't used.
        private static string? Pack(long?[] values) {
            var text = new StringBuilder(values.Length * 2);
            var previous = 0L;
            foreach (var value in values) {
                if (value is not { } number) { text.Append('!'); continue; }
                if (Math.Abs(number) > 1L << 50) return null;
                var rest = number - previous;
                previous = number;
                rest = rest < 0 ? -2 * rest - 1 : 2 * rest;
                do {
                    var digit = (int)(rest % 45);
                    rest /= 45;
                    text.Append(Digits[rest > 0 ? digit + 45 : digit]);
                } while (rest > 0);
            }
            return text.ToString();
        }

        private static readonly string Digits = string.Concat(Enumerable.Range('#', 92).Select(code => (char)code).Where(code => code is not ('<' or '\\')));

        /// <summary>Writes a list in which a repeated value is one [value, count] pair.</summary>
        internal Json Run(IEnumerable<string> values) {
            Open('[');
            string? current = null;
            var count = 0;
            void Flush() {
                if (current == null) return;
                // A pair is worth it when it is shorter than the repetition.
                var pair = "[" + current + "," + count.ToString(CultureInfo.InvariantCulture) + "]";
                if (pair.Length < count * (current.Length + 1) - 1) Raw(pair);
                else for (var index = 0; index < count; index++) Raw(current);
            }
            foreach (var value in values) {
                if (value == current) { count++; continue; }
                Flush();
                current = value; count = 1;
            }
            Flush();
            return Close(']');
        }

        internal Json Text(string text) {
            Separate();
            _text.Append('"');
            for (var index = 0; index < text.Length; index++) {
                var character = text[index];
                var pair = char.IsHighSurrogate(character) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]);
                if (pair) _text.Append(character).Append(text[++index]);
                else if (character is '"' or '\\') _text.Append('\\').Append(character);
                else if (character < ' ' || character is '<' or (char)0x2028 or (char)0x2029 || char.IsSurrogate(character)) _text.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                else _text.Append(character);
            }
            _text.Append('"');
            _comma = true;
            return this;
        }

        internal static string Format(double value) => value.ToString("R", CultureInfo.InvariantCulture);
        private Json Raw(string text) { Separate(); _text.Append(text); _comma = true; return this; }
        private void Separate() { if (_comma) _text.Append(','); _comma = false; }
        public override string ToString() => _text.ToString();
    }
}
