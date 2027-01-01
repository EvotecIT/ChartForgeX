using System;
using System.Linq;
using System.Xml.Linq;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using ChartForgeX.Topology;
using ChartForgeX.Typography;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class NativeTopologyCaptionFootprintTests {
    [Theory]
    [InlineData(48)]
    [InlineData(155.2)]
    public void GeographicCalloutObstaclesReserveBothPreservedIconAndCaption(double width) {
        var node = new TopologyNode { Id = "api", Label = "Payments API", X = 32, Y = 40, Width = width, Height = 42,
            DisplayMode = TopologyNodeDisplayMode.Icon, PreserveDisplayModeSize = true };
        var options = new TopologyRenderOptions { IncludeIconLabels = true };
        var obstacle = TopologyGeographicCallouts.CalloutBox.FromNodeVisual(node, options);
        var paintedNode = TopologyGeographicCallouts.CalloutBox.FromRect(node.X, node.Y, node.Width, node.Height);
        Assert.Equal(node.Width * node.Height, obstacle.OverlapArea(paintedNode), 6);
        var plateWidth = TopologyRenderPrimitives.IconLabelPlateWidth(node);
        var plateHeight = TopologyRenderPrimitives.IconLabelPlateHeight(node);
        var paintedPlate = TopologyGeographicCallouts.CalloutBox.FromRect(node.X + node.Width / 2 - plateWidth / 2,
            TopologyRenderPrimitives.IconLabelPlateY(node), plateWidth, plateHeight);
        Assert.Equal(plateWidth * plateHeight, obstacle.OverlapArea(paintedPlate), 6);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void DetailedCardFitsItsHeaderAndOnlyPaintsADividerWithACompleteDetailLine(bool preserveSize, bool detailFits) {
        var chart = new TopologyChart().Viewport(new TopologyViewport(360, 260, 20)).Legend((TopologyLegend?)null)
            .Node("small", "A", 40, 40, n => n.Width(160).Height(40))
            .NodeDetail("small", "Status", "Ready");
        Assert.Single(chart.Nodes).PreserveDisplayModeSize = preserveSize;
        var baseTheme = VisualTheme.Graphite();
        var theme = new VisualTheme(baseTheme.Resolve(ThemeMode.Light).ToTokens(), baseTheme.Resolve(ThemeMode.Dark).ToTokens(),
            new VisualTypography(dataLabelSize: 40));
        var prepared = chart.Prepare(new VisualRenderContext(new VisualLayoutOptions(new VisualSize(360, 260), 20), theme,
            frame: new VisualFrame(showLegend: false)), new TopologyRenderOptions { IncludeLegend = false });
        var svg = XDocument.Parse(prepared.ToSvg());
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "A");
        Assert.Equal(detailFits, svg.Descendants().Any(element => (string?)element.Attribute("data-cfx-role") == "topology-node-detail-separator"));
        Assert.Equal(detailFits, svg.Descendants().Any(element => (string?)element.Attribute("data-cfx-role") == "topology-node-detail"));
        if (detailFits) Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Status Ready");
        Assert.Equal("Ready", Assert.Single(Assert.Single(prepared.SemanticInterchange!.Nodes).Details).Value);
    }

    [Theory]
    [InlineData(TextMeasurementMode.PortableEstimate)]
    [InlineData(TextMeasurementMode.InstalledFonts)]
    public void LargeThemeIconCaptionReservesItsPaintedPlateForLayoutAndRelationshipLabels(TextMeasurementMode measurement) {
        var chart = new TopologyChart().Id("large-icon-caption").Viewport(new TopologyViewport(700, 380, 20)).Legend((TopologyLegend?)null)
            .Node("left", "Left", 40, 130, nodeOptions => nodeOptions.Width(120).Height(70))
            .Node("right", "Right", 530, 130, nodeOptions => nodeOptions.Width(120).Height(70))
            .Node("owner", "Payments Platform Owner", 290, 88, nodeOptions => nodeOptions.Width(48).Height(42))
            .UpdateNode("owner", n => n.DisplayMode(TopologyNodeDisplayMode.Icon).Badge((string?)null))
            .Edge("link", "left", "right", "64 ms", nodeOptions => nodeOptions.Routing(TopologyEdgeRouting.Straight));
        var baseTheme = VisualTheme.Graphite();
        var theme = new VisualTheme(baseTheme.Resolve(ThemeMode.Light).ToTokens(), baseTheme.Resolve(ThemeMode.Dark).ToTokens(),
            new VisualTypography(dataLabelSize: 28));
        var context = new VisualRenderContext(new VisualLayoutOptions(new VisualSize(700, 380), 20), theme,
            frame: new VisualFrame(showLegend: false));
        var prepared = chart.Prepare(context, new TopologyRenderOptions { IncludeLegend = false, IncludeIconLabels = true, TextMeasurementMode = measurement });
        var svg = XDocument.Parse(prepared.ToSvg());
        var plate = Assert.Single(svg.Descendants(), element => (string?)element.Attribute("data-cfx-role") == "topology-node-icon-label");
        var x = (double)plate.Attribute("x")!; var y = (double)plate.Attribute("y")!;
        var width = (double)plate.Attribute("width")!; var height = (double)plate.Attribute("height")!;
        Assert.True(width > 34 && height >= 15);
        Assert.True(x >= 20 && y >= 20 && x + width <= 680 && y + height <= 360);
        var label = Assert.Single(prepared.SemanticInterchange!.Edges).ResolvedLabelBounds!.Value;
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "64 ms"
            && Math.Abs((double)element.Attribute("font-size")! - 28) < .001);
        Assert.True(label.Right <= x || label.Left >= x + width || label.Bottom <= y || label.Top >= y + height,
            "An edge caption must avoid the complete plate drawn at the selected typography scale.");
        var caption = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Ancestors().Any(parent =>
            (string?)parent.Attribute("data-cfx-role") == "topology-node-label") && element.Value.StartsWith("Payments", StringComparison.Ordinal));
        Assert.InRange((double)caption.Attribute("font-size")!, 10.5, 28 * 10.5 / 11);
        Assert.True((double)caption.Attribute("y")! >= y && (double)caption.Attribute("y")! <= y + height);
        Assert.NotEmpty(prepared.ToPng());
        Assert.Equal(88, chart.Nodes.Single(node => node.Id == "owner").Y);
    }
}
