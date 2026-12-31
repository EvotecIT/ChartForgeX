using System;
using System.Collections.Generic;
using System.Linq;

namespace ChartForgeX.Core;

/// <summary>Summarizes finite values without overflowing, underflowing or cancelling small values between large ones.</summary>
internal static class ChartStatistics {
    /// <summary>Gets the arithmetic mean, which never leaves the range of the values.</summary>
    internal static double Mean(IReadOnlyList<double> values) {
        var scale = Scale(values);
        double sum = 0, correction = 0;
        foreach (var value in values) {
            var scaled = value / scale;
            var next = sum + scaled;
            correction += Math.Abs(sum) >= Math.Abs(scaled) ? sum - next + scaled : scaled - next + sum;
            sum = next;
        }
        return Math.Max(values.Min(), Math.Min(values.Max(), (sum + correction) / values.Count * scale));
    }

    /// <summary>Gets the middle value, or the midpoint of the two middle values.</summary>
    internal static double Median(IEnumerable<double> values) {
        var sorted = values.OrderBy(value => value).ToArray();
        var middle = sorted.Length / 2;
        if (sorted.Length % 2 != 0) return sorted[middle];
        var sum = sorted[middle - 1] + sorted[middle];
        return double.IsInfinity(sum) ? sorted[middle - 1] / 2 + sorted[middle] / 2 : sum / 2;
    }

    /// <summary>Gets the population standard deviation around a mean from <see cref="Mean"/>.</summary>
    internal static double StandardDeviation(IReadOnlyList<double> values, double mean) {
        var scale = Scale(values);
        double squares = 0, drift = 0;
        foreach (var value in values) {
            var deviation = value / scale - mean / scale;
            squares += deviation * deviation;
            drift += deviation;
        }
        // The rounding of the mean leaves a small common drift in every deviation.
        return Math.Sqrt(Math.Max(0, squares - drift * drift / values.Count) / values.Count) * scale;
    }

    /// <summary>Gets a power of two near the largest magnitude, so dividing by it keeps every significant digit.</summary>
    private static double Scale(IReadOnlyList<double> values) {
        var largest = values.Max(value => Math.Abs(value));
        return largest == 0 ? 1 : Math.Pow(2, Math.Max(-1022, Math.Min(1023, Math.Floor(Math.Log(largest, 2)))));
    }
}
