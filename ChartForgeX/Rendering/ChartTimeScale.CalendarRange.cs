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
            // FromOADate rounds to a millisecond, which can move the last instant of a period into the next one.
            var local = end < 0 ? ToLocal(end, zone) : DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(
                DateTime.SpecifyKind(ChartDateTime.FromOrderedOaDate(end), DateTimeKind.Utc), zone), DateTimeKind.Unspecified);
            ResolveInstants(start(local), zone, new TimeInterval(TimeUnit.Day, 1), instants);
            return instants.Count == 0 ? double.NegativeInfinity : ChartDateTime.ToOADate(instants[0]);
        } catch (Exception exception) when (exception is ArgumentException or OverflowException) {
            // Earlier than any representable date, so the range covers everything.
            return double.NegativeInfinity;
        }
    }
}
