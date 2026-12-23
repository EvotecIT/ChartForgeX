using System;

namespace ChartForgeX.Rendering;

/// <summary>The exact native export boundary retained by an adapter; never reconstructed from a DOM or authored source IDs.</summary>
internal sealed class VisualSvgEmission {
    internal VisualSvgEmission(string svg, string prefix, bool capturePngText) : this(svg, prefix, capturePngText, new VisualSvgOptions(prefix)) { }
    internal VisualSvgEmission(string svg, string prefix, bool capturePngText, VisualSvgOptions options, VisualSvgFontResources? fonts = null) {
        Svg = svg; Fonts = fonts; Prefix = prefix; CapturePngText = capturePngText;
        Options = options.WithIdPrefix(prefix);
    }
    internal VisualSvgFontResources? Fonts { get; }
    internal VisualSvgOptions Options { get; }
    internal string Svg { get; }
    internal string Prefix { get; }
    internal bool CapturePngText { get; }
}

public sealed partial class PreparedVisual {
    internal VisualSvgEmission ExportSvgEmission(VisualSvgTextPresentation textPresentation) =>
        ExportSvgEmission(DefaultSvgOptions.WithTextPresentation(textPresentation));
    /// <summary>The export policy the visual was prepared with.</summary>
    internal VisualSvgOptions DefaultSvgOptions => _defaultSvgOptions ?? new VisualSvgOptions();
    /// <summary>Emits once and retains the actual resolved native namespace and requested interactive export mode.</summary>
    /// <param name="options">The export policy.</param>
    /// <param name="accessibleName">A host's name for the drawing; null keeps the prepared one.</param>
    internal VisualSvgEmission ExportSvgEmission(VisualSvgOptions options, string? accessibleName = null) {
        if (options == null) throw new ArgumentNullException(nameof(options));
        options = options.WithoutProductFonts();
        var svg = VisualSceneSvgRenderer.RenderForHtml(_scene, accessibleName ?? _accessibility.Name, _accessibility.Description,
            _accessibility.Language, _accessibility.IsDecorative, options.IdScope, options, _capturePngText, out var prefix, out var fonts);
        return new VisualSvgEmission(svg, prefix, _capturePngText, options, fonts);
    }
}
