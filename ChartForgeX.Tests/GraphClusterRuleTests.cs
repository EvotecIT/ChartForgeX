using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class GraphClusterRuleTests {
    // Two hubs (dc01 with four sites, dc02 with three) joined by a link, plus a leaf chain hanging off "core".
    private static GraphScene Directory() {
        var scene = GraphScene.Create("rules", "Directory")
            .AddNode("dc01", "DC01", node => node.Kind = "domain-controller")
            .AddNode("dc02", "DC02", node => node.Kind = "domain-controller")
            .AddNode("core", "Core switch")
            .AddNode("printer", "Printer", node => node.Kind = "device")
            .AddNode("scanner", "Scanner", node => node.Kind = "device");
        foreach (var site in new[] { "s1", "s2", "s3", "s4" }) scene.AddNode(site, "Site " + site).AddEdge("dc01-" + site, "dc01", site);
        foreach (var site in new[] { "s5", "s6", "s7" }) scene.AddNode(site, "Site " + site).AddEdge("dc02-" + site, "dc02", site);
        scene.AddEdge("dc01-dc02", "dc01", "dc02").AddEdge("dc02-core", "dc02", "core")
            .AddEdge("core-printer", "core", "printer").AddEdge("core-scanner", "core", "scanner");
        return scene;
    }

    [Fact]
    public void HubRuleClustersEachHubWithItsUnclusteredNeighboursUnderStableIds() {
        var scene = Directory();
        scene.Options.Cluster.Rules.Add(GraphClusterRule.Hubs(4));

        var clusters = scene.GetEffectiveClusters();

        // dc01 has 5 neighbours and dc02 has 5 too; ties go by id, so dc01 takes dc02 and dc02 can't become a hub.
        var hub = Assert.Single(clusters);
        Assert.Equal("hub-dc01", hub.Id);
        Assert.Equal("DC01", hub.Label);
        Assert.Equal("hub", hub.Kind);
        Assert.Equal(new[] { "dc01", "dc02", "s1", "s2", "s3", "s4" }, hub.NodeIds);
        Assert.Equal("rule-hubs", hub.Metadata["cluster.source"]);
        Assert.Equal("dc01", hub.Metadata["cluster.anchorNodeId"]);
        Assert.Equal(Ids(clusters), Ids(scene.GetEffectiveClusters()));
    }

    [Fact]
    public void HubNeighbourFilterKeepsOtherHubsOut() {
        var scene = Directory();
        scene.Options.Cluster.Rules.Add(GraphClusterRule.Hubs(4, node => node.Kind != "domain-controller"));

        var clusters = scene.GetEffectiveClusters();

        Assert.Equal(new[] { "hub-dc01", "hub-dc02" }, Ids(clusters));
        Assert.Equal(new[] { "dc01", "s1", "s2", "s3", "s4" }, clusters[0].NodeIds);
        Assert.Equal(new[] { "core", "dc02", "s5", "s6", "s7" }, clusters[1].NodeIds);
    }

    [Fact]
    public void OutlierRuleGroupsLeavesWithTheirNeighbour() {
        var scene = Directory();
        scene.Options.Cluster.Rules.Add(GraphClusterRule.Outliers());

        var clusters = scene.GetEffectiveClusters();

        Assert.Equal(new[] { "outliers-core", "outliers-dc01", "outliers-dc02" }, Ids(clusters));
        Assert.Equal(new[] { "core", "printer", "scanner" }, clusters[0].NodeIds);
        Assert.Equal(new[] { "dc01", "s1", "s2", "s3", "s4" }, clusters[1].NodeIds);
        Assert.Equal("outlier", clusters[0].Kind);
        Assert.Equal("Core switch", clusters[0].Label);
    }

    [Fact]
    public void RulesRunInOrderAndNeverShareNodes() {
        var scene = Directory();
        scene.AddCluster("declared", "Declared", new[] { "printer" });
        scene.Options.Cluster.Rules.Add(GraphClusterRule.Where("controllers", "Domain controllers", node => node.Kind == "domain-controller"));
        scene.Options.Cluster.Rules.Add(GraphClusterRule.Outliers());

        var clusters = scene.GetEffectiveClusters();

        Assert.Equal(new[] { "declared", "controllers", "outliers-core", "outliers-dc01", "outliers-dc02" }, Ids(clusters));
        Assert.Equal(new[] { "dc01", "dc02" }, clusters[1].NodeIds);
        Assert.Equal("group", clusters[1].Kind);
        // The anchor already belongs to the predicate cluster, so its leaves form the outlier cluster on their own.
        Assert.Equal(new[] { "s1", "s2", "s3", "s4" }, clusters[3].NodeIds);
        Assert.Equal(new[] { "core", "scanner" }, clusters[2].NodeIds);
        var all = clusters.SelectMany(cluster => cluster.NodeIds).ToArray();
        Assert.Equal(all.Length, all.Distinct().Count());
    }

    [Fact]
    public void PredicateRuleIdThatCollidesWithADeclaredClusterGetsASuffix() {
        var scene = Directory();
        scene.AddCluster("devices", "Declared", new[] { "s1", "s2" });
        scene.AddCluster("devices-2", "Declared too", new[] { "s3", "s4" });
        scene.Options.Cluster.Rules.Add(GraphClusterRule.Where("devices", "Devices", node => node.Kind == "device"));

        var clusters = scene.GetEffectiveClusters();

        Assert.Equal(new[] { "devices", "devices-2", "devices-3" }, Ids(clusters));
    }

    [Fact]
    public void ConnectionRuleAndSmallGroupsFollowTheMinimumClusterSize() {
        var scene = Directory();
        scene.Options.Cluster.MinimumClusterSize = 3;
        scene.Options.Cluster.Rules.Add(GraphClusterRule.Connections("core", idPrefix: "around"));
        scene.Options.Cluster.Rules.Add(GraphClusterRule.Where("lonely", "Lonely", node => node.Id == "s7"));

        var cluster = Assert.Single(scene.GetEffectiveClusters());

        Assert.Equal("around-core", cluster.Id);
        Assert.Equal(new[] { "core", "dc02", "printer", "scanner" }, cluster.NodeIds);
    }

    [Fact]
    public void RulesNeedTheClusteringFeatureAndRespectCollapsePolicy() {
        var scene = Directory();
        var rule = GraphClusterRule.Outliers();
        rule.Collapsed = true;
        scene.Options.Cluster.Rules.Add(rule);
        Assert.All(scene.GetEffectiveClusters(), cluster => Assert.True(cluster.Collapsed));

        scene.Options.Disable(GraphSceneFeatures.Clustering);
        Assert.Empty(scene.GetEffectiveClusters());
    }

    [Fact]
    public void RuleFactoriesRejectInvalidInput() {
        Assert.Throws<ArgumentOutOfRangeException>(() => GraphClusterRule.Hubs(1));
        Assert.Throws<ArgumentNullException>(() => GraphClusterRule.Where("x", "X", null!));
        Assert.Throws<ArgumentException>(() => GraphClusterRule.Where("not a token", "X", _ => true));
        Assert.Throws<ArgumentException>(() => GraphClusterRule.Connections("bad id"));
    }

    [Fact]
    public void RuleClustersReachHtmlAndStaticSvgWithTheirIds() {
        var scene = Directory();
        var rule = GraphClusterRule.Hubs(4, node => node.Kind != "domain-controller");
        rule.Collapsed = true;
        scene.Options.Cluster.Rules.Add(rule);

        var html = scene.ToGraphExplorerHtmlFragment();
        var svg = scene.ToGraphSvg();

        Assert.Contains("data-cluster-id=\"hub-dc01\"", html, StringComparison.Ordinal);
        Assert.Contains("data-cluster-node-ids=\"dc01,s1,s2,s3,s4\"", html, StringComparison.Ordinal);
        Assert.Contains("data-cluster-collapsed=\"true\"", html, StringComparison.Ordinal);
        Assert.Contains("data-node-cluster=\"hub-dc02\"", html, StringComparison.Ordinal);
        Assert.Contains("hub-dc01", svg, StringComparison.Ordinal);
        Assert.Contains("hub-dc02", svg, StringComparison.Ordinal);
        Assert.Contains("data-cluster-id=\"hub-dc01\"", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("data-cluster-collapsed=\"true\"", svg, StringComparison.Ordinal);
        Assert.Contains("data-node-id=\"s1\"", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void InteractiveRenderingEvaluatesAHostPredicateOncePerNode() {
        var scene = GraphScene.Create("predicate", "Predicate").AddNode("a", "A").AddNode("b", "B");
        var calls = 0;
        scene.Options.Cluster.Rules.Add(GraphClusterRule.Where("members", "Members", _ => ++calls <= 2));

        var html = scene.ToGraphExplorerHtmlFragment();

        Assert.Contains("data-cluster-id=\"members\"", html, StringComparison.Ordinal);
        Assert.Equal(2, calls);
    }

    private static string[] Ids(IEnumerable<GraphSceneCluster> clusters) => clusters.Select(cluster => cluster.Id).ToArray();
}
