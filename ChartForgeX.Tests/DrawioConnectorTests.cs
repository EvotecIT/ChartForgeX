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
    [InlineData("", "routed", true)]
    public void ReportsRoundedLossOnlyWhenTheResolvedCornerChanges(string style, string route, bool expectLoss) {
        var targetY = route is "bent" or "routed" ? 65 : 20;
        var waypoints = route switch {
            "collinear" => "<Array as='points'><mxPoint x='110' y='40'/><mxPoint x='110' y='40'/></Array>",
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
        if (expectLoss) {
            var error = Assert.Throws<DrawioFidelityException>(() => page.Render(options));
            Assert.Contains(error.Diagnostics, finding => finding.Code == "RouteApproximated" && finding.CellId == "connector"
                && finding.Message.StartsWith("Rounded connector", StringComparison.Ordinal));
        } else {
            var result = page.Render(options);
            Assert.Empty(result.Diagnostics);
            Assert.Single(result.Topology.ToInterchangeEnvelope().Edges);
        }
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
