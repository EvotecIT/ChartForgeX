using System;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Svg;
using ChartForgeX.Typography;

namespace ChartForgeX.VisualBlocks;

internal sealed partial class SvgVisualBlockRenderer {
    private const double InlineCaptionLineHeight = 1.25;

    /// <summary>
    /// Draws a structured caption centered in its box. The size shrinks until every authored line fits. A caption that is still too
    /// large at the smallest readable size ends in an ellipsis: on the line that is too wide, or on the last line there is room for.
    /// </summary>
    private static void WriteInlineCaption(SvgMarkupWriter writer, TextContent content, TextStyle style, ChartRect box, string role, string? ownerId = null) {
        // A small arrow can leave its caption no height at all. The block's accessible title still names it.
        if (box.Width <= 0 || box.Height <= 0) return;
        style = style.Clone(); style.LineHeight = InlineCaptionLineHeight;
        content = content.Transform(style.TextCase); style.TextCase = TextCaseTransform.None;
        var size = ChartTextFitting.FitFontSize(Math.Min(8, style.FontSize), style.FontSize, candidate => {
            style.FontSize = candidate;
            var metrics = TextLayoutEngine.Measure(content, style);
            return metrics.Width <= box.Width && metrics.Height <= box.Height;
        });
        // One line always fits the height, however small the box.
        style.FontSize = Math.Max(.001, Math.Min(size, box.Height / InlineCaptionLineHeight));
        var room = Math.Max(1, (int)Math.Floor(box.Height / TextLayoutEngine.Measure("Ag", style).LineHeight + .001));
        var layout = TextLayoutEngine.Layout(content, Math.Max(1, box.Width), style, TextWrapMode.NoWrap, room);
        var lineHeight = layout.Metrics.LineHeight;
        var baseline = box.Top + box.Height / 2 - lineHeight * layout.Lines.Count / 2 + (lineHeight - style.FontSize) / 2
            + VisualBlockRendering.TextAscent(new TextStyle { Font = style.Font, FontSize = style.FontSize, LineHeight = 1 });
        foreach (var line in layout.Lines) {
            if (line.Text.Length > 0) {
                writer.StartElement("text").Attribute("data-cfx-role", role).Attribute("data-block-id", ownerId)
                    .Attribute("x", F(box.Left + box.Width / 2)).Attribute("y", F(baseline)).Attribute("text-anchor", "middle")
                    .Attribute("fill", style.Color.ToCss()).Attribute("font-family", style.Font.Family)
                    .Attribute("font-size", F(style.FontSize)).Attribute("font-weight", style.Font.Weight)
                    .Attribute("font-style", style.Font.Italic ? "italic" : null).Attribute("letter-spacing", style.LetterSpacing == 0 ? null : F(style.LetterSpacing))
                    .Attribute("xml:space", "preserve").EndStartElement();
                foreach (var run in line.Content.Runs) {
                    var face = TextContentStyle.Resolve(style, run.Emphasis).Font;
                    if (face.Weight == style.Font.Weight && face.Italic == style.Font.Italic) { writer.Text(run.Text); continue; }
                    writer.StartElement("tspan").Attribute("font-weight", face.Weight == style.Font.Weight ? null : F(face.Weight))
                        .Attribute("font-style", face.Italic == style.Font.Italic ? null : "italic").EndStartElement().Text(run.Text).EndElement();
                }
                writer.EndElement().Line();
            }
            baseline += lineHeight;
        }
    }
}
