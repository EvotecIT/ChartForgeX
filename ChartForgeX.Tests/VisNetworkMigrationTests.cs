using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class VisNetworkMigrationTests {
    // Shaped like the HtmlForgeX 2.x physics and node styling examples: a forceAtlas2Based solver, stabilization,
    // box and icon nodes, colour objects with highlight states, fixed positions and global edge defaults.
    private const string StyledOptions = """
        {"autoResize":true,"width":"100%","height":"400px",
         "physics":{"enabled":true,"solver":"forceAtlas2Based","forceAtlas2Based":{"gravitationalConstant":-26,"centralGravity":0.005,"springLength":230,"springConstant":0.18,"avoidOverlap":0.5},
           "maxVelocity":146,"timestep":0.35,"stabilization":{"enabled":true,"iterations":150,"updateInterval":25,"onlyDynamicEdges":false},"wind":{"x":0,"y":0}},
         "layout":{"randomSeed":42,"improvedLayout":true},
         "interaction":{"hover":true,"multiselect":true,"navigationButtons":true,"keyboard":{"enabled":true},"hideEdgesOnDrag":true,"selectConnectedEdges":true,"tooltipDelay":200},
         "nodes":{"shape":"box","font":{"color":"#ffffff","size":14,"face":"Segoe UI"},"borderWidth":2},
         "edges":{"arrows":{"to":{"enabled":true,"type":"vee","scaleFactor":1.2}},"color":{"color":"#64748b","highlight":"#2563eb","inherit":false},"smooth":{"enabled":true,"type":"cubicBezier","roundness":0.4}},
         "groups":{"useDefaultGroups":false,"servers":{"color":{"background":"#1e40af","border":"#1e3a8a"},"shape":"database"}},
         "configure":{"enabled":true,"filter":"physics","showButton":true},
         "clickToUse":false,"someFutureOption":1}
        """;

    private const string StyledNodes = """
        [{"id":"web","label":"Web","group":"servers","title":"Front end","x":0,"y":0,"fixed":{"x":true,"y":true}},
         {"id":"db 1","label":"Database","group":"servers","color":{"background":"#16a34a","highlight":{"background":"#22c55e"}}},
         {"id":7,"label":"Seven","shape":"hexagon","size":30,"icon":{"code":"","face":"FontAwesome"},"shadow":true,"ctxRenderer":"x"},
         {"id":"cache","label":"Cache","shape":"custom","hidden":false,"physics":false,"value":10}]
        """;

    private const string StyledEdges = """
        [{"id":"e1","from":"web","to":"db 1","label":"reads","title":"SQL","width":3,"dashes":[6,3],"length":180},
         {"from":"web","to":7,"arrows":"to, middle","smooth":false,"color":"red","value":4},
         {"from":7,"to":"cache","arrows":{"from":{"enabled":true,"type":"crow"}},"smooth":{"type":"continuous"},"color":{"inherit":"from"},"shadow":true},
         {"from":"cache","to":"missing"}]
        """;

    [Fact]
    public void StyledHtmlForgeXConfigurationMapsEveryOptionOrReportsIt() {
        var result = VisNetworkMigration.Translate("styled", "Styled network", new VisNetworkMigrationInput { NodesJson = StyledNodes, EdgesJson = StyledEdges, OptionsJson = StyledOptions });
        var scene = result.Scene;

        Assert.Equal(GraphPhysicsSolver.ForceAtlas2, scene.Options.Physics.Solver);
        Assert.True(scene.Options.HasFeature(GraphSceneFeatures.RuntimePhysics) && scene.Options.HasFeature(GraphSceneFeatures.Stabilization));
        Assert.Equal(-26, scene.Options.Physics.ForceAtlas2.GravitationalConstant);
        Assert.Equal(230, scene.Options.Physics.ForceAtlas2.SpringLength);
        Assert.Equal(0.5, scene.Options.Physics.ForceAtlas2.AvoidOverlap);
        Assert.Equal(150, scene.Options.Physics.Stabilization.Iterations);
        Assert.Equal(25, scene.Options.Physics.Stabilization.UpdateInterval);
        Assert.Equal(146, scene.Options.Physics.MaxVelocity);
        // The compatibility envelope's own spring values must not leak into the vis-network defaults.
        Assert.Equal(-2000, scene.Options.Physics.BarnesHut.GravitationalConstant);
        Assert.Equal(95, scene.Options.Physics.BarnesHut.SpringLength);
        Assert.True(scene.Options.HasFeature(GraphSceneFeatures.MultiSelection));
        Assert.Equal("true", scene.Metadata["vis.configure"]);

        var web = scene.Nodes.Single(node => node.Id == "web");
        Assert.Equal(GraphNodeShape.Database, web.Shape);
        Assert.Equal("#1e40af", web.Style.BackgroundColor);
        Assert.Equal("#1e3a8a", web.Style.BorderColor);
        Assert.Equal("#ffffff", web.Style.LabelColor);
        Assert.Equal("Front end", web.Tooltip);
        Assert.True(web.Fixed);
        Assert.Equal("servers", web.GroupId);
        Assert.Null(web.ClusterId);
        Assert.Empty(scene.Clusters);
        var db = scene.Nodes.Single(node => node.Metadata.TryGetValue("vis.id", out var id) && id == "db 1");
        Assert.Equal("#16a34a", db.Style.BackgroundColor);
        Assert.Null(db.Style.BorderColor);
        var seven = scene.Nodes.Single(node => node.Id == "7");
        Assert.Equal(GraphNodeShape.Circle, seven.Shape);
        Assert.Equal(30, seven.Size);
        Assert.True(seven.Style.Shadow);

        Assert.Equal(3, scene.Edges.Count);
        var reads = scene.Edges.Single(edge => edge.Id == "e1");
        Assert.True(reads.TargetArrow);
        Assert.Equal(GraphEdgeArrowShape.Vee, reads.Style.TargetArrowShape);
        Assert.Equal(1.2, reads.Style.ArrowScale);
        Assert.Equal("6 3", reads.Style.DashPattern);
        Assert.Equal(3, reads.Style.Width);
        Assert.Equal(GraphEdgeShape.Curve, reads.Shape);
        Assert.Equal("SQL", reads.Tooltip);
        var toSeven = scene.Edges.Single(edge => edge.TargetNodeId == "7");
        Assert.True(toSeven.TargetArrow && toSeven.MiddleArrow && !toSeven.SourceArrow);
        Assert.Equal(GraphEdgeShape.Line, toSeven.Shape);
        Assert.Equal("red", toSeven.Style.Color);
        var toCache = scene.Edges.Single(edge => edge.TargetNodeId == "cache");
        Assert.True(toCache.SourceArrow);
        Assert.True(toCache.TargetArrow);
        Assert.Equal(GraphEdgeShape.ContinuousCurve, toCache.Shape);

        AssertOutcome(result, "options.autoResize", VisNetworkMigrationOutcome.NotNeeded);
        AssertOutcome(result, "options.physics.solver", VisNetworkMigrationOutcome.Mapped);
        AssertOutcome(result, "options.physics.forceAtlas2Based.gravitationalConstant", VisNetworkMigrationOutcome.Mapped);
        AssertOutcome(result, "options.physics.stabilization.onlyDynamicEdges", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "options.physics.wind", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "options.layout.randomSeed", VisNetworkMigrationOutcome.Approximated);
        Assert.Equal(42, result.Scene.Options.Layout.Seed);
        AssertOutcome(result, "options.layout.improvedLayout", VisNetworkMigrationOutcome.NotNeeded);
        AssertOutcome(result, "options.interaction.multiselect", VisNetworkMigrationOutcome.Mapped);
        AssertOutcome(result, "options.interaction.keyboard", VisNetworkMigrationOutcome.Approximated);
        AssertOutcome(result, "options.interaction.selectConnectedEdges", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "options.nodes.font.size", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "options.nodes.borderWidth", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "options.edges.color.highlight", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "options.edges.color.inherit", VisNetworkMigrationOutcome.NotNeeded);
        AssertOutcome(result, "options.edges.smooth.type", VisNetworkMigrationOutcome.Approximated);
        AssertOutcome(result, "options.edges.smooth.roundness", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "options.edges.arrows.to.scaleFactor", VisNetworkMigrationOutcome.Approximated);
        AssertOutcome(result, "options.groups.useDefaultGroups", VisNetworkMigrationOutcome.Approximated);
        AssertOutcome(result, "options.groups.servers", VisNetworkMigrationOutcome.Mapped);
        AssertOutcome(result, "options.groups.servers.shape", VisNetworkMigrationOutcome.Mapped);
        AssertOutcome(result, "options.configure", VisNetworkMigrationOutcome.Approximated);
        AssertOutcome(result, "options.configure.filter", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "options.clickToUse", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "options.someFutureOption", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "nodes[].fixed", VisNetworkMigrationOutcome.Approximated);
        AssertOutcome(result, "nodes[].color.highlight", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "nodes[].shape", VisNetworkMigrationOutcome.Approximated);
        AssertOutcome(result, "nodes[].icon.face", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "nodes[].ctxRenderer", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "nodes[].physics", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "nodes[].value", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "edges[].dashes", VisNetworkMigrationOutcome.Mapped);
        AssertOutcome(result, "edges[].arrows.from.type", VisNetworkMigrationOutcome.Approximated);
        AssertOutcome(result, "edges[].color.inherit", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "edges[].shadow", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "edges[].from", VisNetworkMigrationOutcome.Unsupported);
        Assert.Equal(4, result.Diagnostics.Single(item => item.Path == "nodes[].label").Count);

        // A migrated scene renders and exports like any other.
        Assert.Contains("data-node-id=\"web\"", scene.ToGraphExplorerHtmlFragment(), StringComparison.Ordinal);
        Assert.Contains("<svg", scene.ToGraphSvg(), StringComparison.Ordinal);
    }

    // Shaped like the HtmlForgeX 2.x layout examples: a hierarchical tree with levels, no physics block.
    [Fact]
    public void HierarchicalConfigurationUsesTheLayeredSolverByDefault() {
        var result = VisNetworkMigration.Translate("tree", "Tree", new VisNetworkMigrationInput {
            NodesJson = """[{"id":"root","label":"Root","level":0},{"id":"a","label":"A","level":1},{"id":"b","label":"B","level":1}]""",
            EdgesJson = """[{"from":"root","to":"a","arrows":"to"},{"from":"root","to":"b","arrows":"to"}]""",
            OptionsJson = """{"layout":{"hierarchical":{"enabled":true,"direction":"LR","sortMethod":"directed","levelSeparation":150,"nodeSpacing":110,"treeSpacing":200,"blockShifting":true,"edgeMinimization":true,"parentCentralization":true,"shakeTowards":"leaves"}},"interaction":{"dragView":false,"zoomView":false},"manipulation":{"enabled":true,"deleteNode":false}}"""
        });
        var scene = result.Scene;

        Assert.Equal(GraphLayoutMode.Hierarchical, scene.Options.Layout.Mode);
        Assert.Equal(GraphLayoutDirection.LeftToRight, scene.Options.Layout.Direction);
        Assert.Equal(150, scene.Options.Layout.LevelSeparation);
        Assert.Equal(110, scene.Options.Layout.NodeSpacing);
        Assert.Equal(200, scene.Options.Layout.ComponentSpacing);
        Assert.Equal(GraphPhysicsSolver.HierarchicalRepulsion, scene.Options.Physics.Solver);
        Assert.False(scene.Options.HasFeature(GraphSceneFeatures.Viewport));
        Assert.True(scene.Options.HasFeature(GraphSceneFeatures.Manipulation));
        Assert.True(scene.Options.Manipulation.CanAddNodes);
        Assert.False(scene.Options.Manipulation.CanDeleteNodes);
        Assert.Equal(1, scene.Nodes.Single(node => node.Id == "a").Level);
        AssertOutcome(result, "options.physics", VisNetworkMigrationOutcome.Mapped);
        AssertOutcome(result, "options.layout.hierarchical.shakeTowards", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "options.layout.hierarchical.blockShifting", VisNetworkMigrationOutcome.Approximated);
        AssertOutcome(result, "options.manipulation.deleteNode", VisNetworkMigrationOutcome.Mapped);
    }

    [Fact]
    public void PhysicsOffKeepsThePreparedLayout() {
        var result = VisNetworkMigration.Translate("static", "Static", new VisNetworkMigrationInput {
            NodesJson = """[{"id":"a"},{"id":"b"}]""",
            EdgesJson = """[{"from":"a","to":"b"}]""",
            OptionsJson = """{"physics":false}"""
        });

        Assert.Equal(GraphPhysicsSolver.StaticPrepared, result.Scene.Options.Physics.Solver);
        Assert.Equal("a", result.Scene.Nodes[0].Label);
    }

    // Shaped like the HtmlForgeX 2.x clustering demo: clusterByHubsize and clusterOutliers after the network is created.
    [Fact]
    public void ClusteringCallsBecomeOrderedRulesWithStableIds() {
        // The hub has four leaves and a relay; the relay has two leaves of its own.
        var nodes = new List<string> { """{"id":"hub","label":"Central Hub","group":"core"}""", """{"id":"relay","label":"Relay"}""" };
        var edges = new List<string> { """{"from":"hub","to":"relay"}""" };
        for (var i = 1; i <= 4; i++) {
            nodes.Add($$"""{"id":"leaf{{i}}","label":"Leaf {{i}}"}""");
            edges.Add($$"""{"from":"hub","to":"leaf{{i}}"}""");
        }

        for (var i = 1; i <= 2; i++) {
            nodes.Add($$"""{"id":"sub{{i}}","label":"Sub {{i}}","group":"leaf"}""");
            edges.Add($$"""{"from":"relay","to":"sub{{i}}"}""");
        }

        var input = new VisNetworkMigrationInput { NodesJson = "[" + string.Join(",", nodes) + "]", EdgesJson = "[" + string.Join(",", edges) + "]", OptionsJson = """{"physics":false}""" };
        input.Clustering.Add(new VisNetworkClusterCommand { Method = VisNetworkClusterMethod.ClusterByHubsize, HubSize = 3, ClusterNodePropertiesJson = """{"label":"Hub cluster","shape":"square","color":"purple"}""", ProcessProperties = "function (o) { return o; }" });
        input.Clustering.Add(new VisNetworkClusterCommand { Method = VisNetworkClusterMethod.ClusterOutliers });
        input.Clustering.Add(new VisNetworkClusterCommand { Method = VisNetworkClusterMethod.Cluster, JoinCondition = "function (n) { return n.group === 'core'; }" });
        input.Clustering.Add(new VisNetworkClusterCommand { Method = VisNetworkClusterMethod.OpenCluster, NodeId = "cluster:1" });

        var result = VisNetworkMigration.Translate("clusters", "Clusters", input);
        var clusters = result.Scene.GetEffectiveClusters();

        Assert.Equal(new[] { "hub-hub", "outliers-relay" }, clusters.Select(cluster => cluster.Id).ToArray());
        Assert.Equal(new[] { "hub", "leaf1", "leaf2", "leaf3", "leaf4", "relay" }, clusters[0].NodeIds);
        Assert.Equal("Hub cluster", clusters[0].Label);
        // The relay already sits in the hub cluster, so its leaves collapse on their own under the relay's id.
        Assert.Equal(new[] { "sub1", "sub2" }, clusters[1].NodeIds);
        Assert.Equal(clusters.Select(cluster => cluster.Id), VisNetworkMigration.Translate("clusters", "Clusters", input).Scene.GetEffectiveClusters().Select(cluster => cluster.Id));
        Assert.All(clusters, cluster => Assert.True(cluster.Collapsed));
        AssertOutcome(result, "clustering[0].hubsize", VisNetworkMigrationOutcome.Approximated);
        AssertOutcome(result, "clustering[1].method", VisNetworkMigrationOutcome.Approximated);
        AssertOutcome(result, "clustering[0].clusterNodeProperties.label", VisNetworkMigrationOutcome.Mapped);
        AssertOutcome(result, "clustering[0].clusterNodeProperties.shape", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "clustering[0].processProperties", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "clustering[2].joinCondition", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "clustering[3].openCluster", VisNetworkMigrationOutcome.Unsupported);
    }

    [Fact]
    public void PredicateReplacesAJoinConditionAndGroupClustersUseTheVisGroup() {
        var input = new VisNetworkMigrationInput {
            NodesJson = """[{"id":"a b","group":"site one"},{"id":"c","group":"site one"},{"id":"d","group":"site two"},{"id":"e","group":"site two"}]""",
            EdgesJson = """[{"from":"a b","to":"c"},{"from":"c","to":"d"},{"from":"d","to":"e"}]"""
        };
        input.Clustering.Add(new VisNetworkClusterCommand { Method = VisNetworkClusterMethod.ClusterByGroup, GroupName = "site one" });
        input.Clustering.Add(new VisNetworkClusterCommand {
            Method = VisNetworkClusterMethod.Cluster,
            JoinCondition = "function (n) { return n.group === 'site two'; }",
            Predicate = node => node.Metadata.TryGetValue("vis.group", out var group) && group == "site two",
            ClusterNodePropertiesJson = """{"id":"cluster:two","label":"Site two"}"""
        });
        input.Clustering.Add(new VisNetworkClusterCommand { Method = VisNetworkClusterMethod.OpenCluster, NodeId = "cluster:two" });

        var result = VisNetworkMigration.Translate("groups", "Groups", input);
        var clusters = result.Scene.GetEffectiveClusters();

        Assert.Equal(new[] { "group-site-one", "cluster-two" }, clusters.Select(cluster => cluster.Id).ToArray());
        Assert.Equal(new[] { "a-b", "c" }, clusters[0].NodeIds);
        Assert.Equal("Site two", clusters[1].Label);
        Assert.True(clusters[0].Collapsed);
        Assert.False(clusters[1].Collapsed);
        AssertOutcome(result, "clustering[1].joinCondition", VisNetworkMigrationOutcome.Mapped);
        AssertOutcome(result, "clustering[2].openCluster", VisNetworkMigrationOutcome.Mapped);
    }

    [Theory]
    [InlineData("""{"selectable":false,"multiselect":true}""")]
    [InlineData("""{"multiselect":true,"selectable":false}""")]
    public void DisablingSelectionTakesPrecedenceOverMultiselect(string interaction) {
        var result = VisNetworkMigration.Translate("selection", "Selection", new VisNetworkMigrationInput {
            OptionsJson = $$"""{"interaction":{{interaction}}}"""
        });

        Assert.False(result.Scene.Options.HasFeature(GraphSceneFeatures.Selection));
        Assert.False(result.Scene.Options.HasFeature(GraphSceneFeatures.MultiSelection));
        Assert.False(result.Scene.Options.HasFeature(GraphSceneFeatures.BoxSelection));
        AssertOutcome(result, "options.interaction.multiselect", VisNetworkMigrationOutcome.NotNeeded);
    }

    [Fact]
    public void HierarchicalLayoutOverridesTheConfiguredSolver() {
        var result = VisNetworkMigration.Translate("hierarchical", "Hierarchy", new VisNetworkMigrationInput {
            OptionsJson = """{"layout":{"hierarchical":true},"physics":{"solver":"barnesHut"}}"""
        });

        Assert.Equal(GraphPhysicsSolver.HierarchicalRepulsion, result.Scene.Options.Physics.Solver);
        AssertOutcome(result, "options.physics.solver", VisNetworkMigrationOutcome.NotNeeded);
    }

    [Fact]
    public void UnsupportedPhysicsRangesReturnDiagnosticsAlongsideTheScene() {
        var result = VisNetworkMigration.Translate("physics", "Physics", new VisNetworkMigrationInput {
            OptionsJson = """{"physics":{"minVelocity":10,"maxVelocity":8,"stabilization":{"iterations":3000000000}}}"""
        });

        Assert.Equal(8, result.Scene.Options.Physics.MaxVelocity);
        Assert.Equal(8, result.Scene.Options.Physics.MinVelocity);
        AssertOutcome(result, "options.physics.minVelocity", VisNetworkMigrationOutcome.Approximated);
        AssertOutcome(result, "options.physics.stabilization.iterations", VisNetworkMigrationOutcome.Unsupported);
    }

    [Fact]
    public void EdgeStyleOverridesInheritedDashesAndAddsInteractionWidthsToTheFinalWidth() {
        var result = VisNetworkMigration.Translate("styles", "Styles", new VisNetworkMigrationInput {
            NodesJson = """[{"id":"a"},{"id":"b"}]""",
            EdgesJson = """[{"from":"a","to":"b","dashes":false,"selectionWidth":1,"width":4}]""",
            OptionsJson = """{"edges":{"dashes":[6,3],"width":2,"hoverWidth":0.5}}"""
        });

        var edge = Assert.Single(result.Scene.Edges);
        Assert.False(edge.Dashed);
        Assert.Null(edge.Style.DashPattern);
        Assert.Equal(4.5, edge.Style.HoverWidth);
        Assert.Equal(5, edge.Style.SelectionWidth);
    }

    [Fact]
    public void UnsupportedNodeVisualsAndOversizedDashPatternsDoNotDiscardTheGraph() {
        var result = VisNetworkMigration.Translate("styles", "Styles", new VisNetworkMigrationInput {
            NodesJson = """[{"id":"a","image":""},{"id":"b","icon":{"code":""}}]""",
            EdgesJson = """[{"from":"a","to":"b","dashes":[1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1]}]"""
        });

        Assert.Equal(2, result.Scene.Nodes.Count);
        Assert.Null(result.Scene.Nodes[0].ImageUrl);
        Assert.Null(result.Scene.Nodes[1].IconText);
        Assert.False(Assert.Single(result.Scene.Edges).Dashed);
        AssertOutcome(result, "nodes[].image", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "nodes[].icon.code", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "edges[].dashes", VisNetworkMigrationOutcome.Unsupported);
    }

    [Fact]
    public void OpeningANamedConnectionClusterUsesTheSourceIdAndReportsLaterMembershipLimits() {
        var input = new VisNetworkMigrationInput {
            NodesJson = """[{"id":"a"},{"id":"b"}]""",
            EdgesJson = """[{"from":"a","to":"b"}]"""
        };
        input.Clustering.Add(new VisNetworkClusterCommand {
            Method = VisNetworkClusterMethod.ClusterByConnection, NodeId = "a",
            ClusterNodePropertiesJson = """{"id":"site:one"}"""
        });
        input.Clustering.Add(new VisNetworkClusterCommand { Method = VisNetworkClusterMethod.OpenCluster, NodeId = "site:one" });
        input.Clustering.Add(new VisNetworkClusterCommand { Method = VisNetworkClusterMethod.Cluster, Predicate = _ => true });

        var result = VisNetworkMigration.Translate("calls", "Clustering calls", input);

        var cluster = Assert.Single(result.Scene.GetEffectiveClusters());
        Assert.Equal("site-one", cluster.Id);
        Assert.False(cluster.Collapsed);
        AssertOutcome(result, "clustering[1].openCluster", VisNetworkMigrationOutcome.Unsupported);
    }

    [Theory]
    [InlineData("site-one", false, true)]
    [InlineData("site-one-2", true, false)]
    public void OpeningAClusterSupportsOriginalAndCollisionAdjustedIds(string id, bool firstCollapsed, bool secondCollapsed) {
        var input = new VisNetworkMigrationInput {
            NodesJson = """[{"id":"a"},{"id":"b"},{"id":"c"},{"id":"d"}]"""
        };
        input.Clustering.Add(new VisNetworkClusterCommand {
            Method = VisNetworkClusterMethod.Cluster, Predicate = node => node.Id is "a" or "b",
            ClusterNodePropertiesJson = """{"id":"site-one"}"""
        });
        input.Clustering.Add(new VisNetworkClusterCommand {
            Method = VisNetworkClusterMethod.Cluster, Predicate = node => node.Id is "c" or "d",
            ClusterNodePropertiesJson = """{"id":"site:one"}"""
        });
        input.Clustering.Add(new VisNetworkClusterCommand { Method = VisNetworkClusterMethod.OpenCluster, NodeId = id });

        var result = VisNetworkMigration.Translate("collision", "Cluster ID collision", input);

        Assert.Collection(result.Scene.GetEffectiveClusters(),
            cluster => { Assert.Equal("site-one", cluster.Id); Assert.Equal(firstCollapsed, cluster.Collapsed); },
            cluster => { Assert.Equal("site-one-2", cluster.Id); Assert.Equal(secondCollapsed, cluster.Collapsed); });
    }

    [Fact]
    public void InheritedNodeGroupAndFixedAxisSurviveOverrides() {
        var result = VisNetworkMigration.Translate("nodes", "Node options", new VisNetworkMigrationInput {
            OptionsJson = """{"nodes":{"fixed":true,"group":"servers"},"groups":{"servers":{"color":"red"},"clients":{"color":"blue"}}}""",
            NodesJson = """[{"id":"a","fixed":{"x":false},"shadow":{"enabled":true,"color":"red","size":20}},{"id":"b","group":"clients","fixed":false}]"""
        });

        Assert.Collection(result.Scene.Nodes, node => {
            Assert.Equal("servers", node.GroupId);
            Assert.Equal("red", node.Style.BackgroundColor);
            Assert.True(node.Fixed);
            Assert.True(node.Style.Shadow);
        }, node => {
            Assert.Equal("clients", node.GroupId);
            Assert.Equal("blue", node.Style.BackgroundColor);
            Assert.False(node.Fixed);
        });
        AssertOutcome(result, "nodes[].shadow.enabled", VisNetworkMigrationOutcome.Mapped);
        AssertOutcome(result, "nodes[].shadow.color", VisNetworkMigrationOutcome.Unsupported);
        AssertOutcome(result, "nodes[].shadow.size", VisNetworkMigrationOutcome.Unsupported);
    }

    [Fact]
    public void EdgeOverridesPreserveInheritedCurveAndArrowTypes() {
        var result = VisNetworkMigration.Translate("styles", "Edge styles", new VisNetworkMigrationInput {
            NodesJson = """[{"id":"a"},{"id":"b"}]""",
            OptionsJson = """{"edges":{"arrows":{"to":{"enabled":true,"type":"vee"}},"smooth":{"type":"continuous"}}}""",
            EdgesJson = """
                [{"from":"a","to":"b","arrows":{"to":{"enabled":true}},"smooth":true,"font":"14px arial rgb(255,0,0)"},
                 {"from":"b","to":"a","arrows":"FROM, TO","smooth":{"enabled":false}},
                 {"from":"a","to":"b","arrows":{"to":{"enabled":"invalid","type":"arrow"}},"smooth":{"type":"dynamic"}}]
                """
        });

        Assert.Collection(result.Scene.Edges, edge => {
            Assert.True(edge.TargetArrow);
            Assert.Equal(GraphEdgeArrowShape.Vee, edge.Style.TargetArrowShape);
            Assert.Equal(GraphEdgeShape.ContinuousCurve, edge.Shape);
            Assert.Equal("rgb(255,0,0)", edge.Style.LabelColor);
        }, edge => {
            Assert.True(edge.SourceArrow && edge.TargetArrow);
            Assert.Equal(GraphEdgeShape.Line, edge.Shape);
        }, edge => {
            Assert.True(edge.TargetArrow);
            Assert.Equal(GraphEdgeArrowShape.Arrow, edge.Style.TargetArrowShape);
            Assert.Equal(GraphEdgeShape.DynamicCurve, edge.Shape);
        });
        AssertOutcome(result, "edges[].arrows.to.enabled", VisNetworkMigrationOutcome.Unsupported);
    }

    [Fact]
    public void NodeFixedOverridesTheWholeGroupFixedOption() {
        var result = VisNetworkMigration.Translate("fixed", "Fixed nodes", new VisNetworkMigrationInput {
            OptionsJson = """{"nodes":{"fixed":false},"groups":{"servers":{"fixed":{"y":true}}}}""",
            NodesJson = """[{"id":"a","group":"servers","fixed":{"x":false}},{"id":"b","group":"servers"}]"""
        });

        Assert.False(result.Scene.Nodes[0].Fixed);
        Assert.True(result.Scene.Nodes[1].Fixed);
    }

    [Fact]
    public void InvalidFlagsAndSectionsAreReportedWithoutEnablingUnsupportedTools() {
        var result = VisNetworkMigration.Translate("options", "Options", new VisNetworkMigrationInput {
            OptionsJson = """
                {"nodes":null,"layout":{"hierarchical":{"enabled":"false"}},"physics":{"enabled":"false","stabilization":{"enabled":"false","iterations":1.5}},
                 "manipulation":{"enabled":true,"deleteNode":{},"editNode":true,"editEdge":{"editWithoutDrag":true}}}
                """
        });

        Assert.Equal(GraphLayoutMode.Hierarchical, result.Scene.Options.Layout.Mode);
        Assert.True(result.Scene.Options.HasFeature(GraphSceneFeatures.RuntimePhysics | GraphSceneFeatures.Stabilization));
        Assert.False(result.Scene.Options.Manipulation.CanDeleteNodes || result.Scene.Options.Manipulation.CanEditNodes || result.Scene.Options.Manipulation.CanEditEdges);
        foreach (var path in new[] { "nodes", "layout.hierarchical.enabled", "physics.enabled", "physics.stabilization.enabled",
            "physics.stabilization.iterations", "manipulation.deleteNode", "manipulation.editNode", "manipulation.editEdge" })
            AssertOutcome(result, "options." + path, VisNetworkMigrationOutcome.Unsupported);
    }

    [Theory]
    [InlineData("""{"physics":{"timestep":01}}""")]
    [InlineData("""{"physics":{"timestep":1.}}""")]
    [InlineData("""{"value":"\u 041"}""")]
    [InlineData("\u00a0")]
    public void InvalidJsonSyntaxThrows(string optionsJson) =>
        Assert.Throws<FormatException>(() => VisNetworkMigration.Translate("json", "JSON", new VisNetworkMigrationInput { OptionsJson = optionsJson }));

    [Fact]
    public void JavaScriptInTheOptionsDocumentIsAnExplicitError() {
        var error = Assert.Throws<FormatException>(() => VisNetworkMigration.Translate("bad", "Bad", new VisNetworkMigrationInput {
            OptionsJson = """{"manipulation":{"addNode":function (data, callback) { callback(data); }}}"""
        }));

        Assert.Contains("JavaScript functions", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("url(javascript:alert(1));")]
    [InlineData("not-a-color")]
    [InlineData("#zzzzzz")]
    [InlineData("rgb(1,2,)")]
    [InlineData("rgb(1.,2,3)")]
    [InlineData("rgb(255,0,0 / 50%)")]
    [InlineData("rgb(255 0 0 / 50% / 20%)")]
    [InlineData("hsl(120,100,50)")]
    public void InvalidColoursAreReportedInsteadOfFailingValidation(string color) {
        var result = VisNetworkMigration.Translate("colours", "Colours", new VisNetworkMigrationInput {
            NodesJson = $$"""[{"id":"a","color":"{{color}}"}]"""
        });

        Assert.Null(result.Scene.Nodes[0].Style.BackgroundColor);
        AssertOutcome(result, "nodes[].color", VisNetworkMigrationOutcome.Unsupported);
    }

    [Theory]
    [InlineData("hwb(120 0% 0%)")]
    [InlineData("rgb(1.0,2,3)")]
    [InlineData("rgb(255 0 0 / 50%)")]
    [InlineData("hsl(120 100 50)")]
    [InlineData("hsl(120 100 50/.5)")]
    [InlineData("hwb(120 0 0 / none)")]
    public void SupportedColorLiteralsArePreserved(string color) {
        var result = VisNetworkMigration.Translate("colors", "Colors", new VisNetworkMigrationInput {
            NodesJson = $$"""[{"id":"a","color":"{{color}}"}]"""
        });

        Assert.Equal(color, Assert.Single(result.Scene.Nodes).Style.BackgroundColor);
        Assert.Contains("data-node-background-color=\"" + color + "\"", result.Scene.ToGraphExplorerHtmlFragment(), StringComparison.Ordinal);
        AssertOutcome(result, "nodes[].color", VisNetworkMigrationOutcome.Mapped);
    }

    [Theory]
    [InlineData("hwb(120 0% 0%)", "#00ff00")]
    [InlineData("hwb(.5turn 20% 20% / 50%)", "#33cccc80")]
    [InlineData("hwb(120 150% 50%)", "#bfbfbf")]
    [InlineData("hwb(120 0 0 / none)", "#00ff0000")]
    [InlineData("hsl(120 100 50 / .5)", "#00ff0080")]
    [InlineData("hsl(30 200 25)", "#bf4000")]
    [InlineData("hsl(30 200% 25%)", "#804000")]
    [InlineData("rgb(255 0 0 / 50%)", "#ff000080")]
    [InlineData("rgb(+2.55e+2 none 0 / 2)", "#ff0000")]
    [InlineData("rgba(255,0,0,2)", "#ff0000")]
    public void MigratedCssColorsPaintTheSameNativePngAsTheirRgbaEquivalents(string color, string referenceColor) {
        byte[] Render(string value) {
            var result = VisNetworkMigration.Translate("colors", "Colors", new VisNetworkMigrationInput {
                NodesJson = $$"""[{"id":"a","color":"{{value}}"}]"""
            });
            AssertOutcome(result, "nodes[].color", VisNetworkMigrationOutcome.Mapped);
            return result.Scene.ToGraphPng(configure: options => { options.Width = 320; options.Height = 180; });
        }

        Assert.Equal(Render(referenceColor), Render(color));
    }

    private static void AssertOutcome(VisNetworkMigrationResult result, string path, VisNetworkMigrationOutcome outcome) {
        var matches = result.Diagnostics.Where(item => item.Path == path).ToArray();
        Assert.True(matches.Length > 0, "No diagnostic for " + path + ". Paths: " + string.Join(", ", result.Diagnostics.Select(item => item.Path)));
        Assert.Contains(matches, item => item.Outcome == outcome);
    }
}
