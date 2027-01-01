using System.Linq;
using System.Text.RegularExpressions;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using ChartForgeX.Typography;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class ThemeCharacterTests {
    private static readonly VisualTheme Character = VisualTheme.Graphite().Configure(theme => {
        theme.BarStyle = ChartBarStyle.Solid;
        theme.SeriesStyles = new[] {
            new VisualSeriesStyle(),
            new VisualSeriesStyle(ChartFillPattern.DiagonalForward, ChartMarkerShape.Diamond, new[] { 6d, 3d })
        };
    });

    private static Chart Bars(VisualTheme theme, ChartFillPattern? authored = null) => Chart.Bar("Orders", c => {
        c.Size(480, 280).Theme(theme).Series("North", ChartPoints.FromValues(3, 5)).Series("South", ChartPoints.FromValues(4, 2));
        if (authored.HasValue) c.Series[1].FillPattern(authored.Value);
    });

    [Fact]
    public void SeriesStyles_ReachSvgAndPngAndYieldToTheSeries() {
        var plain = Bars(VisualTheme.Graphite());
        var styled = Bars(Character);
        Assert.NotEqual(plain.ToSvg(), styled.ToSvg());
        Assert.NotEqual(plain.ToPng(), styled.ToPng());
        // The same look authored on the series, and an authored pattern that wins over the theme's.
        var solid = VisualTheme.Graphite().Configure(theme => theme.BarStyle = ChartBarStyle.Solid);
        Assert.Equal(Bars(solid, ChartFillPattern.DiagonalForward).ToPng(), styled.ToPng());
        Assert.Equal(Bars(solid, ChartFillPattern.Crosshatch).ToPng(), Bars(Character, ChartFillPattern.Crosshatch).ToPng());
    }

    [Fact]
    public void Character_RoundTripsThroughJsonAndFontChanges() {
        var restored = VisualTheme.FromJson(Character.WithFontFamily("Georgia, serif").ToJson());
        Assert.Equal(ChartBarStyle.Solid, restored.BarStyle);
        Assert.Equal(Character.SeriesStyles, restored.SeriesStyles);
        Assert.Equal("Georgia, serif", restored.Typography.Family);
    }

    [Fact]
    public void ThemeMarker_ShowsOnTheLineAsInItsLegendKey() {
        Chart Line(VisualTheme theme) => Chart.Line("Orders", c => c.Size(480, 280).Theme(theme)
            .Series("North", ChartPoints.FromValues(3, 5, 4)).Series("South", ChartPoints.FromValues(4, 2, 6)));
        static int Count(Chart chart, string role) => Regex.Matches(chart.ToSvg(), "data-cfx-role=\"" + role + "\"").Count;
        Assert.Equal(1, Count(Line(Character), "legend-swatch-ring"));
        Assert.Equal(3, Count(Line(Character), "marker"));
        // A dash alone asks for no marker on either.
        var dashed = VisualTheme.Graphite().Configure(theme => theme.SeriesStyles = new[] { new VisualSeriesStyle(dash: new[] { 6d, 3d }) });
        Assert.Equal(0, Count(Line(dashed), "legend-swatch-ring"));
        Assert.Equal(0, Count(Line(dashed), "marker"));
        var hidden = Line(Character); hidden.Options.Lines.MarkerMode = ChartLineMarkerMode.None;
        Assert.Equal(0, Count(hidden, "legend-swatch-ring") + Count(hidden, "marker"));
    }

    [Fact]
    public void LayoutDefaults_ComeFromTheThemeAndYieldToTheChart() {
        var theme = VisualTheme.FromJson(VisualTheme.Graphite().Configure(t => {
            t.TitleAlignment = TextAlignment.Center; t.LegendPosition = ChartLegendPosition.Bottom; t.DonutInnerRadiusRatio = .8;
        }).ToJson());
        Chart Donut(VisualTheme look) => Chart.Donut("Spend", c => c.Size(480, 320).Theme(look).XLabels("Cloud", "People").Series("Spend", ChartPoints.FromValues(4, 3)));
        var authored = Donut(VisualTheme.Graphite());
        authored.Options.TitleAlignment = TextAlignment.Center; authored.Options.Legend.Position = ChartLegendPosition.Bottom; authored.Options.Pie.InnerRadiusRatio = .8;
        Assert.Equal(authored.ToPng(), Donut(theme).ToPng());
        Assert.NotEqual(Donut(VisualTheme.Graphite()).ToPng(), Donut(theme).ToPng());
        var own = Donut(theme);
        own.Options.TitleAlignment = TextAlignment.Left; own.Options.Legend.Position = ChartLegendPosition.TopLeft; own.Options.Pie.InnerRadiusRatio = .62;
        var plain = Donut(VisualTheme.Graphite()); plain.Options.Legend.Position = ChartLegendPosition.TopLeft;
        Assert.Equal(plain.ToPng(), own.ToPng());
    }

    [Fact]
    public void AGridThemePlacesTheLegendsOfItsPanels() {
        string Grid(Action<Chart> configure, ChartLegendPosition? themed) {
            var chart = new Chart().Size(420, 300).Line("North", ChartPoints.FromValues(3, 5, 4)).Line("South", ChartPoints.FromValues(2, 4, 6));
            configure(chart);
            return new ChartGrid { Theme = VisualTheme.Graphite().Configure(theme => theme.LegendPosition = themed) }.Add(chart).ToSvg();
        }
        var bottom = Grid(chart => chart.Options.Legend.Position = ChartLegendPosition.Bottom, null);
        var top = Grid(_ => { }, null);
        Assert.NotEqual(top, bottom);
        Assert.Equal(bottom, Grid(_ => { }, ChartLegendPosition.Bottom));
        // The chart's own position wins, and the theme it was made with does not apply inside the grid.
        Assert.Equal(top, Grid(chart => chart.Options.Legend.Position = ChartLegendPosition.TopLeft, ChartLegendPosition.Bottom));
        Assert.Equal(top, Grid(chart => chart.Theme(VisualTheme.Graphite().Configure(theme => theme.LegendPosition = ChartLegendPosition.Bottom)), null));
    }

    [Fact]
    public void MarkerSettingsReturnedToNullAskForNothing() {
        static void Reset(ChartMarkerOptions markers) {
            markers.Enabled = false; markers.Enabled = null; markers.Fill = ChartColor.White; markers.Fill = null;
            markers.StrokeWidth = 2; markers.StrokeWidth = null; markers.Radius = 4; markers.Radius = null;
        }
        static Chart Line(VisualTheme theme) => Chart.Line("Orders", c => c.Size(480, 280).Theme(theme).Series("North", ChartPoints.FromValues(3, 5, 4)));
        var chart = Line(VisualTheme.Graphite()); var plain = chart.ToSvg();
        Reset(chart.Series[0].Markers);
        Assert.Equal(plain, chart.ToSvg());
        var theme = VisualTheme.Graphite().Configure(t => t.Series(ChartSeriesKind.Line, defaults => Reset(defaults.Markers)));
        Assert.Equal(plain, Line(theme).ToSvg());
        Assert.Equal(plain, Line(VisualTheme.FromJson(theme.ToJson())).ToSvg());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnUnfilledRangeStaysVisibleWhenBordersMatchTheCard(bool progress) {
        var theme = VisualTheme.Graphite().Configure(t => { t.Light.Border = t.Light.ElevatedSurface; t.Light.Surface = t.Light.ElevatedSurface; t.Light.Neutral2 = null; });
        var chart = progress ? new Chart().ProgressBars("Done", new[] { new ChartProgressItem("Site", 40) }) : new Chart().Gauge("Used", 72);
        chart.Theme(theme);
        var track = chart.Prepare(VisualExportRequest.ForChart(chart).Context).Scene.Nodes.OfType<VisualSceneMark>().Single(node => node.Role is "gauge-track" or "progress-track");
        var card = theme.Resolve(ThemeMode.Light).ElevatedSurface;
        Assert.True(ChartColorMath.ContrastRatio(ChartColorMath.CompositeOverOpaque(track.Fill!.Value, card), card) > 1.1);
    }

    [Fact]
    public void AShadowLeavesTheTitleHalfOfThePadding() {
        var theme = VisualTheme.Graphite().Configure(t => t.CardShadowOpacity = .25);
        var chart = Chart.Line("Orders", c => c.Size(480, 280).Theme(theme).Series("North", ChartPoints.FromValues(3, 5, 4)));
        var context = VisualExportRequest.ForChart(chart).Context;
        var scene = chart.Prepare(context).Scene;
        var card = scene.Nodes.OfType<VisualSceneRectangle>().Single(node => node.Role == "frame-card").Bounds;
        // The border is centred on the card's edge, which moves the rectangle by up to half a pixel.
        Assert.InRange(card.Left, 0, context.Layout.PaddingEdges.Left / 2 + .5);
        Assert.InRange(card.Top, 0, context.Layout.PaddingEdges.Top / 2 + .5);
    }
}
