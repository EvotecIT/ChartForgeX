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
}
