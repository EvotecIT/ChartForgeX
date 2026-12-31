using System;
using ChartForgeX;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Rendering;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void AxisVisibilityCanBeConfiguredIndependently() {
        var horizontal = new Chart()
            .Size(520, 320)
            .XAxis(x => x.Title("Score").Visible(false))
            .ShowAxisLines(false)
            .Legend(false)
            .XLabels("Awareness", "Preference")
            .HorizontalBar("Metric", Points(82, 64));
        var horizontalSvg = horizontal.ToSvg();
        Assert(horizontal.Options.ShowAxes && !horizontal.Options.XAxis.Visible && horizontal.Options.YAxis.Visible && !horizontal.Options.ShowAxisLines, "Axis visibility should support hiding one axis while keeping the other and suppressing axis rules separately.");
        Assert(horizontalSvg.Contains(">Awareness</text>", StringComparison.Ordinal), "Hiding the x-axis should keep horizontal bar category labels visible.");
        Assert(!horizontalSvg.Contains(">Score</text>", StringComparison.Ordinal), "Hiding the x-axis should suppress x-axis titles.");
        Assert(horizontal.ToPng().Length > 64, "Independent axis visibility should render PNG output.");

        var vertical = new Chart()
            .Size(520, 320)
            .YAxis(y => y.Title("Count").Visible(false))
            .Bar("Values", Points(12, 24));
        var verticalSvg = vertical.ToSvg();
        Assert(!verticalSvg.Contains(">Count</text>", StringComparison.Ordinal), "Hiding the y-axis should suppress y-axis titles.");
        Assert(verticalSvg.Contains("data-cfx-role=\"axis-x-label\"", StringComparison.Ordinal), "Hiding the y-axis should keep x-axis labels visible.");
        Assert(vertical.ToPng().Length > 64, "Independent y-axis visibility should render PNG output.");

        var theme = VisualTheme.Graphite();
        theme = theme.Configure(builder => { builder.Light.Axis = builder.Dark.Axis = ChartColor.FromHex("#FF00FF"); });
        var independentRules = new Chart()
            .Size(360, 220)
            .Theme(theme)
            .ShowGrid(false)
            .Legend(false)
            .Line("Values", Points(12, 24));
        independentRules.Options.XAxis.ShowLine = false;
        independentRules.Options.YAxis.ShowLine = true;
        var independentRulesSvg = VisualSceneSvgRenderer.WithoutTextures(independentRules.ToSvg());
        Assert(CountOccurrences(independentRulesSvg, "stroke=\"#FF00FF\"") == 1, "Disabling one axis rule should not suppress independently enabled axis rules.");
        Assert(independentRules.ToPng().Length > 64, "Independent SVG and PNG axis-rule visibility should stay aligned.");

        var horizontalRules = new Chart()
            .Size(420, 260)
            .Theme(theme)
            .ShowGrid(false)
            .Legend(false)
            .XAxis(x => x.Visible(false))
            .HorizontalBar("Change", Points(-40, 40));
        horizontalRules.Options.XAxis.ShowLine = false;
        horizontalRules.Options.YAxis.ShowLine = true;
        var horizontalPrepared = horizontalRules.Prepare(VisualExportRequest.ForChart(horizontalRules).Context);
        var categoryRule = horizontalPrepared.Scene.Nodes.OfType<VisualSceneLine>().Single(node => node.Role == "axis-y");
        Assert(categoryRule.Start.X == categoryRule.End.X && categoryRule.End.Y - categoryRule.Start.Y > 80,
            "The visible category y-axis should retain its vertical rule when horizontal value-axis labels are hidden.");
        Assert(!horizontalPrepared.Scene.Nodes.Any(node => node.Role == "axis-x"), "The independently hidden value-axis rule should remain absent.");
        var horizontalRulePng = horizontalRules.ToPng();
        horizontalRules.Options.YAxis.ShowLine = false;
        Assert(!horizontalRulePng.AsSpan().SequenceEqual(horizontalRules.ToPng()), "The retained category-axis rule should paint native PNG pixels.");

        var hiddenSecondaryTheme = VisualTheme.Graphite();
        hiddenSecondaryTheme = hiddenSecondaryTheme.Configure(builder => { builder.Light.Axis = builder.Dark.Axis = ChartColor.FromHex("#FF00FF"); });
        hiddenSecondaryTheme = hiddenSecondaryTheme.Configure(builder => { builder.Light.Muted = builder.Dark.Muted = ChartColor.FromHex("#FF00FF"); });
        var hiddenSecondary = new Chart()
            .Size(420, 240)
            .Theme(hiddenSecondaryTheme)
            .ShowGrid(false)
            .Legend(false)
            .XAxis(x => x.Visible(false))
            .YAxis(y => y.Visible(false))
            .SecondaryYAxis(s => s.Title("Rate"))
            .Line("Primary", Points(2, 4))
            .Line("Secondary", Points(20, 40));
        hiddenSecondary.Series[1].SecondaryAxis();
        hiddenSecondary.Options.SecondaryYAxis.Visible = false;
        var hiddenSecondarySvg = hiddenSecondary.ToSvg();
        Assert(!hiddenSecondarySvg.Contains("secondary-y-axis", StringComparison.Ordinal), "A hidden secondary axis should suppress its rule, ticks, title, and layout reserve.");
        var hiddenSecondaryPixels = ReadPngRgba(hiddenSecondary.ToPng(), out var hiddenSecondaryWidth, out _);
        Assert(FindNearColorBounds(hiddenSecondaryPixels, hiddenSecondaryWidth, 255, 0, 255, 4).IsEmpty, "A hidden secondary axis should suppress its PNG rule, labels, and title.");
    }
}
