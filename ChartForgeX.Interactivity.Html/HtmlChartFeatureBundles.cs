using System;

namespace ChartForgeX.Interactivity.Html;

/// <summary>Optional runtime bundles a page loads beside its chart runtime.</summary>
[Flags]
internal enum HtmlChartFeatureBundles {
    None = 0,
    /// <summary>Load animation and eased window transitions.</summary>
    Motion = 1,
    /// <summary>Context menu, CSV/JSON download and copy, and host menu items.</summary>
    Data = 2,
    /// <summary>Double-click and double-tap series isolation.</summary>
    Isolate = 4,
    /// <summary>Saved-page Treemap and Sunburst drill views.</summary>
    Hierarchy = 8,
    /// <summary>Configured category drill-down into child charts.</summary>
    Drilldown = 16,
    /// <summary>Collapse and expand nested state timeline and Gantt lane groups, and classic Gantt sections.</summary>
    Schedule = 32,
    /// <summary>Font loading and text checks for PDF downloads.</summary>
    Pdf = 64,
    /// <summary>Opt-in schedule editing.</summary>
    ScheduleEdit = 128,
    /// <summary>One dashboard legend that shows or hides series in every chart.</summary>
    SharedLegend = 256,
    /// <summary>Playing the visible values as sound.</summary>
    Sonification = 512
}
