using System;
using System.Collections.Generic;

namespace ChartForgeX.Rendering;

internal static class ChartMath {
    internal static double Normalize(double value, double minimum, double maximum) {
        if (!IsFinite(value) || !IsFinite(minimum) || !IsFinite(maximum) || maximum <= minimum) return 0.5;
        var directSpan = maximum - minimum;
        var directOffset = value - minimum;
        if (IsFinite(directSpan) && IsFinite(directOffset)) return directOffset / directSpan;
        var scale = Math.Max(Math.Abs(value), Math.Max(Math.Abs(minimum), Math.Abs(maximum)));
        if (scale == 0) return 0.5;
        var normalizedMinimum = minimum / scale;
        var normalizedMaximum = maximum / scale;
        var span = normalizedMaximum - normalizedMinimum;
        if (!IsFinite(span) || span <= 0) return 0.5;
        return (value / scale - normalizedMinimum) / span;
    }

    /// <summary>Interpolates finite range endpoints without overflowing their span, preserving both endpoints exactly.</summary>
    internal static double InterpolateRange(double minimum, double maximum, double ratio) {
        if (ratio <= 0) return minimum;
        if (ratio >= 1) return maximum;
        var span = maximum - minimum;
        return IsFinite(span) ? minimum + span * ratio : minimum * (1 - ratio) + maximum * ratio;
    }

    /// <summary>Uses the range interpolation contract inside the window and linear extrapolation outside it.</summary>
    internal static double InterpolateOrExtrapolateRange(double minimum, double maximum, double ratio) {
        if (ratio >= 0 && ratio <= 1) return InterpolateRange(minimum, maximum, ratio);
        var span = maximum - minimum;
        var result = IsFinite(span) ? minimum + span * ratio : minimum * (1 - ratio) + maximum * ratio;
        if (IsFinite(result)) return result;
        // Cancellation can yield a finite extrapolation even when the unscaled product overflows.
        var scale = Math.Max(Math.Abs(minimum), Math.Abs(maximum));
        return (minimum / scale + (maximum / scale - minimum / scale) * ratio) * scale;
    }

    /// <summary>
    /// Returns the divisor that keeps sums and squares of the values finite and above zero: 1 for ordinary numbers,
    /// so they are calculated as they are, otherwise a power of two near the largest magnitude, which keeps every digit.
    /// </summary>
    internal static double ComputationScale(IEnumerable<double> values) {
        var largest = 0d;
        foreach (var value in values) largest = Math.Max(largest, Math.Abs(value));
        return largest == 0 || largest >= 1e-100 && largest <= 1e100 ? 1
            : Math.Pow(2, Math.Max(-1022, Math.Min(1023, Math.Floor(Math.Log(largest, 2)))));
    }

    internal static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    /// <summary>Gets the preceding finite-double boundary for a closed transport of a half-open interval.</summary>
    internal static double PreviousRepresentable(double value) => value == 0 ? -double.Epsilon
        : BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(value) + (value > 0 ? -1 : 1));

    internal static (double Minimum, double Maximum) ResolveFiniteLaneWindow(double minimum, double maximum, bool minimumExplicit, bool maximumExplicit) {
        if (IsFinite(minimum) && IsFinite(maximum) && maximum > minimum) return (minimum, maximum);
        if (maximumExplicit && !minimumExplicit) {
            var earlier = maximum - Math.Max(1.0 / 24.0, Math.Abs(maximum) * 1e-12);
            if (!IsFinite(earlier) || !(earlier < maximum))
                throw new ArgumentOutOfRangeException(nameof(maximum), maximum, "The upper axis bound cannot form a finite visible window.");
            return (earlier, maximum);
        }

        if (minimumExplicit && !maximumExplicit) {
            var later = minimum + Math.Max(1.0 / 24.0, Math.Abs(minimum) * 1e-12);
            if (!IsFinite(later) || !(later > minimum))
                throw new ArgumentOutOfRangeException(nameof(minimum), minimum, "The lower axis bound cannot form a finite visible window.");
            return (minimum, later);
        }

        if (minimumExplicit && maximumExplicit)
            throw new ArgumentOutOfRangeException(nameof(maximum), maximum, "The axis bounds must form a finite visible window.");
        if (!IsFinite(minimum) || !IsFinite(maximum)) return (0, 1);

        var step = Math.Max(1.0 / 24.0, Math.Abs(minimum) * 1e-12);
        var upper = minimum + step;
        if (IsFinite(upper) && upper > minimum) return (minimum, upper);
        var lower = minimum - step;
        if (IsFinite(lower) && lower < minimum) return (lower, minimum);
        throw new ArgumentOutOfRangeException(nameof(minimum), minimum, "The lane values cannot form a finite visible window.");
    }

    internal static bool SameCoordinate(double left, double right) {
        if (left == right) return true;
        if (!IsFinite(left) || !IsFinite(right)) return false;
        var magnitude = Math.Max(Math.Abs(left), Math.Abs(right));
        if (magnitude == 0) return false;
        var bits = BitConverter.DoubleToInt64Bits(magnitude);
        var next = BitConverter.Int64BitsToDouble(bits + 1);
        var tolerance = next - magnitude;
        return IsFinite(tolerance) && Math.Abs(left - right) <= tolerance * 4;
    }
}
