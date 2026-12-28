using System.Globalization;
using System.Xml.Linq;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class GraphRepeatableLayoutTests {
    [Fact]
    public void TheSameSeedRepeatsTheStartAndAnotherSeedMovesIt() {
        var standard = Start(Scene(null));
        var seven = Start(Scene(7));
        Assert.Equal(seven, Start(Scene(7)));
        Assert.NotEqual(standard, seven);
        // Neighbouring seeds must give arrangements a reader can tell apart, not the same one slightly moved.
        foreach (var other in new int?[] { null, -7, 0, 6, 8 }) {
            var moved = Start(Scene(other)).Sum(pair => Math.Abs(pair.Value.X - seven[pair.Key].X) + Math.Abs(pair.Value.Y - seven[pair.Key].Y)) / seven.Count;
            Assert.True(moved > 40, $"Seed {other} moved the nodes by {moved} on average.");
        }
    }

    [Fact]
    public void SeededStartsStayOnTheStageAndLeaveAuthoredPositionsAlone() {
        for (var seed = 0; seed < 25; seed++) {
            var scene = Scene(seed);
            Assert.All(Start(scene).Values, point => Assert.True(point.X is > 0 and < 960 && point.Y is > 0 and < 560, $"Seed {seed} left the stage at {point}."));
            scene.Nodes[3].X = 11; scene.Nodes[3].Y = 22;
            Assert.Equal((11d, 22d), Start(scene)[scene.Nodes[3].Id]);
        }
    }

    [Fact]
    public void AHierarchicalLayoutDoesNotDependOnTheSeed() {
        var first = Scene(1); var second = Scene(2);
        first.Options.Layout.Mode = second.Options.Layout.Mode = GraphLayoutMode.Hierarchical;
        Assert.Equal(Start(first), Start(second));
    }

    [Fact]
    public void StaticImagesFollowTheSeed() {
        // From 40 nodes, static images use hierarchy rings instead of the prepared layout.
        Assert.Equal(Scene(5, 30).ToGraphSvg(), Scene(5, 30).ToGraphSvg());
        Assert.NotEqual(Scene(5, 30).ToGraphSvg(), Scene(6, 30).ToGraphSvg());
    }

    [Fact]
    public void SavedPhysicsRestoresEverySettingExactly() {
        var saved = new GraphPhysicsOptions { Solver = GraphPhysicsSolver.ForceAtlas2, MinVelocity = 0.0125, MaxVelocity = 61, Timestep = 0.1 + 0.2, AdaptiveTimestep = false };
        saved.Stabilization.Enabled = false; saved.Stabilization.Iterations = 321; saved.Stabilization.UpdateInterval = 9; saved.Stabilization.Fit = false;
        saved.BarnesHut.Theta = 0.61; saved.BarnesHut.GravitationalConstant = -2400.5;
        saved.ForceAtlas2.SpringConstant = 0.00012345; saved.ForceAtlas2.Damping = 0.33;
        saved.Repulsion.NodeDistance = 141; saved.HierarchicalRepulsion.Strength = 1.7;
        var json = saved.ToJson();
        var culture = CultureInfo.CurrentCulture;
        var restored = new GraphPhysicsOptions();
        try {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pl-PL");
            Assert.Equal(json, saved.ToJson());
            restored.ApplyJson(json);
        } finally { CultureInfo.CurrentCulture = culture; }
        Assert.Equal(json, restored.ToJson());
        Assert.Equal(0.00012345, restored.ForceAtlas2.SpringConstant);
        Assert.Equal(GraphPhysicsSolver.ForceAtlas2, restored.Solver);

        // Settings the document leaves out keep their current values.
        restored.ApplyJson("""{"version":1,"repulsion":{"nodeDistance":80}}""");
        Assert.Equal(80, restored.Repulsion.NodeDistance);
        Assert.Equal(321, restored.Stabilization.Iterations);
    }

    [Theory]
    [InlineData("[]", "must be a JSON object")]
    [InlineData("{", "is invalid at character")]
    [InlineData("{}", "version 1")]
    [InlineData("""{"version":2}""", "version 1")]
    [InlineData("""{"version":1,"gravity":3}""", "'gravity'")]
    [InlineData("""{"version":1,"barnesHut":{"nodeDistance":3}}""", "'barnesHut.nodeDistance'")]
    [InlineData("""{"version":1,"barnesHut":3}""", "'barnesHut' must be an object")]
    [InlineData("""{"version":1,"solver":"Magnetic"}""", "'Magnetic'")]
    [InlineData("""{"version":1,"solver":"2"}""", "'2'")]
    [InlineData("""{"version":1,"timestep":"0.5"}""", "'timestep' must be a number")]
    [InlineData("""{"version":1,"timestep":0}""", "timestep")]
    [InlineData("""{"version":1,"minVelocity":60}""", "max velocity")]
    [InlineData("""{"version":1,"stabilization":{"iterations":1.5}}""", "whole number")]
    [InlineData("""{"version":1,"timestep":0.7,"repulsion":{"damping":2}}""", "damping")]
    public void InvalidSavedPhysicsIsRefusedWithoutChangingAnything(string json, string reason) {
        var physics = new GraphPhysicsOptions();
        var before = physics.ToJson();
        Assert.Contains(reason, Assert.Throws<FormatException>(() => physics.ApplyJson(json)).Message);
        Assert.Equal(before, physics.ToJson());
    }

    [Fact]
    public void VisNetworkSeedsMapToTheLayoutSeed() {
        // getSeed() returns text like this in current vis-network releases.
        var text = Migrate("\"0.52:0.71\"");
        Assert.NotNull(text);
        Assert.Equal(text, Migrate("\"0.52:0.71\""));
        Assert.NotEqual(text, Migrate("\"0.52:0.72\""));
        Assert.Equal(12, Migrate("12"));
        Assert.NotNull(Migrate("0.5"));
        Assert.Null(Migrate("true"));

        var typed = VisNetworkGraph.Create().AddNode("a", "A");
        typed.Options.Layout.RandomSeed = 9;
        Assert.Equal(9, typed.ToGraphScene("typed", "Typed").Options.Layout.Seed);
    }

    private static int? Migrate(string seed) => VisNetworkMigration.Translate("seeded", "Seeded", new VisNetworkMigrationInput {
        NodesJson = """[{"id":"a","label":"A"}]""", EdgesJson = "[]", OptionsJson = "{\"layout\":{\"randomSeed\":" + seed + "}}"
    }).Scene.Options.Layout.Seed;

    private static GraphScene Scene(int? seed, int nodes = 60) {
        var scene = GraphLayoutScaleBrowserTests.RandomTree(nodes);
        scene.AddNode("lone-a", "Lone A").AddNode("lone-b", "Lone B").AddEdge("lone", "lone-a", "lone-b");
        scene.Options.Layout.Seed = seed;
        return scene;
    }

    private static Dictionary<string, (double X, double Y)> Start(GraphScene scene) {
        var html = scene.ToGraphExplorerHtmlFragment();
        var start = html.IndexOf("<svg direction=", StringComparison.Ordinal);
        var svg = XElement.Parse(html.Substring(start, html.IndexOf("</svg>", start, StringComparison.Ordinal) + 6 - start));
        return svg.Descendants().Where(element => (string?)element.Attribute("data-cfx-role") == "graph-node").ToDictionary(
            element => (string)element.Attribute("data-node-id")!, element => ((double)element.Attribute("data-node-x")!, (double)element.Attribute("data-node-y")!));
    }
}
