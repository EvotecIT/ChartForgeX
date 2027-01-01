using ChartForgeX.Rendering;
using ChartForgeX.Topology;
using ChartForgeX.Typography;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class TopologyTextWrappingTests {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CaptionWithNoDrawableSpaceReportsOmissionAndKeepsSource(bool structured) {
        const string caption = "Release";
        var chart = new TopologyChart();
        chart.Node("release", caption, 40, 40, n => n.Width(10).Height(10));
        chart.Nodes[0].Shape = TopologyNodeShape.Rectangle;
        if (structured) chart.Nodes[0].LabelContent = TextContent.FromRuns(new[] { new TextContentRun(caption, TextInlineEmphasis.Bold) });

        var prepared = chart.Prepare();
        var visual = Assert.IsType<PreparedVisual>(prepared.ToArtifact().Model);
        Assert.Contains(visual.Diagnostics, diagnostic => diagnostic.Code == "topology.label-height");
        Assert.DoesNotContain("data-cfx-role=\"topology-node-label\"", prepared.ToSvg());
        Assert.Equal(caption, Assert.Single(prepared.ToInterchangeEnvelope().Nodes).Label);
    }

    [Fact]
    public void WrappingKeepsACompleteFittingWordAndOnlyTheFinalRowReservesAnEllipsis() {
        const string caption = "Review access and approve";
        const double width = 80;
        var options = new TopologyRenderOptions { WrapNodeLabels = true };
        var diagnostics = new List<string>();
        TextMetrics Measure(string text, double size, int weight) => new(text.Length * 6, 12, 12);

        var wrapped = TopologyTextLayout.FitLines(caption, width, 12, 600, 2, false, options, Measure,
            (code, _) => diagnostics.Add(code), out var overflow);
        Assert.Equal(new[] { "Review access", "and approve" }, wrapped);
        Assert.Equal(caption, string.Join(" ", wrapped));
        Assert.False(overflow); Assert.Empty(diagnostics);
        Assert.All(wrapped, line => Assert.True(Measure(line, 12, 600).Width <= width));

        var finalRow = TopologyTextLayout.FitLines(caption, width, 12, 600, 1, false, options, Measure,
            (code, _) => diagnostics.Add(code), out overflow);
        Assert.Equal("Review acces…", Assert.Single(finalRow));
        Assert.True(overflow); Assert.Contains("topology.label-truncated", diagnostics);
        Assert.True(Measure(finalRow[0], 12, 600).Width <= width);
    }

    [Fact]
    public void TruncationPaintsNeitherHalfAFlagNorAStandaloneEllipsis() {
        const string caption = "🇵🇱 release";
        TextMetrics Measure(string text, double size, int weight) => new(text.Length * 6, 12, 12);
        var lines = TopologyTextLayout.FitLines(caption, 18, 12, 600, 1, false,
            new TopologyRenderOptions(), Measure, null, out var overflow);

        Assert.True(overflow);
        Assert.Equal(string.Empty, Assert.Single(lines));
    }
}
