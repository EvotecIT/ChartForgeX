using System;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using ChartForgeX.Typography;
using ChartForgeX.VisualBlocks;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Protects structured block captions that outgrow their block, and composites named only by one.</summary>
public sealed class BlockCaptionLayoutTests {
    private static readonly string TenLines = string.Join("\n", Enumerable.Range(1, 10).Select(line => "Line " + line));

    [Fact]
    public void ALongHeadingLeavesTheChildrenTheirShare() {
        var block = BlockLayoutBlock.Create().Size(640, 150).Padding(0).Columns(1).AddComposite("group", "Group", 1).AddItem("child", "Child", "group");
        block.Items[0].LabelContent = Bold(TenLines);
        var xml = XDocument.Parse(block.ToSvg()); var child = Cell(xml, "child"); var group = Cell(xml, "group");
        Assert.True(Number(child, "data-height") >= 20, "The child kept " + Number(child, "data-height"));
        // The heading ends where the child begins, on the last line there is room for.
        var lines = Captions(xml, "group"); Assert.NotEmpty(lines); Assert.EndsWith("…", lines[lines.Length - 1].Value.Replace("...", "…"));
        Assert.All(lines, line => Assert.InRange(Number(line, "y"), Number(group, "data-y"), Number(child, "data-y")));
        Assert.NotEmpty(block.ToPng());
    }

    [Fact]
    public void ACompositeNamedOnlyByItsContentShowsIt() {
        var block = BlockLayoutBlock.Create().Size(400, 240).Columns(1).AddComposite("group", "", 1).AddItem("child", "Child", "group");
        block.Items[0].LabelContent = Bold("Named");
        var xml = XDocument.Parse(block.ToSvg());
        Assert.Equal("Named", Assert.Single(Captions(xml, "group")).Value);
        Assert.Contains(xml.Descendants(), node => node.Name.LocalName == "title" && node.Value == "Named");
    }

    [Fact]
    public void AStructuredCaptionWritesItsLetterSpacing() {
        var block = BlockLayoutBlock.Create().Size(400, 200).AddItem("a", "Wide"); block.Items[0].LabelContent = Bold("Wide"); block.Items[0].TextStyle.LetterSpacing = 3;
        Assert.Equal("3", (string?)Assert.Single(Captions(XDocument.Parse(block.ToSvg()), "a")).Attribute("letter-spacing"));
    }

    [Fact]
    public void ACaptionWithoutRoomIsOnlyInTheTitle() {
        var block = BlockLayoutBlock.Create().Size(200, 24).Padding(0).Columns(1).AddItem("go", "Go", 1, BlockLayoutShape.Arrow); block.Items[0].LabelContent = Bold("Go");
        var xml = XDocument.Parse(block.ToSvg());
        Assert.Empty(Captions(xml, "go"));
        Assert.Contains(xml.Descendants(), node => node.Name.LocalName == "title" && node.Value.Contains("Go"));
        Assert.NotEmpty(block.ToPng());
    }

    private static TextContent Bold(string text) => TextContent.FromRuns(new[] { new TextContentRun(text, TextInlineEmphasis.Bold) });
    private static XElement Cell(XDocument xml, string id) => xml.Descendants().Single(node => (string?)node.Attribute("data-block-id") == id && node.Attribute("data-height") != null);
    private static XElement[] Captions(XDocument xml, string id) => xml.Descendants().Where(node => node.Name.LocalName == "text" && (string?)node.Attribute("data-block-id") == id).ToArray();
    private static double Number(XElement node, string name) => double.Parse((string)node.Attribute(name)!, CultureInfo.InvariantCulture);
}
