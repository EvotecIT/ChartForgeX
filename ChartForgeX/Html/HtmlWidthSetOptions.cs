using System;

namespace ChartForgeX.Html;

/// <summary>What a chart width set carries besides its drawings. By default, nothing.</summary>
public sealed class HtmlWidthSetOptions {
    /// <summary>The attribute that marks the data block's <c>script</c> element.</summary>
    public const string DataAttribute = "data-cfx-chart-data";

    private int? _maxRows;

    /// <summary>Gets or sets whether the fragment carries the chart's data as one inert JSON block, shared by every drawing, for
    /// <c>CfxEnhance.data</c>.</summary>
    public bool IncludeData { get; set; }

    /// <summary>Gets or sets whether the hover runtime can show values at the pointer and for the keyboard. Includes the data block.
    /// Charts without vertical lines or areas only get the data.</summary>
    public bool Hover { get; set; }

    /// <summary>Gets or sets the most rows or periods the block carries, or null (the default) for all. Time rows and periods keep the newest. Category rows keep the first.
    /// Readers report the number left out. Hover reaches the carried samples visible in the plot.</summary>
    public int? MaxRows {
        get => _maxRows;
        set => _maxRows = value is null or >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The row limit must be zero or greater.");
    }
}
