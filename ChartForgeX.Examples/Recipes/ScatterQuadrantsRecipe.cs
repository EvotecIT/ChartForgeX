/// <summary>Places proposed work into effort and impact regions.</summary>
public static class ScatterQuadrantsRecipe {
    /// <summary>Creates the selected example without choosing a renderer or export backend.</summary>
    public static Chart Create(string variant = "quadrants", ThemeMode mode = ThemeMode.Light) {
        if (variant is not ("quadrants" or "compact-quadrants")) throw new ArgumentOutOfRangeException(nameof(variant));
        return Quadrants();
    }

    private static Chart Quadrants() {
        var proposed = ChartSeries.CreateScatter(new ChartSeriesId("proposed-work"), "Proposed work", new[] {
            new ChartPoint(1.4, 8.1), new ChartPoint(3.1, 7.3), new ChartPoint(7.2, 8.8),
            new ChartPoint(8.4, 6.8), new ChartPoint(2.5, 2.1), new ChartPoint(6.5, 3.2)
        });
        return new Chart().XAxis(x => x.Bounds(0, 10)).YAxis(y => y.Bounds(0, 10)).DataLabels(false)
            .XAxis(x => x.Title("Effort (days)")).YAxis(y => y.Title("Impact (score)")).Series(proposed)
            .PlotRegion(new(ChartColor.FromHex("#328c68"), xMaximum: 4, yMinimum: 6, label: "Prioritize", opacity: .18))
            .PlotRegion(new(ChartColor.FromHex("#5487b8"), xMinimum: 4, yMinimum: 6, label: "Plan", opacity: .15))
            .PlotRegion(new(ChartColor.FromHex("#ac9148"), xMaximum: 4, yMaximum: 6, label: "Consider", opacity: .13))
            .PlotRegion(new(ChartColor.FromHex("#ba6d67"), xMinimum: 4, yMaximum: 6, label: "Reassess", opacity: .13));
    }
}
