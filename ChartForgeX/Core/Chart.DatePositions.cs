using ChartForgeX.Rendering;

namespace ChartForgeX.Core;

public sealed partial class Chart {
    /// <summary>Creates a chart with default options.</summary>
    public Chart() => Options.HasDatePositions = HasDatePositions;

    /// <summary>
    /// Gets whether every position on the X axis, or on the Y axis of a horizontal chart, was created from a date.
    /// An axis without a scale of its own then uses the time scale; one numeric position keeps it numeric. Labels that name
    /// the rows of a horizontal chart, which may sit on either axis, keep them categories.
    /// </summary>
    private bool HasDatePositions(bool vertical) {
        var dates = false;
        foreach (var series in Series) {
            if (series.DatePositions is not { } own) continue;
            if (!own) return false;
            dates = true;
        }
        return dates && ChartSeriesKindTraits.UsesCartesianXAxis(this) && ChartCartesianOrientation.IsHorizontal(this) == vertical
            && (!vertical || ChartCartesianOrientation.CategoryLabels(this).Count == 0);
    }
}
