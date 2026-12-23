using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChartForgeX.Interactivity.Html;

/// <summary>
/// Writes columns of equal length in the shortest form that restores every value exactly: a constant, an earlier column,
/// text around earlier columns, whole-number steps, or text that shares its start with the row above.
/// </summary>
internal sealed class HtmlPackedColumns {
    private const string Shared = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
    private const long LargestNumber = 100_000_000_000_000;
    // Milliseconds in a day: a time coordinate counts days, so its instants are whole at this divisor.
    private const double Day = 864e5;
    private static readonly double[] Divisors = { 1, 10, 100, 1e3, 1e4, 1e5, 1e6, Day };

    private readonly int _count;
    private readonly List<(string[] Values, bool Varies, Numbers? Numbers)> _columns = new();

    internal HtmlPackedColumns(int count) => _count = count;

    // Whole numbers over a divisor, between shared text. Decimals is the fixed count, -1 the 17 digits data attributes use,
    // or null for the shortest text.
    private sealed class Numbers {
        internal string Prefix = string.Empty;
        internal string Suffix = string.Empty;
        internal long[] Whole = Array.Empty<long>();
        internal double Divisor = 1;
        internal int? Decimals;
    }

    /// <summary>Appends the column as JSON and keeps it for later columns to refer to.</summary>
    internal void Append(StringBuilder json, string[] values) {
        var varies = false;
        for (var row = 1; row < values.Length && !varies; row++) varies = values[row] != values[0];
        Numbers? numbers = null;
        if (!varies) json.Append(HtmlJsonString.Encode(values[0]));
        else if (!AppendCopy(json, values)) {
            numbers = ReadNumbers(values);
            var step = numbers == null ? null : Step(numbers.Whole);
            if (step == null && AppendJoin(json, values)) numbers = null;
            else if (numbers != null) AppendNumbers(json, numbers, step);
            else AppendText(json, values);
        }
        _columns.Add((values, varies, numbers));
    }

    /// <summary>
    /// Appends prepared positions: a constant, a line through an earlier numeric column (what a linear or time axis
    /// draws), or steps of 1/10,000 pixel.
    /// </summary>
    internal void AppendPositions(StringBuilder json, double[] values) {
        var constant = true;
        for (var row = 1; row < values.Length && constant; row++) constant = values[row] == values[0];
        if (constant) { json.Append('[').Append(Number(values[0])).Append(']'); return; }
        for (var column = 0; column < _columns.Count; column++) {
            if (!_columns[column].Varies || _columns[column].Numbers is not { } numbers) continue;
            int low = 0, high = 0;
            for (var row = 1; row < _count; row++) {
                if (numbers.Whole[row] < numbers.Whole[low]) low = row;
                if (numbers.Whole[row] > numbers.Whole[high]) high = row;
            }
            var slope = (values[high] - values[low]) / (numbers.Whole[high] - numbers.Whole[low]);
            var origin = values[low]; var from = numbers.Whole[low]; var straight = true;
            for (var row = 0; row < _count && straight; row++) straight = Math.Abs(origin + (numbers.Whole[row] - from) * slope - values[row]) <= 1e-7;
            if (!straight) continue;
            json.Append('[').Append(column.ToString(CultureInfo.InvariantCulture)).Append(',').Append(from.ToString(CultureInfo.InvariantCulture))
                .Append(',').Append(Number(origin)).Append(',').Append(Number(slope)).Append(']');
            return;
        }
        var whole = new long[values.Length];
        for (var row = 0; row < whole.Length; row++) whole[row] = (long)Math.Round(values[row] * 1e4);
        json.Append("{\"q\":10000,");
        AppendSteps(json, whole, Step(whole));
        json.Append('}');
    }

    private bool AppendCopy(StringBuilder json, string[] values) {
        for (var column = 0; column < _columns.Count; column++) {
            if (!_columns[column].Varies) continue;
            var same = true;
            for (var row = 0; row < values.Length && same; row++) same = _columns[column].Values[row] == values[row];
            if (!same) continue;
            json.Append(column.ToString(CultureInfo.InvariantCulture));
            return true;
        }
        return false;
    }

    // An accessible name repeats the coordinate and value of its mark: text, one or two earlier columns, text.
    // A long name that repeats a short value offers millions of places to look, so the search gives up early and the text is written as it is.
    private const int MaximumJoinAttempts = 512;

    private bool AppendJoin(StringBuilder json, string[] values) {
        var attempts = 0;
        for (var first = 0; first < _columns.Count; first++) {
            if (!_columns[first].Varies) continue;
            for (var at = Find(values[0], first, 0); at >= 0; at = Find(values[0], first, at + 1)) {
                var middle = at + _columns[first].Values[0].Length;
                if (++attempts > MaximumJoinAttempts) return false;
                if (Joins(values, first, -1, at, middle)) { AppendJoin(json, values[0], first, -1, at, middle); return true; }
                for (var second = 0; second < _columns.Count; second++) {
                    if (!_columns[second].Varies || second == first) continue;
                    for (var then = Find(values[0], second, middle); then >= 0; then = Find(values[0], second, then + 1)) {
                        if (++attempts > MaximumJoinAttempts) return false;
                        if (!Joins(values, first, second, at, then)) continue;
                        AppendJoin(json, values[0], first, second, at, then);
                        return true;
                    }
                }
            }
        }
        return false;
    }

    private int Find(string text, int column, int from) {
        var part = _columns[column].Values[0];
        return part.Length == 0 || from > text.Length ? -1 : text.IndexOf(part, from, StringComparison.Ordinal);
    }

    private bool Joins(string[] values, int first, int second, int at, int then) {
        var sample = values[0]; var middle = at + _columns[first].Values[0].Length;
        var end = second < 0 ? middle : then + _columns[second].Values[0].Length;
        for (var row = 1; row < values.Length; row++) {
            var text = values[row]; var one = _columns[first].Values[row]; var two = second < 0 ? string.Empty : _columns[second].Values[row];
            if (text.Length != at + one.Length + (then - middle) + two.Length + (sample.Length - end)
                || string.CompareOrdinal(text, 0, sample, 0, at) != 0 || string.CompareOrdinal(text, at, one, 0, one.Length) != 0
                || string.CompareOrdinal(text, at + one.Length, sample, middle, then - middle) != 0
                || string.CompareOrdinal(text, at + one.Length + then - middle, two, 0, two.Length) != 0
                || string.CompareOrdinal(text, text.Length - (sample.Length - end), sample, end, sample.Length - end) != 0) return false;
        }
        return true;
    }

    private void AppendJoin(StringBuilder json, string sample, int first, int second, int at, int then) {
        var middle = at + _columns[first].Values[0].Length;
        json.Append('[').Append(HtmlJsonString.Encode(sample.Substring(0, at))).Append(',').Append(first.ToString(CultureInfo.InvariantCulture)).Append(',');
        if (second >= 0) {
            json.Append(HtmlJsonString.Encode(sample.Substring(middle, then - middle))).Append(',').Append(second.ToString(CultureInfo.InvariantCulture)).Append(',');
            middle = then + _columns[second].Values[0].Length;
        }
        json.Append(HtmlJsonString.Encode(sample.Substring(middle))).Append(']');
    }

    private void AppendNumbers(StringBuilder json, Numbers numbers, long? step) {
        json.Append('{');
        if (numbers.Prefix.Length > 0) json.Append("\"p\":").Append(HtmlJsonString.Encode(numbers.Prefix)).Append(',');
        if (numbers.Suffix.Length > 0) json.Append("\"s\":").Append(HtmlJsonString.Encode(numbers.Suffix)).Append(',');
        if (numbers.Divisor != 1) json.Append("\"q\":").Append(Number(numbers.Divisor)).Append(',');
        if (numbers.Decimals is int decimals && (decimals < 0 || numbers.Divisor != 1)) json.Append("\"e\":").Append(decimals.ToString(CultureInfo.InvariantCulture)).Append(',');
        for (var column = 0; step == null && column < _columns.Count; column++) {
            if (_columns[column].Numbers is not { } earlier || earlier.Divisor != numbers.Divisor || !Same(earlier.Whole, numbers.Whole)) continue;
            json.Append("\"n\":").Append(column.ToString(CultureInfo.InvariantCulture)).Append('}');
            return;
        }
        AppendSteps(json, numbers.Whole, step);
        json.Append('}');
    }

    private static bool Same(long[] first, long[] second) {
        for (var row = 0; row < first.Length; row++) if (first[row] != second[row]) return false;
        return true;
    }

    private static long? Step(long[] whole) {
        var step = whole[1] - whole[0];
        for (var row = 2; row < whole.Length; row++) if (whole[row] - whole[row - 1] != step) return null;
        return step;
    }

    private static void AppendSteps(StringBuilder json, long[] whole, long? step) {
        json.Append(step == null ? "\"d\":[" : "\"i\":[").Append(whole[0].ToString(CultureInfo.InvariantCulture));
        if (step != null) json.Append(',').Append(step.Value.ToString(CultureInfo.InvariantCulture));
        else for (var row = 1; row < whole.Length; row++) json.Append(',').Append((whole[row] - whole[row - 1]).ToString(CultureInfo.InvariantCulture));
        json.Append(']');
    }

    // Each row says how many characters it keeps from the row above, then its own.
    private static void AppendText(StringBuilder json, string[] values) {
        var suffix = SharedEnd(values, 0);
        var separator = '|';
        foreach (var value in values) if (value.IndexOf(separator) >= 0) separator = '\n';
        foreach (var value in values) if (value.IndexOf(separator) >= 0) separator = '\0';
        if (separator == '\0') {
            json.Append("{\"v\":[");
            for (var row = 0; row < values.Length; row++) json.Append(row > 0 ? "," : string.Empty).Append(HtmlJsonString.Encode(values[row]));
            json.Append("]}");
            return;
        }
        var text = new StringBuilder(); var previous = string.Empty;
        for (var row = 0; row < values.Length; row++) {
            var value = values[row].Substring(0, values[row].Length - suffix); var keep = 0;
            while (keep < value.Length && keep < previous.Length && keep < Shared.Length - 1 && value[keep] == previous[keep]) keep++;
            // Half a surrogate pair is not text a page can carry.
            if (keep > 0 && char.IsHighSurrogate(value[keep - 1])) keep--;
            if (row > 0) text.Append(separator);
            text.Append(Shared[keep]).Append(value, keep, value.Length - keep);
            previous = value;
        }
        json.Append('{');
        if (suffix > 0) json.Append("\"s\":").Append(HtmlJsonString.Encode(values[0].Substring(values[0].Length - suffix))).Append(',');
        if (separator != '|') json.Append("\"l\":1,");
        json.Append("\"v\":").Append(HtmlJsonString.Encode(text.ToString())).Append('}');
    }

    private static int SharedStart(string[] values) {
        var length = values[0].Length;
        for (var row = 1; row < values.Length && length > 0; row++) {
            length = Math.Min(length, values[row].Length);
            var same = 0;
            while (same < length && values[row][same] == values[0][same]) same++;
            length = same;
        }
        return length > 0 && char.IsHighSurrogate(values[0][length - 1]) ? length - 1 : length;
    }

    private static int SharedEnd(string[] values, int start) {
        var length = values[0].Length - start;
        for (var row = 1; row < values.Length && length > 0; row++) {
            length = Math.Min(length, values[row].Length - start);
            var same = 0;
            while (same < length && values[row][values[row].Length - 1 - same] == values[0][values[0].Length - 1 - same]) same++;
            length = same;
        }
        return length > 0 && char.IsLowSurrogate(values[0][values[0].Length - length]) ? length - 1 : length;
    }

    private static bool Digit(char value) => value is >= '0' and <= '9';

    private static Numbers? ReadNumbers(string[] values) {
        // Shared text never takes digits away from the numbers between it.
        var start = SharedStart(values);
        while (start > 0 && (Digit(values[0][start - 1]) || values[0][start - 1] == '.')) start--;
        var end = SharedEnd(values, start);
        while (end > 0 && (Digit(values[0][values[0].Length - end]) || values[0][values[0].Length - end] == '.')) end--;
        var numbers = new Numbers { Prefix = values[0].Substring(0, start), Suffix = values[0].Substring(values[0].Length - end), Whole = new long[values.Length] };
        var texts = new string[values.Length]; var decimals = new int[values.Length];
        int fewest = int.MaxValue, most = 0; var trailing = false;
        for (var row = 0; row < values.Length; row++) {
            var text = texts[row] = values[row].Substring(start, values[row].Length - start - end);
            if (!Plain(text)) return null;
            var point = text.IndexOf('.');
            decimals[row] = point < 0 ? 0 : text.Length - point - 1;
            fewest = Math.Min(fewest, decimals[row]); most = Math.Max(most, decimals[row]);
            trailing |= point >= 0 && text[text.Length - 1] == '0';
        }
        if (most <= 6 && (fewest == most || !trailing)) {
            numbers.Divisor = Divisors[most];
            if (fewest == most) numbers.Decimals = most;
            for (var row = 0; row < texts.Length; row++) {
                if (!long.TryParse(texts[row].Replace(".", string.Empty) + new string('0', most - decimals[row]), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var whole)
                    || whole > LargestNumber || whole < -LargestNumber || whole == 0 && texts[row][0] == '-') return null;
                numbers.Whole[row] = whole;
            }
            return numbers;
        }
        // Data attributes carry 17 significant digits; the number behind them is usually far shorter.
        numbers.Decimals = -1;
        var exact = new double[values.Length];
        for (var row = 0; row < texts.Length; row++) {
            exact[row] = double.Parse(texts[row], NumberStyles.Float, CultureInfo.InvariantCulture);
            if (exact[row] != 0 && (Math.Abs(exact[row]) < 1e-4 || Math.Abs(exact[row]) > 1e14) || exact[row] == 0 && texts[row] != "0"
                || exact[row].ToString("G17", CultureInfo.InvariantCulture) != texts[row]) return null;
        }
        foreach (var divisor in Divisors) {
            var whole = true;
            for (var row = 0; row < exact.Length && whole; row++) {
                var scaled = Math.Round(exact[row] * divisor);
                whole = Math.Abs(scaled) <= LargestNumber && scaled / divisor == exact[row];
                numbers.Whole[row] = whole ? (long)scaled : 0;
            }
            if (!whole) continue;
            numbers.Divisor = divisor;
            return numbers;
        }
        return null;
    }

    private static bool Plain(string text) {
        var at = text.Length > 0 && text[0] == '-' ? 1 : 0;
        if (at == text.Length || !Digit(text[at]) || text[at] == '0' && text.Length > at + 1 && text[at + 1] != '.') return false;
        var points = 0;
        for (; at < text.Length; at++) if (text[at] == '.') points++; else if (!Digit(text[at])) return false;
        return points == 0 || points == 1 && text[text.Length - 1] != '.';
    }

    private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}
