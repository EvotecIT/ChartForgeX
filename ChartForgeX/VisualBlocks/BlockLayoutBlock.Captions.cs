using System;
using ChartForgeX.Typography;

namespace ChartForgeX.VisualBlocks;

public sealed partial class BlockLayoutItem {
    /// <summary>
    /// Gets or sets a caption with bold and italic runs and line breaks. It is drawn in place of <see cref="Label"/>, which stays the
    /// accessible name. Null draws the label on one line.
    /// </summary>
    public TextContent? LabelContent { get; set; }
}

public sealed partial class BlockLayoutEdge {
    /// <summary>
    /// Gets or sets a caption with bold and italic runs and line breaks, drawn in place of <see cref="Label"/>.
    /// Null draws the label on one line.
    /// </summary>
    public TextContent? LabelContent { get; set; }
}

internal static partial class VisualBlockRendering {
    /// <summary>The caption as plain text: the label, or the text of the content when there is no label.</summary>
    internal static string CaptionText(BlockLayoutItem item) => item.Label.Length > 0 ? item.Label : item.LabelContent?.PlainText ?? string.Empty;

    /// <summary>The height a composite asks for its own caption; nothing without one.</summary>
    private static double HeadingNeed(BlockLayoutItem item) => item.IsComposite && CaptionText(item).Length > 0 ? 22 + CaptionGrowth(item) : 0;

    /// <summary>Number of authored lines in a caption; a caption without content has one.</summary>
    internal static int CaptionLines(TextContent? content) {
        if (content == null) return 1;
        var lines = 1;
        foreach (var character in content.PlainText) if (character == '\n') lines++;
        return lines;
    }
}
