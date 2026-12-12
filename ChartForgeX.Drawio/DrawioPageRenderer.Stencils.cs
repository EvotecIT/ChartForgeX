using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Topology;

namespace ChartForgeX.Drawio;

internal sealed partial class DrawioPageRenderer {
    private const int MaximumStencilLibraries = 32;
    private const int MaximumInlineDefinitionsPerPage = 32;
    private const int MaximumStencilPlacementsPerPage = 1024;
    private const int MaximumStencilWarningsPerCell = 8;
    private readonly DrawioStencilLibrary[] _stencilLibraries;
    private readonly Dictionary<string, XElement?> _inlineStencils = new(StringComparer.Ordinal);
    private int _stencilPlacements;

    private static DrawioStencilLibrary[] CaptureStencilLibraries(DrawioRenderOptions? options) {
        if (options == null) return Array.Empty<DrawioStencilLibrary>();
        if (options.StencilLibraries.Count > MaximumStencilLibraries)
            throw new ArgumentOutOfRangeException(nameof(options), "A draw.io render accepts at most 32 stencil libraries.");
        var libraries = options.StencilLibraries.ToArray();
        if (libraries.Any(library => library == null))
            throw new ArgumentException("A stencil library list cannot contain null.", nameof(options));
        return libraries;
    }

    private bool FindStencil(string? name, string cellId, out XElement? definition) {
        definition = null;
        if (name == null || DrawioStyle.IsBuiltInShape(name)) return false;
        if (name.StartsWith("stencil(", StringComparison.Ordinal)) {
            if (!_inlineStencils.TryGetValue(name, out definition)) {
                if (_inlineStencils.Count >= MaximumInlineDefinitionsPerPage) {
                    Report("StencilLimitExceeded", "Too many distinct inline stencils were requested on this page. The cell uses a rectangle.", cellId);
                    return true;
                }
                try {
                    definition = DrawioStencilSource.ParseInline(name);
                } catch (FormatException) { }
                _inlineStencils.Add(name, definition);
            }
            if (definition == null)
                Report("InvalidStencil", "The inline stencil XML is malformed or exceeds its input limits. The cell uses a rectangle.", cellId);
            return true;
        }

        foreach (var library in _stencilLibraries) {
            definition = library.Find(name);
            if (definition != null) return true;
        }
        // This palette entry has an adjustable wave and uses the path renderer.
        if (name == FlowchartDocument) return false;
        definition = DrawioFlowchartStencils.Library.Find(name);
        if (definition != null) return true;
        if (!name.StartsWith("mxgraph.", StringComparison.Ordinal)) return false;
        Report("MissingStencil", "The named stencil was not found in the supplied libraries. The cell uses a rectangle.", cellId);
        return true;
    }

    private bool PaintStencil(TopologyNode node, XElement definition, ChartColor fill, ChartColor stroke, double strokeWidth) {
        if (_stencilPlacements >= MaximumStencilPlacementsPerPage || _authoredPaths >= TopologyPathDecoration.MaximumPaths) {
            Report("StencilLimitExceeded", "The page exceeds its stencil geometry budget. The cell uses a rectangle.", node.Id);
            return false;
        }
        _stencilPlacements++;

        var warnings = new HashSet<string>(StringComparer.Ordinal);
        bool moreWarnings = false;
        var parts = DrawioStencilDrawing.Render(definition, node.Width, node.Height, fill, stroke, strokeWidth,
            node.DashPattern.Count == 0 ? null : node.DashPattern,
            message => {
                if (warnings.Count < MaximumStencilWarningsPerCell) {
                    if (warnings.Add(message)) Report("UnsupportedStencilInstruction", message, node.Id);
                } else if (!warnings.Contains(message)) moreWarnings = true;
            }, name => _stencilLibraries.Select(library => library.Find(name)).FirstOrDefault(shape => shape != null)
                ?? DrawioFlowchartStencils.Library.Find(name));
        if (moreWarnings) Report("UnsupportedStencilInstruction", "Other stencil instructions were omitted.", node.Id);
        if (parts.Count == 0) {
            if (warnings.Count == 0) {
                node.BackgroundColor = ChartColor.Transparent;
                node.BorderColor = ChartColor.Transparent;
                return true;
            }
            Report("InvalidStencil", "The stencil produced no supported drawable geometry. The cell uses a rectangle.", node.Id);
            return false;
        }
        if (!TryAddSurfacePaths(node, parts)) {
            Report("StencilLimitExceeded", "The page exceeds its stencil geometry budget. The cell uses a rectangle.", node.Id);
            return false;
        }
        return true;
    }

    private bool TryAddSurfacePaths(TopologyNode node, IReadOnlyList<TopologyPathDecoration> parts) {
        var commands = parts.Sum(part => part.Commands.Count);
        if (parts.Count > TopologyPathDecoration.MaximumPaths - _authoredPaths
            || commands > TopologyPathDecoration.MaximumTotalCommands - _authoredPathCommands) return false;
        _authoredPaths += parts.Count;
        _authoredPathCommands += commands;
        node.SurfacePaths.AddRange(parts);
        return true;
    }
}
