using System.Xml.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using ChartForgeX.Topology;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class NativeTopologyAuthoredPaintTests {
    [Theory]
    [InlineData(TopologyNodeDisplayMode.Card, false, false)]
    [InlineData(TopologyNodeDisplayMode.Card, true, false)]
    [InlineData(TopologyNodeDisplayMode.Card, false, true)]
    [InlineData(TopologyNodeDisplayMode.Tile, false, true)]
    public void AuthoredNodeTextPaintIncludesSubtitlesAcrossCardsShapesAndChips(TopologyNodeDisplayMode display, bool shape, bool chip) {
        foreach (var mode in new[] { ThemeMode.Light, ThemeMode.Dark }) {
            var chart = new TopologyChart().Theme(VisualTheme.Graphite()).ThemeMode(mode).Viewport(new TopologyViewport(720, 400, 20)).Legend((TopologyLegend?)null)
                .Node("styled", "Title", 70, 80, n => n.Subtitle("Subcaption").Width(240).Height(160))
                .Node("focus", "Focus", 470, 80);
            var node = chart.Nodes[0];
            node.BackgroundColor = ChartColor.FromHex("#123456");
            node.LabelColor = ChartColorText.Parse("var(--node-text, #FEF3C780)");
            if (shape) { node.Shape = TopologyNodeShape.Rectangle; node.FitLabelToContent = true; }
            var options = new TopologyRenderOptions { IncludeLegend = false, IncludeStatusBadges = false, NodeDisplayMode = display,
                IncludeTileSubtitles = true, CardSubtitleMode = chip ? TopologyCardSubtitleMode.Chip : TopologyCardSubtitleMode.Text,
                DimmedOpacity = .5 };
            options.HighlightNodeIds.Add("focus");
            var prepared = chart.Prepare(options);
            var caption = Assert.Single(prepared.Visual.Scene.Nodes.OfType<VisualSceneText>(), item =>
                item.Text.Lines.Any(line => line.Text == "Subcaption"));
            Assert.Equal(ChartColor.FromRgba(254, 243, 199, 64), caption.Color);
            var svg = prepared.ToSvg(); var png = prepared.ToPng();
            var painted = Assert.Single(XDocument.Parse(svg).Descendants(), item => item.Name.LocalName == "text" && item.Value == "Subcaption");
            Assert.Contains("var(--node-text,", (string?)painted.Attribute("fill"));
            node.LabelColor = ChartColor.FromHex("#FEF3C780");
            Assert.Equal(chart.ToPng(options), png);
            node.LabelColor = null;
            var fallback = Assert.Single(chart.Prepare(options).Visual.Scene.Nodes.OfType<VisualSceneText>(), item =>
                item.Text.Lines.Any(line => line.Text == "Subcaption")).Color;
            var muted = chart.Theme.Resolve(mode).MutedForeground;
            // Without a colour of its own the subtitle is the theme's muted text, or readable ink on a fill that text would vanish in.
            var onFill = !chip && ChartColorMath.ContrastRatio(muted, ChartColor.FromHex("#123456")) < 4.5;
            var expected = onFill ? ChartColor.White : muted;
            Assert.Equal((expected.R, expected.G, expected.B), (fallback.R, fallback.G, fallback.B));
            Assert.Equal(svg, prepared.ToSvg());
            Assert.Equal(png, prepared.ToPng());
        }
    }

    /// <summary>A label is read against what a group really shows: its fill with its transparency, over the groups around it.</summary>
    [Theory]
    [InlineData(ThemeMode.Light, "#111111", 0d, false)]
    [InlineData(ThemeMode.Dark, "#FFFFFF", 0d, false)]
    [InlineData(ThemeMode.Dark, "#FFFFFF", .1, true)]
    [InlineData(ThemeMode.Dark, "#FFFFFF", 1d, true)]
    [InlineData(ThemeMode.Dark, "#FFFFFF", 1d, false)]
    public void EdgeLabels_ReadOnTheFillTheirGroupShows(ThemeMode mode, string fill, double opacity, bool plates) {
        foreach (var nested in new[] { false, true }) {
            var chart = new TopologyChart().Theme(VisualTheme.Graphite()).ThemeMode(mode).Viewport(new TopologyViewport(760, 360, 20)).Legend((TopologyLegend?)null)
                .Group("outer", "Outer", 40, 40, 680, 280);
            chart.Groups[0].BackgroundColor = ChartColor.FromHex(fill); chart.Groups[0].SurfaceOpacity = opacity;
            if (nested) { chart.Group("inner", "Inner", 60, 80, 640, 220); chart.Groups[1].ParentGroupId = "outer"; }
            var owner = nested ? "inner" : "outer";
            chart.Node("a", "A", 100, 160, n => n.GroupId(owner)).Node("b", "B", 520, 160, n => n.GroupId(owner)).Edge("ab", "a", "b", "carries");
            var scene = chart.Prepare(new TopologyRenderOptions { IncludeLegend = false, IncludeEdgeLabelBackplates = plates }).Visual.Scene;
            var label = Assert.Single(scene.Nodes.OfType<VisualSceneText>(), item => item.Role == "topology-edge-label-text");
            var canvas = chart.Theme.Resolve(mode).Background;
            var ground = plates ? scene.Nodes.OfType<VisualSceneRectangle>().Single(item => item.Role == "topology-edge-label-surface").Fill!.Value
                : ChartColorMath.CompositeOverOpaque(ChartColor.FromHex(fill).WithOpacity(opacity), canvas);
            Assert.True(ChartColorMath.ContrastRatio(label.Color, ground) >= 4.5, nested + " " + label.Color.ToHex() + " on " + ground.ToHex());
        }
    }

    [Fact]
    public void AnEdgeLabelPlateFollowsAGroupFillTheHostSuppliesThroughAVariable() {
        string? Plate(string fill) {
            var chart = new TopologyChart().Theme(VisualTheme.Graphite()).Viewport(new TopologyViewport(760, 360, 20)).Legend((TopologyLegend?)null)
                .Group("group", "Group", 40, 40, 680, 280);
            chart.Groups[0].BackgroundColor = ChartColorText.Parse(fill);
            chart.Node("a", "A", 100, 160, n => n.GroupId("group")).Node("b", "B", 520, 160, n => n.GroupId("group")).Edge("ab", "a", "b", "carries");
            return (string?)XDocument.Parse(chart.ToSvg(new TopologyRenderOptions { IncludeLegend = false })).Descendants()
                .Single(item => (string?)item.Attribute("data-cfx-role") is "topology-edge-label-clearance" or "topology-edge-label-surface").Attribute("fill");
        }
        // Without a value from the host, the plate falls back to the opaque colour under the see-through group.
        Assert.Matches("var\\(--group-fill, #[0-9A-F]{6}\\)", Plate("var(--group-fill, #00000000)"));
        Assert.Matches("^#[0-9A-F]{6}$", Plate("#00000000"));
    }

    [Theory]
    [InlineData(ThemeMode.Light)]
    [InlineData(ThemeMode.Dark)]
    public void AuthoredGroupPaintsSurviveThemeBindingsHighlightAndDetachedPreparation(ThemeMode mode) {
        var variable = Diagram(mode, true);
        var literal = Diagram(mode, false);
        var options = new TopologyRenderOptions { IncludeLegend = false, IncludeGroupStatusDots = false, DimmedOpacity = .5,
            SvgColorVariables = new SvgColorVariables().ThemeToken(VisualThemeColorToken.Surface, "--theme-card") };
        options.HighlightNodeIds.Add("focus");
        var prepared = variable.Prepare(options);
        var svg = XDocument.Parse(prepared.ToSvg());
        var surface = svg.Descendants().Single(item => (string?)item.Attribute("data-cfx-role") == "topology-group-surface");
        Assert.Contains("var(--group-fill,", (string?)surface.Attribute("fill"));
        Assert.Contains("var(--group-border,", (string?)surface.Attribute("stroke"));
        foreach (var role in new[] { "topology-group-label", "topology-group-subtitle" }) {
            var caption = Assert.Single(svg.Descendants(), item => (string?)item.Attribute("data-cfx-role") == role);
            var text = Assert.Single(caption.Descendants(), item => item.Name.LocalName == "text");
            Assert.Equal(role == "topology-group-label" ? "Domain" : "Native paints", text.Value);
            Assert.Contains("var(--group-text,", (string?)text.Attribute("fill"));
            var nativeText = Assert.Single(prepared.Visual.Scene.Nodes.OfType<VisualSceneText>(), item => item.Role == role);
            Assert.Equal(64, nativeText.Color.A);
        }
        var native = prepared.Visual.Scene.Nodes.OfType<VisualSceneRectangle>().Single(item => item.Role == "topology-group-surface");
        Assert.Equal(64, native.Fill!.Value.A);
        Assert.Equal(64, native.Stroke!.Value.A);
        var literalOptions = options.Clone(); literalOptions.SvgColorVariables = null;
        Assert.Equal(literal.ToPng(literalOptions), prepared.ToPng());
        var originalSvg = prepared.ToSvg(); var originalPng = prepared.ToPng();
        var group = variable.Groups[0];
        group.BackgroundColor = ChartColor.FromHex("#FF0000"); group.BorderColor = ChartColor.FromHex("#00FF00"); group.LabelColor = ChartColor.FromHex("#0000FF");
        Assert.Equal(originalSvg, prepared.ToSvg());
        Assert.Equal(originalPng, prepared.ToPng());
        var saved = Assert.Single(prepared.ToInterchangeEnvelope().Groups);
        Assert.Equal(("#A855F7", "var(--group-fill, #BAE6FD80)", "var(--group-border, #07598580)", "var(--group-text, #082F4980)"),
            (saved.Color, saved.BackgroundColor, saved.BorderColor, saved.LabelColor));
        saved.BackgroundColor = "#000000";
        Assert.Equal("var(--group-fill, #BAE6FD80)", Assert.Single(prepared.ToInterchangeEnvelope().Groups).BackgroundColor);
        var fitted = prepared.WithOutputSize(prepared.Width + 30, prepared.Height + 20);
        Assert.Equal("var(--group-fill, #BAE6FD80)", Assert.Single(fitted.ToInterchangeEnvelope().Groups).BackgroundColor);
    }

    [Fact]
    public void CompartmentsDoNotPaintDuplicateSurfacesOrOverrideTheirContainersClearance() {
        var chart = new TopologyChart().Viewport(new TopologyViewport(660, 400, 20)).Legend((TopologyLegend?)null)
            .Group("container", "Container", 10, 10, 610, 350)
            .Group("region", "Region", 20, 60, 590, 290)
            .Node("a", "A", 60, 160, n => n.GroupId("region"))
            .Node("b", "B", 380, 160, n => n.GroupId("region"))
            .Edge("link", "a", "b", "Owns", n => n.Routing(TopologyEdgeRouting.Straight));
        chart.Groups[0].BackgroundColor = ChartColor.FromHex("#BAE6FD");
        var compartment = chart.Groups[1];
        compartment.ParentGroupId = "container";
        compartment.Presentation = TopologyGroupPresentation.Compartment;
        compartment.BackgroundColor = ChartColor.FromHex("#FF0000");
        var options = new TopologyRenderOptions { IncludeLegend = false, VisualStyle = TopologyVisualStyle.MonitoringDashboard,
            IncludeEdgeLabelBackplates = false };
        var prepared = chart.Prepare(options);
        var surfaces = prepared.Visual.Scene.Nodes.OfType<VisualSceneRectangle>().Where(item => item.Role == "topology-group-surface").ToArray();
        Assert.Single(surfaces);
        var clearance = prepared.Visual.Scene.Nodes.OfType<VisualSceneRectangle>().Single(item => item.Role == "topology-edge-label-clearance");
        Assert.Equal(ChartColor.Parse("#BAE6FD").R, clearance.Fill!.Value.R);
        Assert.Equal(ChartColor.Parse("#BAE6FD").G, clearance.Fill!.Value.G);
        Assert.Equal(ChartColor.Parse("#BAE6FD").B, clearance.Fill!.Value.B);
        Assert.Equal("container", (string?)XDocument.Parse(prepared.ToSvg()).Descendants().Single(item => item.Attribute("data-clearance-group-id") != null).Attribute("data-clearance-group-id"));
    }

    [Fact]
    public void EdgeTextPaintIsIndependentOfLinePaintAcrossAllLabelRowsAndEndpoints() {
        var chart = new TopologyChart().Viewport(new TopologyViewport(780, 420, 20)).Legend((TopologyLegend?)null)
            .Node("a", "A", 60, 80).Node("b", "B", 500, 80)
            .Node("c", "C", 60, 270).Node("d", "D", 500, 270)
            .Edge("focus", "c", "d", "Focus", n => n.Routing(TopologyEdgeRouting.Straight))
            .Edge("styled", "a", "b", "Primary", n => n.Routing(TopologyEdgeRouting.Straight).Color(ChartColor.FromHex("#123456")));
        var edge = chart.Edges.Single(item => item.Id == "styled");
        edge.LabelColor = ChartColorText.Parse("var(--relationship-text, #7C2D1280)");
        edge.SecondaryLabel = "Secondary"; edge.TertiaryLabel = "Tertiary";
        edge.SourceLabel = "One"; edge.TargetLabel = "Many";
        var options = new TopologyRenderOptions { IncludeLegend = false, DimmedOpacity = .5 };
        options.HighlightEdgeIds.Add("focus");
        var prepared = chart.Prepare(options);
        var svg = XDocument.Parse(prepared.ToSvg());
        var labels = svg.Descendants().Where(item => item.Name.LocalName == "text" && new[] { "Primary", "Secondary", "Tertiary", "One", "Many" }.Contains(item.Value)).ToArray();
        Assert.Equal(5, labels.Length);
        Assert.All(labels, label => Assert.Contains("var(--relationship-text,", (string?)label.Attribute("fill")));
        Assert.All(prepared.Visual.Scene.Nodes.OfType<VisualSceneText>().Where(item => item.Text.Lines.Any(line => new[] { "Primary", "Secondary", "Tertiary", "One", "Many" }.Contains(line.Text))),
            item => Assert.Equal(64, item.Color.A));
        Assert.Equal(("#123456", "var(--relationship-text, #7C2D1280)"), (prepared.ToInterchangeEnvelope().Edges.Single(item => item.Id == "styled").Color,
            prepared.ToInterchangeEnvelope().Edges.Single(item => item.Id == "styled").LabelColor));
        edge.LabelColor = ChartColor.FromHex("#7C2D1280");
        Assert.Equal(chart.ToPng(options), prepared.ToPng());
    }

    private static TopologyChart Diagram(ThemeMode mode, bool variables) {
        string Paint(string name, string fallback) => variables ? "var(--" + name + ", " + fallback + ")" : fallback;
        var chart = new TopologyChart().Theme(VisualTheme.Graphite()).ThemeMode(mode).Viewport(new TopologyViewport(780, 380, 20)).Legend((TopologyLegend?)null)
            .Group("domain", "Domain", 20, 20, 520, 310, n => n.Subtitle("Native paints").Color(ChartColor.FromHex("#A855F7")))
            .Node("member", "Member", 80, 130, n => n.GroupId("domain"))
            .Node("focus", "Focus", 590, 130);
        chart.Groups[0].BackgroundColor = ChartColorText.Parse(Paint("group-fill", "#BAE6FD80"));
        chart.Groups[0].BorderColor = ChartColorText.Parse(Paint("group-border", "#07598580"));
        chart.Groups[0].LabelColor = ChartColorText.Parse(Paint("group-text", "#082F4980"));
        return chart;
    }
}
