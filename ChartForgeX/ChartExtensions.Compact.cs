using System;
using ChartForgeX.Core;
using ChartForgeX.Rendering;
using ChartForgeX.Svg;
using ChartForgeX.VisualBlocks;

namespace ChartForgeX;

public static partial class ChartExtensions {
    /// <summary>Renders a self-contained static chart for a print or email copy without interaction metadata.</summary>
    /// <param name="chart">The chart to render.</param>
    /// <param name="idScope">An optional identity for embedding multiple copies in one document.</param>
    public static string ToCompactSvg(this Chart chart, string? idScope = null) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        return chart.ToSvg(new VisualSvgOptions(colorVariables: chart.Options.SvgColorVariables).WithCompactMarkup(), idScope);
    }

    /// <summary>Renders a built-in diagram or factual block for print or email without interaction metadata.</summary>
    /// <param name="block">The visual block to render. Custom producers retain their original scoped SVG.</param>
    /// <param name="idScope">An optional identity for embedding multiple copies in one document.</param>
    public static string ToCompactSvg(this IVisualBlock block, string? idScope = null) {
        if (block == null) throw new ArgumentNullException(nameof(block));
        var svg = block.RenderSvg(idScope ?? string.Empty);
        if (!SvgVisualBlockRenderer.IsNativeBlock(block) && block is not ICompactBlockSource { OwnsMarkup: true }) return svg;
        svg = VisualSceneSvgRenderer.WithoutTextures(svg);
        return CompactSvgDrawing.CreateStandalone(svg, VisualSvgOptions.CompactNamespace(svg, false), visualBlock: true);
    }
}

// Only owners of known static markup can opt into the chart compactor.
internal interface ICompactBlockSource {
    bool OwnsMarkup { get; }
}
