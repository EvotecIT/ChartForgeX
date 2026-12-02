using ChartForgeX.Drawio;
using ChartForgeX.Raster;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class DrawioStackingTests {
    [Theory]
    [InlineData(100, 0)]
    [InlineData(0, 100)]
    [InlineData(0, 0)]
    public void StrictStackingAccountsForOrdinaryStrokeInkWithoutMovingAnchors(int nodeOpacity, int groupOpacity) {
        string xml = $"""
            <mxGraphModel><root><mxCell id="0"/><mxCell id="1" parent="0"/>
              <mxCell id="node" parent="1" vertex="1" style="fillColor=#257350;strokeColor=#923F36;strokeWidth=20;strokeOpacity={nodeOpacity}">
                <mxGeometry x="25" y="30" width="95" height="65" as="geometry"/>
              </mxCell>
              <mxCell id="group" parent="1" vertex="1" style="group;fillColor=#EEA155;strokeColor=#923F36;strokeWidth=20;strokeOpacity={groupOpacity}">
                <mxGeometry x="125" y="30" width="100" height="65" as="geometry"/>
              </mxCell>
              <mxCell id="edge" parent="1" edge="1" source="node" target="group"
                      style="exitX=1;exitY=0.5;exitPerimeter=0;entryX=0;entryY=0.5;entryPerimeter=0;endArrow=none;startArrow=none">
                <mxGeometry relative="1" as="geometry"/>
              </mxCell>
            </root></mxGraphModel>
            """;
        var page = Assert.Single(DrawioDocument.Parse(xml).Pages);
        var result = page.Render();
        var envelope = result.Topology.ToInterchangeEnvelope();
        var node = Assert.Single(envelope.Nodes);
        var group = Assert.Single(envelope.Groups);
        var route = Assert.Single(envelope.Edges).ResolvedRoute;
        double nodeRight = node.X!.Value + node.Width!.Value;
        Assert.Equal(5, group.X!.Value - nodeRight);
        Assert.Equal(nodeRight, route[0].X);
        Assert.Equal(group.X.Value, route[^1].X);

        // The middle of the cell gap contains only the visible stroke, away from the connector.
        var image = RasterImageDecoder.Decode(result.Artifact.ToPng());
        int gapPixel = ((int)(node.Y!.Value + 20) * image.Width + (int)(nodeRight + 2)) * 4;
        bool overlaps = nodeOpacity > 0 || groupOpacity > 0;
        Assert.Equal(overlaps ? new byte[] { 146, 63, 54, 255 } : new byte[] { 255, 255, 255, 255 },
            image.Pixels.AsSpan(gapPixel, 4).ToArray());

        var strict = new DrawioRenderOptions { RequireLossless = true };
        if (overlaps) {
            var failure = Assert.Throws<DrawioFidelityException>(() => page.Render(strict));
            Assert.Contains(failure.Diagnostics, diagnostic => diagnostic.Code == "StackingApproximated" && diagnostic.CellId == "group");
        } else {
            Assert.Empty(page.Render(strict).Diagnostics);
        }
    }
}
