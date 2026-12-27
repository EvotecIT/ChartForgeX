using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ChartForgeX.Primitives;
using ChartForgeX.Svg;

namespace ChartForgeX.Rendering;

internal static partial class VisualSceneSvgRenderer {
    /// <summary>
    /// Writes a run as one path where markers together cover what they cover one after another. Translucent, outlined, ringed and
    /// pierced markers show their overlaps, so each is a reference to one shared marker.
    /// </summary>
    private static void WriteMarkerRun(SvgMarkupWriter writer, VisualSceneMarkerRun run, string prefix, int index, VisualSvgOptions? options,
        VisualSceneTransform? transform = null, double fluidWidth = 0) {
        var mark = run.Template[0];
        var fill = ResolvePaint(mark.Fill, mark.Paint?.Fill, options);
        // A fluid drawing moves its markers with the width but keeps their size, which one path cannot. A page can define a
        // custom property as a translucent colour, whose overlaps show.
        if (run.IsOneArea && fluidWidth <= 0 && fill.IndexOf("var(", StringComparison.Ordinal) < 0) {
            // Subpaths of one direction overlap without holes by the default nonzero rule.
            writer.StartElement("path").Attribute("d", MarkerRunData(run)).Attribute("data-cfx-role", mark.Role)
                .Attribute("fill", fill).EndEmptyElement();
            return;
        }
        var id = prefix + "-marker-" + index.ToString(CultureInfo.InvariantCulture);
        writer.StartElement("defs").EndStartElement();
        writer.StartElement("g").Attribute("id", id).EndStartElement();
        foreach (var part in run.Template) {
            if (part is VisualSceneEllipse ellipse) writer.StartElement("ellipse").Attribute("cx", ellipse.Cx).Attribute("cy", ellipse.Cy).Attribute("rx", ellipse.Rx).Attribute("ry", ellipse.Ry);
            else writer.StartElement("path").Attribute("d", PathData((VisualScenePath)part));
            Paint(writer, part, prefix, index, options: options); writer.EndEmptyElement();
        }
        writer.EndElement(); writer.EndElement();
        foreach (var center in run.Centers) {
            writer.StartElement("use");
            if (fluidWidth > 0) writer.Attribute("x", FluidPercent(center.X + transform!.Value.E, fluidWidth)).Attribute("y", center.Y + transform.Value.F);
            else writer.Attribute("x", center.X).Attribute("y", center.Y);
            writer.Attribute("href", "#" + id).EndEmptyElement();
        }
    }

    /// <summary>One closed subpath for each place a marker is drawn at. Markers at the same written place are one marker.</summary>
    private static string MarkerRunData(VisualSceneMarkerRun run) {
        var data = new StringBuilder(run.Centers.Count * 48);
        double startX, startY; string contour;
        if (run.Template[0] is VisualSceneEllipse circle) {
            string radius = N(circle.Rx), across = N(circle.Rx * 2);
            (startX, startY) = (circle.Cx - circle.Rx, circle.Cy);
            contour = "a" + radius + " " + radius + " 0 1 0 " + across + " 0a" + radius + " " + radius + " 0 1 0-" + across + " 0";
        } else {
            var commands = ((VisualScenePath)run.Template[0]).Commands;
            (startX, startY) = (commands[0].X, commands[0].Y);
            contour = RelativeContour(commands);
        }
        var drawn = new HashSet<(string, string)>();
        foreach (var center in run.Centers) {
            string x = N(center.X + startX), y = N(center.Y + startY);
            if (drawn.Add((x, y))) data.Append('M').Append(x).Append(' ').Append(y).Append(contour);
        }
        return data.ToString();
    }

    // Steps between vertices rounded where they lie, so rounding never adds up along the contour.
    private static string RelativeContour(IReadOnlyList<ChartPathCommand> commands) {
        var contour = new StringBuilder();
        double x = 0, y = 0;
        double X(double value) => Math.Round(value - commands[0].X, 3); double Y(double value) => Math.Round(value - commands[0].Y, 3);
        void Pair(double px, double py) => contour.Append(N(px - x)).Append(' ').Append(N(py - y));
        foreach (var command in commands.Skip(1)) {
            double endX = X(command.X), endY = Y(command.Y);
            if (command.Kind == ChartPathCommandKind.CubicTo) {
                contour.Append('c'); Pair(X(command.Control1X), Y(command.Control1Y)); contour.Append(' ');
                Pair(X(command.Control2X), Y(command.Control2Y)); contour.Append(' ');
            } else contour.Append('l');
            Pair(endX, endY);
            (x, y) = (endX, endY);
        }
        return contour.Append('z').ToString();
    }

    private static ChartRect? MarkerRunBounds(VisualSceneMarkerRun run) {
        if (run.Centers.Count == 0) return null;
        double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
        foreach (var center in run.Centers) {
            left = Math.Min(left, center.X); right = Math.Max(right, center.X); top = Math.Min(top, center.Y); bottom = Math.Max(bottom, center.Y);
        }
        double before = 0, above = 0, after = 0, below = 0;
        foreach (var mark in run.Template) {
            if (!InkBounds(mark, null, out var ink) || ink is not { } bounds) return null;
            before = Math.Min(before, bounds.Left); after = Math.Max(after, bounds.Right); above = Math.Min(above, bounds.Top); below = Math.Max(below, bounds.Bottom);
        }
        return new ChartRect(left + before, top + above, right - left + after - before, bottom - top + below - above);
    }

    private static void MarkerRunIdentity(BinaryWriter writer, VisualSceneMarkerRun run) {
        writer.Write(run.Template.Count);
        foreach (var mark in run.Template) {
            Text(writer, mark.Role); Color(writer, mark.Fill); Color(writer, mark.Stroke); writer.Write(mark.StrokeWidth); PaintIdentity(writer, mark.Paint);
            WriteOpacityIdentity(writer, mark.Opacity);
            if (mark is VisualSceneEllipse ellipse) { writer.Write(ellipse.Cx); writer.Write(ellipse.Cy); writer.Write(ellipse.Rx); writer.Write(ellipse.Ry); }
            else WritePathIdentity(writer, (VisualScenePath)mark);
        }
        writer.Write(run.IsOneArea); writer.Write(run.Centers.Count);
        foreach (var center in run.Centers) { writer.Write(center.X); writer.Write(center.Y); }
    }
}
