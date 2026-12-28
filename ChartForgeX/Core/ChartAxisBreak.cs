using System;
using ChartForgeX.Rendering;

namespace ChartForgeX.Core;

/// <summary>One numeric or time range cut out of a Cartesian axis. The drawing closes the range to a narrow, marked gap.</summary>
/// <remarks>Both ends stay on the axis; only values strictly between them are cut. Add breaks through
/// <c>ChartAxis.Break(from, to)</c> and read them from <see cref="ChartAxis.Breaks"/>.</remarks>
public sealed class ChartAxisBreak {
    /// <summary>Creates a break between two finite axis values.</summary>
    /// <param name="from">The last value kept before the break. Time axes use OLE Automation dates holding UTC instants.</param>
    /// <param name="to">The first value kept after the break; greater than <paramref name="from"/>.</param>
    public ChartAxisBreak(double from, double to) {
        if (!ChartMath.IsFinite(from)) throw new ArgumentOutOfRangeException(nameof(from), from, "An axis break must start at a finite value.");
        if (!ChartMath.IsFinite(to)) throw new ArgumentOutOfRangeException(nameof(to), to, "An axis break must end at a finite value.");
        if (to <= from) throw new ArgumentOutOfRangeException(nameof(to), to, "An axis break must end after it starts.");
        From = from; To = to;
    }

    /// <summary>Creates a break between two instants of a time axis.</summary>
    /// <param name="from">The last instant kept before the break.</param>
    /// <param name="to">The first instant kept after the break.</param>
    public ChartAxisBreak(DateTime from, DateTime to) : this(ChartDateTime.ToOADate(from), ChartDateTime.ToOADate(to)) { }

    /// <summary>Gets the last value kept before the break.</summary>
    public double From { get; }

    /// <summary>Gets the first value kept after the break.</summary>
    public double To { get; }

    /// <summary>Whether a value lies strictly inside the range that is not drawn.</summary>
    internal bool Cuts(double value) => value > From && value < To;

    /// <summary>Whether a visible domain reaches both sides of the break, or starts or ends exactly on it.</summary>
    internal bool Within(double minimum, double maximum) => From >= minimum && To <= maximum;
}
