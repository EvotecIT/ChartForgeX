using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChartForgeX.Svg;

/// <summary>
/// Writes path data in fewer characters without moving what it draws by more than a hundredth of a unit. Every point is
/// rounded where it lies, so subpaths that share an edge keep sharing it, and each command is written absolute or relative,
/// whichever is shorter. Points that lie on the straight line between their neighbours are left out. Arcs aren't rounded:
/// a small move of an arc's ends can flip or drop the whole arc.
/// </summary>
internal static class CompactSvgPathData {
    /// <summary>The rounding step, in user units: a hundredth of a CSS pixel at the drawing's own size.</summary>
    internal const int Decimals = 2;
    // A point closer than this to the line through its neighbours is drawn by that line already.
    private const double Collinear = 0.005;

    // A stroke of at least a pixel paints a column this narrow as one bar from its lowest to its highest point.
    private const double Column = 0.5;

    /// <summary>The same drawing in the shortest data this writer finds, or null when it can't be read or has an arc.</summary>
    /// <param name="data">The path data.</param>
    /// <param name="straighten">Whether points on a straight run may go; not for a path with markers at its vertices.</param>
    /// <param name="thin">Whether a run of points inside one column may keep only its first, lowest, highest and last; only
    /// for an undashed stroke at least a pixel wide without fill or markers.</param>
    internal static string? Shorten(string data, bool straighten = true, bool thin = false) {
        var segments = Read(data);
        if (segments == null) return null;
        if (thin) Thin(segments);
        if (straighten) Straighten(segments);
        return Write(segments);
    }

    // Within a half-pixel column a polyline zigzags over the same bar, so its first, lowest, highest and last points draw it.
    private static void Thin(List<Segment> segments) {
        var result = new List<Segment>(segments.Count);
        var i = 0;
        while (i < segments.Count) {
            if (!IsLine(segments[i])) { result.Add(segments[i++]); continue; }
            var column = Math.Floor(End(segments[i]).X / Column);
            var end = i + 1;
            while (end < segments.Count && IsLine(segments[end]) && Math.Floor(End(segments[end]).X / Column) == column) end++;
            if (end - i <= 4) { for (; i < end; i++) result.Add(segments[i]); continue; }
            int low = i, high = i;
            for (var k = i; k < end; k++) {
                if (End(segments[k]).Y < End(segments[low]).Y) low = k;
                if (End(segments[k]).Y > End(segments[high]).Y) high = k;
            }
            var (x, y) = (segments[i].StartX, segments[i].StartY);
            foreach (var keep in new SortedSet<int> { i, low, high, end - 1 }) {
                var (kx, ky) = End(segments[keep]);
                result.Add(new Segment { Command = 'L', Values = new[] { kx, ky }, StartX = x, StartY = y });
                (x, y) = (kx, ky);
            }
            i = end;
        }
        segments.Clear();
        segments.AddRange(result);
    }

    private struct Segment {
        internal char Command; // Upper case: M L H V C S Q T Z, all with absolute, rounded values.
        internal double[] Values;
        internal double StartX, StartY; // The current point before the segment.
    }

    private static List<Segment>? Read(string data) {
        var segments = new List<Segment>();
        var index = 0; var command = '\0';
        double x = 0, y = 0, startX = 0, startY = 0;
        while (true) {
            Skip(data, ref index);
            if (index >= data.Length) break;
            var c = data[index];
            if (SvgPathData.IsCommand(c)) { command = c; index++; }
            else if (command == '\0') return null;
            var upper = char.ToUpperInvariant(command);
            if (upper == 'A') return null;
            var relative = command != upper;
            if (upper == 'Z') {
                segments.Add(new Segment { Command = 'Z', Values = Array.Empty<double>(), StartX = x, StartY = y });
                x = startX; y = startY; command = '\0';
                continue;
            }
            var count = SvgPathData.GetParameterCount(command);
            var values = new double[count];
            for (var i = 0; i < count; i++) {
                Skip(data, ref index);
                if (!ReadNumber(data, ref index, out values[i])) return null;
            }
            // Absolute values, rounded where they lie, so a relative step never carries rounding into the next point.
            switch (upper) {
                case 'H': values[0] = Round(relative ? x + values[0] : values[0]); break;
                case 'V': values[0] = Round(relative ? y + values[0] : values[0]); break;
                default:
                    for (var i = 0; i < count; i += 2) {
                        values[i] = Round(relative ? x + values[i] : values[i]);
                        values[i + 1] = Round(relative ? y + values[i + 1] : values[i + 1]);
                    }
                    break;
            }
            segments.Add(new Segment { Command = upper, Values = values, StartX = x, StartY = y });
            switch (upper) {
                case 'H': x = values[0]; break;
                case 'V': y = values[0]; break;
                default: x = values[count - 2]; y = values[count - 1]; break;
            }
            if (upper == 'M') {
                startX = x; startY = y;
                // Further pairs after a moveto are linetos.
                command = relative ? 'l' : 'L';
            }
        }
        return segments.Count == 0 ? null : segments;
    }

    // Leaves out linetos whose ends all lie within Collinear of one straight run. Seen from the run's start, each left-out point
    // allows only the directions that pass close enough to it; the run goes on while the next end lies in every one of those
    // directions and beyond every left-out point. Kept segments are written in place, so a long run costs one pass.
    private static void Straighten(List<Segment> segments) {
        var kept = 0;
        var run = false; // Whether the last kept segment already replaces a run.
        double ax = 0, ay = 0, baseAngle = 0, low = 0, high = 0, reach = 0;
        for (var i = 0; i < segments.Count; i++) {
            var next = segments[i];
            if (kept > 0 && IsLine(segments[kept - 1]) && IsLine(next)) {
                var current = segments[kept - 1];
                if (!run) { (ax, ay) = (current.StartX, current.StartY); baseAngle = double.NaN; }
                var (bx, by) = End(current);
                var (cx, cy) = End(next);
                double newBase = baseAngle, newLow = low, newHigh = high, newReach = reach;
                var distance = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
                if (distance > 0) {
                    if (double.IsNaN(newBase)) { newBase = Math.Atan2(by - ay, bx - ax); newLow = -Math.PI; newHigh = Math.PI; }
                    var spread = distance <= Collinear ? Math.PI : Math.Asin(Collinear / distance);
                    var angle = Turn(Math.Atan2(by - ay, bx - ax) - newBase);
                    newLow = Math.Max(newLow, angle - spread); newHigh = Math.Min(newHigh, angle + spread);
                    newReach = Math.Max(newReach, distance);
                }
                var length = Math.Sqrt((cx - ax) * (cx - ax) + (cy - ay) * (cy - ay));
                var direction = double.IsNaN(newBase) ? 0 : Turn(Math.Atan2(cy - ay, cx - ax) - newBase);
                if (!double.IsNaN(newBase) && length > newReach && direction >= newLow && direction <= newHigh) {
                    segments[kept - 1] = new Segment { Command = 'L', Values = new[] { cx, cy }, StartX = ax, StartY = ay };
                    (run, baseAngle, low, high, reach) = (true, newBase, newLow, newHigh, newReach);
                    continue;
                }
            }
            segments[kept++] = next;
            run = false; low = high = reach = 0;
        }
        segments.RemoveRange(kept, segments.Count - kept);
    }

    private static double Turn(double angle) {
        while (angle > Math.PI) angle -= 2 * Math.PI;
        while (angle <= -Math.PI) angle += 2 * Math.PI;
        return angle;
    }

    private static bool IsLine(Segment segment) => segment.Command is 'L' or 'H' or 'V';

    private static (double X, double Y) End(Segment segment) => segment.Command switch {
        'H' => (segment.Values[0], segment.StartY),
        'V' => (segment.StartX, segment.Values[0]),
        _ => (segment.Values[segment.Values.Length - 2], segment.Values[segment.Values.Length - 1])
    };

    private static string Write(List<Segment> segments) {
        var result = new StringBuilder();
        var absolute = new StringBuilder(); var relative = new StringBuilder();
        var previous = '\0'; var last = string.Empty;
        foreach (var source in segments) {
            var segment = source;
            if (segment.Command == 'L') {
                // A level or upright line names one coordinate.
                if (segment.Values[1] == segment.StartY) segment = new Segment { Command = 'H', Values = new[] { segment.Values[0] }, StartX = segment.StartX, StartY = segment.StartY };
                else if (segment.Values[0] == segment.StartX) segment = new Segment { Command = 'V', Values = new[] { segment.Values[1] }, StartX = segment.StartX, StartY = segment.StartY };
            }
            if (segment.Command == 'Z') {
                result.Append('Z'); previous = 'Z'; last = string.Empty;
                continue;
            }
            absolute.Clear(); relative.Clear();
            Append(absolute, segment, false, previous, last, out var absoluteEnd);
            Append(relative, segment, true, previous, last, out var relativeEnd);
            // The first moveto is absolute whatever it says, so it stays upper case.
            var useRelative = result.Length > 0 && relative.Length < absolute.Length;
            result.Append(useRelative ? relative : absolute);
            previous = useRelative ? char.ToLowerInvariant(segment.Command) : segment.Command;
            // Pairs after a moveto are linetos of the same kind.
            if (segment.Command == 'M') previous = useRelative ? 'l' : 'L';
            last = useRelative ? relativeEnd : absoluteEnd;
        }
        return result.ToString();
    }

    private static void Append(StringBuilder builder, Segment segment, bool relative, char previous, string last, out string end) {
        var command = relative ? char.ToLowerInvariant(segment.Command) : segment.Command;
        if (command != previous) { builder.Append(command); last = string.Empty; }
        var values = segment.Values;
        for (var i = 0; i < values.Length; i++) {
            double value;
            if (!relative) value = values[i];
            else if (segment.Command == 'H') value = values[i] - segment.StartX;
            else if (segment.Command == 'V') value = values[i] - segment.StartY;
            else value = values[i] - (i % 2 == 0 ? segment.StartX : segment.StartY);
            var text = Format(value);
            if (last.Length > 0 && NeedsSeparator(last, text)) builder.Append(' ');
            builder.Append(text);
            last = text;
        }
        end = last;
    }

    private static bool NeedsSeparator(string previous, string next) =>
        next[0] != '-' && !(next[0] == '.' && previous.IndexOf('.') >= 0);

    private static double Round(double value) => Math.Round(value, Decimals, MidpointRounding.AwayFromZero);

    // "0.5" as ".5" and "-0.5" as "-.5"; a relative step is rounded again so a difference of rounded values stays exact.
    internal static string Format(double value) {
        value = Math.Round(value, Decimals, MidpointRounding.AwayFromZero);
        if (value == 0) return "0";
        var text = value.ToString("0.##", CultureInfo.InvariantCulture);
        if (text.StartsWith("0.", StringComparison.Ordinal)) return text.Substring(1);
        if (text.StartsWith("-0.", StringComparison.Ordinal)) return "-" + text.Substring(2);
        return text;
    }

    private static void Skip(string data, ref int index) {
        while (index < data.Length && (char.IsWhiteSpace(data[index]) || data[index] == ',')) index++;
    }

    private static bool ReadNumber(string data, ref int index, out double value) {
        var start = index;
        if (index < data.Length && (data[index] == '+' || data[index] == '-')) index++;
        var digits = false;
        while (index < data.Length && char.IsDigit(data[index])) { index++; digits = true; }
        if (index < data.Length && data[index] == '.') {
            index++;
            while (index < data.Length && char.IsDigit(data[index])) { index++; digits = true; }
        }
        if (digits && index < data.Length && (data[index] == 'e' || data[index] == 'E')) {
            var exponent = index++;
            if (index < data.Length && (data[index] == '+' || data[index] == '-')) index++;
            var exponentDigits = false;
            while (index < data.Length && char.IsDigit(data[index])) { index++; exponentDigits = true; }
            if (!exponentDigits) index = exponent;
        }
        value = 0;
        return digits && double.TryParse(data.Substring(start, index - start), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !double.IsInfinity(value);
    }
}
