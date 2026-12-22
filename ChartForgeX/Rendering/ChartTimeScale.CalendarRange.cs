using System;
using System.Collections.Generic;
using ChartForgeX.Primitives;

namespace ChartForgeX.Rendering;

internal static partial class ChartTimeScale {
    /// <summary>Resolves the instant a calendar range starts, given its start on the display zone's clock.</summary>
    /// <remarks>A start the clocks skip becomes the first instant after the change; a repeated one is its first occurrence.</remarks>
    internal static double CalendarStart(double end, TimeZoneInfo? timeZone, Func<DateTime, DateTime> start) {
        var zone = timeZone ?? TimeZoneInfo.Utc; var instants = new List<DateTime>(2);
        try {
            ResolveInstants(start(ToLocal(end, zone)), zone, new TimeInterval(TimeUnit.Day, 1), instants);
            return instants.Count == 0 ? double.NegativeInfinity : ChartDateTime.ToOADate(instants[0]);
        } catch (Exception exception) when (exception is ArgumentException or OverflowException) {
            // Earlier than any representable date, so the range covers everything.
            return double.NegativeInfinity;
        }
    }
}
