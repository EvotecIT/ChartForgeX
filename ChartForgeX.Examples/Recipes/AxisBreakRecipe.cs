/// <summary>Builds charts whose axes are broken, transposed or inverted on purpose.</summary>
public static class AxisBreakRecipe {
    /// <summary>Gets the variants this recipe draws; each also has a compact form.</summary>
    public static readonly string[] Options = { "axis-break", "axis-break-time", "axis-transposed", "axis-inverted" };

    /// <summary>Creates the selected example.</summary>
    public static Chart Create(string variant = "axis-break", ThemeMode mode = ThemeMode.Light) {
        var option = variant.StartsWith("compact-", StringComparison.Ordinal) ? variant.Substring(8) : variant;
        return option switch {
            // The snippet runner asks every recipe for its "wide" form.
            "axis-break" or "wide" => Requests(),
            // The same chart on its side: the categories, the break and the axis title move with their axes.
            "axis-transposed" => Requests().Transpose(),
            "axis-break-time" => Readings(),
            "axis-inverted" => Ranking(),
            _ => throw new ArgumentOutOfRangeException(nameof(variant))
        };
    }

    // One service handles over ten times the traffic of the others. The break keeps the small columns readable.
    private static Chart Requests() => Chart.Create()
        .XLabels("Search", "Orders", "Billing", "Sign-in", "Reports")
        .AddBar("Requests", new[] { 42d, 65, 88, 1240, 57 }.Select((value, index) => new ChartPoint(index + 1, value)).ToArray())
        .YAxis(axis => axis.Title("Requests per second").Break(120, 1100));

    // Two measurement periods with a three-month shutdown between them.
    private static Chart Readings() {
        var start = new DateTime(2026, 2, 2, 0, 0, 0, DateTimeKind.Utc);
        var days = Enumerable.Range(0, 35).Concat(Enumerable.Range(126, 35));
        return Chart.Create().YAxis(axis => axis.Title("Temperature (°C)"))
            .AddLine("Inlet", days.Select(day => new ChartPoint(start.AddDays(day), Math.Round(19 + 3 * Math.Sin(day / 5d) + day % 3 * .6, 1))).ToArray())
            .XAxis(axis => axis.Break(start.AddDays(36), start.AddDays(125)));
    }

    // Rank 1 is best, so it belongs at the top.
    private static Chart Ranking() {
        ChartPoint[] Weeks(params double[] ranks) => ranks.Select((rank, index) => new ChartPoint(index + 1, rank)).ToArray();
        return Chart.Create().XAxis(axis => axis.Title("Week")).YAxis(axis => axis.Title("Rank").Bounds(.5, 5.5).TickStep(1).Reversed())
            .AddLine("Alpha", Weeks(4, 3, 3, 2, 1, 1)).AddLine("Bravo", Weeks(1, 1, 2, 3, 3, 4)).AddLine("Charlie", Weeks(5, 5, 4, 4, 2, 2));
    }
}
