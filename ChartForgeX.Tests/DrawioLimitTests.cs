using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using ChartForgeX.Diagnostics;
using ChartForgeX.Drawio;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class DrawioLimitTests {
    private const string Layer = "<mxCell id='0'/><mxCell id='1' parent='0'/>";

    [Fact]
    public void RejectsXmlNestedBeyondTheDepthLimit() {
        var xml = "<mxGraphModel><root>" + Layer + "<a><b><c><d/></c></b></a></root></mxGraphModel>";

        var diagnostic = Import(xml, new DrawioImportOptions { MaximumDepth = 4 });

        Assert.Equal("XmlDepthExceeded", diagnostic.Code);
    }

    [Fact]
    public void RejectsDocumentsWithMoreCellsThanTheLimit() {
        var cells = string.Concat(Enumerable.Range(0, 4).Select(index => $"<mxCell id='s{index}' parent='1' vertex='1'/>"));

        var diagnostic = Import(Page(cells), new DrawioImportOptions { MaximumCells = 5 });

        Assert.Equal("CellLimitExceeded", diagnostic.Code);
        Assert.Equal("p1", diagnostic.PageId);
    }

    [Fact]
    public void RejectsDocumentsWithMorePagesThanTheLimit() {
        var xml = "<mxfile>" + string.Concat(Enumerable.Range(1, 3).Select(index => $"<diagram id='p{index}'/>")) + "</mxfile>";

        Assert.Equal(2, DrawioDocument.Parse(xml.Replace("<diagram id='p3'/>", string.Empty), new DrawioImportOptions { MaximumPages = 2 }).Pages.Count);
        Assert.Equal("PageLimitExceeded", Import(xml, new DrawioImportOptions { MaximumPages = 2 }).Code);
    }

    [Fact]
    public void RejectsCellParentChainsDeeperThanTheLimit() {
        var cells = "<mxCell id='a' parent='1' vertex='1'/><mxCell id='b' parent='a' vertex='1'/>" +
            "<mxCell id='c' parent='b' vertex='1'/><mxCell id='d' parent='c' vertex='1'/>";

        var diagnostic = Import(Page(cells), new DrawioImportOptions { MaximumDepth = 4 });

        Assert.Equal("CellDepthExceeded", diagnostic.Code);
        Assert.Equal("p1", diagnostic.PageId);
    }

    [Fact]
    public void RejectsConnectorsWithMoreWaypointsThanTheLimit() {
        var points = string.Concat(Enumerable.Repeat("<mxPoint x='1' y='1'/>", 4097));
        var cells = "<mxCell id='edge' parent='1' edge='1'><mxGeometry relative='1' as='geometry'>" +
            "<Array as='points'>" + points + "</Array></mxGeometry></mxCell>";

        var diagnostic = Import(Page(cells), null);

        Assert.Equal("WaypointLimitExceeded", diagnostic.Code);
        Assert.Equal("edge", diagnostic.CellId);
    }

    [Fact]
    public void FitsAnOversizedPageIntoTheStaticOutputLimitAsOneUnit() {
        var cells = "<mxCell id='wide' parent='1' vertex='1' value='Wide'><mxGeometry x='0' y='0' width='9000' height='60' as='geometry'/></mxCell>" +
            "<mxCell id='small' parent='1' vertex='1' value='Small'><mxGeometry x='0' y='100' width='900' height='60' as='geometry'/></mxCell>";
        var page = DrawioDocument.Parse(Page(cells)).Pages[0];

        var result = page.Render();

        var fitted = Assert.Single(result.Diagnostics, diagnostic => diagnostic.Code == "OutputFitted");
        Assert.Equal(VisualDiagnosticSeverity.Information, fitted.Severity);
        Assert.InRange(result.Topology.Width, 1, 4096);
        var nodes = result.Topology.ToInterchangeEnvelope().Nodes;
        var wide = nodes.Single(node => node.Id == "wide");
        var small = nodes.Single(node => node.Id == "small");
        Assert.Equal(10, wide.Width!.Value / small.Width!.Value, 6);
        result.ThrowIfLoss();
    }

    [Fact]
    public void RejectsPagesNestedBeyondTheRenderingLimit() {
        var cells = new StringBuilder();
        for (var index = 0; index < 130; index++)
            cells.Append($"<mxCell id='g{index}' parent='{(index == 0 ? "1" : "g" + (index - 1))}' vertex='1'>" +
                "<mxGeometry x='1' y='1' width='10' height='10' as='geometry'/></mxCell>");
        var page = DrawioDocument.Parse(Page(cells.ToString()), new DrawioImportOptions { MaximumDepth = 200 }).Pages[0];

        var diagnostic = Assert.Throws<DrawioImportException>(() => page.Render()).Diagnostic;

        Assert.Equal("RenderLimitExceeded", diagnostic.Code);
        Assert.Equal(VisualDiagnosticSeverity.Error, diagnostic.Severity);
    }

    [Fact]
    public void ReplacesAnInlineStencilThatInflatesBeyondItsBudgetWithARectangle() {
        var stencil = "<shape w='10' h='10'><foreground>" + new string(' ', 2 * 1024 * 1024) + "<rect x='0' y='0' w='10' h='10'/><fillstroke/></foreground></shape>";
        using var buffer = new MemoryStream();
        using (var deflate = new DeflateStream(buffer, CompressionLevel.Optimal, leaveOpen: true)) {
            var bytes = Encoding.UTF8.GetBytes(stencil);
            deflate.Write(bytes, 0, bytes.Length);
        }
        var style = "shape=stencil(" + Convert.ToBase64String(buffer.ToArray()) + ")";
        Assert.True(style.Length < 65_536);
        var cells = $"<mxCell id='bomb' parent='1' vertex='1' style='{style}'><mxGeometry x='0' y='0' width='40' height='40' as='geometry'/></mxCell>";

        var result = DrawioDocument.Parse(Page(cells)).Pages[0].Render();

        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "InvalidStencil" && diagnostic.CellId == "bomb");
        Assert.Single(result.Topology.ToInterchangeEnvelope().Nodes, node => node.Id == "bomb");
    }

    private static string Page(string cells) =>
        "<mxfile><diagram id='p1'><mxGraphModel><root>" + Layer + cells + "</root></mxGraphModel></diagram></mxfile>";

    private static DrawioDiagnostic Import(string xml, DrawioImportOptions? options) =>
        Assert.Throws<DrawioImportException>(() => DrawioDocument.Parse(xml, options)).Diagnostic;
}
