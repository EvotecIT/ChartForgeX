public static partial class V2Examples {
    private static readonly (string Id, string Label)[] CatalogGroups = {
        ("compare", "Compare values"), ("trends", "Trends and ranges"), ("distribution", "Distributions"),
        ("proportion", "Parts of a whole"), ("indicators", "Progress and targets"),
        ("matrices-maps", "Matrices and maps"), ("schedule", "Schedules"), ("relationships", "Relationships"),
        ("dashboards", "Dashboards and reports")
    };

    private static string GroupFor(string family) => family switch {
        "line" or "step-line" or "area" or "step-area" or "stacked-area" or "range-band" or "range-area" or "difference-area" or "trend-line" or "cartesian" => "trends",
        "scatter" or "quadrant" or "bubble" or "histogram" or "error-bar" or "box-plot" or "candlestick" or "ohlc" or "polar" or "radar" => "distribution",
        "pie" or "donut" or "polar-area" or "treemap" or "sunburst" or "funnel" or "cone-funnel" or "pyramid" or "pictorial" => "proportion",
        "gauge" or "linear-gauge" or "circle" or "progress-ring" or "layered-radial" or "bullet" or "progress-bar" => "indicators",
        "heatmap" or "hexbin-heatmap" or "calendar-heatmap" or "dotted-map" or "tile-map" or "region-map" => "matrices-maps",
        "timeline" or "state-timeline" or "gantt" or "gantt-lane" => "schedule",
        "tree" or "org-chart" or "sankey" or "topology" or "flow" or "sequence" or "chord" => "relationships",
        "chart-grid" or "dashboard" => "dashboards",
        _ => "compare"
    };

    private static int GroupOrder(string family) => Array.FindIndex(CatalogGroups, group => group.Id == GroupFor(family));

    private static bool IsCompactVariant(string variant) => variant == "compact" || variant.StartsWith("compact-", StringComparison.Ordinal);

    private static string FamilyLabel(string family) => family switch {
        "cartesian" => "Combination chart", "chart-grid" => "Chart grid", "circle" => "Circular progress",
        "ohlc" => "OHLC", "hexbin-heatmap" => "Hexbin heatmap", "state-timeline" => "State timeline",
        "quadrant" => "Quadrant chart", "org-chart" => "Org chart", "cone-funnel" => "Cone funnel", "linear-gauge" => "Linear gauge",
        _ => string.Join(" ", family.Split('-').Select(word => char.ToUpperInvariant(word[0]) + word.Substring(1)))
    };

    private static string VariantLabel(string variant) => variant switch {
        "x-zoom" => "Prepared X zoom", "compact-x-zoom" => "Compact X zoom",
        "step-x-zoom" => "Reversed X zoom", "compact-step-x-zoom" => "Compact reversed X zoom",
        "axis-step" => "Axis tick step", "axis-values" => "Axis tick values", "axis-spacing" => "Axis tick spacing",
        "axis-minor" => "Minor grid lines", "axis-grid" => "Axis grid style", "axis-time-step" => "Calendar tick step", "axis-log-step" => "Logarithmic tick step", "axis-stacked" => "Stacked value axes",
        "axis-break" => "Broken value axis", "axis-break-time" => "Broken time axis", "axis-transposed" => "Transposed chart", "axis-inverted" => "Inverted value axis",
        _ when variant.StartsWith("compact-axis-", StringComparison.Ordinal) => "Compact " + VariantLabel(variant.Substring(8)).ToLowerInvariant(),
        "legend-reference" => "Reference legend entries", "legend-values" => "Legend entry totals", "legend-keys" => "Legend marker keys",
        _ when variant.StartsWith("compact-legend-", StringComparison.Ordinal) => "Compact " + VariantLabel(variant.Substring(8)).ToLowerInvariant(),
        "wide" => "Standard", "expanded" => "Detailed", "compact" => "Compact", "compact-options" => "Compact options", "feasibility" => "Simple",
        "explicit-status" => "Status colors", "explicit-series" => "Series colors", "surface" => "Filled surface",
        "wrapped-legend" => "Long legend", "long-title" => "Long title", "missing" => "Missing observations",
        "zero" => "Zero values", "empty" => "Empty data", "dense" => "Dense data", "options" => "Configured options",
        "sparse" => "Sparse data", "shapes" => "Node shapes", "above-labels" => "Outer labels", "below-labels" => "Inner labels",
        "density" => "Density", "compact-density" => "Compact density", "sum" => "Sum", "compact-sum" => "Compact sum",
        "mean" => "Mean", "compact-mean" => "Compact mean",
        "dashed" => "Dashed strokes", "compact-dashed" => "Compact dashed strokes",
        _ => FamilyLabel(variant)
    };
}
