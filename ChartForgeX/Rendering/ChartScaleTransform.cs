using System;
using ChartForgeX.Core;

namespace ChartForgeX.Rendering;

internal static class ChartScaleTransform {
    public static double Normalize(double value, double minimum, double maximum, ChartAxis axis) {
        return Normalize(Forward(value, axis), Bound(minimum, axis, false), Bound(maximum, axis, true), axis.Reversed);
    }

    internal static double Normalize(double value, double minimum, double maximum, bool reversed) {
        var ratio = ChartMath.Normalize(value, minimum, maximum);
        return reversed ? 1 - ratio : ratio;
    }

    /// <summary>Calendar bands enclose a source window by complete units while marks remain at band centers.</summary>
    internal static double Bound(double value, ChartAxis axis, bool maximum, bool? maximumInclusive = null) => axis.Scale == ChartScaleKind.Time && axis.PreparedTimeDomain is { } domain
        ? domain.Bound(value, maximum, maximumInclusive ?? MaximumInclusive(axis, value)) : Forward(value, axis);
    internal static bool MaximumInclusive(ChartAxis axis, double maximum) => axis.PreparedViewportWindow is not { } window
        || window.Maximum != maximum || window.MaximumInclusive;
    internal static double InverseBound(double value, ChartAxis axis, bool maximum) => axis.Scale == ChartScaleKind.Time && axis.PreparedTimeDomain is { } domain
        ? domain.InverseBound(value, maximum) : Inverse(value, axis);

    /// <summary>Maps a source value to the axis's evenly spaced coordinate, with every break closed to its marked gap.</summary>
    public static double Forward(double value, ChartAxis axis) => axis.HasBreaks
        ? ChartAxisBreakMap.For(axis).Close(Scale(value, axis)) : Scale(value, axis);

    /// <summary>Returns the source value of a coordinate. A coordinate inside a break gap reads its nearer kept end.</summary>
    public static double Inverse(double value, ChartAxis axis) => axis.HasBreaks
        ? ChartAxisBreakMap.For(axis).Source(value, axis) : Unscale(value, axis);

    /// <summary>Applies the scale alone, without breaks.</summary>
    internal static double Scale(double value, ChartAxis axis) {
        if (axis.Scale == ChartScaleKind.Time && axis.PreparedTimeDomain is { } domain) return domain.Forward(value);
        if (axis.Scale == ChartScaleKind.Time && axis.TimeSessions != null) return axis.TimeSessions.Forward(value);
        switch (axis.Scale) {
            case ChartScaleKind.Logarithmic:
                if (!axis.IsInLogarithmicDomain(value)) throw new InvalidOperationException("Logarithmic axes require " + axis.LogarithmicDomainName + " source values and bounds.");
                return axis.LogarithmicDomain == ChartLogarithmicDomain.Negative ? -Logarithm(-value, axis) : Logarithm(value, axis);
            case ChartScaleKind.SymmetricLogarithmic:
                return Math.Sign(value) * SymmetricLogarithm(Math.Abs(value), axis);
            default:
                return value;
        }
    }

    internal static double Unscale(double value, ChartAxis axis) {
        if (axis.Scale == ChartScaleKind.Time && axis.PreparedTimeDomain is { } domain) return domain.Inverse(value);
        if (axis.Scale == ChartScaleKind.Time && axis.TimeSessions != null) return axis.TimeSessions.Inverse(value);
        switch (axis.Scale) {
            case ChartScaleKind.Logarithmic:
                return axis.LogarithmicDomain == ChartLogarithmicDomain.Negative ? -Math.Pow(axis.LogarithmBase, -value) : Math.Pow(axis.LogarithmBase, value);
            case ChartScaleKind.SymmetricLogarithmic:
                return Math.Sign(value) * SymmetricPower(Math.Abs(value), axis);
            default:
                return value;
        }
    }

    /// <summary>Maps a magnitude to log(1 + magnitude / threshold) without losing magnitudes far below or above the threshold.</summary>
    private static double SymmetricLogarithm(double magnitude, ChartAxis axis) {
        var ratio = magnitude / axis.SymmetricLogarithmThreshold;
        if (double.IsInfinity(ratio)) return Logarithm(magnitude, axis) - Logarithm(axis.SymmetricLogarithmThreshold, axis);
        var sum = 1 + ratio;
        if (ratio >= 1) return Logarithm(sum, axis);
        // The quotient restores the digits that adding one rounded away.
        return sum == 1 ? ratio / Math.Log(axis.LogarithmBase) : Logarithm(sum, axis) * (ratio / (sum - 1));
    }

    /// <summary>Reverses <see cref="SymmetricLogarithm"/> with the same care for very small and very large coordinates.</summary>
    private static double SymmetricPower(double coordinate, ChartAxis axis) {
        var exponent = coordinate * Math.Log(axis.LogarithmBase);
        if (exponent < .5) {
            var power = Math.Exp(exponent);
            return axis.SymmetricLogarithmThreshold * (power == 1 ? exponent : (power - 1) * (exponent / Math.Log(power)));
        }
        var ratio = Math.Pow(axis.LogarithmBase, coordinate) - 1;
        return double.IsInfinity(ratio) ? Math.Pow(axis.LogarithmBase, coordinate + Logarithm(axis.SymmetricLogarithmThreshold, axis))
            : axis.SymmetricLogarithmThreshold * ratio;
    }

    /// <summary>Keeps the established base-ten arithmetic exact while allowing an authored logarithm base.</summary>
    internal static double Logarithm(double value, ChartAxis axis) => axis.LogarithmBase == 10 ? Math.Log10(value) : Math.Log(value, axis.LogarithmBase);
}
