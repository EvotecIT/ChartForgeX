using System;
using ChartForgeX.Raster;
using ChartForgeX.Rendering;
using ChartForgeX.VisualArtifacts;
using ChartForgeX.Accessibility;
using ChartForgeX.Themes;

namespace ChartForgeX.Topology;

/// <summary>
/// A detached layout snapshot shared by SVG, PNG, diagnostics, and native-document interchange.
/// Changes to the source chart, options, artwork or font resources do not change the compiled scene.
/// </summary>
public sealed partial class PreparedTopology {
    private readonly TopologyChart _chart;
    private readonly TopologyRenderOptions _options;
    private readonly double _requestedWidth;
    private readonly double _requestedHeight;
    private readonly PreparedVisual _visual;
    private readonly VisualRenderContext _context;
    private readonly VisualRenderOptions _rasterOptions;
    private readonly string? _title;
    private readonly string? _subtitle;
    private readonly TopologyLegend? _legend;
    private readonly Lazy<ResolvedTopologyGeometry> _geometry;
    private readonly Func<TopologyLayoutDiagnosticReport> _diagnostics;
    internal ResolvedTopologyGeometry Geometry => _geometry.Value;
    internal VisualRenderOptions RasterOptions => _rasterOptions;
    internal TopologyChart LayoutChart => _chart;
    internal TopologyChart? CellLayoutSource { get; }
    internal string[]? CellAutomaticEdges { get; }

    internal PreparedTopology(VisualTopologyCompiler compiler, PreparedVisual visual, VisualRenderOptions rasterOptions, PreparedTopology? cellSnapshot = null) {
        _chart = compiler.LayoutSnapshot(); _options = compiler.OptionsSnapshot();
        CellLayoutSource = cellSnapshot == null ? compiler.CellLayoutSourceSnapshot() : cellSnapshot.CellLayoutSource;
        CellAutomaticEdges = cellSnapshot == null ? compiler.CellAutomaticEdgesSnapshot() : cellSnapshot.CellAutomaticEdges;
        _visual = visual; _geometry = compiler.GeometrySnapshot(_chart, _options);
        _diagnostics = compiler.DiagnosticsSnapshot(_chart, _chart.RenderOptions ?? _options);
        _context = compiler.Context; _rasterOptions = rasterOptions;
        _title = compiler.SourceTitle; _subtitle = compiler.SourceSubtitle;
        _legend = compiler.FrameLegend;
        _requestedWidth = visual.Size.Width; _requestedHeight = visual.Size.Height;
    }

    private PreparedTopology(PreparedTopology source, PreparedVisual visual) {
        _chart = source._chart; CellLayoutSource = source.CellLayoutSource; CellAutomaticEdges = source.CellAutomaticEdges; _options = source._options; _requestedWidth = source._requestedWidth;
        _requestedHeight = source._requestedHeight; _visual = visual; _context = source._context;
        _rasterOptions = source._rasterOptions; _title = source._title; _subtitle = source._subtitle;
        _legend = source._legend; _geometry = source._geometry; _diagnostics = source._diagnostics;
    }

    internal PreparedTopology ForInteractivePngExport() => new PreparedTopology(this, _visual.ForInteractivePngExport());

    /// <summary>Gets the prepared geometry width in pixels, before optional output fitting.</summary>
    public double Width => _visual.Size.Width;
    /// <summary>Gets the prepared geometry height in pixels, before optional output fitting.</summary>
    public double Height => _visual.Size.Height;
    /// <summary>Gets the number of nodes retained by the selected view.</summary>
    public int NodeCount => _chart.Nodes.Count;
    /// <summary>Gets the immutable organization request, or null for ordinary preparation.</summary>
    public TopologyHierarchyView? HierarchyView => _visual.TopologyHierarchyView;
    /// <summary>Gets the complete captured source count for an organization view, otherwise the retained node count.</summary>
    public int SourceNodeCount => _visual.TopologyHierarchyPreparation?.SourceNodeCount ?? NodeCount;
    /// <summary>Gets the number of retained relationships.</summary>
    public int EdgeCount => _chart.Edges.Count;
    /// <summary>Gets the source title without requiring interchange serialization.</summary>
    public string? Title => _title;
    /// <summary>Gets the source language for accessible labels and surrounding document content.</summary>
    public string? Language => _chart.Accessibility.Language;

    /// <summary>Fits an existing validated layout to an artifact's output size without using that size as layout input.</summary>
    internal PreparedTopology WithOutputSize(double width, double height) {
        if (width == _requestedWidth && height == _requestedHeight) return this;
        var context = new VisualRenderContext(new VisualLayoutOptions(new VisualSize(width, height), _context.Layout.PaddingEdges),
            _context.Theme, _context.ThemeMode, _context.Frame, _context.Font).WithNativeTextCapture(_context.NativeTextCapture);
        var source = TopologyLayoutEngine.Clone(_chart);
        source.Title = _title; source.Subtitle = _subtitle;
        source.Legend = _legend == null ? null : TopologyLegend.Clone(_legend);
        var compiler = new VisualTopologyCompiler(source, context, _options, resolvedLayout: true);
        return new PreparedTopology(compiler, compiler.Compile(), _rasterOptions, this);
    }

    /// <summary>Recompiles the resolved layout with changed paint (colors, emphasis, arrows) without running layout again.</summary>
    internal PreparedTopology Restyle(Action<TopologyChart> restyle, TopologyRenderOptions options) {
        var source = TopologyLayoutEngine.Clone(_chart);
        source.Title = _title; source.Subtitle = _subtitle;
        source.Legend = _legend == null ? null : TopologyLegend.Clone(_legend);
        restyle(source);
        var compiler = new VisualTopologyCompiler(source, _context, source.ResolveRenderOptions(options).CloneForRendering(), resolvedLayout: true);
        return new PreparedTopology(compiler, compiler.Compile(), _rasterOptions, this);
    }

    /// <summary>Renders the prepared geometry without running layout again.</summary>
    public string ToSvg() => _visual.ToSvg();
    internal string ToSvg(VisualAccessibility accessibility, int? maximumCharacters = null, bool productFonts = true) =>
        _visual.ToSvg(accessibility, maximumCharacters: maximumCharacters, productFonts: productFonts);

    /// <summary>Renders the same prepared geometry through the dependency-free raster renderer.</summary>
    public byte[] ToPng() => _visual.ToPng(AffordableRasterOptions());

    internal PreparedVisual Visual => _visual;
    internal RgbaImage ToRgbaImage() => _visual.ToRgbaImage(AffordableRasterOptions());

    // A diagram too large to supersample within the pixel budget is drawn at its output resolution instead of being refused.
    private VisualRenderOptions AffordableRasterOptions() {
        var supersampling = _rasterOptions.Supersampling;
        var pixels = Math.Ceiling(_visual.Size.Width * _rasterOptions.Scale) * Math.Ceiling(_visual.Size.Height * _rasterOptions.Scale);
        while (supersampling > 1 && pixels * supersampling * supersampling > _rasterOptions.PixelBudget) supersampling--;
        return supersampling == _rasterOptions.Supersampling ? _rasterOptions
            : new VisualRenderOptions(_rasterOptions.Scale, supersampling, _rasterOptions.PixelBudget, _rasterOptions.TextHinting);
    }

    /// <summary>Returns a detached semantic envelope with the positions used by the renderers.</summary>
    public VisualArtifactInterchangeEnvelope ToInterchangeEnvelope() => _visual.SemanticInterchange!;

    /// <summary>Wraps the prepared scene and its captured topology for static exports and document hosts without laying it out again.</summary>
    public VisualArtifact ToArtifact() => _visual.ToArtifact();

    /// <summary>Measures the prepared geometry in output coordinates without running layout again. The returned report is detached.</summary>
    public TopologyLayoutDiagnosticReport Analyze() => _diagnostics();

    /// <summary>Evaluates collisions, viewport expansion, and readability at a target display size.</summary>
    public TopologyReadabilityReport AssessReadability(double targetWidth, double targetHeight, double minimumScale = 0.65) =>
        TopologyReadabilityReport.Create(Analyze(), _chart, _options, targetWidth, targetHeight, minimumScale);
}

public static partial class TopologyChartExtensions {
    /// <summary>
    /// Validates and prepares a detached layout once for multiple exports and diagnostics.
    /// Use <see cref="PreparedTopology.AssessReadability"/> before fitting a dense layout into a small output.
    /// </summary>
    public static PreparedTopology Prepare(this TopologyChart chart, TopologyRenderOptions? options = null) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        var effective = chart.ResolveRenderOptions(options).CloneForRendering();
        var request = VisualExportRequest.ForTopology(chart, effective);
        var compiler = new VisualTopologyCompiler(chart, request.Context, effective, naturalSize: true);
        var visual = compiler.Compile();
        return new PreparedTopology(compiler, visual, request.RasterOptions);
    }
}
