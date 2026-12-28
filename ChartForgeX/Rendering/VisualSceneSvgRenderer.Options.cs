using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;

namespace ChartForgeX.Rendering;

internal static partial class VisualSceneSvgRenderer {
    private static string ResolvePaint(ChartColor? color, SvgPaint? paint, VisualSvgOptions? options) {
        if (!color.HasValue) return "none";
        if (color.Value.CssVariable != null) return color.Value.ToCss();
        // Unbound paints stay literal. A renderer must retain provenance explicitly instead of
        // guessing whether an equal RGB value is a theme token, derived contrast ink or highlight.
        if (!paint.HasValue || paint.Value.Value == null) return color.Value.ToCss();
        if (!paint.Value.IsRaw) {
            if (SvgPaint.TryCssVariable(paint.Value.Value, color.Value, out var fallback, out var authored) && fallback.Equals(color.Value))
                return SvgPaint.Resolve(authored.Value!, options?.Variables);
            return options?.Variables != null && options.Variables.TryPaint(color.Value, SvgColorRole.Any, out var mapped) ? mapped : color.Value.ToCss();
        }
        if (options?.Variables == null && !paint.Value.HasCssVariable) return color.Value.ToCss();
        return SvgPaint.Resolve(paint.Value.Value, options?.Variables);
    }

    /// <summary>Returns the paint a native legend shows for each series of a line, area or bar chart, without preparing the chart.</summary>
    internal static IReadOnlyDictionary<int, string> SeriesPaints(Chart chart, VisualSvgOptions options) {
        var colors = chart.Options.Theme.Resolve(chart.Options.ThemeMode);
        var paints = new Dictionary<int, string>();
        for (var ordinal = 0; ordinal < chart.Series.Count; ordinal++) {
            var color = ChartSeriesColours.Resolve(chart, ordinal, colors);
            paints[ordinal] = ResolvePaint(color, VisualChartPaint.Series(chart.Series[ordinal], color), options);
        }
        return paints;
    }

    private static void PaintIdentity(BinaryWriter writer, VisualScenePaintBinding? paint) {
        Text(writer, paint?.Fill?.Value); Text(writer, paint?.Stroke?.Value);
    }

    private static string ExportIdentity(VisualScene scene, string identity, VisualSvgOptions? options) {
        var colorScopes = ColorScopeOptions(scene, options);
        var effectOptions = (scene.HasSurfaceEffects || scene.HasRetainedEffects || scene.HasProceduralSources) && options != null &&
            (options.EffectProfile != VisualSvgEffectProfile.Baked || options.EffectRasterOptions != null);
        var textRasterOptions = options != null && options.TextPresentation == VisualSvgTextPresentation.Automatic && options.EffectRasterOptions != null;
        if (colorScopes == null && (options == null || options.Variables == null &&
            options.LinkTarget == VisualSvgLinkTarget.SameContext && !options.Responsive && !options.FluidWidth &&
            !options.PatternTiles && !options.Explorable && !options.EnhanceHooks && !effectOptions && !textRasterOptions && !options.HasPageFonts)) return identity;
        using var hash = SHA256.Create();
        using var stream = new CryptoStream(Stream.Null, hash, CryptoStreamMode.Write);
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true)) {
            writer.Write(identity);
            if (scene.HasSurfaceEffects || scene.HasRetainedEffects || scene.HasProceduralSources) {
                writer.Write((int)(options?.EffectProfile ?? VisualSvgEffectProfile.Baked));
                if (options?.EffectProfile != VisualSvgEffectProfile.NativeFilters && options?.EffectRasterOptions is { } raster) {
                    writer.Write(raster.Scale); writer.Write(raster.Supersampling);
                }
            }
            if (textRasterOptions) {
                var raster = options!.EffectRasterOptions!;
                writer.Write("native-text-raster"); writer.Write(raster.Scale); writer.Write(raster.Supersampling);
                writer.Write(raster.TextHinting.HasValue ? (int)raster.TextHinting.Value : -1);
            }
            writer.Write((int)(options?.LinkTarget ?? VisualSvgLinkTarget.SameContext));
            if (options?.Responsive == true) writer.Write("responsive");
            if (options?.FluidWidth == true) writer.Write("fluid-width");
            if (options?.PatternTiles == true) writer.Write("pattern-tiles");
            if (options?.Explorable == true) writer.Write("explorable");
            if (options?.EnhanceHooks == true) writer.Write("enhance-hooks");
            if (options?.HasPageFonts == true) {
                writer.Write("page-fonts"); writer.Write(options.PageFontFamily!); writer.Write(options.PageFontSize ?? "prepared");
            }
            for (var i = 0; i < scene.Nodes.Count; i++) {
                var node = scene.Nodes[i];
                var paintOptions = colorScopes == null ? options : colorScopes[i];
                if (node is VisualSceneMark mark) Mark(mark);
                else if (node is VisualSceneMarkerRun markers) foreach (var part in markers.Template) Mark(part);
                else if (node is VisualSceneText text) {
                    writer.Write(ResolvePaint(text.Color, text.Paint, paintOptions));
                    writer.Write(ResolvePaint(text.Stroke, text.StrokePaint, paintOptions));
                }
                else if (node is VisualSceneGradient gradient) {
                    Mark(gradient.Shape);
                    foreach (var stop in gradient.Stops) writer.Write(ResolvePaint(stop.Color, stop.Paint, paintOptions));
                }
                void Mark(VisualSceneMark mark) {
                    writer.Write(ResolvePaint(mark.Fill, mark.Paint?.Fill, paintOptions));
                    writer.Write(ResolvePaint(mark.Stroke, mark.Paint?.Stroke, paintOptions));
                }
            }
        }
        stream.FlushFinalBlock();
        return ContentNamespace(hash.Hash!);
    }

    /// <summary>
    /// Names a drawing after its content. Every ID and reference repeats the name, so it holds only the first 96 bits
    /// of the hash, as URL-safe base64. Compact HTML pages name their drawings the same way.
    /// </summary>
    private static string ContentNamespace(byte[] hash) =>
        "cfx-" + System.Convert.ToBase64String(hash, 0, 12).Replace('+', '-').Replace('/', '_');

    /// <summary>Names a drawing after a host identifier of any length, in the form of a content name.</summary>
    internal static string ContentNamespace(string externalId) {
        using var hash = SHA256.Create();
        return ContentNamespace(hash.ComputeHash(Encoding.UTF8.GetBytes(externalId)));
    }

    // Scope resolution is shared by paint attributes, gradient definitions and deterministic export identity.
    // Ordinary scenes keep the existing allocation-free path. Scope mappings were detached during preparation.
    private static VisualSvgOptions?[]? ColorScopeOptions(VisualScene scene, VisualSvgOptions? options) {
        var hasScope = false;
        foreach (var node in scene.Nodes) if (node is VisualSceneGroup group && group.ColorScope != null) { hasScope = true; break; }
        if (!hasScope) return null;
        var result = new VisualSvgOptions?[scene.Nodes.Count];
        var stack = new Stack<VisualSvgOptions?>();
        var current = options;
        for (var i = 0; i < scene.Nodes.Count; i++) {
            if (scene.Nodes[i] is VisualSceneGroup group) {
                stack.Push(current);
                if (group.ColorScope != null) current = (current ?? new VisualSvgOptions()).WithColorScope(group.ColorScope.Variables);
            }
            result[i] = current;
            if (scene.Nodes[i] is VisualSceneEndGroup) current = stack.Pop();
        }
        return result;
    }
}
