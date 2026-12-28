using System;
using ChartForgeX.Svg;

namespace ChartForgeX.Rendering;

internal static partial class VisualSceneSvgRenderer {
    /// <summary>Hides theme shadows and glow for readers who ask for forced colours or less transparency. Written only when a scene has them.</summary>
    private static void WriteThemeEffectFallback(SvgMarkupWriter writer, VisualScene scene) {
        foreach (var node in scene.Nodes) {
            if (node.Role != VisualElevation.Role && node.Role?.EndsWith(ChartLineVisualLayer.GlowSuffix, StringComparison.Ordinal) != true) continue;
            writer.StartElement("style").Raw("@media (forced-colors:active),(prefers-reduced-transparency:reduce){[data-cfx-role=\"" + VisualElevation.Role
                + "\"],[data-cfx-role$=\"" + ChartLineVisualLayer.GlowSuffix + "\"]{display:none}}").EndElement();
            return;
        }
    }
}
