using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;

namespace ChartForgeX.Core;

public sealed partial class Chart {
    /// <summary>Adds bubble observations projected once from typed rows. Selectors are evaluated during ingestion; later row changes do not edit the series.</summary>
    public Chart Bubble<T>(string name, IEnumerable<T> rows, Func<T, ChartBubble> observation, ChartColor? color = null) {
        if (rows == null) throw new ArgumentNullException(nameof(rows));
        if (observation == null) throw new ArgumentNullException(nameof(observation));
        return Bubble(name, rows.Select(observation), color);
    }

    /// <summary>Adds candlestick observations projected once from typed rows. Selectors are evaluated during ingestion; later row changes do not edit the series.</summary>
    public Chart Candlestick<T>(string name, IEnumerable<T> rows, Func<T, ChartCandlestick> observation, ChartColor? color = null) {
        if (rows == null) throw new ArgumentNullException(nameof(rows));
        if (observation == null) throw new ArgumentNullException(nameof(observation));
        return Candlestick(name, rows.Select(observation), color);
    }

    /// <summary>Adds ohlc observations projected once from typed rows. Selectors are evaluated during ingestion; later row changes do not edit the series.</summary>
    public Chart Ohlc<T>(string name, IEnumerable<T> rows, Func<T, ChartCandlestick> observation, ChartColor? color = null) {
        if (rows == null) throw new ArgumentNullException(nameof(rows));
        if (observation == null) throw new ArgumentNullException(nameof(observation));
        return Ohlc(name, rows.Select(observation), color);
    }

    /// <summary>Adds rangeband observations projected once from typed rows. Selectors are evaluated during ingestion; later row changes do not edit the series.</summary>
    public Chart RangeBand<T>(string name, IEnumerable<T> rows, Func<T, ChartRangeBand> observation, ChartColor? color = null) {
        if (rows == null) throw new ArgumentNullException(nameof(rows));
        if (observation == null) throw new ArgumentNullException(nameof(observation));
        return RangeBand(name, rows.Select(observation), color);
    }

    /// <summary>Adds rangearea observations projected once from typed rows. Selectors are evaluated during ingestion; later row changes do not edit the series.</summary>
    public Chart RangeArea<T>(string name, IEnumerable<T> rows, Func<T, ChartRangeBand> observation, ChartColor? color = null, bool smooth = true) {
        if (rows == null) throw new ArgumentNullException(nameof(rows));
        if (observation == null) throw new ArgumentNullException(nameof(observation));
        return RangeArea(name, rows.Select(observation), color, smooth);
    }

    /// <summary>Adds rangebar observations projected once from typed rows. Selectors are evaluated during ingestion; later row changes do not edit the series.</summary>
    public Chart RangeBar<T>(string name, IEnumerable<T> rows, Func<T, ChartInterval> observation, ChartColor? color = null) {
        if (rows == null) throw new ArgumentNullException(nameof(rows));
        if (observation == null) throw new ArgumentNullException(nameof(observation));
        return RangeBar(name, rows.Select(observation), color);
    }

    /// <summary>Adds errorbar observations projected once from typed rows. Selectors are evaluated during ingestion; later row changes do not edit the series.</summary>
    public Chart ErrorBar<T>(string name, IEnumerable<T> rows, Func<T, ChartErrorBar> observation, ChartColor? color = null) {
        if (rows == null) throw new ArgumentNullException(nameof(rows));
        if (observation == null) throw new ArgumentNullException(nameof(observation));
        return ErrorBar(name, rows.Select(observation), color);
    }

    /// <summary>Adds boxplot observations projected once from typed rows. Selectors are evaluated during ingestion; later row changes do not edit the series.</summary>
    public Chart BoxPlot<T>(string name, IEnumerable<T> rows, Func<T, ChartBoxPlot> observation, ChartColor? color = null) {
        if (rows == null) throw new ArgumentNullException(nameof(rows));
        if (observation == null) throw new ArgumentNullException(nameof(observation));
        return BoxPlot(name, rows.Select(observation), color);
    }

    /// <summary>Adds dumbbell observations projected once from typed rows. Selectors are evaluated during ingestion; later row changes do not edit the series.</summary>
    public Chart Dumbbell<T>(string name, IEnumerable<T> rows, Func<T, ChartDumbbell> observation, ChartColor? color = null) {
        if (rows == null) throw new ArgumentNullException(nameof(rows));
        if (observation == null) throw new ArgumentNullException(nameof(observation));
        return Dumbbell(name, rows.Select(observation), color);
    }

    /// <summary>Adds differencearea observations projected once from typed rows. Selectors are evaluated during ingestion; later row changes do not edit the series.</summary>
    public Chart DifferenceArea<T>(string name, IEnumerable<T> rows, Func<T, ChartDifferencePoint> observation, ChartColor? color = null) {
        if (rows == null) throw new ArgumentNullException(nameof(rows));
        if (observation == null) throw new ArgumentNullException(nameof(observation));
        return DifferenceArea(name, rows.Select(observation), color);
    }

}
