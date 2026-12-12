using System.Text.Json;
using ChartForgeX.Mermaid;
using ChartForgeX.Rendering;
using ChartForgeX.VisualArtifacts;
using ChartForgeX.Topology;
using Xunit;

namespace ChartForgeX.Tests;

[Trait("BrowserSuite", "Compatibility")]
public sealed class MermaidCrossingPaintTests {
    [Theory]
    [InlineData(TopologyCrossingPaintStyle.Gap, 0)]
    [InlineData(TopologyCrossingPaintStyle.Arc, 0)]
    [InlineData(TopologyCrossingPaintStyle.Gap, 1)]
    public void InvisibleLinksDoNotCreateHopsOnEitherRoute(TopologyCrossingPaintStyle style, int hidden) {
        var chart = CrossingPaintControlFixture.Create();
        chart.CrossingPaint = new TopologyCrossingPaint(style);
        chart.Edges[hidden].Opacity = 0;
        var prepared = chart.Prepare(CrossingPaintControlFixture.Options());
        Assert.Equal(2, prepared.ToInterchangeEnvelope().Edges.Count);
        Assert.DoesNotContain(prepared.Visual.Scene.Nodes, mark => mark.Role == "topology-crossing-hit");
        chart.CrossingPaint = null;
        Assert.Equal(chart.Prepare(CrossingPaintControlFixture.Options()).ToPng(), prepared.ToPng());
    }

    [Fact]
    public void InvisibleMonitoringLinksLeaveNoHalo() {
        var chart = CrossingPaintControlFixture.Create();
        foreach (var edge in chart.Edges) edge.Kind = TopologyEdgeKind.Link;
        chart.Edges[0].Opacity = 0;
        var scene = chart.Prepare(CrossingPaintControlFixture.Options().MonitoringDashboardStyle()).Visual.Scene;
        Assert.Single(scene.Nodes, mark => mark.Role == "topology-edge-route-halo");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MarkerClearanceContinuesAcrossAGapNearAShortBend(bool reverse) {
        var chart = CrossingPaintControlFixture.Create();
        var edge = chart.Edges[1];
        edge.PathGeometry = new TopologyPathGeometry(reverse ? "M 173 123 L 170 123 L 170 60" : "M 170 60 L 170 123 L 173 123");
        var marker = new TopologyMarkerStyle { Scale = 2 };
        if (reverse) { edge.SourceMarker = TopologyMarkerKind.OpenCircle; edge.SourceMarkerStyle = marker; }
        else { edge.TargetMarker = TopologyMarkerKind.OpenCircle; edge.TargetMarkerStyle = marker; }
        var options = CrossingPaintControlFixture.Options();
        var ordinary = chart.Prepare(options).ToPng();
        chart.CrossingPaint = new TopologyCrossingPaint(TopologyCrossingPaintStyle.Gap, 1);
        var gapped = chart.Prepare(options);
        Assert.Contains(gapped.Visual.Scene.Nodes, mark => mark.Role == "topology-crossing-hit");
        Assert.Equal(ordinary, gapped.ToPng());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShortDashedStubStopsAtTheOppositeOpenRing(bool reverse) {
        var chart = CrossingPaintControlFixture.Create();
        var edge = chart.Edges[0];
        edge.PathGeometry = new TopologyPathGeometry("M 60 120 L 70 120");
        edge.LineStyle = TopologyEdgeLineStyle.Dashed;
        if (reverse) edge.TargetMarker = TopologyMarkerKind.OpenCircle;
        else edge.SourceMarker = TopologyMarkerKind.OpenCircle;
        var prepared = chart.Prepare(CrossingPaintControlFixture.Options());
        var stubs = prepared.Visual.Scene.Nodes.OfType<VisualScenePath>().Where(path => path.Role == "topology-edge-endpoint-connector").ToArray();
        Assert.NotEmpty(stubs);
        Assert.All(stubs, stub => Assert.Equal(4d, Math.Abs(stub.Commands[0].X - stub.Commands[1].X), 6));
    }

    [Fact]
    public void CrossingGapKeepsBothOpenMarkerInteriorsClear() {
        var chart = CrossingPaintControlFixture.Create();
        chart.CrossingPaint = new TopologyCrossingPaint(TopologyCrossingPaintStyle.Gap);
        VisualScenePath GappedLine() => Assert.Single(chart.Prepare(CrossingPaintControlFixture.Options()).Visual.Scene.Nodes
            .OfType<VisualScenePath>(), path => path.Role == "topology-edge-line" && path.Commands.Count(c => c.Kind == ChartPathCommandKind.MoveTo) == 2);
        var original = GappedLine().Commands;
        chart.Edges[1].SourceMarker = chart.Edges[1].TargetMarker = TopologyMarkerKind.OpenCircle;
        var painted = GappedLine().Commands;
        Assert.Equal(original[0].Y + 6, painted[0].Y, 6);
        Assert.Equal(original[original.Count - 1].Y - 6, painted[painted.Count - 1].Y, 6);
        Assert.Equal(original.Skip(1).SkipLast(1), painted.Skip(1).SkipLast(1));
    }

    [Theory]
    [InlineData("absent")] [InlineData("null")] [InlineData("false")] [InlineData("true")] [InlineData("\"arc\"")] [InlineData("\"gap\"")]
    public void SourceKeepsPinnedDefaultAndUnsupportedRoundedGraphsRemainAnErrorFreePaintNoOp(string value) {
        var source = CrossingPaintControlFixture.Swimlane(value); var parsed = new MermaidParser().ParseFlowchart(source);
        var chart = parsed.Document!.ToTopologyChart(); var prepared = chart.Prepare();
        CrossingPaintControlFixture.Capture(prepared.Visual, "crossing-after-source-" + value.Replace("\"", ""));
        Assert.Empty(parsed.Diagnostics); Assert.All(chart.Edges, edge => Assert.Equal(TopologyEdgeInterpolation.Rounded, edge.Interpolation));
        if (value == "false") Assert.Null(chart.CrossingPaint);
        else { Assert.NotNull(chart.CrossingPaint); Assert.Equal(TopologyCrossingCurveHandling.SkipUnsupported, chart.CrossingPaint.CurveHandling); Assert.Equal(value == "\"gap\"" ? TopologyCrossingPaintStyle.Gap : TopologyCrossingPaintStyle.Arc, chart.CrossingPaint.Style); }
        chart.CrossingPaint = null; var ordinary = chart.Prepare(); Assert.Equal(ordinary.ToSvg(), prepared.ToSvg()); Assert.Equal(ordinary.ToPng(), prepared.ToPng());
    }
    [Theory] [InlineData("true")] [InlineData("\"arc\"")] [InlineData("\"gap\"")]
    public void ExplicitLinearSourceUsesTheNativeResolvedPathAndRetainsSourcePolicy(string value) {
        var source = CrossingPaintControlFixture.Swimlane(value, "linear"); var parsed = new MermaidParser().ParseFlowchart(source);
        var chart = parsed.Document!.ToTopologyChart(); var prepared = chart.Prepare(); CrossingPaintControlFixture.Capture(prepared.Visual, "crossing-linear-source-" + value.Replace("\"", ""));
        Assert.Empty(parsed.Diagnostics); Assert.All(chart.Edges, edge => Assert.Equal(TopologyEdgeInterpolation.Linear, edge.Interpolation));
        Assert.Equal(TopologyCrossingCurveHandling.SkipUnsupported, prepared.ToInterchangeEnvelope().Topology!.CrossingPaint!.CurveHandling);
        Assert.Equal(source, parsed.Document!.SourceText); Assert.NotEmpty(prepared.ToPng());
    }
    [Theory] [InlineData("7")] [InlineData("\"lineJumps\"")] [InlineData("{}")] [InlineData("[]")]
    public void UnsupportedSourceValuesProduceLocatedErrorsInsteadOfGuessingPaint(string value) {
        var source = CrossingPaintControlFixture.Swimlane(value); var parsed = new MermaidParser().ParseFlowchart(source);
        if (Environment.GetEnvironmentVariable("CFX_BROWSER_CAPTURE_DIRECTORY") is { Length: > 0 } output) {
            Directory.CreateDirectory(output); File.WriteAllText(Path.Combine(output, "crossing-invalid-" + value.Replace("\"", "").Replace("{", "object").Replace("}", "").Replace("[", "array").Replace("]", "") + ".diagnostics.json"), JsonSerializer.Serialize(parsed.Diagnostics));
        }
        Assert.Contains(parsed.Diagnostics, diagnostic => diagnostic.Severity == MermaidDiagnosticSeverity.Error && diagnostic.Span.Line == 1 && diagnostic.Message.Contains("lineHops", StringComparison.Ordinal));
    }
    [Fact]
    public void DirectivePrecedenceUsesTheExistingLocatedConfigurationOwner() {
        var source = "---\nconfig:\n  swimlane:\n    lineHops: false\n---\n" + CrossingPaintControlFixture.Swimlane("\"gap\"");
        var parsed = new MermaidParser().ParseFlowchart(source); var chart = parsed.Document!.ToTopologyChart();
        CrossingPaintControlFixture.Capture(chart.Prepare().Visual, "crossing-source-precedence"); Assert.Empty(parsed.Diagnostics);
        Assert.Equal(TopologyCrossingPaintStyle.Gap, chart.CrossingPaint!.Style); Assert.Equal(TopologyCrossingCurveHandling.SkipUnsupported, chart.CrossingPaint.CurveHandling);
        Assert.Equal(2, parsed.Document!.Configuration.Settings.Count(setting => setting.Path == "swimlane.lineHops"));
    }
}
