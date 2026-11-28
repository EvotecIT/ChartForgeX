using System.Collections.Generic;
using ChartForgeX.Core;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

/// <summary>Declares the native mark described by separately layered caption ink, without duplicating its source identity.</summary>
internal static class VisualMarkLabel {
    /// <summary>Preserves the complete caption and, when supplied, references a stable scene mark ID rather than a scoped SVG element ID.</summary>
    internal static Dictionary<string, string> Metadata(string fullText, string? markId = null) {
        var facts = new Dictionary<string, string> { ["data-cfx-full-label"] = fullText };
        if (markId != null) {
            facts["data-cfx-label-for"] = markId;
            facts["data-cfx-label-decoration"] = "true";
        }
        return facts;
    }

    /// <summary>
    /// Paints a transparent area over a caption's footprint, below its text. Native text ink takes the pointer only where a
    /// glyph is painted, so the area lets a pointer between glyphs reach the caption and, through it, the mark it describes.
    /// </summary>
    internal static void HitArea(VisualSceneBuilder builder, ChartRect bounds, string role) =>
        builder.Rect(bounds, ChartColor.Transparent, role: role + "-hit");
}
