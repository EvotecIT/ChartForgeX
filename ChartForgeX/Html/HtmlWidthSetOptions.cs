using System;
using PowerForge.Fluent;

namespace ChartForgeX.Html;

/// <summary>Data options for chart width sets and charts drawn from data.</summary>
[Fluent]
public sealed class HtmlWidthSetOptions {
    /// <summary>The attribute that marks the data block's <c>script</c> element.</summary>
    public const string DataAttribute = "data-cfx-chart-data";

    private int? _maxRows, _liveMaximumPoints;
    private TimeSpan? _liveMaximumAge;
    private string? _rangeGroup;

    /// <summary>Gets or sets whether the fragment carries the chart's data as one inert JSON block, shared by every drawing, for
    /// <c>CfxEnhance.data</c>.</summary>
    public bool IncludeData { get; set; }

    /// <summary>Gets or sets whether the hover runtime can show values at the pointer and for the keyboard. Includes the data block.
    /// Applies to width sets with vertical lines or areas and to line, area and stacked-area charts, straight or stepped, and scatters, written by <see cref="HtmlChartRenderer.TryRenderData"/>.</summary>
    public bool Hover { get; set; }

    /// <summary>Gets or sets the most rows or periods the block carries, or null (the default) for all. Time rows and periods keep the newest. Category rows keep the first.
    /// Readers report the number left out. Hover reaches the carried samples visible in the plot.</summary>
    public int? MaxRows {
        get => _maxRows;
        set => _maxRows = value is null or >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The row limit must be zero or greater.");
    }

    /// <summary>Gets or sets the most periods a line, area or stacked-area chart, or points a series of a scatter, written by <see cref="HtmlChartRenderer.TryRenderData"/> keeps
    /// when the page appends live values with <c>ChartForgeXRenderer.get(element).append(…)</c>, or null (the default) for no limit
    /// of its own. The oldest leave first; the points written with a scatter over numbers count from left to right. The written chart itself keeps all its values until the first append.</summary>
    public int? LiveMaximumPoints {
        get => _liveMaximumPoints;
        set => _liveMaximumPoints = value is null or >= 1 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A live window keeps at least one point.");
    }

    /// <summary>Gets or sets the age beyond the newest period at which live appends drop a period, such as fifteen minutes, or null (the default) for
    /// none. It needs a time axis. With <see cref="LiveMaximumPoints"/>, both limits apply.</summary>
    public TimeSpan? LiveMaximumAge {
        get => _liveMaximumAge;
        set => _liveMaximumAge = value is null || value.Value > TimeSpan.Zero ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "A live window needs a positive age.");
    }

    /// <summary>Gets or sets whether readers can zoom a chart over time written by <see cref="HtmlChartRenderer.TryRenderData"/> into a period, by dragging
    /// across it or from the keyboard, and reset it. Applies to lines, areas, stacked areas and state timelines. A scatter zooms into an area of both axes.</summary>
    public bool RangeNavigation { get; set; }

    /// <summary>Gets or sets the name shared by the charts of a page that show the same period, or null (the default) for a chart on its own.
    /// Needs <see cref="RangeNavigation"/>. A scatter shows an area of its own and takes no part in a group.</summary>
    public string? RangeGroup {
        get => _rangeGroup;
        set => _rangeGroup = value == null || !string.IsNullOrWhiteSpace(value) && value.Length <= 2000 ? value : throw new ArgumentException("A range group is a name of at most 2,000 characters.", nameof(value));
    }
}
