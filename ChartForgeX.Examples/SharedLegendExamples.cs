using ChartForgeX.Core;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Themes;

/// <summary>Executable examples of one legend for several charts, in a static grid and in an interactive dashboard.</summary>
public static class SharedLegendExamples {
    private static readonly string[] Sites = { "Warsaw", "Berlin", "Paris", "Madrid" };

    /// <summary>Creates a grid that names the requests and their error share once for every site.</summary>
    /// <param name="dark">Whether to use the dark Graphite palette.</param>
    /// <returns>A static grid for SVG, HTML and PNG output.</returns>
    public static ChartGrid CreateGrid(bool dark = false) {
        var grid = ChartGrid.Create().Title("Traffic by site")
            .Subtitle("Requests as columns and the share that failed as a line; the dashed line is each site's average share")
            .Theme(VisualTheme.Graphite()).ThemeMode(dark ? ThemeMode.Dark : ThemeMode.Light)
            .Columns(2).SharedLegend();
        for (var site = 0; site < Sites.Length; site++) grid.Add(Site(site));
        return grid;
    }

    /// <summary>Creates a dashboard whose legend shows or hides a series in every chart.</summary>
    /// <param name="dark">Whether to use the dark Graphite palette.</param>
    /// <returns>A complete interactive HTML page.</returns>
    public static string CreateDashboard(bool dark = false) =>
        Enumerable.Range(0, Sites.Length).Select(site => Site(site).Theme(VisualTheme.Graphite()).ThemeMode(dark ? ThemeMode.Dark : ThemeMode.Light))
            .ToInteractiveHtmlDashboardPage(options => {
                options.PageTitle = "Traffic by site";
                options.SharedLegend = true;
            });

    private static Chart Site(int site) {
        var share = Enumerable.Range(1, 7).Select(day => new ChartPoint(day, Math.Round(1.4 + site * .3 + Math.Sin(day * 1.3 + site) * .9, 2))).ToArray();
        var chart = Chart.Create().Size(480, 300).Title(Sites[site])
            .XLabels("Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun")
            .SecondaryYAxis(axis => axis.Bounds(0, 5))
            .AddBar("Requests", Enumerable.Range(1, 7).Select(day => new ChartPoint(day, 420 + site * 90 + Math.Round(150 * Math.Cos(day * .9 + site)))))
            .AddLine("Failed (%)", share);
        chart.Series[1].ValueAxis = ChartAxisSide.Secondary;
        return chart.AddMeanLine("", share, ChartAxisSide.Secondary);
    }
}
