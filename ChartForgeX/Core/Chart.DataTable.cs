using System;
using ChartForgeX.Rendering;

namespace ChartForgeX.Core;

public sealed partial class Chart {
    /// <summary>Reads the chart's data as rows with raw values and the texts the chart's own formatters write.</summary>
    /// <param name="maxRows">The most rows or periods to read, or null for all. Time rows and periods are newest first.
    /// Only the rows that are read are formatted.</param>
    /// <param name="includeState">Selects the states of a period table, for example <c>state =&gt; !state.IsQuiet</c>; null selects all.
    /// The limit and the counts apply to the selected periods.</param>
    /// <returns>The table. Series whose kind has no tabular data are listed in <see cref="ChartDataTable.Unsupported"/>.</returns>
    public ChartDataTable ToDataTable(int? maxRows = null, Func<ChartDataState, bool>? includeState = null) {
        if (maxRows < 0) throw new ArgumentOutOfRangeException(nameof(maxRows), maxRows, "The row limit must be zero or greater.");
        return new ChartDataSource(this).Table(maxRows, includeState);
    }
}
