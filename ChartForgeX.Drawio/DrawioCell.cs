using System;
using System.Collections.Generic;

namespace ChartForgeX.Drawio;

internal sealed class DrawioCell
{
    internal DrawioCell(string id)
    {
        Id = id;
    }

    internal string Id { get; }
    internal string? ParentId { get; set; }
    internal string? SourceId { get; set; }
    internal string? TargetId { get; set; }
    internal string? Label { get; set; }
    internal string? Style { get; set; }
    internal bool IsVertex { get; set; }
    internal bool IsEdge { get; set; }
    internal bool IsVisible { get; set; } = true;
    internal bool IsCollapsed { get; set; }
    internal DrawioGeometry? Geometry { get; set; }
}

internal sealed class DrawioGeometry
{
    internal double X { get; set; }
    internal double Y { get; set; }
    internal double Width { get; set; }
    internal double Height { get; set; }
    internal bool Relative { get; set; }
    internal DrawioPoint? Offset { get; set; }
    internal DrawioPoint? SourcePoint { get; set; }
    internal DrawioPoint? TargetPoint { get; set; }
    internal IReadOnlyList<DrawioPoint> Points { get; set; } = Array.Empty<DrawioPoint>();
}

internal readonly struct DrawioPoint
{
    internal DrawioPoint(double x, double y)
    {
        X = x;
        Y = y;
    }

    internal double X { get; }
    internal double Y { get; }
}
