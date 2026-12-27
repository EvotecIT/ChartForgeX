using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;
using ChartForgeX.Typography;

namespace ChartForgeX.Rendering;

internal static partial class VisualSceneSvgRenderer {
    /// <summary>
    /// The rectangle clips of a static drawing that cut nothing: everything in them, strokes and text included, lies inside.
    /// A clip around a level or upright line that cuts only its round caps is a butt cap. The PNG renderer keeps every clip.
    /// </summary>
    private sealed class InertClipPlan {
        internal HashSet<int> Groups { get; } = new();
        internal HashSet<int> ButtLines { get; } = new();
    }

    private static InertClipPlan? PlanInertClips(VisualScene scene, VisualSvgOptions? options, bool fittedText, bool fittedLegend) {
        // Effects paint before a clip cuts and reach past their marks.
        if (scene.HasSurfaceEffects || scene.HasRetainedEffects || scene.HasProceduralSources) return null;
        // The page sets the text font or size, so prepared text bounds say nothing about what the browser draws.
        if (options?.PageOwnsFonts == true) return null;
        var plan = new InertClipPlan();
        var frames = new Stack<Frame>();
        frames.Push(new Frame(-1));
        for (var i = 0; i < scene.Nodes.Count; i++) {
            var node = scene.Nodes[i];
            if (node is VisualSceneGroup) { frames.Push(new Frame(i)); continue; }
            if (node is VisualSceneEndGroup) {
                if (frames.Count == 1) return null;
                var frame = frames.Pop();
                var group = (VisualSceneGroup)scene.Nodes[frame.Index];
                if (!Close(scene, frame, group, options, plan, out var painted)) frames.Peek().Unknown = true;
                else if (painted.HasValue) frames.Peek().Add(painted.Value);
                continue;
            }
            var fittedRight = node is VisualSceneText ? FittedTextRight(scene, i, fittedText, fittedLegend) : null;
            if (!InkBounds(node, fittedRight, out var bounds, options?.HasSharedFont == true)) frames.Peek().Unknown = true;
            else if (bounds.HasValue) frames.Peek().Add(bounds.Value, i);
        }
        return plan.Groups.Count == 0 ? null : plan;
    }

    // What a closed group paints as its parent sees it: false when that is not known, null bounds when nothing.
    private static bool Close(VisualScene scene, Frame frame, VisualSceneGroup group, VisualSvgOptions? options, InertClipPlan plan, out ChartRect? painted) {
        painted = null;
        if (group.ImageResource != null) return false;
        ChartRect? limit = null;
        if (group.Clip is { } clip && group.PathClip == null) {
            if (!frame.Unknown && (frame.Bounds == null || Contains(clip, frame.Bounds.Value))) plan.Groups.Add(frame.Index);
            else if (!frame.Unknown && frame.Count == 1 && frame.Last >= 0 && scene.Nodes[frame.Last] is VisualSceneLine line && CutsOnlyCaps(clip, line)) {
                plan.Groups.Add(frame.Index); plan.ButtLines.Add(frame.Last);
            }
            limit = clip;
        } else if (group.PathClip != null) {
            if (!InkBounds(group.PathClip, null, out limit)) return false;
            if (limit == null) return true;
        }
        if (frame.Unknown && limit == null) return false;
        // A pattern tile fills the outline that clips it.
        var inside = frame.Unknown || group.PathClip != null && TiledCell(scene, frame.Index, options) != null ? limit : frame.Bounds;
        painted = inside is { } bounds && limit is { } cut ? Intersect(cut, bounds) : inside;
        if (painted is { } local) painted = Transform(local, group);
        return true;
    }

    // Rotation about a point, then translation, as the group's transform writes them.
    private static ChartRect Transform(ChartRect rect, VisualSceneGroup group) {
        if (group.Translation is { } offset) rect = new ChartRect(rect.X + offset.X, rect.Y + offset.Y, rect.Width, rect.Height);
        if (group.Rotation is not { } rotation || rotation.Degrees % 360 == 0) return rect;
        var radians = rotation.Degrees * Math.PI / 180;
        var (cos, sin) = (Math.Cos(radians), Math.Sin(radians));
        double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
        foreach (var (x, y) in new[] { (rect.Left, rect.Top), (rect.Right, rect.Top), (rect.Left, rect.Bottom), (rect.Right, rect.Bottom) }) {
            var (dx, dy) = (x - rotation.X, y - rotation.Y);
            var (rx, ry) = (rotation.X + dx * cos - dy * sin, rotation.Y + dx * sin + dy * cos);
            left = Math.Min(left, rx); right = Math.Max(right, rx); top = Math.Min(top, ry); bottom = Math.Max(bottom, ry);
        }
        return new ChartRect(left, top, right - left, bottom - top);
    }

    // A level or upright line whose clip ends where the line ends and holds its full width.
    private static bool CutsOnlyCaps(ChartRect clip, VisualSceneLine line) {
        if (line.Dash != null || !HasStroke(line)) return false;
        var half = line.StrokeWidth / 2;
        if (line.Start.Y == line.End.Y)
            return Near(Math.Min(line.Start.X, line.End.X), clip.Left) && Near(Math.Max(line.Start.X, line.End.X), clip.Right)
                && line.Start.Y - half >= clip.Top - Tolerance && line.Start.Y + half <= clip.Bottom + Tolerance;
        if (line.Start.X == line.End.X)
            return Near(Math.Min(line.Start.Y, line.End.Y), clip.Top) && Near(Math.Max(line.Start.Y, line.End.Y), clip.Bottom)
                && line.Start.X - half >= clip.Left - Tolerance && line.Start.X + half <= clip.Right + Tolerance;
        return false;
    }

    // Where a node can put ink: false when that is not known, null bounds when nowhere.
    private static bool InkBounds(VisualSceneNode node, double? fittedRight, out ChartRect? ink, bool hostFont = false) {
        ink = null;
        switch (node) {
            case VisualSceneRectangle rect:
                ink = Inflate(rect.Bounds, Half(rect)); return true;
            case VisualSceneEllipse ellipse:
                ink = Inflate(new ChartRect(ellipse.Cx - ellipse.Rx, ellipse.Cy - ellipse.Ry, ellipse.Rx * 2, ellipse.Ry * 2), Half(ellipse)); return true;
            case VisualSceneLine line:
                // The drawing's caps are round, so a stroke reaches half its width past the ends in every direction.
                ink = Inflate(Span(line.Start.X, line.Start.Y, line.End.X, line.End.Y), Half(line)); return true;
            case VisualScenePath path:
                if (path.Commands.Count == 0) return true;
                double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
                foreach (var command in path.Commands) {
                    Extend(command.X, command.Y);
                    // A curve stays within its control points.
                    if (command.Kind == ChartPathCommandKind.CubicTo) { Extend(command.Control1X, command.Control1Y); Extend(command.Control2X, command.Control2Y); }
                }
                var reach = Half(path);
                if (path.Join == VisualStrokeJoin.Miter) reach *= 4; // the default miter limit
                else if (path.Cap == VisualStrokeCap.Square) reach *= Math.Sqrt(2);
                ink = Inflate(new ChartRect(left, top, right - left, bottom - top), reach);
                return true;

                void Extend(double x, double y) {
                    left = Math.Min(left, x); right = Math.Max(right, x); top = Math.Min(top, y); bottom = Math.Max(bottom, y);
                }
            case VisualSceneMarkerRun markers:
                ink = MarkerRunBounds(markers); return ink.HasValue;
            case VisualSceneSlice slice:
                ink = Inflate(new ChartRect(slice.Cx - slice.Outer, slice.Cy - slice.Outer, slice.Outer * 2, slice.Outer * 2), Half(slice)); return true;
            case VisualSceneImage image:
                ink = image.Bounds; return true;
            case VisualSceneText text:
                ink = TextBounds(text, fittedRight, hostFont); return ink.HasValue;
            default:
                return false;
        }
    }

    // Text is measured in the drawing's font. Another font may run wider, to the right, unless the text is fitted to its length.
    // A host page may name any text font: the widest common ones set a label up to 1.4 times as wide. Height needs no room: a clip
    // that is a line's own box would cut a taller font's accents, where dropping it lets them show.
    private const double HostFontSlack = 1.5;

    private static ChartRect? TextBounds(VisualSceneText node, double? fittedRight, bool hostFont) {
        var prepared = node.Text;
        if (prepared.NativeGlyphInk || prepared.Lines.Count == 0) return null;
        var font = prepared.Face.Font;
        // The face's ascent and descent hold most glyphs; the line height may add leading below them.
        var faceHeight = font is { } face ? face.LineHeight(prepared.Size) : prepared.Size * 0.3 + prepared.Ascent;
        double left = double.MaxValue, right = double.MinValue, above = 0, below = 0;
        foreach (var line in prepared.Lines) {
            var start = node.LineLeft(line);
            var growth = line.Width > 0 && ReachesPast(start, line.Width, fittedRight) ? 0 : line.Width * ((hostFont ? HostFontSlack : FittedTextSlack) - 1);
            // A glyph may paint past its advance, such as a J that hangs left of its origin or an accent above the ascent.
            var ink = font?.MeasureGlyphInk(line.Glyphs, prepared.Size, prepared.Face.SynthesizeItalic);
            var (before, after) = ink is { } box ? (Math.Max(0, -box.X), Math.Max(0, box.Right - line.Width)) : (0d, 0d);
            if (ink is { } run) { above = Math.Max(above, -run.Y); below = Math.Max(below, run.Bottom - faceHeight); }
            // Every line is written from its left edge, so a wider font runs to the right whatever the alignment.
            left = Math.Min(left, start - before); right = Math.Max(right, start + line.Width + Math.Max(growth, after));
        }
        var lineHeight = prepared.Metrics.LineHeight;
        var top = node.Baseline - prepared.Ascent - above;
        var bottom = node.Baseline + (prepared.Lines.Count - 1) * lineHeight + faceHeight - prepared.Ascent + below;
        var halo = node.Stroke.HasValue && node.StrokeWidth > 0 ? node.StrokeWidth / 2 : 0;
        return Inflate(new ChartRect(left, top, right - left, bottom - top), halo);
    }

    private static bool Near(double a, double b) => Math.Abs(a - b) <= Tolerance;

    private static bool HasStroke(VisualSceneMark mark) => mark.StrokeWidth > 0 && (mark.Stroke.HasValue || mark.Paint?.Stroke != null);

    private static double Half(VisualSceneMark mark) => HasStroke(mark) ? mark.StrokeWidth / 2 : 0;

    private static ChartRect Span(double x1, double y1, double x2, double y2) =>
        new(Math.Min(x1, x2), Math.Min(y1, y2), Math.Abs(x2 - x1), Math.Abs(y2 - y1));

    private static ChartRect Inflate(ChartRect rect, double by) =>
        by <= 0 ? rect : new ChartRect(rect.X - by, rect.Y - by, rect.Width + by * 2, rect.Height + by * 2);

    // Within a thousandth of a pixel, which no rasterizer resolves, so arithmetic noise doesn't keep a clip.
    private static bool Contains(ChartRect clip, ChartRect ink) =>
        ink.Left >= clip.Left - Tolerance && ink.Top >= clip.Top - Tolerance && ink.Right <= clip.Right + Tolerance && ink.Bottom <= clip.Bottom + Tolerance;

    private const double Tolerance = 0.001;

    private static ChartRect? Intersect(ChartRect a, ChartRect b) {
        var left = Math.Max(a.Left, b.Left); var top = Math.Max(a.Top, b.Top);
        var right = Math.Min(a.Right, b.Right); var bottom = Math.Min(a.Bottom, b.Bottom);
        return right < left || bottom < top ? null : new ChartRect(left, top, right - left, bottom - top);
    }

    private sealed class Frame {
        internal Frame(int index) => Index = index;
        internal int Index { get; }
        internal bool Unknown { get; set; }
        internal ChartRect? Bounds { get; private set; }
        internal int Count { get; private set; }
        internal int Last { get; private set; } = -1;

        internal void Add(ChartRect bounds, int node = -1) {
            Bounds = Bounds is { } current ? Union(current, bounds) : bounds;
            Count++; Last = node;
        }

        private static ChartRect Union(ChartRect a, ChartRect b) {
            var left = Math.Min(a.Left, b.Left); var top = Math.Min(a.Top, b.Top);
            return new ChartRect(left, top, Math.Max(a.Right, b.Right) - left, Math.Max(a.Bottom, b.Bottom) - top);
        }
    }
}
