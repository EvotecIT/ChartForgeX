using System;
using System.Linq;
using System.Xml.Linq;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;
using Xunit;
using static ChartForgeX.Tests.TopologyEdgePresentationTests;

namespace ChartForgeX.Tests;

public sealed class TopologySiblingGroupingTests {
    [Fact]
    public void SameKindLeavesUnderOneParentBecomeOneCardWithMemberRows() {
        var chart = Site(5).SiblingGrouping(new TopologySiblingGrouping { TitleFormatter = (kind, members) => "Domain controllers" });
        chart.Nodes.Single(node => node.Id == "dc2").Badge = "PDC";
        chart.Nodes.Single(node => node.Id == "dc3").Status = TopologyHealthStatus.Warning;
        var prepared = chart.Prepare(Options());
        Assert.Equal(3, prepared.NodeCount);
        Assert.Equal(2, prepared.EdgeCount);
        var document = XDocument.Parse(prepared.ToSvg());
        var card = Assert.Single(document.Descendants(), element => Role(element) == "topology-node" && element.Attribute("data-sibling-count") != null);
        Assert.Equal("5", (string?)card.Attribute("data-sibling-count"));
        Assert.Equal("dc1 dc2 dc3 dc4 dc5", (string?)card.Attribute("data-sibling-member-ids"));
        Assert.Equal("Domain controllers", (string?)card.Attribute("data-node-label"));
        Assert.Equal("Warning", (string?)card.Attribute("data-cfx-status"));
        var rows = card.Descendants().Where(element => Role(element) == "topology-sibling-row").ToArray();
        Assert.Equal(new[] { "dc1", "dc2", "dc3", "dc4", "dc5" }, rows.Select(row => (string?)row.Attribute("data-node-id")));
        Assert.Equal("10.0.0.1", (string?)rows[0].Attribute("data-node-subtitle"));
        Assert.Single(rows[1].Descendants(), element => Role(element) == "topology-sibling-chip-surface");
        var surface = Rect(card.Elements().First(element => Role(element) == "topology-node-surface"));
        Assert.Equal(TopologySiblingCard.HeaderHeight + 5 * TopologySiblingCard.RowHeight + TopologySiblingCard.BottomPadding, surface.Height, 3);
        // Every row sits inside the card below its header.
        Assert.All(rows.SelectMany(row => row.Descendants()).Where(element => element.Name.LocalName == "rect").Select(Rect),
            rect => Assert.True(rect.Y >= surface.Y + TopologySiblingCard.HeaderHeight - 1 && rect.Bottom <= surface.Bottom && rect.Right <= surface.Right));
        Assert.DoesNotContain(document.Descendants(), element => Role(element) == "topology-sibling-toggle");
        var edge = Assert.Single(document.Descendants(), element => Role(element) == "topology-edge" && (string?)element.Attribute("data-target-node-id") == (string?)card.Attribute("data-node-id"));
        Assert.Equal("hub", (string?)edge.Attribute("data-source-node-id"));
        Assert.Equal(5, chart.Nodes.Count(node => node.Kind == TopologyNodeKind.Server));
    }

    [Fact]
    public void ThresholdKindAndNamedNodesDecideWhatIsGrouped() {
        Assert.Equal(7, Site(5).SiblingGrouping(new TopologySiblingGrouping { MinimumCount = 6,  }).Prepare(Options()).NodeCount);
        Assert.Equal(7, Site(5).Prepare(Options()).NodeCount);

        var mixed = Site(4).SiblingGrouping(new TopologySiblingGrouping {  });
        mixed.Nodes.Single(node => node.Id == "dc4").Kind = TopologyNodeKind.Database;
        Assert.Equal(4, mixed.Prepare(Options()).NodeCount);

        var named = Site(3).SiblingGrouping(new TopologySiblingGrouping {  });
        named.Scenarios.Add(new TopologyScenario { Id = "path", Label = "Path" });
        named.Scenarios[0].Steps.Add(new TopologyScenarioStep { Id = "dc1", Kind = TopologyScenarioStepKind.Node });
        Assert.Equal(5, named.Prepare(Options()).NodeCount);

        var routed = Site(3).SiblingGrouping(new TopologySiblingGrouping {  });
        routed.Scenarios.Add(new TopologyScenario { Id = "replication", Label = "Replication" });
        routed.Scenarios[0].Steps.Add(new TopologyScenarioStep { Id = "e1", Kind = TopologyScenarioStepKind.Edge });
        var kept = routed.Prepare(Options());
        Assert.Equal(5, kept.NodeCount);
        Assert.Contains(XDocument.Parse(kept.ToSvg()).Descendants(), element => Role(element) == "topology-edge" && (string?)element.Attribute("data-edge-id") == "e1");

        var viewed = Site(3).SiblingGrouping(new TopologySiblingGrouping {  });
        var view = new TopologyView(); view.FocusNodeIds.Add("dc1"); view.NeighborDepth = 1;
        var focused = viewed.Prepare(new TopologyRenderOptions { FitContentToViewport = false, View = view });
        Assert.Contains(XDocument.Parse(focused.ToSvg()).Descendants(), element => Role(element) == "topology-node" && (string?)element.Attribute("data-node-id") == "dc1");

        var mixed2 = Site(6).SiblingGrouping(new TopologySiblingGrouping {  });
        foreach (var edge in mixed2.Edges.Where(edge => edge.Id is "e4" or "e5" or "e6")) { edge.SourceNodeId = edge.TargetNodeId; edge.TargetNodeId = "hub"; }
        var split = XDocument.Parse(mixed2.Prepare(Options()).ToSvg());
        Assert.Equal(new[] { "3", "3" }, split.Descendants().Where(element => element.Attribute("data-sibling-count") != null).Select(element => (string?)element.Attribute("data-sibling-count")));
        Assert.Contains(split.Descendants(), element => Role(element) == "topology-edge" && (string?)element.Attribute("data-target-node-id") == "hub");

        var highlighted = new TopologyRenderOptions { FitContentToViewport = false }; highlighted.HighlightEdgeIds.Add("e2");
        Assert.Equal(5, Site(3).SiblingGrouping(new TopologySiblingGrouping {  }).Prepare(highlighted).NodeCount);
        var selected = new TopologyRenderOptions { FitContentToViewport = false }; selected.SelectedNodeIds.Add("dc3");
        Assert.Equal(5, Site(3).SiblingGrouping(new TopologySiblingGrouping {  }).Prepare(selected).NodeCount);

        var health = Site(3).SiblingGrouping(new TopologySiblingGrouping {  });
        health.Nodes.Single(node => node.Id == "dc3").Status = TopologyHealthStatus.Critical;
        var healthy = new TopologyView(); healthy.HealthStatuses.Add(TopologyHealthStatus.Healthy);
        Assert.Contains(XDocument.Parse(health.Prepare(new TopologyRenderOptions { FitContentToViewport = false, View = healthy }).ToSvg()).Descendants(),
            element => Role(element) == "topology-node" && (string?)element.Attribute("data-node-id") == "dc1");

        var shared = Site(3).SiblingGrouping(new TopologySiblingGrouping {  });
        foreach (var index in new[] { 1, 2, 3 }) shared.EdgeStripe("e" + index, ChartColor.FromHex("#2563EB"), "IP").EdgeStripe("e" + index, ChartColor.FromHex("#F97316"), "SMTP").EdgeChip("e" + index, "cost 100")
            .UpdateEdge("e" + index, e => e.SourceLabel(null).TargetLabel("bridgehead")).UpdateEdge("e" + index, e => e.UplinkEnd(TopologyEdgeEnd.Target));
        var aggregate = XDocument.Parse(shared.Prepare(Options()).ToSvg()).Descendants().Single(element => Role(element) == "topology-edge"
            && ((string?)element.Attribute("data-target-node-id"))!.EndsWith("~siblings", StringComparison.Ordinal));
        Assert.Equal("#2563EB;#F97316", (string?)aggregate.Attribute("data-edge-stripes"));
        Assert.Equal("cost 100", (string?)aggregate.Attribute("data-edge-chips"));
        Assert.Equal("↑ bridgehead", (string?)aggregate.Attribute("data-target-label"));

        var hidden = Site(3).SiblingGrouping(new TopologySiblingGrouping {  });
        foreach (var node in hidden.Nodes.Where(node => node.Kind == TopologyNodeKind.Server)) node.DisplayMode = TopologyNodeDisplayMode.Hidden;
        Assert.DoesNotContain(XDocument.Parse(hidden.Prepare(Options()).ToSvg()).Descendants(), element => element.Attribute("data-sibling-count") != null);

        var styled = Site(3).SiblingGrouping(new TopologySiblingGrouping {  });
        foreach (var index in new[] { 1, 2, 3 }) styled.EdgeStroke("e" + index, 3, .6, 6, 2).UpdateEdge("e" + index, e => e.SourceMarker(null).TargetMarker(TopologyMarkerKind.Arrow));
        var styledEdge = XDocument.Parse(styled.Prepare(Options()).ToSvg()).Descendants().Single(element => Role(element) == "topology-edge"
            && ((string?)element.Attribute("data-target-node-id"))!.EndsWith("~siblings", StringComparison.Ordinal));
        Assert.Equal(("3", "0.6", "6 2", "Arrow"), ((string?)styledEdge.Attribute("data-edge-stroke-width"), (string?)styledEdge.Attribute("data-edge-opacity"),
            (string?)styledEdge.Attribute("data-edge-dash-pattern"), (string?)styledEdge.Attribute("data-target-marker")));

        var both = Site(3).SiblingGrouping(new TopologySiblingGrouping {  });
        foreach (var index in new[] { 1, 2, 3 }) both.Edge("back" + index, "dc" + index, "hub", n => n.Kind(TopologyEdgeKind.Replication));
        var bothWays = XDocument.Parse(both.Prepare(Options()).ToSvg());
        var cardId = (string?)bothWays.Descendants().Single(element => element.Attribute("data-sibling-count") != null).Attribute("data-node-id");
        Assert.Single(bothWays.Descendants(), element => Role(element) == "topology-edge" && (string?)element.Attribute("data-target-node-id") == cardId);
        Assert.Single(bothWays.Descendants(), element => Role(element) == "topology-edge" && (string?)element.Attribute("data-source-node-id") == cardId);

        var linked = Site(3).SiblingGrouping(new TopologySiblingGrouping {  }).Edge("peer", "dc1", "dc2");
        Assert.Equal(5, linked.Prepare(Options()).NodeCount);
    }

    [Fact]
    public void LongMemberListsSummariseTheRowsBeyondTheLimit() {
        var prepared = Site(12).SiblingGrouping(new TopologySiblingGrouping { MaximumRows = 8,  }).Prepare(Options());
        var card = XDocument.Parse(prepared.ToSvg()).Descendants().Single(element => element.Attribute("data-sibling-count") != null);
        Assert.Equal(7, card.Descendants().Count(element => Role(element) == "topology-sibling-row"));
        Assert.Single(card.Descendants(), element => Role(element) == "topology-sibling-more");
        Assert.Equal("12", (string?)card.Attribute("data-sibling-count"));
    }

    [Fact]
    public void SavedGroupedChartsReopenWithTheirCardMembers() {
        var chart = Site(14).SiblingGrouping(new TopologySiblingGrouping { TitleFormatter = (kind, members) => "Domain controllers" });
        chart.Nodes.Single(node => node.Id == "dc2").Href = "https://example.test/dc2";
        chart.Nodes.Single(node => node.Id == "dc4").Subtitle = "~ops~";
        chart.Nodes.Single(node => node.Id == "dc3").Status = TopologyHealthStatus.Warning;
        var prepared = chart.Prepare(Options());
        var restored = VisualArtifactInterchangeEnvelope.FromJson(prepared.ToInterchangeEnvelope().ToJson()).ToTopologyChart();
        var card = Assert.Single(restored.Nodes, node => node.SiblingGroup != null);
        Assert.Equal(14, card.SiblingGroup!.Members.Count);
        Assert.True(card.SiblingGroup.Collapsed);
        Assert.Equal(7, card.SiblingGroup.VisibleCount);
        Assert.Equal("https://example.test/dc2", card.SiblingGroup.Members[1].Href);
        Assert.Equal(TopologyHealthStatus.Warning, card.SiblingGroup.Members[2].Status);
        Assert.Null(card.SiblingGroup.Members[0].Badge);
        Assert.Equal("~ops~", card.SiblingGroup.Members[3].Subtitle);
        Assert.DoesNotContain(card.Metadata.Keys, key => key.StartsWith("chartforgex.siblings.", StringComparison.Ordinal));
        var original = XDocument.Parse(prepared.ToSvg()).Descendants().Single(element => element.Attribute("data-sibling-count") != null);
        var reopened = XDocument.Parse(restored.Prepare(Options()).ToSvg()).Descendants().Single(element => element.Attribute("data-sibling-count") != null);
        Assert.Equal((string?)original.Attribute("data-sibling-member-ids"), (string?)reopened.Attribute("data-sibling-member-ids"));
        Assert.Equal(7, reopened.Descendants().Count(element => Role(element) == "topology-sibling-row"));
    }

    [Fact]
    public void SummaryOnlyCardsReopenAndLabelFreeStylesStayLabelFree() {
        var summary = Site(4).SiblingGrouping(new TopologySiblingGrouping { MaximumRows = 1,  }).Prepare(Options());
        var reopened = VisualArtifactInterchangeEnvelope.FromJson(summary.ToInterchangeEnvelope().ToJson()).ToTopologyChart();
        var card = Assert.Single(reopened.Nodes, node => node.SiblingGroup != null).SiblingGroup!;
        Assert.Equal((0, 4), (card.VisibleCount, card.Members.Count));

        var labelled = XDocument.Parse(Site(4).SiblingGrouping(new TopologySiblingGrouping {  }).Prepare(Options()).ToSvg());
        Assert.Contains(labelled.Descendants(), element => Role(element) == "topology-sibling-title");
        Assert.Equal(4, labelled.Descendants().Count(element => Role(element) == "topology-sibling-name"));
        var options = Options(); options.IncludeNodeLabels = false;
        var plain = XDocument.Parse(Site(4).SiblingGrouping(new TopologySiblingGrouping {  }).Prepare(options).ToSvg());
        Assert.DoesNotContain(plain.Descendants(), element => Role(element) is "topology-sibling-title" or "topology-sibling-name" or "topology-sibling-secondary");
        Assert.Equal(4, plain.Descendants().Count(element => Role(element) == "topology-sibling-row"));
    }

    [Fact]
    public void LargeSetsStartCollapsedToTheirHeaderAndCount() {
        var prepared = Site(40).SiblingGrouping(new TopologySiblingGrouping {  }).Prepare(Options());
        var card = XDocument.Parse(prepared.ToSvg()).Descendants().Single(element => element.Attribute("data-sibling-count") != null);
        Assert.Equal("false", (string?)card.Attribute("data-sibling-expanded"));
        var surface = Rect(card.Elements().First(element => Role(element) == "topology-node-surface"));
        Assert.Equal(TopologySiblingCard.HeaderHeight, surface.Height, 3);
        var rows = card.Descendants().Single(element => Role(element) == "topology-sibling-rows");
        Assert.Equal("0", (string?)rows.Attribute("opacity"));
        Assert.Equal(7, rows.Descendants().Count(element => Role(element) == "topology-sibling-row"));
        Assert.DoesNotContain(rows.Descendants(), element => element.Name.LocalName is "a" or "title");
        Assert.Equal(TopologySiblingCard.HeaderHeight + 8 * TopologySiblingCard.RowHeight + TopologySiblingCard.BottomPadding,
            double.Parse((string)card.Attribute("data-sibling-expanded-height")!, System.Globalization.CultureInfo.InvariantCulture), 3);
        Assert.Equal("true", (string?)XDocument.Parse(Site(40).SiblingGrouping(new TopologySiblingGrouping { CollapseCount = 0,  }).Prepare(Options()).ToSvg()).Descendants()
            .Single(element => element.Attribute("data-sibling-count") != null).Attribute("data-sibling-expanded"));
    }

    [Theory]
    [InlineData(TopologyLayoutDirection.TopToBottom)]
    [InlineData(TopologyLayoutDirection.LeftToRight)]
    public void ManyChildrenStaggerIntoTwoOffsetRowsWithClearLinks(TopologyLayoutDirection direction) {
        var chart = Site(12, direction).SiblingGrouping(new TopologySiblingGrouping { MinimumCount = 50,  });
        var document = XDocument.Parse(chart.Prepare(Options()).ToSvg());
        var vertical = direction == TopologyLayoutDirection.TopToBottom;
        var children = document.Descendants().Where(element => Role(element) == "topology-node" && ((string?)element.Attribute("data-node-id"))!.StartsWith("dc", StringComparison.Ordinal))
            .Select(element => (Id: (string)element.Attribute("data-node-id")!, Row: (string?)element.Attribute("data-cfx-meta-siblinggroup-staggerrow"),
                Box: Rect(element.Elements().First(child => Role(child) == "topology-node-surface")))).ToArray();
        Assert.Equal(12, children.Length);
        Assert.Equal(6, children.Count(child => child.Row == "0"));
        Assert.Equal(6, children.Count(child => child.Row == "1"));
        double Rank(ChartRect box) => vertical ? box.Y : box.X;
        double Along(ChartRect box) => vertical ? box.X + box.Width / 2 : box.Y + box.Height / 2;
        Assert.Single(children.Where(child => child.Row == "0").Select(child => Math.Round(Rank(child.Box))).Distinct());
        Assert.Single(children.Where(child => child.Row == "1").Select(child => Math.Round(Rank(child.Box))).Distinct());
        // Consecutive children alternate rows and sit half a slot apart, so the far row looks through the gaps.
        var ordered = children.OrderBy(child => Along(child.Box)).ToArray();
        Assert.All(ordered.Skip(1).Select((child, index) => (child, previous: ordered[index])), pair => Assert.NotEqual(pair.previous.Row, pair.child.Row));
        foreach (var a in children) Assert.DoesNotContain(children, b => b.Id != a.Id && Overlaps(a.Box, b.Box));
        foreach (var edge in document.Descendants().Where(element => Role(element) == "topology-edge")) {
            var target = (string?)edge.Attribute("data-target-node-id");
            var route = Points((string?)edge.Descendants().First(element => Role(element) == "topology-edge-line").Attribute("d"));
            foreach (var other in children.Where(child => child.Id != target))
                Assert.False(Crosses(route, other.Box), target + " crosses " + other.Id);
        }
    }

    [Fact]
    public void InteractiveCardsCarryTheToggleAndCollapsedGeometry() {
        var html = Site(4).SiblingGrouping(new TopologySiblingGrouping {  }).ToInteractiveHtmlFragment(Options());
        Assert.Contains("data-cfx-role=\"topology-sibling-toggle\"", html);
        Assert.Contains("data-sibling-collapsed-height=\"36\"", html);
        Assert.Contains("data-sibling-expanded=\"true\"", html);
        Assert.Contains("cfx-topology-sibling-toggle", html);
    }

    private static TopologyChart Site(int controllers, TopologyLayoutDirection direction = TopologyLayoutDirection.TopToBottom) {
        var chart = new TopologyChart().Id("site").Viewport(new TopologyViewport(1200, 700, 30)).LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(direction).Legend((TopologyLegend?)null)
            .Node("hub", "London", n => n.Kind(TopologyNodeKind.Location).Status(TopologyHealthStatus.Healthy))
            .Node("par", "Paris", n => n.Kind(TopologyNodeKind.Location).Status(TopologyHealthStatus.Healthy))
            .Edge("link", "hub", "par", n => n.Kind(TopologyEdgeKind.Replication));
        for (var index = 1; index <= controllers; index++)
            chart.Node("dc" + index, "LON-DC" + index.ToString("00", System.Globalization.CultureInfo.InvariantCulture), n => n.Kind(TopologyNodeKind.Server).Status(TopologyHealthStatus.Healthy).Subtitle("10.0.0." + index).Symbol("DC"))
                .Edge("e" + index, "hub", "dc" + index, n => n.Kind(TopologyEdgeKind.Replication));
        return chart;
    }

    private static bool Crosses(ChartPoint[] route, ChartRect box) {
        var inner = new ChartRect(box.X + 1, box.Y + 1, box.Width - 2, box.Height - 2);
        for (var index = 1; index < route.Length; index++) {
            var a = route[index - 1]; var b = route[index];
            for (var step = 0; step <= 40; step++) {
                var x = a.X + (b.X - a.X) * step / 40; var y = a.Y + (b.Y - a.Y) * step / 40;
                if (x > inner.X && x < inner.Right && y > inner.Y && y < inner.Bottom) return true;
            }
        }
        return false;
    }
}
