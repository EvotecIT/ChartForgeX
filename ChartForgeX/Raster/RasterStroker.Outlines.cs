using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;

namespace ChartForgeX.Raster;

internal static partial class RasterStroker {
    internal static List<List<ChartPoint>> CreateOutline(IReadOnlyList<IReadOnlyList<ChartPoint>> paths,
        double width, RasterLineCap cap, RasterLineJoin join, double miter, IReadOnlyList<double>? pattern,
        double offset, double pixelsPerUnit, double left, double top, double right, double bottom, DashBudget? budget = null) {
        var outline = new RasterContours();
        AppendOutlines(outline, paths, width, cap, join, miter, pattern, offset, pixelsPerUnit, left, top, right, bottom, budget);
        return outline.ToLists();
    }

    /// <summary>Appends the pieces of every path, dashed or solid, that can reach the given bounds.</summary>
    internal static void AppendOutlines(RasterContours outline, IReadOnlyList<IReadOnlyList<ChartPoint>> paths,
        double width, RasterLineCap cap, RasterLineJoin join, double miter, IReadOnlyList<double>? pattern,
        double offset, double pixelsPerUnit, double left, double top, double right, double bottom, DashBudget? budget = null) {
        if (!(width > 0) || double.IsInfinity(width)) return;
        if (!(miter >= 1) || double.IsInfinity(miter)) miter = 4;
        double padding = DashPadding(width, miter);
        var dashPieces = 0;
        foreach (var path in paths) {
            if (path == null || path.Count == 0) continue;
            var previousOutlines = outline.Count;
            if (pattern == null || pattern.Count == 0) AppendOutline(path, width, cap, join, miter, pixelsPerUnit, outline);
            else if (TryAppendDenseCapOutline(path, pattern, width, cap, join, miter, offset, pixelsPerUnit,
                left-padding, top-padding, right+padding, bottom+padding, outline)) {
                budget?.Consume(outline.Count - previousOutlines);
                continue;
            }
            else foreach (var dash in Dash(path, pattern, left-padding, top-padding, right+padding, bottom+padding, offset, pixelsPerUnit, width, cap, budget)) {
                if (++dashPieces > MaximumDashPieces)
                    throw new InvalidOperationException("The visible stroke exceeds the raster dash-piece limit.");
                AppendOutline(dash, width, cap, join, miter, pixelsPerUnit, outline);
            }
        }
    }
}
