using System;
using System.Collections.Generic;

namespace ChartForgeX.Core;

public sealed partial class ChartSeries {
    private bool _readDatePositions;
    private bool? _datePositions;

    /// <summary>Gets whether every position was created from a date, or null for a series without positions. Kept until the data changes.</summary>
    internal bool? DatePositions {
        get {
            if (_readDatePositions) return _datePositions;
            _datePositions = Kind switch {
                ChartSeriesKind.Bubble => AllDates(Bubbles, value => value.IsDate),
                ChartSeriesKind.Candlestick or ChartSeriesKind.Ohlc => AllDates(FinancialValues, value => value.IsDate),
                ChartSeriesKind.RangeBand or ChartSeriesKind.RangeArea => AllDates(Ranges, value => value.IsDate),
                ChartSeriesKind.RangeBar => AllDates(Intervals, value => value.IsDate),
                ChartSeriesKind.ErrorBar => AllDates(ErrorBars, value => value.IsDate),
                ChartSeriesKind.BoxPlot => AllDates(BoxPlots, value => value.IsDate),
                ChartSeriesKind.Dumbbell => AllDates(Dumbbells, value => value.IsDate),
                ChartSeriesKind.DifferenceArea => AllDates(DifferencePoints, value => value.IsDate),
                _ => AllDates(_points, value => value.IsDate)
            };
            _readDatePositions = true;
            return _datePositions;
        }
    }

    private static bool? AllDates<T>(IReadOnlyList<T> values, Func<T, bool> isDate) {
        if (values.Count == 0) return null;
        for (var index = 0; index < values.Count; index++) if (!isDate(values[index])) return false;
        return true;
    }
}
