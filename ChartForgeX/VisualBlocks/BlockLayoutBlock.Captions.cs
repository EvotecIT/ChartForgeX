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
    /// <summary>Number of authored lines in a caption; a caption without content has one.</summary>
    internal static int CaptionLines(TextContent? content) {
        if (content == null) return 1;
        var lines = 1;
        foreach (var character in content.PlainText) if (character == '\n') lines++;
        return lines;
    }
}
