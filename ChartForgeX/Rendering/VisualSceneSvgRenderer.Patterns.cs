using System;
using System.Collections.Generic;
using System.Globalization;
using ChartForgeX.Core;
using ChartForgeX.Svg;

namespace ChartForgeX.Rendering;

internal static partial class VisualSceneSvgRenderer {
    private const string PatternKind = "data-cfx-pattern-kind", PatternSpacing = "data-cfx-pattern-spacing";

    // The same native brush and clip as raster export, with a stable tile instead of a width-dependent line count.
    // Equal tiles (same pattern, spacing and brush paint) are written once and shared by every clip that uses them.
    private static bool WritePatternTile(SvgMarkupWriter writer, VisualScene scene, VisualSceneGroup group, string prefix, ref int index, VisualSvgOptions? options, PatternTileCache tiles, bool outlined) {
        if (group.PathClip == null || !group.Metadata.TryGetValue(PatternKind, out var kind)
            || !Enum.TryParse<ChartFillPattern>(kind, out var pattern) || index + 1 >= scene.Nodes.Count
            || !(scene.Nodes[index + 1] is VisualSceneLine brush)) return false;
        var spacing = Math.Max(4, double.Parse(group.Metadata[PatternSpacing], CultureInfo.InvariantCulture));
        var lines = tiles.Scratch();
        foreach (var line in ChartPatternLineGeometry.BuildUserSpace(pattern, -spacing, -spacing, spacing * 3, spacing * 3, 0, spacing, 0)) {
            lines.StartElement("line").Attribute("x1", line.X1).Attribute("y1", line.Y1).Attribute("x2", line.X2).Attribute("y2", line.Y2);
            Paint(lines, brush, prefix, index + 1, options: options); lines.EndEmptyElement();
        }
        var content = lines.Build();
        var key = tiles.Spacing(spacing) + "|" + content;
        if (!tiles.Ids.TryGetValue(key, out var id)) {
            id = prefix + "-pattern-tile-" + index.ToString(CultureInfo.InvariantCulture);
            tiles.Ids.Add(key, id);
            writer.StartElement("defs").EndStartElement();
            writer.StartElement("pattern").Attribute("id", id).Attribute("patternUnits", "userSpaceOnUse")
                .Attribute("width", spacing).Attribute("height", spacing).EndStartElement();
            writer.Raw(content);
            writer.EndElement(); writer.EndElement();
        }
        // Heatmap and calendar cells are rounded rectangles: as a rect the tile's outline takes a fifth of the path's text,
        // and the rect fills exactly the area the group would clip to, so the group carries no clip.
        if (RoundedRectangle(group.PathClip) is { } cell) {
            writer.StartElement("rect").Attribute("x", cell.Bounds.X).Attribute("y", cell.Bounds.Y).Attribute("width", cell.Bounds.Width).Attribute("height", cell.Bounds.Height);
            if (cell.Radius > 0) writer.Attribute("rx", cell.Radius);
        } else if (outlined) writer.StartElement("use").Attribute("href", "#" + OutlineId(prefix, index));
        else writer.StartElement("path").Attribute("d", PathData(group.PathClip));
        writer.Attribute("fill", "url(#" + id + ")").Attribute("stroke", "none").EndEmptyElement();
        while (index + 1 < scene.Nodes.Count && scene.Nodes[index + 1] is VisualSceneLine) index++;
        return true;
    }

    /// <summary>The rounded rectangle a pattern tile group at <paramref name="index"/> fills, when the tile is drawn as one.</summary>
    private static (ChartRect Bounds, double Radius)? TiledCell(VisualScene scene, int index, VisualSvgOptions? options) =>
        IsPatternTile(scene, index, options) ? RoundedRectangle(((VisualSceneGroup)scene.Nodes[index]).PathClip!) : null;

    private static bool IsPatternTile(VisualScene scene, int index, VisualSvgOptions? options) =>
        options?.PatternTiles == true && scene.Nodes[index] is VisualSceneGroup { PathClip: not null } group
            && group.Metadata.TryGetValue(PatternKind, out var kind) && Enum.TryParse<ChartFillPattern>(kind, out _)
            && index + 1 < scene.Nodes.Count && scene.Nodes[index + 1] is VisualSceneLine;

    // The bounds and corner radius of a closed outline that ChartPathBuilder.RoundedRectangle drew with one radius, or null
    // for any other outline. The rect draws the corners as arcs, which the outline's cubic curves approximate to 0.03%.
    private static (ChartRect Bounds, double Radius)? RoundedRectangle(VisualScenePath path) {
        var c = path.Commands;
        if (!path.Close || c.Count is not (4 or 9) || c[0].Kind != ChartPathCommandKind.MoveTo) return null;
        static bool Same(double a, double b) => Math.Abs(a - b) <= 1e-9 * Math.Max(1, Math.Abs(a));
        if (c.Count == 4) {
            if (c[1].Kind != ChartPathCommandKind.LineTo || c[2].Kind != ChartPathCommandKind.LineTo || c[3].Kind != ChartPathCommandKind.LineTo) return null;
            double left = c[0].X, top = c[0].Y, right = c[1].X, bottom = c[2].Y;
            if (!Same(c[1].Y, top) || !Same(c[2].X, right) || !Same(c[3].X, left) || !Same(c[3].Y, bottom) || right <= left || bottom <= top) return null;
            return (new ChartRect(left, top, right - left, bottom - top), 0);
        }
        for (var i = 1; i < 9; i++) if (c[i].Kind != (i % 2 == 1 ? ChartPathCommandKind.LineTo : ChartPathCommandKind.CubicTo)) return null;
        // M(left + r, top) … C(…, right, top + r) … C(…, right - r, bottom) … L(left, top + r) …
        double x = c[7].X, y = c[0].Y, r = c[2].Y - y, rightEdge = c[2].X, bottomEdge = c[4].Y;
        if (r <= 0 || rightEdge <= x || bottomEdge <= y) return null;
        var expected = ChartPathBuilder.RoundedRectangle(new ChartRect(x, y, rightEdge - x, bottomEdge - y), r).Commands;
        if (expected.Count != 9) return null;
        for (var i = 0; i < 9; i++) {
            var a = c[i]; var b = expected[i];
            if (a.Kind != b.Kind || !Same(a.X, b.X) || !Same(a.Y, b.Y) || !Same(a.Control1X, b.Control1X) || !Same(a.Control1Y, b.Control1Y)
                || !Same(a.Control2X, b.Control2X) || !Same(a.Control2Y, b.Control2Y)) return null;
        }
        return (new ChartRect(x, y, rightEdge - x, bottomEdge - y), r);
    }

    // One scratch writer renders each tile's lines; the rendered lines are the identity of the tile.
    private sealed class PatternTileCache {
        private readonly System.Text.StringBuilder _buffer = new(256);
        private readonly SvgMarkupWriter _writer;
        private readonly bool _parsedForm;
        internal PatternTileCache(bool parsedForm) {
            _parsedForm = parsedForm;
            _writer = new SvgMarkupWriter(_buffer) { WritesParsedForm = parsedForm };
        }
        // A responsive drawing shares the tiles that are written alike.
        internal string Spacing(double value) => _parsedForm ? N(value) : value.ToString("R", CultureInfo.InvariantCulture);
        internal Dictionary<string, string> Ids { get; } = new(StringComparer.Ordinal);
        internal SvgMarkupWriter Scratch() { _buffer.Clear(); return _writer; }
    }
}
