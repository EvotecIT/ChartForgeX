using System;
using ChartForgeX.Diagnostics;
using ChartForgeX.Drawio;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class DrawioConnectorTests {
    [Theory]
    [InlineData("", "straight", false)]
    [InlineData("rounded=1;", "straight", false)]
    [InlineData("rounded=1;", "collinear", false)]
    [InlineData("", "bent", true)]
    [InlineData("rounded=1;", "bent", true)]
    [InlineData("rounded=0;", "bent", false)]
    [InlineData("rounded=1;arcSize=0;", "bent", false)]
    [InlineData("", "routed", false)]
    [InlineData("", "hint", true)]
    public void ProjectsAuthoredCornersAndReportsInferredRoutes(string style, string route, bool expectCurve) {
        var targetY = route is "bent" or "routed" or "hint" ? 65 : 20;
        var waypoints = route switch {
            "collinear" => "<Array as='points'><mxPoint x='110' y='40'/><mxPoint x='110' y='40'/></Array>",
            "hint" => "<Array as='points'><mxPoint x='110' y='40'/></Array>",
            "bent" => "<Array as='points'><mxPoint x='110' y='40'/><mxPoint x='110' y='85'/></Array>",
            _ => ""
        };
        var page = Assert.Single(DrawioDocument.Parse($"""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="source" parent="1" vertex="1">
                <mxGeometry x="20" y="20" width="60" height="40" as="geometry"/>
              </mxCell>
              <mxCell id="target" parent="1" vertex="1">
                <mxGeometry x="180" y="{targetY}" width="60" height="40" as="geometry"/>
              </mxCell>
              <mxCell id="connector" parent="1" edge="1" source="source" target="target"
                      style="edgeStyle=orthogonalEdgeStyle;endArrow=none;exitX=1;exitY=0.5;entryX=0;entryY=0.5;{style}">
                <mxGeometry as="geometry" relative="1">{waypoints}</mxGeometry>
              </mxCell>
            </root></mxGraphModel>
            """).Pages);

        var options = new DrawioRenderOptions { RequireLossless = true };
        if (route == "hint") {
            var result = page.Render();
            Assert.Contains(result.Diagnostics, d => d.Code == "RouteApproximated");
            Assert.Throws<DrawioFidelityException>(() => page.Render(options));
            var path = Assert.Single(result.Topology.ToInterchangeEnvelope().Edges).Topology!.PathGeometry;
            Assert.Contains("L 110 75 C", path!.PathData);
        } else if (route == "routed") {
            var error = Assert.Throws<DrawioFidelityException>(() => page.Render(options));
            Assert.Contains(error.Diagnostics, finding => finding.Code == "RouteApproximated" && finding.CellId == "connector"
                && finding.Message.StartsWith("Rounded connector", StringComparison.Ordinal));
        } else {
            var result = page.Render(options);
            Assert.Empty(result.Diagnostics);
            var path = Assert.Single(result.Topology.ToInterchangeEnvelope().Edges).Topology!.PathGeometry;
            Assert.Equal(expectCurve, path?.PathData.Contains(" C ", StringComparison.Ordinal) == true);
        }
    }

    [Fact]
    public void FreeAndAttachedEndsKeepGroupCoordinatesAndCurvesAcrossReplay() {
        var page = DrawioDocument.Parse("""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="g" vertex="1" parent="1" style="group"><mxGeometry x="40" y="30" width="300" height="160"/></mxCell>
              <mxCell id="drawio-anchor-1" vertex="1" parent="g"><mxGeometry x="220" y="30" width="60" height="60"/></mxCell>
              <mxCell id="curve" edge="1" parent="g" target="drawio-anchor-1" style="curved=1;endArrow=open;entryX=0;entryY=0.25;">
                <mxGeometry relative="1"><mxPoint x="10" y="45" as="sourcePoint"/>
                  <Array as="points"><mxPoint x="115" y="135"/></Array></mxGeometry></mxCell>
              <mxCell id="free" edge="1" parent="g" style="startArrow=oval;startFill=0;endArrow=openThin;">
                <mxGeometry relative="1"><mxPoint x="10" y="140" as="sourcePoint"/><mxPoint x="270" y="140" as="targetPoint"/></mxGeometry></mxCell>
            </root></mxGraphModel>
            """).Pages[0];
        var result = page.Render(new DrawioRenderOptions { RequireLossless = true });
        var chart = VisualArtifactInterchangeEnvelope.FromJson(result.Artifact.ToInterchangeJson()).ToTopologyChart();
        var curve = Assert.Single(chart.Edges, edge => edge.Id == "curve");
        Assert.Equal("drawio-anchor-1", curve.TargetNodeId);
        Assert.Equal(TopologyMarkerKind.OpenArrow, curve.TargetMarker);
        Assert.Equal("M 50 75 C 120 135 190 135 260 75", curve.PathGeometry!.PathData);
        var free = Assert.Single(chart.Edges, edge => edge.Id == "free");
        Assert.Equal(TopologyMarkerKind.OpenCircle, free.SourceMarker);
        Assert.Equal("M 50 170 L 310 170", free.PathGeometry!.PathData);
        Assert.Contains("topology-marker", chart.Prepare().ToSvg());
        Assert.Contains("1 shapes", result.Artifact.Accessibility.Description);
    }

    [Fact]
    public void CardinalitiesSurviveAlongsideTheRelationshipName() {
        var result = DrawioDocument.Parse("""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
            <mxCell id="e" edge="1" parent="1" value="owns"><mxGeometry relative="1">
              <mxPoint x="40" y="60" as="sourcePoint"/><mxPoint x="280" y="60" as="targetPoint"/></mxGeometry></mxCell>
            <mxCell id="end" vertex="1" parent="e" style="edgeLabel;html=1;" value="0..*"><mxGeometry relative="1" x="0.9"/></mxCell>
            <mxCell id="start" vertex="1" parent="e" style="edgeLabel;" value="1..1"><mxGeometry relative="1" x="-0.8"/></mxCell>
            </root></mxGraphModel>
            """).Pages[0].Render();
        var svg = System.Xml.Linq.XDocument.Parse(result.Artifact.ToSvg()).Root!.Value;
        Assert.Contains("owns", svg);
        Assert.Contains("1..1", svg);
        Assert.Contains("0..*", svg);
        Assert.All(result.Diagnostics, item => Assert.Equal("RouteApproximated", item.Code));
        Assert.Throws<DrawioFidelityException>(() => result.ThrowIfLoss());
    }

    [Theory]
    [InlineData("edgeStyle=orthogonalEdgeStyle;rounded=0;html=1;endArrow=classic;", TopologyMarkerKind.NotchedArrow, 1d)]
    [InlineData("", TopologyMarkerKind.NotchedArrow, 1d)]
    [InlineData("endArrow=classicThin;endSize=10;strokeWidth=2;", TopologyMarkerKind.NotchedArrow, 2d / 3)]
    [InlineData("endArrow=classic;endFill=0;", TopologyMarkerKind.OpenNotchedArrow, 1d)]
    public void StrictModeAcceptsTheEditorDefaultClassicArrowhead(string style, TopologyMarkerKind marker, double width) {
        var page = Assert.Single(DrawioDocument.Parse($"""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="source" value="Source" parent="1" vertex="1" style="rounded=0;whiteSpace=wrap;html=1;">
                <mxGeometry x="20" y="20" width="120" height="60" as="geometry"/>
              </mxCell>
              <mxCell id="target" value="Target" parent="1" vertex="1" style="rounded=0;whiteSpace=wrap;html=1;">
                <mxGeometry x="240" y="20" width="120" height="60" as="geometry"/>
              </mxCell>
              <mxCell id="connector" parent="1" edge="1" source="source" target="target" style="{style}">
                <mxGeometry as="geometry" relative="1"/>
              </mxCell>
            </root></mxGraphModel>
            """).Pages);

        var result = page.Render(new DrawioRenderOptions { RequireLossless = true });

        Assert.DoesNotContain(result.Diagnostics, finding => finding.Severity != VisualDiagnosticSeverity.Information);
        var envelope = VisualArtifactInterchangeEnvelope.FromJson(result.Topology.ToInterchangeEnvelope().ToJson());
        var edge = Assert.Single(envelope.Edges).Topology!;
        Assert.Equal(marker, edge.TargetMarker);
        Assert.Equal(width, edge.TargetMarkerStyle!.Width, 6);
        Assert.Contains("topology-marker", result.Topology.ToSvg(), StringComparison.Ordinal);
    }
}
