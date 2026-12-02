using System;
using ChartForgeX.Drawio;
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
}
