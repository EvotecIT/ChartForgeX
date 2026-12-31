using System;
using System.Collections.Generic;
using System.Linq;

namespace ChartForgeX.Core;

public sealed partial class Chart {
    /// <summary>Returns this chart with other series in the same places, for measuring how it would be prepared. The original isn't changed.</summary>
    internal Chart WithPreparationSeries(IEnumerable<ChartSeries> series) {
        var view = (Chart)MemberwiseClone();
        view._preparationSeries = Array.AsReadOnly(series.ToArray());
        return view;
    }

    /// <summary>Returns a view whose part-to-whole series carry their resolved categories, or this chart when none needs them.
    /// Counting a legend reads the authored chart, which would otherwise rank every category again for each slice.</summary>
    internal Chart WithCategories() => Series.Any(series => series.NeedsCategories) ? WithPreparationSeries(Series.Select(series => series.WithCategories())) : this;
}
