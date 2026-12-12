using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using ChartForgeX.Diagnostics;
using ChartForgeX.Drawio;
using ChartForgeX.Raster;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class DrawioRenderingTests
{
    [Theory]
    [InlineData("review-workflow.drawio")]
    [InlineData("review-workflow-compressed.drawio")]
    public void PreservesAuthoredGeometryAndLabelsAcrossStaticOutputs(string fixture)
    {
        using var source = File.OpenRead(DrawioImportTests.Fixture(fixture));
        var page = DrawioDocument.Load(source).Pages[0];
        var result = page.Render();
        var diagram = result.Topology.ToInterchangeEnvelope();
        var group = Assert.Single(diagram.Groups);
        var stage = Assert.Single(diagram.Nodes, node => node.Id == "stage");
        var overlay = Assert.Single(diagram.Nodes, node => node.Id == "overlay");
        Assert.Equal("work-group", group.Id);
        Assert.Equal(190, group.Width);
        Assert.Equal(150, group.Height);
        Assert.Equal(17, stage.X!.Value - group.X!.Value, 5);
        Assert.Equal(21, stage.Y!.Value - group.Y!.Value, 5);
        Assert.Equal(148, stage.Width);
        Assert.Equal(100, overlay.X!.Value - group.X.Value, 5);
        Assert.DoesNotContain(diagram.Nodes, node => node.Id == "internal-note");

        var edge = Assert.Single(diagram.Edges);
        Assert.Equal("stage", edge.SourceId);
        Assert.Equal("destination", edge.TargetId);
        Assert.Contains(edge.ResolvedRoute, point => Near(point.X, group.X.Value + 218) &&
            Near(point.Y, group.Y.Value + 54));
        Assert.Contains(edge.ResolvedRoute, point => Near(point.X, group.X.Value + 218) &&
            Near(point.Y, group.Y.Value + 111));
        Assert.Contains(result.Diagnostics, finding => finding.Code == "HiddenLayer" &&
            finding.PageId == "overview" && finding.CellId == "hidden-layer");
        Assert.Contains(result.Diagnostics, finding => finding.Code == "StackingApproximated");
        Assert.Throws<DrawioFidelityException>(() => result.ThrowIfLoss());

        var svg = XDocument.Parse(result.Artifact.ToSvg());
        var text = string.Join(" ", svg.Descendants().Where(element => element.Name.LocalName == "text")
            .Select(element => element.Value));
        Assert.Contains("Plan + 25%", text);
        Assert.Contains("Łódź", text);
        var shapedLabel = Assert.Single(svg.Descendants(), element =>
            (string?)element.Attribute("data-cfx-ink-line") == "Review notes");
        Assert.Contains(shapedLabel.Descendants(), element => element.Name.LocalName == "use");
        Assert.Contains(svg.Descendants(), element =>
            ((string?)element.Attribute("data-cfx-caption"))?.Contains("Prepare the second release") == true);
        Assert.DoesNotContain("Internal-only note", text);

        var png = RasterImageDecoder.Decode(result.Artifact.ToPng());
        int x = (int)Math.Round(overlay.X.Value + 31);
        int y = (int)Math.Round(overlay.Y!.Value + 6);
        var pixel = png.Pixels.AsSpan((y * png.Width + x) * 4, 4).ToArray();
        Assert.Equal(new byte[] { 0xfe, 0xf3, 0xc7, 0xff }, pixel);

        string html = result.Artifact.ToHtmlPage();
        Assert.Contains("<svg", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Internal-only note", html);
    }

    [Fact]
    public void RetainsTheSecondPageAndWrappedLabelUnicodeWithReusedCellIds()
    {
        string xml = File.ReadAllText(DrawioImportTests.Fixture("review-workflow-compressed.drawio"));
        var result = DrawioDocument.Parse(xml).Pages[1].Render();

        var nodes = result.Topology.ToInterchangeEnvelope().Nodes;
        Assert.Equal(new[] { "stage", "destination" }, nodes.Select(node => node.Id));
        string svg = result.Artifact.ToSvg();
        Assert.Contains("Scope + 100% Ω", svg);
        Assert.DoesNotContain("Plan + 25%", svg);
    }

    [Fact]
    public void RejectsUnsupportedStencilInStrictModeWithActionableDiagnostics()
    {
        string xml = """
            <mxGraphModel><root>
              <mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="custom" parent="1" vertex="1" value="Custom" style="shape=mxgraph.vendor.stencil;">
                <mxGeometry width="120" height="50" as="geometry"/>
              </mxCell>
            </root></mxGraphModel>
            """;
        var page = Assert.Single(DrawioDocument.Parse(xml).Pages);

        var loss = Assert.Throws<DrawioFidelityException>(() =>
            page.Render(new DrawioRenderOptions { RequireLossless = true }));

        Assert.Contains(loss.Diagnostics, diagnostic => diagnostic.PageId == "page-1" &&
            diagnostic.CellId == "custom" && diagnostic.Severity == VisualDiagnosticSeverity.Warning);
    }

    [Fact]
    public void ReportsAVisibleCaptionThatCannotFitItsAuthoredShape()
    {
        string xml = """
            <mxGraphModel><root>
              <mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="label" parent="1" vertex="1" value="Actually very long across this diagram"
                      style="text;align=center;verticalAlign=middle;whiteSpace=wrap;">
                <mxGeometry x="10" y="10" width="10" height="10" as="geometry"/>
              </mxCell>
            </root></mxGraphModel>
            """;
        var page = Assert.Single(DrawioDocument.Parse(xml).Pages);

        var loss = Assert.Throws<DrawioFidelityException>(() =>
            page.Render(new DrawioRenderOptions { RequireLossless = true }));

        Assert.Contains(loss.Diagnostics, diagnostic => diagnostic.Code == "CaptionOverflow" &&
            diagnostic.PageId == "page-1" && diagnostic.Severity == VisualDiagnosticSeverity.Warning);
    }

    [Fact]
    public void StandaloneConditionsUseTheFullAuthoredTextCellOnImportAndReplay()
    {
        var result = DrawioDocument.Parse("""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="condition" parent="1" vertex="1" value="[itemName=valid]"
                      style="text;html=1;align=center;verticalAlign=middle;strokeColor=none;fillColor=none;">
                <mxGeometry x="200" y="270" width="110" height="20" as="geometry"/>
              </mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render(new DrawioRenderOptions { RequireLossless = true });
        var replay = VisualArtifactInterchangeEnvelope.FromJson(result.Artifact.ToInterchangeJson()).ToTopologyChart().Prepare().ToArtifact();
        foreach (var artifact in new[] { result.Artifact, replay }) {
            var lines = XDocument.Parse(artifact.ToSvg()).Descendants().Attributes("data-cfx-ink-line");
            Assert.Equal("[itemName=valid]", Assert.Single(lines).Value);
        }
    }

    [Fact]
    public void DefaultDrawioWhitespaceKeepsOneAuthoredLine()
    {
        string xml = """
            <mxGraphModel><root>
              <mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="label" parent="1" vertex="1" value="No wrap but words actually very long across this diagram">
                <mxGeometry x="10" y="10" width="80" height="200" as="geometry"/>
              </mxCell>
            </root></mxGraphModel>
            """;
        var result = Assert.Single(DrawioDocument.Parse(xml).Pages).Render();

        var svg = XDocument.Parse(result.Artifact.ToSvg());
        var label = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text");
        Assert.StartsWith("No wrap", label.Value);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "CaptionOverflow");
    }

    [Theory]
    [InlineData("One two three four five", "")]
    [InlineData("&lt;b&gt;One two three four five&lt;/b&gt;", "html=1;")]
    public void MixedCaptionWrappingFollowsEachCellAndSurvivesInterchange(string caption, string htmlStyle)
    {
        string xml = $"""
            <mxGraphModel><root>
              <mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="unwrapped" parent="1" vertex="1" value="{caption}" style="{htmlStyle}whiteSpace=nowrap;">
                <mxGeometry x="10" y="10" width="80" height="160" as="geometry"/>
              </mxCell>
              <mxCell id="wrapped" parent="1" vertex="1" value="{caption}" style="{htmlStyle}whiteSpace=wrap;">
                <mxGeometry x="110" y="10" width="80" height="160" as="geometry"/>
              </mxCell>
            </root></mxGraphModel>
            """;
        var result = Assert.Single(DrawioDocument.Parse(xml).Pages).Render();
        var chart = VisualArtifactInterchangeEnvelope.FromJson(result.Topology.ToInterchangeEnvelope().ToJson()).ToTopologyChart();
        foreach (var svg in new[] { result.Artifact.ToSvg(), chart.Prepare().ToSvg() })
        {
            string[] unwrapped = Lines(svg, "unwrapped");
            Assert.StartsWith("One", Assert.Single(unwrapped));
            string[] wrapped = Lines(svg, "wrapped");
            Assert.True(wrapped.Length > 1);
            Assert.Equal("One two three four five", string.Join(" ", wrapped));
        }

        string[] Lines(string svg, string id)
        {
            var group = Assert.Single(XDocument.Parse(svg).Descendants(), element =>
                element.Name.LocalName == "g" && (string?)element.Attribute("data-node-id") == id);
            return htmlStyle.Length == 0
                ? group.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value).ToArray()
                : group.Descendants().Select(element => (string?)element.Attribute("data-cfx-ink-line")).OfType<string>().ToArray();
        }
    }

    [Fact]
    public void RendersACompactDiagramFarAboveAndLeftOfThePageOrigin()
    {
        string xml = """
            <mxGraphModel><root>
              <mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="label" parent="1" vertex="1" value="Ready">
                <mxGeometry x="-100000" y="-200000" width="100" height="50" as="geometry"/>
              </mxCell>
            </root></mxGraphModel>
            """;
        var result = Assert.Single(DrawioDocument.Parse(xml).Pages).Render();

        var authored = Assert.Single(result.Topology.ToInterchangeEnvelope().Nodes);
        Assert.Equal(100, authored.Width);
        Assert.Equal(50, authored.Height);
        Assert.InRange(result.Topology.Width, 100, 150);
        Assert.InRange(result.Topology.Height, 50, 100);
        Assert.DoesNotContain(result.Diagnostics, finding => finding.Code == "OutputFitted");
    }

    [Theory]
    [InlineData("&lt;div&gt;Ready&lt;/div&gt;", "Ready")]
    [InlineData("&lt;div&gt;Ready&lt;/div&gt;&lt;div&gt;Ship&lt;/div&gt;", "Ready\nShip")]
    [InlineData("&lt;div&gt;Ready&lt;br&gt;&lt;/div&gt;", "Ready\n")]
    [InlineData("&lt;div&gt;Ready&lt;/div&gt;&lt;div&gt;&amp;nbsp;&lt;/div&gt;&lt;div&gt;Ship&lt;/div&gt;", "Ready\n \nShip")]
    [InlineData("&lt;div&gt;Ready&lt;/div&gt;   &lt;div&gt;Ship&lt;/div&gt;", "Ready\nShip")]
    public void KeepsOnlyAuthoredCaptionRowsAtBlockBoundaries(string label, string expected)
    {
        string xml = $"""
            <mxGraphModel><root>
              <mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="label" parent="1" vertex="1" value="{label}" style="html=1;whiteSpace=wrap;">
                <mxGeometry width="150" height="100" as="geometry"/>
              </mxCell>
            </root></mxGraphModel>
            """;
        var page = Assert.Single(DrawioDocument.Parse(xml).Pages);
        var result = page.Render(new DrawioRenderOptions { RequireLossless = true });

        Assert.Equal(expected, Assert.Single(result.Topology.ToInterchangeEnvelope().Nodes).Label);
    }

    private static bool Near(double actual, double expected) => Math.Abs(actual - expected) < 0.001;
}
