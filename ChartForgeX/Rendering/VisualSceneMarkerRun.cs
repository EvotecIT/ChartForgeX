using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

/// <summary>
/// Consecutive markers that look the same and say nothing of their own, painted one after another in the order of their centres.
/// Only scenes that are exported as a drawing and then dropped hold runs, so nothing looks for the points behind them.
/// </summary>
internal sealed class VisualSceneMarkerRun : VisualSceneNode {
    /// <param name="template">One marker's marks in painting order, drawn around the origin.</param>
    /// <param name="centers">Where the marker is drawn. The run keeps this list, so nothing may change it afterwards.</param>
    /// <param name="simpleContour">Whether the marker is one contour without holes or crossings.</param>
    internal VisualSceneMarkerRun(IReadOnlyList<VisualSceneMark> template, IReadOnlyList<ChartPoint> centers, bool simpleContour) : base(template[0].Role, null) {
        Template = Array.AsReadOnly(template.ToArray()); Centers = centers;
        // Opaque markers of one paint without an outline cover the same area together as one after another.
        IsOneArea = simpleContour && Template.Count == 1 && Template[0] is { Opacity: 1, Fill: { A: 255 } } mark && (!mark.Stroke.HasValue || mark.StrokeWidth <= 0)
            && (mark is VisualScenePath || mark is VisualSceneEllipse ellipse && ellipse.Rx == ellipse.Ry);
    }
    internal IReadOnlyList<VisualSceneMark> Template { get; }
    internal IReadOnlyList<ChartPoint> Centers { get; }
    /// <summary>Whether the run looks the same drawn as one shape.</summary>
    internal bool IsOneArea { get; }

    /// <summary>Whether a run can repeat this mark.</summary>
    internal static bool Supports(VisualSceneNode node) => node is VisualSceneEllipse or VisualScenePath;

    /// <summary>A mark of the template at one of the centres.</summary>
    internal static VisualSceneMark At(VisualSceneMark mark, ChartPoint center) {
        if (mark is VisualSceneEllipse ellipse) return new VisualSceneEllipse(center.X + ellipse.Cx, center.Y + ellipse.Cy, ellipse.Rx, ellipse.Ry,
            ellipse.Fill, ellipse.Stroke, ellipse.StrokeWidth, ellipse.Role, ellipse.Id, ellipse.Paint, ellipse.Opacity);
        if (mark is not VisualScenePath path) throw new NotSupportedException("A marker run repeats ellipses and paths.");
        return new VisualScenePath(new ChartPath(path.Commands.Select(command => command.Kind switch {
            ChartPathCommandKind.MoveTo => ChartPathCommand.MoveTo(center.X + command.X, center.Y + command.Y),
            ChartPathCommandKind.LineTo => ChartPathCommand.LineTo(center.X + command.X, center.Y + command.Y),
            _ => ChartPathCommand.CubicTo(center.X + command.Control1X, center.Y + command.Control1Y,
                center.X + command.Control2X, center.Y + command.Control2Y, center.X + command.X, center.Y + command.Y)
        }).ToArray()), path.Close, path.Fill, path.Stroke, path.StrokeWidth, path.Role, path.Id, path.Dash?.ToArray(), path.Cap, path.Join, path.Paint, path.DashOffset, path.Opacity);
    }
}
