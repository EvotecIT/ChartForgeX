using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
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
}
