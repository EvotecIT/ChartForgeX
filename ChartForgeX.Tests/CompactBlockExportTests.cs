using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Raster;
using ChartForgeX.VisualBlocks;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class CompactBlockExportTests {
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PrintCopiesKeepTextAndAccessibleReferencesWithSeparateScopes(bool diagram) {
        IVisualBlock block = diagram
            ? new RailroadDiagramBlock().Rule("state", RailroadExpression.Terminal("Ready & waiting")).NaturalSize()
            : new ChartTable().Size(480, 180).Columns("Name", "Status").Row("Site A", "Ready & waiting");
        var ordinary = block.ToSvg("left");
        var compact = block.ToCompactSvg("left");
        Assert.Equal(ordinary, block.ToSvg("left"));
        Assert.Equal(compact, block.ToCompactSvg("left"));
        Assert.True(compact.Length < ordinary.Length, $"{ordinary.Length} -> {compact.Length}");
        var root = XElement.Parse(compact);
        Assert.DoesNotContain(root.DescendantsAndSelf().Attributes(), a => a.Name.LocalName.StartsWith("data-", StringComparison.Ordinal));
        var original = XElement.Parse(ordinary);
        Assert.Equal(original.Attribute("viewBox")?.Value, root.Attribute("viewBox")?.Value);
        Assert.Equal(Labels(original), Labels(root));
        Assert.Contains("Ready & waiting", root.Value);
        var ids = Ids(root);
        Assert.NotEmpty(ids);
        var style = Assert.Single(root.Descendants(), e => e.Name.LocalName == "style");
        Assert.Contains("#" + root.Attribute("id")!.Value + " text", style.Value);
        Assert.Empty(ids.Intersect(Ids(XElement.Parse(block.ToCompactSvg("right")))));
        foreach (var attribute in root.DescendantsAndSelf().Attributes().Where(a => a.Name.LocalName is "aria-labelledby" or "aria-describedby"))
            foreach (var id in attribute.Value.Split(' ')) Assert.Contains(id, ids);
    }

    [Fact]
    public void RailroadReferencesStillNavigateWithinTheirOwnCopy() {
        var block = new RailroadDiagramBlock().Rule("start", RailroadExpression.Reference("state"))
            .Rule("state", RailroadExpression.Terminal("ready")).NaturalSize();
        var left = XElement.Parse(block.ToCompactSvg("left"));
        var right = XElement.Parse(block.ToCompactSvg("right"));
        var link = Assert.Single(left.Descendants(), node => node.Name.LocalName == "a");
        var href = link.Attribute("href")!.Value;
        Assert.StartsWith("#", href);
        var target = Assert.Single(left.Descendants(), node => (string?)node.Attribute("id") == href.Substring(1));
        Assert.Contains("ready", target.Value);
        Assert.DoesNotContain(href.Substring(1), Ids(right));
    }

    [Fact]
    public void ChartShortcutUsesTheSameScopedPolicy() {
        var chart = CompactWidthSetTests.Heatmap(3, 6);
        Assert.Equal(chart.ToSvg(new Rendering.VisualSvgOptions(colorVariables: chart.Options.SvgColorVariables).WithCompactMarkup(), "a"),
            chart.ToCompactSvg("a"));
    }

    private static string[] Labels(XElement svg) => svg.Descendants().Where(e => e.Name.LocalName is "text" or "title" or "desc").Select(e => e.Value).ToArray();
    private static string[] Ids(XElement svg) => svg.DescendantsAndSelf().Attributes("id").Select(a => a.Value).ToArray();

    [Fact]
    public void CustomMarkupStaysWithItsProducer() {
        IVisualBlock custom = new CustomBlock();
        Assert.Equal("<svg data-custom='copy'/>", custom.ToCompactSvg("copy"));
    }

    private sealed class CustomBlock : IVisualBlock {
        public RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null) => VisualBlockOutput.Render(this, format, options);
        public string Title => "Custom";
        public string Subtitle => "";
        public string AccessibleName => Title;
        public VisualBlockOptions Options { get; } = new();
        public string RenderSvg(string idScope) => $"<svg data-custom='{idScope}'/>";
        public RgbaImage RenderRgba() => throw new NotSupportedException();
    }
}
