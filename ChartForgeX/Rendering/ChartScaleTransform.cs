using System;
using ChartForgeX.Core;

namespace ChartForgeX.Rendering;

internal static class ChartScaleTransform {
    private const double SmallRatio = 1e-8;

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
                var ratio = Math.Abs(value) / axis.SymmetricLogarithmThreshold;
                // Adding one would lose a ratio this small; the curve is a straight line there.
                return Math.Sign(value) * (ratio < SmallRatio ? (ratio - ratio * ratio / 2) / Math.Log(axis.LogarithmBase) : Logarithm(1 + ratio, axis));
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
                var exponent = Math.Abs(value) * Math.Log(axis.LogarithmBase);
                return Math.Sign(value) * axis.SymmetricLogarithmThreshold
                    * (exponent < SmallRatio ? exponent + exponent * exponent / 2 : Math.Pow(axis.LogarithmBase, Math.Abs(value)) - 1);
            default:
                return value;
        }
    }

    /// <summary>Keeps the established base-ten arithmetic exact while allowing an authored logarithm base.</summary>
    internal static double Logarithm(double value, ChartAxis axis) => axis.LogarithmBase == 10 ? Math.Log10(value) : Math.Log(value, axis.LogarithmBase);
}
