using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;

namespace ChartForgeX.Interactivity.Html;

/// <summary>
/// Writes the wrappers of long mark runs once, as columns, in place of one element per observation. The painted children
/// stay in the drawing, so it reads without scripts; the runtime rebuilds the same elements, attributes and prepared
/// regions before it reads the section (<c>04-packed-marks.js</c>).
/// </summary>
internal sealed class HtmlPackedMarks {
    /// <summary>Shorter runs keep their plain markup, where the shared description would outweigh the saving.</summary>
    internal const int MinimumRun = 16;

    private readonly Dictionary<int, (int Pack, int Count)> _regions;

    private HtmlPackedMarks(string svg, Dictionary<int, (int Pack, int Count)> regions) { Svg = svg; _regions = regions; }

    /// <summary>The drawing with its long runs packed.</summary>
    internal string Svg { get; }

    /// <summary>Whether the prepared region at <paramref name="index"/> starts a run that a pack carries.</summary>
    internal bool TryRegionRun(int index, out int pack, out int count) {
        var found = _regions.TryGetValue(index, out var run);
        pack = run.Pack; count = run.Count;
        return found;
    }

    /// <summary>Packs every run of at least <see cref="MinimumRun"/> neighbouring marks that share their attribute names.</summary>
    /// <param name="svg">The emitted drawing.</param>
    /// <param name="regions">The prepared regions the section's metadata lists.</param>
    /// <param name="interiors">Fill interiors by region ID.</param>
    internal static HtmlPackedMarks Pack(string svg, IReadOnlyList<VisualSemanticRegion> regions, IReadOnlyDictionary<string, List<ChartRect>> interiors) {
        var carried = new Dictionary<int, (int Pack, int Count)>();
        StringBuilder? output = null;
        Dictionary<string, int>? regionIndexes = null;
        var copied = 0; var packs = 0; var position = 0;
        while ((position = svg.IndexOf("<g ", position, StringComparison.Ordinal)) >= 0) {
            if (!Mark.TryRead(svg, position, out var first)) { position += 3; continue; }
            var run = new List<Mark> { first };
            while (Mark.TryRead(svg, run[run.Count - 1].End, out var next) && next.SharesShape(first)) run.Add(next);
            var end = run[run.Count - 1].End;
            if (run.Count >= MinimumRun) {
                if (regionIndexes == null) {
                    regionIndexes = new Dictionary<string, int>(StringComparer.Ordinal);
                    for (var index = 0; index < regions.Count; index++) if (regions[index].Role == ChartDomRoles.Point) regionIndexes[regions[index].Id] = index;
                }
                output ??= new StringBuilder(svg.Length / 2);
                output.Append(svg, copied, position - copied);
                WriteRun(output, svg, run, regions, regionIndexes, interiors, packs, carried);
                packs++;
                copied = end;
            }
            position = end;
        }
        if (output == null) return new HtmlPackedMarks(svg, carried);
        output.Append(svg, copied, svg.Length - copied);
        return new HtmlPackedMarks(output.ToString(), carried);
    }

    private static void WriteRun(StringBuilder output, string svg, List<Mark> run, IReadOnlyList<VisualSemanticRegion> regions,
        Dictionary<string, int> regionIndexes, IReadOnlyDictionary<string, List<ChartRect>> interiors, int pack, Dictionary<int, (int Pack, int Count)> carried) {
        var names = run[0].Names;
        var columns = new HtmlPackedColumns(run.Count);
        output.Append("<g data-cfx-marks=\"").Append(run.Count.ToString(CultureInfo.InvariantCulture)).Append("\"><metadata>{");
        if (run[0].Children > 0) output.Append("\"c\":").Append(run[0].Children.ToString(CultureInfo.InvariantCulture)).Append(',');
        output.Append("\"a\":[");
        string[]? sources = null;
        for (var name = 0; name < names.Length; name++) {
            var values = new string[run.Count];
            for (var row = 0; row < values.Length; row++) values[row] = run[row].Value(svg, name);
            if (names[name] == "data-cfx-source-id") sources = values;
            output.Append(name == 0 ? "[" : ",[").Append(HtmlJsonString.Encode(names[name])).Append(',');
            columns.Append(output, values);
            output.Append(']');
        }
        output.Append(']');
        if (sources != null && regionIndexes.TryGetValue(sources[0], out var start) && start + sources.Length <= regions.Count) {
            var consecutive = true;
            for (var row = 0; row < sources.Length && consecutive; row++) consecutive = regions[start + row].Id == sources[row] && regions[start + row].Role == ChartDomRoles.Point;
            if (consecutive) {
                WriteRegions(output, columns, regions, start, sources.Length, interiors);
                carried.Add(start, (pack, sources.Length));
            }
        }
        output.Append("}</metadata>");
        foreach (var mark in run) output.Append(svg, mark.InnerStart, mark.InnerEnd - mark.InnerStart);
        output.Append("</g>");
    }

    private static void WriteRegions(StringBuilder output, HtmlPackedColumns columns, IReadOnlyList<VisualSemanticRegion> regions, int start, int count,
        IReadOnlyDictionary<string, List<ChartRect>> interiors) {
        var labels = new string[count];
        var bounds = new[] { new double[count], new double[count], new double[count], new double[count] };
        var filled = false;
        for (var row = 0; row < count; row++) {
            var region = regions[start + row];
            labels[row] = region.Label ?? string.Empty;
            bounds[0][row] = region.Bounds.X; bounds[1][row] = region.Bounds.Y;
            bounds[2][row] = region.Bounds.Width; bounds[3][row] = region.Bounds.Height;
            filled |= interiors.ContainsKey(region.Id);
        }
        output.Append(",\"r\":[");
        columns.Append(output, labels);
        foreach (var bound in bounds) { output.Append(','); columns.AppendPositions(output, bound); }
        output.Append(']');
        if (!filled) return;
        output.Append(",\"f\":[");
        for (var row = 0; row < count; row++) {
            if (row > 0) output.Append(',');
            if (interiors.TryGetValue(regions[start + row].Id, out var candidates)) AppendInteriors(output, candidates);
            else output.Append('0');
        }
        output.Append(']');
    }

    /// <summary>Writes a region's fill interiors: centre X, centre Y and half the width of each.</summary>
    internal static void AppendInteriors(StringBuilder json, List<ChartRect> interiors) {
        json.Append('[');
        for (var candidate = 0; candidate < interiors.Count; candidate++) {
            if (candidate > 0) json.Append(',');
            var box = interiors[candidate];
            json.Append('[').Append((box.X + box.Width / 2).ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append((box.Y + box.Height / 2).ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append((box.Width / 2).ToString("R", CultureInfo.InvariantCulture)).Append(']');
        }
        json.Append(']');
    }

    // One <g> that identifies an observation and paints nothing itself, read from the writer's canonical markup.
    private readonly struct Mark {
        private readonly int[] _values;
        private Mark(string[] names, int[] values, int innerStart, int innerEnd, int children) {
            Names = names; _values = values; InnerStart = innerStart; InnerEnd = innerEnd; Children = children;
        }
        internal string[] Names { get; }
        internal int InnerStart { get; }
        internal int InnerEnd { get; }
        internal int Children { get; }
        internal int End => InnerEnd + 4;
        internal string Value(string svg, int name) =>
            System.Net.WebUtility.HtmlDecode(svg.Substring(_values[name * 2], _values[name * 2 + 1] - _values[name * 2]));

        internal bool SharesShape(Mark other) {
            if (Children != other.Children || Names.Length != other.Names.Length) return false;
            for (var index = 0; index < Names.Length; index++) if (Names[index] != other.Names[index]) return false;
            return true;
        }

        internal static bool TryRead(string svg, int start, out Mark mark) {
            mark = default;
            if (string.CompareOrdinal(svg, start, "<g ", 0, 3) != 0) return false;
            var names = new List<string>(24); var values = new List<int>(48);
            var position = start + 2; var identified = false;
            while (svg[position] == ' ') {
                var equals = svg.IndexOf('=', position);
                if (equals < 0 || svg[equals + 1] != '"') return false;
                var close = svg.IndexOf('"', equals + 2);
                if (close < 0) return false;
                var name = svg.Substring(position + 1, equals - position - 1);
                // Anything else on the wrapper (a clip, a transform, a style) paints, so the element stays in the drawing.
                if (name != "id" && name != "role" && !name.StartsWith("aria-", StringComparison.Ordinal) && !name.StartsWith("data-", StringComparison.Ordinal)) return false;
                identified |= name == "data-cfx-point";
                names.Add(name); values.Add(equals + 2); values.Add(close);
                position = close + 1;
            }
            if (!identified || svg[position] != '>') return false;
            var inner = position + 1;
            if (!TryReadChildren(svg, inner, out var end, out var children)) return false;
            mark = new Mark(names.ToArray(), values.ToArray(), inner, end, children);
            return true;
        }

        // Finds the wrapper's closing tag and counts its direct children. Text or a title belongs to the wrapper itself.
        private static bool TryReadChildren(string svg, int position, out int end, out int children) {
            end = position; children = 0;
            var depth = 0;
            while (position < svg.Length) {
                if (svg[position] != '<') {
                    if (depth == 0) return false;
                    position = svg.IndexOf('<', position);
                    if (position < 0) return false;
                }
                var close = TagEnd(svg, position);
                if (close < 0) return false;
                if (svg[position + 1] == '/') {
                    if (depth == 0) { end = position; return string.CompareOrdinal(svg, position, "</g>", 0, 4) == 0; }
                    depth--;
                } else {
                    if (svg[position + 1] is '!' or '?' || string.CompareOrdinal(svg, position, "<title", 0, 6) == 0) return false;
                    if (depth == 0) children++;
                    if (svg[close - 1] != '/') depth++;
                }
                position = close + 1;
            }
            return false;
        }

        private static int TagEnd(string svg, int position) {
            var quoted = false;
            for (; position < svg.Length; position++) {
                if (svg[position] == '"') quoted = !quoted;
                else if (svg[position] == '>' && !quoted) return position;
            }
            return -1;
        }
    }
}
