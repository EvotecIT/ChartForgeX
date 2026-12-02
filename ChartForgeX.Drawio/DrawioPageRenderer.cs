using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using ChartForgeX.Topology;

namespace ChartForgeX.Drawio;

/// <summary>Projects the visible draw.io cell tree to the existing authored topology preparation path.</summary>
internal sealed partial class DrawioPageRenderer {
    private const int Padding = 12;
    private const int MaximumOutputDimension = 4096;
    private const int MaximumCaptionLength = 8192;
    private const int MaximumPageCaptionCharacters = 1_000_000;
    private const int MaximumPageWaypoints = 65_536;
    private const int MaximumRenderNesting = 128;
    private const double MaximumResolvedCoordinate = 100_000_000;
    private readonly DrawioPage _page;
    private readonly TopologyChart _chart;
    private readonly ILookup<string, DrawioCell> _children;
    private readonly List<DrawioDiagnostic> _diagnostics;
    private readonly List<string> _noWrapLabels = new();
    private bool _hasWrappedLabels;
    private readonly Dictionary<string, PlacedVertex> _vertices = new(StringComparer.Ordinal);
    private readonly List<PlacedEdge> _edges = new();
    private readonly List<(PlacedEdge Source, TopologyEdge Edge, IReadOnlyList<ChartPoint> Route)> _mappedEdges = new();
    private double _left = double.PositiveInfinity, _top = double.PositiveInfinity;
    private double _right = double.NegativeInfinity, _bottom = double.NegativeInfinity;
    private int _order;
    private int _captionCharacters;
    private int _waypointCount;

    private DrawioPageRenderer(DrawioPage page, DrawioRenderOptions? options) {
        _page = page;
        _stencilLibraries = CaptureStencilLibraries(options);
        _children = page.Cells.Where(cell => cell.ParentId != null).ToLookup(cell => cell.ParentId!, StringComparer.Ordinal);
        _diagnostics = new List<DrawioDiagnostic>(page.ImportDiagnostics);
        _chart = new TopologyChart {
            Id = page.Id, Title = page.Name, LayoutMode = TopologyLayoutMode.Manual,
            PreserveManualGeometry = true, ThemeMode = ThemeMode.Light, Theme = CreateTheme()
        };
        _chart.Accessibility.Name = page.Name;
    }

    internal static DrawioPageRenderResult Render(DrawioPage page, DrawioRenderOptions? options) =>
        new DrawioPageRenderer(page, options).Render(options?.RequireLossless == true);

    private DrawioPageRenderResult Render(bool requireLossless) {
        foreach (var layer in _children[_page.RootId]) {
            if (layer.IsVertex || layer.IsEdge) {
                Place(layer, null, null, null);
                continue;
            }
            if (!layer.IsVisible) {
                Report("HiddenLayer", "A hidden draw.io layer was excluded from the visible diagram.", layer.Id, DrawioDiagnosticSeverity.Information);
                continue;
            }
            foreach (var cell in _children[layer.Id]) Place(cell, null, null, layer);
        }

        foreach (var edge in _edges) AddEdge(edge);
        ReportStacking();
        var summary = FormattableString.Invariant(
            $"Draw.io diagram with {_chart.Nodes.Count} shapes, {_chart.Groups.Count} groups and {_chart.Edges.Count} connectors.");
        _chart.Accessibility.Description = _page.Name.Length + summary.Length + 2 <= 65_536
            ? _page.Name + ". " + summary : _page.Name;

        if (_hasWrappedLabels) {
            foreach (var id in _noWrapLabels) {
                Report("WrapApproximated", "This unwrapped caption shares a page with wrapped captions and may wrap in the native rendering.", id);
            }
        }

        var nativeOptions = new TopologyRenderOptions {
            IncludeTitle = false, IncludeLegend = false, IncludeStatusBadges = false,
            IncludeTooltips = false, IncludeCss = false, WrapNodeLabels = _hasWrappedLabels, MaxNodeLabelLines = 6
        };
        var width = Math.Max(2 * Padding + 1, _right + Padding + Math.Max(0, Padding - _left));
        var height = Math.Max(2 * Padding + 1, _bottom + Padding + Math.Max(0, Padding - _top));
        nativeOptions.FitContentToViewport = width > MaximumOutputDimension || height > MaximumOutputDimension;
        if (nativeOptions.FitContentToViewport) {
            // Once fitting is needed, size the output from visible extents. A large
            // source origin must not make a small, otherwise ordinary drawing unreadable.
            width = Math.Max(2 * Padding + 1, _right - _left + 2 * Padding);
            height = Math.Max(2 * Padding + 1, _bottom - _top + 2 * Padding);
        }
        double scale = OutputScale(width, height);
        _chart.Viewport = new TopologyViewport(Math.Max(2 * Padding + 1, Math.Ceiling(width * scale)),
            Math.Max(2 * Padding + 1, Math.Ceiling(height * scale)), Padding);

        var topology = _chart.Prepare(nativeOptions);
        if (topology.Width > MaximumOutputDimension || topology.Height > MaximumOutputDimension) {
            // Extra native ink such as a caption can extend the measured viewport beyond its model bounds.
            scale = OutputScale(topology.Width, topology.Height);
            _chart.Viewport = new TopologyViewport(Math.Max(2 * Padding + 1, Math.Ceiling(topology.Width * scale)),
                Math.Max(2 * Padding + 1, Math.Ceiling(topology.Height * scale)), Padding);
            nativeOptions.FitContentToViewport = true;
            topology = _chart.Prepare(nativeOptions);
        }
        if (!(topology.Width > 0) || topology.Width > MaximumOutputDimension
            || !(topology.Height > 0) || topology.Height > MaximumOutputDimension)
            throw RenderLimit("The projected draw.io page exceeds the static output size limit.");
        if (nativeOptions.FitContentToViewport) Report("OutputFitted", "The page was uniformly fitted to the static output size limit.",
            severity: DrawioDiagnosticSeverity.Information);

        var artifact = topology.ToArtifact();
        artifact.Metadata["drawio.pageId"] = _page.Id;
        artifact.Metadata["drawio.pageName"] = _page.Name;
        if (artifact.Model is PreparedVisual scene && scene.Diagnostics.Any(diagnostic =>
            diagnostic.Code is "topology.shape-content-overflow" or "topology.label-height" or
                "topology.label-truncated" or "topology.label-lines" or "text.inline-truncated")) {
            Report("CaptionOverflow", "One or more captions did not fit their authored bounds. Their complete labels remain in the diagram semantics.");
        }
        var result = new DrawioPageRenderResult(topology, artifact, _diagnostics.ToArray(), _page.SourceXml);
        if (requireLossless) result.ThrowIfLoss();
        return result;
    }

    private static double OutputScale(double width, double height) =>
        Math.Min(1d, MaximumOutputDimension / Math.Max(width, height));

    private VisualTheme CreateTheme() {
        var builder = new VisualThemeBuilder { BarRadius = 0 };
        builder.Light.Background = ChartColor.White;
        if (_page.Background == "none") builder.Light.Background = ChartColor.Transparent;
        else if (!string.IsNullOrEmpty(_page.Background)) {
            if (ChartColor.TryParse(_page.Background, out var background)) builder.Light.Background = background;
            else Report("UnsupportedFeature", "The authored page background could not be preserved.");
        }
        return builder.Build();
    }

    private void Place(DrawioCell cell, ChartRect? parentBounds, string? parentGroup, DrawioCell? layer, int depth = 0) {
        if (!cell.IsVisible) return;
        if (depth >= MaximumRenderNesting)
            throw RenderLimit("The draw.io page exceeds the topology rendering nesting limit.", cell.Id);
        var order = _order++;
        if (cell.IsEdge) {
            _edges.Add(new PlacedEdge(cell, new ChartPoint(parentBounds?.X ?? 0, parentBounds?.Y ?? 0), layer, order));
            return;
        }
        if (!cell.IsVertex || cell.Geometry is not { Width: > 0, Height: > 0 } geometry) {
            Report("UnsupportedFeature", "A visible cell without usable vertex or connector geometry was omitted.", cell.Id);
            return;
        }
        if (geometry.Relative && !parentBounds.HasValue) {
            Report("UnsupportedFeature", "A relative vertex without a parent shape was omitted.", cell.Id);
            return;
        }

        var style = Style(cell);
        double x = geometry.X, y = geometry.Y;
        if (geometry.Relative && parentBounds is { } relativeTo) {
            x = x * relativeTo.Width + (geometry.Offset?.X ?? 0);
            y = y * relativeTo.Height + (geometry.Offset?.Y ?? 0);
        } else if (geometry.Offset is { } offset && (offset.X != 0 || offset.Y != 0)) {
            Report("UnsupportedFeature", "A vertex caption offset could not be preserved.", cell.Id);
        }
        x += parentBounds?.X ?? 0;
        y += parentBounds?.Y ?? 0;
        var bounds = new ChartRect(x, y, geometry.Width, geometry.Height);
        if (Math.Abs(bounds.Left) > MaximumResolvedCoordinate || Math.Abs(bounds.Right) > MaximumResolvedCoordinate
            || Math.Abs(bounds.Top) > MaximumResolvedCoordinate || Math.Abs(bounds.Bottom) > MaximumResolvedCoordinate)
            throw RenderLimit("The resolved draw.io vertex lies outside the supported coordinate range.", cell.Id);
        Include(bounds.Left, bounds.Top);
        Include(bounds.Right, bounds.Bottom);
        var isGroup = style.Peek("shape") == "group" || _children[cell.Id].Any();
        var vertex = new PlacedVertex(cell.Id, bounds, order, depth, isGroup);
        _vertices.Add(cell.Id, vertex);

        if (isGroup) {
            AddGroup(vertex, cell, style, parentGroup, layer);
            if (cell.IsCollapsed && _children[cell.Id].Any())
                Report("UnsupportedFeature", "A collapsed container uses its saved shell and excludes its children.", cell.Id);
            else foreach (var child in _children[cell.Id]) Place(child, bounds, cell.Id, layer, depth + 1);
        } else AddNode(vertex, cell, style, parentGroup, layer);
        style.ReportUnused();
    }

    private DrawioStyle Style(DrawioCell cell) {
        var source = cell.Style;
        if (source?.Length > 65_536) {
            Report("UnsupportedStyle", "The cell style was omitted because it exceeds the style length limit.", cell.Id);
            source = null;
        }
        return new DrawioStyle(source, (code, message) => Report(code, message, cell.Id));
    }

    private DrawioImportException RenderLimit(string message, string? cell = null) =>
        new(new DrawioDiagnostic("RenderLimitExceeded", message, DrawioDiagnosticSeverity.Error, _page.Id, cell));

    private void Report(string code, string message, string? cell = null,
        DrawioDiagnosticSeverity severity = DrawioDiagnosticSeverity.Warning) =>
        _diagnostics.Add(new DrawioDiagnostic(code, message, severity, _page.Id, cell));

    private void Include(double x, double y) {
        _left = Math.Min(_left, x);
        _right = Math.Max(_right, x);
        _top = Math.Min(_top, y);
        _bottom = Math.Max(_bottom, y);
    }

    private static void PreserveSource(Dictionary<string, string> metadata, DrawioCell? layer, int order) {
        metadata["drawio.paintOrder"] = order.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (layer == null) return;
        metadata["drawio.layerId"] = layer.Id;
        if (!string.IsNullOrEmpty(layer.Label)) metadata["drawio.layerName"] = layer.Label!;
    }

    private sealed class PlacedVertex {
        internal PlacedVertex(string id, ChartRect bounds, int order, int depth, bool isGroup) {
            Id = id; Bounds = bounds; Order = order; Depth = depth; IsGroup = isGroup;
        }

        internal string Id { get; }
        internal ChartRect Bounds { get; }
        internal int Order { get; }
        internal int Depth { get; }
        internal bool IsGroup { get; }
        internal bool HasVisibleInk { get; set; }
        internal bool HasStencilSurface { get; set; }
        internal ChartRect? StencilInkBounds { get; set; }
        internal ChartRect StackingBounds => StencilInkBounds ?? Bounds;
        internal ChartPoint Center => new(Bounds.X + Bounds.Width / 2, Bounds.Y + Bounds.Height / 2);
    }

    private readonly struct PlacedEdge {
        internal PlacedEdge(DrawioCell cell, ChartPoint origin, DrawioCell? layer, int order) {
            Cell = cell; Origin = origin; Layer = layer; Order = order;
        }

        internal DrawioCell Cell { get; }
        internal ChartPoint Origin { get; }
        internal DrawioCell? Layer { get; }
        internal int Order { get; }
    }
}
