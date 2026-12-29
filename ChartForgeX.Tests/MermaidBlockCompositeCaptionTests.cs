using System.Linq;
using ChartForgeX.Mermaid;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>A composite takes a caption in the same brackets as an ordinary block.</summary>
public sealed class MermaidBlockCompositeCaptionTests {
    [Theory]
    [InlineData("block:grp[\"A caption: two\"]:2", 2)]
    [InlineData("block:grp[\"A caption: two\"]", 1)]
    [InlineData("block:grp((\"A caption: two\")):2", 2)]
    public void ACompositeKeepsItsCaptionAndSpan(string opening, int span) {
        var source = "block-beta\n  columns 2\n  " + opening + "\n    a b\n  end";
        var result = new MermaidParser().Parse(source); Assert.Empty(result.Diagnostics);
        var group = Assert.IsType<MermaidBlockDocument>(result.Document).Items.Single(item => item.Id == "grp");
        Assert.Equal(("A caption: two", span, true), (group.Label, group.ColumnSpan, group.IsComposite));
        Assert.Contains("A caption: two", MermaidRenderer.Render(source).Artifact!.ToSvg());
    }

    [Fact]
    public void AnUnbalancedCompositeCaptionIsReported() =>
        Assert.True(new MermaidParser().Parse("block-beta\n  block:grp[\"A caption\"\n    a\n  end").HasErrors);
}
