using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class ChartGridSharedLegendTests {
    internal static Chart Panel(string title, params string[] series) {
        var chart = Chart.Create().Size(420, 280).Title(title);
        for (var index = 0; index < series.Length; index++)
            chart.AddLine(series[index], new[] { new ChartPoint(1, 2 + index), new ChartPoint(2, 5 + index), new ChartPoint(3, 3 + index) });
        return chart;
    }

    private static ChartGrid Grid(params Chart[] charts) {
        var grid = ChartGrid.Create().Title("Sites").Columns(2);
        foreach (var chart in charts) grid.Add(chart);
        return grid;
    }

    private static string[] Labels(ChartGrid grid) => grid.Prepare(VisualExportRequest.ForGrid(grid).Context).Regions
        .Where(region => region.Role == "legend").Select(region => region.Label ?? "").ToArray();

    [Theory]
    [InlineData(ChartLegendPosition.TopLeft)]
    [InlineData(ChartLegendPosition.Bottom)]
    public void OneLegendNamesEachSeriesOnceAndPanelsGrowIntoTheSpace(ChartLegendPosition position) {
        var grid = Grid(Panel("Warsaw", "Requests", "Errors"), Panel("Berlin", "Requests", "Errors"));
        Assert.Equal(4, Labels(grid).Length);
        var before = grid.Prepare(VisualExportRequest.ForGrid(grid).Context);
        grid.SharedLegend = true; grid.SharedLegendPosition = position;
        Assert.Equal(new[] { "Requests", "Errors" }, Labels(grid));
        var prepared = grid.Prepare(VisualExportRequest.ForGrid(grid).Context);
        var legend = prepared.Regions.First(region => region.Role == "legend").Bounds;
        var panels = prepared.Regions.Where(region => region.Role == "panel").ToArray();
        Assert.All(panels, panel => Assert.True(position == ChartLegendPosition.Bottom ? legend.Top >= panel.Bounds.Bottom : legend.Bottom <= panel.Bounds.Top));
        // The page grows by the legend, so panels keep the height they had.
        Assert.Equal(before.Regions.First(region => region.Role == "panel").Bounds.Height, panels[0].Bounds.Height, 3);
        // The names belong to no single panel, so nothing links them to one panel's series.
        var entries = XDocument.Parse(prepared.ToSvg("shared")).Descendants().Where(node => (string?)node.Attribute("data-cfx-role") == "legend-entry").ToArray();
        Assert.Equal(2, entries.Length);
        Assert.All(entries, entry => Assert.Equal("", (string?)entry.Attribute("data-cfx-series-key")));
        Assert.NotEqual(before.ToPng(), prepared.ToPng());
    }

    [Fact]
    public void EntriesThatLookDifferentStaySeparate() {
        var dashed = Panel("Dashed", "Requests");
        dashed.Series[0].StrokeStyle = new ChartStrokeStyle(dash: new[] { 6d, 4d });
        var recolored = Panel("Recolored", "Requests");
        recolored.Series[0].Color = ChartColor.FromHex("#AA3300");
        var grid = Grid(Panel("Plain", "Requests").Legend(true), dashed.Legend(true), recolored.Legend(true), Panel("Same", "Requests").Legend(true));
        grid.SharedLegend = true;
        Assert.Equal(new[] { "Requests", "Requests", "Requests" }, Labels(grid));
    }

    [Theory]
    [InlineData("shape", 2)]
    [InlineData("size", 2)]
    [InlineData("band", 2)]
    [InlineData("same", 1)]
    public void AuthoredKeysThatLookDifferentStaySeparate(string difference, int expected) {
        Chart Site(bool changed) {
            var chart = Panel(changed ? "Berlin" : "Warsaw", "Requests").Legend(true);
            var legend = chart.Options.Legend;
            legend.KeyShape = ChartLegendKeyShape.Marker;
            chart.Series[0].Markers.Shape = changed && difference == "shape" ? ChartMarkerShape.Diamond : ChartMarkerShape.Triangle;
            legend.KeySize = changed && difference == "size" ? 16 : 10;
            if (difference == "band") {
                chart.Series[0].ShowInLegend = false;
                legend.Items.Add(ChartLegendItem.Band("Target", ChartColor.FromHex("#AA3300"), changed ? .5 : .2));
            }
            return chart;
        }
        var grid = Grid(Site(false), Site(true)); grid.SharedLegend = true;
        Assert.Equal(expected, Labels(grid).Length);
        // A dashboard shows the keys as its charts draw them.
        var html = new[] { Site(false), Site(true) }.ToInteractiveHtmlDashboardPage(options => options.SharedLegend = true);
        var items = html.Split("class=\"cfx-dashboard-legend__item\"").Skip(1).Select(item => item[..item.IndexOf("</svg>", StringComparison.Ordinal)]).ToArray();
        Assert.Equal(expected, items.Length);
        Assert.Equal(expected, items.Distinct().Count());
        Assert.All(items, item => Assert.Contains("currentColor", item));
    }

    [Fact]
    public void GaugesWithoutALegendAddNoSharedEntry() {
        var gauge = Chart.Create().Size(420, 280).Title("Load").AddGauge("Load", 40);
        var grid = Grid(Panel("Warsaw", "Requests", "Errors"), gauge); grid.SharedLegend = true;
        Assert.Equal(new[] { "Requests", "Errors" }, Labels(grid));
    }

    [Fact]
    public void LegendsWithValuesStayInTheirPanelAndHiddenOnesStayOut() {
        var pie = Chart.Create().Size(420, 280).Title("Share").XLabels("Open", "Closed").AddPie("Tickets", ChartPoints.FromValues(3, 7));
        var hidden = Panel("Quiet", "Internal", "Hidden").Legend(false);
        var grid = Grid(Panel("Warsaw", "Requests", "Errors"), pie, hidden);
        var own = Labels(Grid(pie));
        Assert.NotEmpty(own);
        grid.SharedLegend = true;
        Assert.Equal(new[] { "Requests", "Errors" }.Concat(own), Labels(grid));
    }

    [Fact]
    public void PagesKeepTheOptionAndSidePositionsAreRefused() {
        var grid = Grid(Panel("One", "Requests", "Errors"), Panel("Two", "Requests", "Latency"));
        grid.SharedLegend = true; grid.SharedLegendPosition = ChartLegendPosition.Bottom;
        var pages = grid.Paginate(1);
        Assert.Equal(new[] { "Requests", "Latency" }, Labels(pages[1].Grid));
        Assert.All(pages, page => Assert.Equal(ChartLegendPosition.Bottom, page.Grid.SharedLegendPosition));
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.SharedLegendPosition = ChartLegendPosition.Right);
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.SharedLegendPosition = (ChartLegendPosition)99);
    }

    [Fact]
    public void DashboardNamesEachSeriesOnceAndTogglesOnlyWhenReadersMay() {
        var charts = new[] { Panel("Warsaw", "Requests", "Errors"), Panel("Berlin", "Errors", "Latency").Legend(l => l.Position(ChartLegendPosition.Right)), Panel("Paris", "Requests", "Errors") };
        Assert.DoesNotContain("<div class=\"cfx-dashboard-legend\"", charts.ToInteractiveHtmlDashboardPage());
        var html = charts.ToInteractiveHtmlDashboardPage(options => options.SharedLegend = true);
        Assert.Contains("data-cfx-entries=\"0/series-0 2/series-0\"", html);
        Assert.Contains("data-cfx-entries=\"0/series-1 2/series-1\"", html);
        Assert.Contains("data-cfx-legend-panel=\"0:", html); Assert.Contains("data-cfx-legend-panel=\"2:", html);
        Assert.DoesNotContain("data-cfx-legend-panel=\"1:", html);
        var readOnly = charts.ToInteractiveHtmlDashboardPage(options => {
            options.Runtime = HtmlChartRuntime.Standalone; options.SharedLegend = true; options.Interaction.Features = ChartInteractionFeatures.Tooltips;
            options.Localization[HtmlChartText.Legend] = "Legenda";
        });
        Assert.Contains("aria-label=\"Legenda\"", readOnly);
        Assert.Contains("<span class=\"cfx-dashboard-legend__item\"", readOnly);
        Assert.DoesNotContain("<button type=\"button\" class=\"cfx-dashboard-legend__item\"", readOnly);
        Assert.DoesNotContain("data-cfx-feature=\"shared-legend\"", readOnly);
    }

    [Fact]
    public void DashboardKeysFollowTheViewersColorScheme() {
        var charts = new[] { Panel("Warsaw", "Requests", "Errors").ThemeMode(ThemeMode.Auto), Panel("Berlin", "Requests", "Errors").ThemeMode(ThemeMode.Auto) };
        var theme = charts[0].Options.Theme; var html = charts.ToInteractiveHtmlDashboardPage(options => options.SharedLegend = true);
        foreach (var (mode, name) in new[] { (ThemeMode.Light, "light"), (ThemeMode.Dark, "dark") })
            foreach (var color in theme.Resolve(mode).Palette.Take(2)) Assert.Contains("class=\"cfx-dashboard-key-" + name + "\" aria-hidden=\"true\" style=\"color:" + color.ToCss() + "\"", html);
        // Everything in a key follows, such as the surface showing between the lines of a pattern.
        Chart Striped() { var chart = Chart.Create().Size(420, 280).ThemeMode(ThemeMode.Auto).Legend(true).AddBar("Errors", ChartPoints.FromValues(2, 5)); chart.Series[0].FillPattern = ChartFillPattern.DiagonalForward; return chart; }
        var keys = new[] { Striped(), Striped() }.ToInteractiveHtmlDashboardPage(options => options.SharedLegend = true).Split("class=\"cfx-dashboard-key-");
        Assert.Equal(3, keys.Length);
        Assert.Contains(theme.Resolve(ThemeMode.Light).Surface.ToCss(), keys[1][..keys[1].IndexOf("</svg>", StringComparison.Ordinal)]);
        Assert.Contains(theme.Resolve(ThemeMode.Dark).Surface.ToCss(), keys[2][..keys[2].IndexOf("</svg>", StringComparison.Ordinal)]);
    }

    [Fact]
    public void ComparingLegendsNeverFormatsEntriesTwice() {
        var calls = 0;
        string Render(bool compared) { calls = 0; var chart = Panel("Warsaw", "Requests", "Errors"); chart.Options.Legend.ItemFormatter = item => { calls++; return item.Label; };
            return compared ? chart.ToInteractiveHtmlFragmentWithoutAssets() : chart.ToSvg(); }
        Render(false); var plain = calls;
        Assert.DoesNotContain("data-cfx-legend-keys", Render(true)); Assert.Equal(plain, calls);
        Assert.Contains("data-cfx-legend-keys", Panel("Warsaw", "Requests", "Errors").ToInteractiveHtmlFragmentWithoutAssets());
    }

    [Theory]
    [InlineData(ChartLegendKeyShape.Auto)]
    [InlineData(ChartLegendKeyShape.Square)]
    public void KeysOfPanelsWithTheirOwnThemeKeepIt(ChartLegendKeyShape shape) {
        var chart = Chart.Create().Size(420, 280).ThemeMode(ThemeMode.Dark).Legend(true).AddBar("Errors", ChartPoints.FromValues(2, 5));
        chart.Series[0].FillPattern = ChartFillPattern.DiagonalForward; chart.Options.Legend.KeyShape = shape;
        var grid = Grid(chart); grid.SharedLegend = true;
        var light = grid.Theme.Resolve(ThemeMode.Light).Surface; var dark = chart.Options.Theme.Resolve(ThemeMode.Dark).Surface;
        string Key() => XDocument.Parse(grid.ToSvg("keys")).Descendants().Single(node => (string?)node.Attribute("data-cfx-role") == "legend-entry").ToString();
        Assert.Contains(light.ToCss(), Key());
        grid.UsePanelThemes = true;
        // Neither the grid's colours nor its variables reach the lines of the pattern.
        grid.SvgColorVariables = new SvgColorVariables().Add("--outer-surface", dark, SvgColorRole.Surface);
        Assert.Contains(dark.ToCss(), Key()); Assert.DoesNotContain(light.ToCss(), Key()); Assert.DoesNotContain("--outer-surface", Key());
    }

    [Fact]
    public void KeysFollowTheColorVariablesOfTheirChart() {
        var blue = ChartColor.FromHex("#0055AA");
        Chart Mapped(string title, string? variable) {
            var chart = Panel(title, "Requests").Legend(true); chart.Series[0].Color = blue;
            return variable == null ? chart : chart.SvgColorVariables(new SvgColorVariables().Add(variable, blue));
        }
        string Dashboard(params Chart[] charts) => charts.ToInteractiveHtmlDashboardPage(options => options.SharedLegend = true);
        int Entries(string html) => html.Split("class=\"cfx-dashboard-legend__item\"").Length - 1;
        var html = Dashboard(Mapped("One", "--site-a"), Mapped("Two", "--site-a"));
        Assert.Equal(1, Entries(html));
        Assert.Contains("style=\"color:var(--site-a, " + blue.ToCss() + ")\"", html);
        // The same colour here, but the page may give each variable another one.
        Assert.Equal(2, Entries(Dashboard(Mapped("One", "--site-a"), Mapped("Two", "--site-b"))));
        Assert.Equal(2, Entries(Dashboard(Mapped("One", "--site-a"), Mapped("Two", null))));
        // A page that maps the colours decides what they are in dark mode.
        Assert.DoesNotContain("class=\"cfx-dashboard-key-dark\"", Dashboard(Panel("One", "Requests").Legend(true).ThemeMode(ThemeMode.Auto).SvgColorVariables(SvgColorVariables.SharedRoles())));
        var grid = Grid(Mapped("One", "--site-a"), Mapped("Two", "--site-b")); grid.SharedLegend = true;
        Assert.Equal(new[] { "Requests" }, Labels(grid));
        grid.UsePanelThemes = true;
        Assert.Equal(new[] { "Requests", "Requests" }, Labels(grid));
        Assert.Contains("--site-b", XDocument.Parse(grid.ToSvg("keys")).Descendants().Last(node => (string?)node.Attribute("data-cfx-role") == "legend-entry").ToString());
    }

    [Fact]
    public void AuthoredItemsDontTakeOverTheButtonOfASeries() {
        var color = ChartColor.FromHex("#0055AA");
        Chart Marked(string title, string series) {
            var chart = Panel(title, series).Legend(true); chart.Series[0].Color = color; chart.Series[0].Markers.Shape = ChartMarkerShape.Triangle;
            chart.Options.Legend.KeyShape = ChartLegendKeyShape.Marker; return chart;
        }
        var html = new[] { Marked("One", "Errors").AddLegendItem(ChartLegendItem.Marker("Requests", color, ChartMarkerShape.Triangle)), Marked("Two", "Requests") }.ToInteractiveHtmlDashboardPage(options => {
            options.Runtime = HtmlChartRuntime.Full; options.SharedLegend = true; options.Interaction.Features |= ChartInteractionFeatures.LegendToggles;
        });
        Assert.Contains("data-cfx-entries=\"1/series-0\"", html);
        Assert.Contains("<span class=\"cfx-dashboard-legend__item\"", html);
    }

    [Fact]
    public void DashboardEntriesMatchInBothColorSchemes() {
        var theme = VisualTheme.Graphite();
        var red = ChartColor.FromHex("#CC2200");
        var other = theme.WithPalette(ThemeMode.Dark, red, red);
        Chart Site(string title, VisualTheme palette, ThemeMode mode) => Panel(title, "Requests").Legend(true).Theme(palette).ThemeMode(mode);
        int Entries(params Chart[] charts) => charts.ToInteractiveHtmlDashboardPage(options => options.SharedLegend = true).Split("class=\"cfx-dashboard-legend__item\"").Length - 1;
        Assert.Equal(1, Entries(Site("One", theme, ThemeMode.Auto), Site("Two", theme, ThemeMode.Auto)));
        // The same blue in light mode, but one of them turns red in dark mode.
        Assert.Equal(2, Entries(Site("One", theme, ThemeMode.Auto), Site("Two", other, ThemeMode.Auto)));
        Assert.Equal(2, Entries(Site("One", other, ThemeMode.Light), Site("Two", other, ThemeMode.Auto)));
        // A page that stays light still shows the dark colour of a chart that doesn't.
        var html = new[] { Site("One", theme, ThemeMode.Light), Site("Two", other, ThemeMode.Auto) }.ToInteractiveHtmlDashboardPage(options => options.SharedLegend = true);
        Assert.Contains("class=\"cfx-dashboard-key-dark\" aria-hidden=\"true\" style=\"color:" + red.ToCss() + "\"", html);
    }
}
