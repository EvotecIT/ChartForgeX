using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ChartForgeX.Svg;

/// <summary>
/// Writes a run of parallel slanted lines with the same stroke, which is a hatch, as one path. It stays a vector, because
/// browsers print a pattern tile as a low-resolution image. Level and upright lines stay as they are: grid lines and marks are
/// few, and WebKit rasterizes a path of them slightly differently.
/// </summary>
internal static class CompactSvgLines {
    private static readonly string[] Ends = { "x1", "y1", "x2", "y2" };

    internal static void Merge(CompactSvgNode node) {
        foreach (var child in node.Elements()) Merge(child);
        if (!(node.Name is "g" or "a" or "pattern")) return;
        for (var i = 0; i < node.Children.Count; i++) {
            if (Read(node.Children[i]) is not { } first) continue;
            var lines = new List<double[]> { first };
            if (!double.TryParse(((CompactSvgNode)node.Children[i])["stroke-width"], NumberStyles.Float, CultureInfo.InvariantCulture, out var width)) continue;
            var side = 0d;
            while (i + lines.Count < node.Children.Count && Read(node.Children[i + lines.Count]) is { } next
                && IsAfter(lines[lines.Count - 1], next, width, ref side) && SamePaint((CompactSvgNode)node.Children[i], (CompactSvgNode)node.Children[i + lines.Count])) lines.Add(next);
            if (lines.Count < 2) continue;
            var data = new StringBuilder();
            for (var line = 0; line < lines.Count; line++) {
                var source = (CompactSvgNode)node.Children[i + line];
                data.Append('M').Append(source["x1"]).Append(' ').Append(source["y1"]).Append('L').Append(source["x2"]).Append(' ').Append(source["y2"]);
            }
            var path = (CompactSvgNode)node.Children[i];
            path.Become("path", path.Attributes.Where(attribute => !Ends.Contains(attribute.Key)).Append(new KeyValuePair<string, string>("d", data.ToString())).ToArray(), new List<object>());
            node.Children.RemoveRange(i + 1, lines.Count - 1);
        }
    }

    private static double[]? Read(object item) {
        // A line with a tooltip, name or role is a mark of its own, and a paint server fits each line separately.
        if (item is not CompactSvgNode line || !line.Is("line") || line.Children.Count > 0 || line["fill"] != "none"
            || line.Attributes.Any(attribute => attribute.Key is "id" or "class" or "role" or "aria-label" or "style" or "transform" or "filter" or "mask" || attribute.Value.StartsWith("url(", StringComparison.Ordinal) && attribute.Key != "clip-path")) return null;
        var values = new double[4];
        for (var i = 0; i < 4; i++)
            if (!double.TryParse(line[Ends[i]], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i])) return null;
        return values[0] == values[2] || values[1] == values[3] ? null : values;
    }

    // Parallel, drawn the same way and further along one side, so translucent strokes never meet. Coordinates are rounded to
    // thousandths.
    private static bool IsAfter(double[] a, double[] b, double width, ref double side) {
        var (dx, dy) = (a[2] - a[0], a[3] - a[1]);
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (dx * (b[2] - b[0]) + dy * (b[3] - b[1]) <= 0) return false;
        double Distance(double x, double y) => (dx * (y - a[1]) - dy * (x - a[0])) / length;
        var (start, end) = (Distance(b[0], b[1]), Distance(b[2], b[3]));
        if (Math.Abs(start - end) > .01 || Math.Abs(start) <= width + .5 || start * side < 0) return false;
        side = start;
        return true;
    }

    private static bool SamePaint(CompactSvgNode a, CompactSvgNode b) =>
        Paint(a).SequenceEqual(Paint(b));

    private static IEnumerable<KeyValuePair<string, string>> Paint(CompactSvgNode node) => node.Attributes.Where(attribute => !Ends.Contains(attribute.Key));
}
