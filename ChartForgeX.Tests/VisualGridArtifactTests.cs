using ChartForgeX.Rendering;
using System.Globalization;
using System.Xml.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Themes;
using ChartForgeX.VisualArtifacts;
using ChartForgeX.VisualBlocks;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class VisualGridArtifactTests {
    [Theory]
    [InlineData("", "ChartForgeX visual grid")]
    [InlineData(" \t\r\n", "ChartForgeX visual grid")]
    [InlineData("Service summary", "Service summary")]
    public void EnvelopesPreserveAnAccessibleNameForBlankAndAuthoredTitles(string title, string expectedName) {
        var child = new MetricCard().Metric("Ready", "12").Size(120, 70);
        var grid = new VisualGrid().Title(title).Add(child);
        var artifact = grid.ToVisualArtifact();

        var envelope = VisualArtifactInterchangeEnvelope.FromJson(artifact.ToInterchangeJson());

        Assert.Equal(expectedName, artifact.Accessibility.Name);
        Assert.Equal(expectedName, envelope.AccessibleName);
        var svg = XDocument.Parse(artifact.ToSvg()).Root!;
        Assert.Equal(expectedName, svg.Element(XName.Get("title", "http://www.w3.org/2000/svg"))!.Value);
        Assert.Contains("<title>" + expectedName + "</title>", new HtmlVisualGridRenderer().RenderPage(grid), StringComparison.Ordinal);
    }

    [Fact]
    public void CreatingAnEnvelopeMeasuresLogicalSizeWithoutRenderingChildren() {
        var child = new DeferredBlock();
        var grid = new VisualGrid().Columns(1).Padding(10).RasterScale(3).Add(child);

        var artifact = grid.ToVisualArtifact("  report-grid  ", VisualArtifactSourceLanguage.Markdown);

        Assert.Same(grid, artifact.Model);
        Assert.Equal("report-grid", artifact.Id);
        Assert.Equal(VisualArtifactKind.ChartGrid, artifact.Kind);
        Assert.Equal(VisualArtifactSourceLanguage.Markdown, artifact.SourceLanguage);
        Assert.Equal(new VisualSize(140, 90), artifact.NaturalSize);
        Assert.Equal("1", artifact.Metadata["visual-grid.items"]);
        Assert.Equal("1", artifact.Metadata["visual-grid.columns"]);
        Assert.Equal("VisualGrid", artifact.Metadata["render.model"]);
        Assert.Equal("ChartForgeX visual grid", artifact.Accessibility.Name);
        Assert.True(artifact.SupportsExport(VisualArtifactExportFormat.Office));
        Assert.Equal(0, child.RenderCalls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MixedSpanningGridsPreserveLogicalSizeAndPortableExports(bool adaptiveRows) {
        var chart = new Chart().Size(180, 110).Title("Requests");
        chart.Line("Completed", ChartPoints.FromValues(3, 7, 5));
        var grid = new VisualGrid().Title("Service summary").Subtitle("Charts and facts")
            .Columns(2).Padding(12).Gap(9).AdaptiveRowHeights(adaptiveRows)
            .Theme(VisualTheme.Graphite()).ThemeMode(ThemeMode.Dark).RasterScale(2)
            .Add("requests", chart, columnSpan: 2)
            .Add("ready", new MetricCard().Metric("Ready", "12").Size(120, 70))
            .Add("waiting", new MetricCard().Metric("Waiting", "3").Size(150, 90));
        var artifact = grid.ToVisualArtifact();

        var svg = XDocument.Parse(artifact.ToSvg()).Root!;
        double width = double.Parse(svg.Attribute("width")!.Value, CultureInfo.InvariantCulture);
        double height = double.Parse(svg.Attribute("height")!.Value, CultureInfo.InvariantCulture);
        var image = RasterImageDecoder.Decode(artifact.ToPng());
        var envelope = VisualArtifactInterchangeEnvelope.FromJson(artifact.ToInterchangeJson());

        Assert.Equal("visual-grid", artifact.Id);
        Assert.Equal(grid.Title, artifact.Title);
        Assert.Equal(grid.Subtitle, artifact.Subtitle);
        Assert.Equal(grid.Title, artifact.Accessibility.Name);
        Assert.Equal("3", artifact.Metadata["visual-grid.items"]);
        Assert.Equal("2", artifact.Metadata["visual-grid.columns"]);
        Assert.Equal(new VisualSize(width, height), artifact.NaturalSize);
        Assert.Equal((int)width * 2, image.Width);
        Assert.Equal((int)height * 2, image.Height);
        Assert.Equal(width, envelope.Width);
        Assert.Equal(height, envelope.Height);
        Assert.Equal(VisualArtifactInterchangeFamily.None, envelope.Family);
        Assert.Equal(grid.Title, envelope.AccessibleName);
        Assert.Contains("Completed", svg.Value);
        Assert.Contains("Ready", svg.Value);
        Assert.Contains("Waiting", svg.Value);
        Assert.Contains("<!doctype html>", artifact.ToHtml(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void InvalidGridsFailBeforeAnEnvelopeCanClaimANaturalSize() {
        Assert.Throws<ArgumentNullException>(() => VisualGridArtifactRendering.ToVisualArtifact(null!));
        Assert.Throws<InvalidOperationException>(() => new VisualGrid().ToVisualArtifact());
    }

    private sealed class DeferredBlock : IVisualBlock {
        public RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null) => VisualBlockOutput.Render(this, format, options);
        public string Title => "Deferred";
        public string Subtitle => string.Empty;
        public string AccessibleName => Title;
        public VisualBlockOptions Options { get; } = new() { Size = new ChartSize(120, 70) };
        public int RenderCalls { get; private set; }
        public string RenderSvg(string idScope) { RenderCalls++; throw new InvalidOperationException("Rendering is deferred."); }
        public RgbaImage RenderRgba() { RenderCalls++; throw new InvalidOperationException("Rendering is deferred."); }
    }
}
