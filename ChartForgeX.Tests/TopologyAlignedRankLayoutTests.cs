using System.Text;
using System.Xml.Linq;
using ChartForgeX.Mermaid;
using ChartForgeX.Primitives;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>What a reader expects of a layered diagram drawn the way Mermaid draws one, whatever its size.</summary>
public sealed class TopologyAlignedRankLayoutTests {
    private const double Tolerance = .6;

    [Theory]
    [InlineData("TB", 30, 0)]
    [InlineData("TB", 50, 10)]
    [InlineData("LR", 50, 10)]
    [InlineData("BT", 80, 30)]
    [InlineData("RL", 80, 30)]
    [InlineData("TB", 200, 40)]
    public void RandomGraph_NoRoutePassesBehindAnUnrelatedNode(string direction, int nodes, int extraEdges) {
        for (var seed = 1; seed <= (nodes > 100 ? 1 : 4); seed++) {
            var chart = Prepared(Tree("flowchart " + direction, nodes, extraEdges, seed));

            Assert.Empty(NodesHit(chart));
            Assert.All(chart.Edges, edge => Assert.True(IsOrthogonal(Route(chart, edge)), edge.Id + " has a slanted leg"));
        }
    }

    [Theory]
    [InlineData("flowchart TB", 40)]
    [InlineData("flowchart LR", 40)]
    [InlineData("classDiagram", 30)]
    [InlineData("classDiagram", 120)]
    public void Tree_HasNoCrossingsAndCentresEveryParentOverItsChildren(string header, int nodes) {
        var chart = Prepared(header == "classDiagram" ? ClassTree(nodes) : Tree(header, nodes, 0, 1));
        var vertical = header != "flowchart LR";

        Assert.Empty(NodesHit(chart));
        Assert.Empty(Crossings(chart));
        var byParent = Enumerable.Range(1, nodes - 1).GroupBy(child => (child - 1) / 3, child => Centre(chart, child, vertical));
        Assert.All(byParent, family => Assert.InRange(Centre(chart, family.Key, vertical), family.Min() - Tolerance, family.Max() + Tolerance));
        // One rank per level: a wrapped rank would put some children of one parent further away than others.
        Assert.All(Enumerable.Range(1, nodes - 1).GroupBy(Depth), level =>
            Assert.Single(level.Select(node => Math.Round(Along(chart, node, vertical))).Distinct()));
    }

    [Theory]
    [InlineData("TB")]
    [InlineData("LR")]
    public void EdgesAcrossNestedGroups_StayClearOfOtherNodesAndGroups(string direction) {
        var chart = Prepared("flowchart " + direction + """

            subgraph outer[Outer]
              a[A] --> b[B]
              subgraph inner[Inner]
                c[C] --> d[D]
              end
              b --> c
            end
            subgraph side[Side]
              e[E] --> f[F]
            end
            a --> f
            d --> e
            f --> a
            start[Start] --> c
            """);

        Assert.Empty(NodesHit(chart));
        foreach (var edge in chart.Edges) {
            var ends = new[] { edge.SourceNodeId, edge.TargetNodeId }.SelectMany(id => Groups(chart, id)).ToHashSet();
            foreach (var group in chart.Groups.Where(group => !ends.Contains(group.Id)))
                Assert.False(Enters(Route(chart, edge), new ChartRect(group.X, group.Y, group.Width, group.Height)), edge.Id + " crosses " + group.Id);
        }
    }

    [Fact]
    public void BypassInsideAGroup_KeepsItsRouteAndLabelOffTheBorder() {
        var prepared = MermaidRenderer.Render(File.ReadAllText(Path.Combine(TestRepository.Root, "tests", "mermaid-conformance", "fixtures", "flowchart-compound-long-edge.mmd")));
        var chart = ((MermaidFlowchartDocument)prepared.Document!).ToTopologyChart().Prepare();
        var layout = chart.LayoutChart;
        var group = layout.Groups.Single(item => item.Id == "a");
        var bypass = layout.Edges.Single(edge => edge.Label == "Bypass");
        var label = chart.Analyze().EdgeLabels.Single(item => item.EdgeId == bypass.Id).Bounds;

        Assert.All(Route(layout, bypass), point => {
            Assert.InRange(point.X, group.X + 4, group.X + group.Width - 4);
            Assert.InRange(point.Y, group.Y + 4, group.Y + group.Height - 4);
        });
        Assert.InRange(label.Y, group.Y, group.Y + group.Height - label.Height);
    }

    [Theory]
    [InlineData("stateDiagram-v2", "Running --> Paused : pause\nPaused --> Running : resume\nRunning --> Stopped : stop\nStopped --> Running : start")]
    [InlineData("stateDiagram-v2\ndirection LR", "Running --> Paused : pause\nPaused --> Running : resume\nRunning --> Stopped : stop\nStopped --> Running : start")]
    [InlineData("flowchart TB", "A[Pull request] --> B{Checks pass?}\nB -->|Yes| C[Merge]\nB -->|No| A")]
    [InlineData("flowchart LR", "A[Pull request] --> B{Checks pass?}\nB -->|Yes| C[Merge]\nB -->|No| A")]
    public void EdgesInBothDirections_StayApartWithEachLabelOnItsOwn(string header, string body) {
        var document = MermaidRenderer.Render(header + "\n" + body).Document;
        var prepared = (document is MermaidStateDocument state ? state.ToTopologyChart() : ((MermaidFlowchartDocument)document!).ToTopologyChart()).Prepare();
        var chart = prepared.LayoutChart;
        var routes = chart.Edges.ToDictionary(edge => edge.Id, edge => Segments(Route(chart, edge)).ToArray());

        foreach (var label in prepared.Analyze().EdgeLabels) {
            var own = routes[label.EdgeId].Min(leg => Distance(label.Bounds, leg));
            Assert.InRange(own, 0, 4);
            Assert.All(routes.Where(route => route.Key != label.EdgeId), other =>
                Assert.True(other.Value.Min(leg => Distance(label.Bounds, leg)) > own + 2, label.EdgeId + "'s label could belong to " + other.Key));
        }
        // Lines may cross, but no two may run along each other.
        foreach (var first in routes) foreach (var second in routes.Where(route => string.CompareOrdinal(route.Key, first.Key) > 0))
            Assert.DoesNotContain(first.Value, a => second.Value.Any(b => Shared(a, b) > 1));
    }

    /// <summary>A note stands beside what it describes, on a short line that passes nothing else and follows no border.</summary>
    [Theory]
    [InlineData("[*] --> f\nstate f <<fork>>\nf --> Ready\nf --> Waiting\nnote right of Ready : Beside Ready\nnote right of Ready : Below the first\nnote left of Waiting : Between the two")]
    [InlineData("[*] --> Active\nstate Active {\n[*] --> Off\nOff --> On : switch\n--\n[*] --> Idle\nIdle --> Busy\n}\nnote right of On : Independent region\nnote left of Active : Whole composite")]
    [InlineData("direction LR\nstate Outer {\ndirection TB\nstate Inner {\nA --> B\n}\n}\nOutside --> Outer\nOuter --> After\nnote right of Outer : Composite note\nnote left of Outside : First")]
    [InlineData("A --> B : go\nB --> B : again\nA --> C\nnote right of B : Beside the loop")]
    public void AttachedNotes_StandBesideWhatTheyDescribe(string body) {
        var prepared = ((MermaidStateDocument)MermaidRenderer.Render("stateDiagram-v2\n" + body).Document!).ToTopologyChart().Prepare();
        var chart = prepared.LayoutChart;
        var boxes = chart.Nodes.Select(node => (node.Id, Box: new ChartRect(node.X, node.Y, node.Width, node.Height))).ToArray();
        var groups = chart.Groups.Select(group => (group.Id, Box: new ChartRect(group.X, group.Y, group.Width, group.Height))).ToArray();
        var notes = chart.Annotations.Select(note => (Note: note, Box: new ChartRect(note.Placement!.Origin.X, note.Placement.Origin.Y, note.MeasuredSize!.Value.X, note.MeasuredSize.Value.Y))).ToArray();
        foreach (var (note, box) in notes) {
            var target = boxes.Concat(groups).Single(item => item.Id == note.TargetId).Box;
            var legs = Segments(note.Placement!.Leader).ToArray();
            Assert.InRange(Distance(target, legs[0]), 0, .01);
            Assert.InRange(Distance(box, legs[^1]), 0, .01);
            Assert.InRange(legs.Sum(leg => Math.Abs(leg.A.X - leg.B.X) + Math.Abs(leg.A.Y - leg.B.Y)), 20, 150);
            Assert.True(note.Side == TopologyAnnotationSide.Left ? box.Right < target.Left : box.Left > target.Right);
            var others = boxes.Where(item => item.Id != note.TargetId).Concat(notes.Where(item => item.Note != note).Select(item => (item.Note.Id, item.Box)));
            Assert.All(others, other => {
                Assert.True(legs.Min(leg => Distance(other.Box, leg)) > 2, note.Text + "'s line touches " + other.Id);
                Assert.False(box.Left < other.Box.Right && other.Box.Left < box.Right && box.Top < other.Box.Bottom && other.Box.Top < box.Bottom, note.Text + " covers " + other.Id);
            });
            Assert.All(groups, group => Assert.DoesNotContain(legs, leg => Borders(group.Box).Any(border => Shared(leg, border) > 1)));
            foreach (var edge in chart.Edges) Assert.DoesNotContain(Segments(Route(chart, edge)), other => legs.Any(leg => Meets(leg, other)));
        }
        // A saved diagram opens with its notes where they were.
        var restored = VisualArtifactInterchangeEnvelope.FromJson(prepared.ToInterchangeEnvelope().ToJson()).ToTopologyChart().Prepare();
        Assert.Equal(Leaders(prepared.ToSvg()), Leaders(restored.ToSvg()));
    }

    private static IEnumerable<(ChartPoint A, ChartPoint B)> Borders(ChartRect box) =>
        Segments(new[] { new ChartPoint(box.Left, box.Top), new ChartPoint(box.Right, box.Top), new ChartPoint(box.Right, box.Bottom), new ChartPoint(box.Left, box.Bottom), new ChartPoint(box.Left, box.Top) });

    private static string?[] Leaders(string svg) => System.Xml.Linq.XDocument.Parse(svg).Descendants()
        .Where(element => (string?)element.Attribute("data-cfx-role") == "topology-annotation-leader").Select(element => (string?)element.Attribute("d")).ToArray();

    /// <summary>An edge between a group and what it holds runs inside the group, straight to the border and clear of the others.</summary>
    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    [InlineData("LR")]
    [InlineData("RL")]
    public void EdgesBetweenAGroupAndItsContent_StayInsideWithTheirLabels(string direction) {
        var source = "flowchart TB\nsubgraph Outer[Outer group]\ndirection D\nsubgraph Inner[Inner group]\ndirection D\na --> b\nend\nc --> Inner\nend\n"
            + "Outer -->|holds| Inner\nOuter -->|to a node inside| b\nb -->|back up| Outer\nother -->|enters| Outer";
        var prepared = ((MermaidFlowchartDocument)MermaidRenderer.Render(source.Replace("direction D", "direction " + direction)).Document!).ToTopologyChart().Prepare();
        var chart = prepared.LayoutChart;
        var outer = Box(chart.Groups.Single(group => group.Id == "Outer")); var inner = Box(chart.Groups.Single(group => group.Id == "Inner"));
        foreach (var edge in chart.Edges.Where(edge => edge.SourceNodeId == "Outer" || edge.TargetNodeId == "Outer" && edge.SourceNodeId != "other")) {
            var route = Route(chart, edge);
            Assert.All(route, point => Assert.InRange(Distance(outer, (point, point)), 0, .01));
            Assert.All(new[] { outer, inner }, box => Assert.DoesNotContain(Segments(route), leg => Borders(box).Any(border => Beside(leg, border))));
        }
        AssertLabelsNameTheirOwnEdge(prepared, "Outer " + direction);

        // A line that runs within a few units of a border reads as part of it.
        static bool Beside((ChartPoint A, ChartPoint B) leg, (ChartPoint A, ChartPoint B) border) {
            var vertical = Math.Abs(leg.A.X - leg.B.X) < .01;
            if (vertical != Math.Abs(border.A.X - border.B.X) < .01) return false;
            var moved = vertical ? border.A.X - leg.A.X : border.A.Y - leg.A.Y;
            ChartPoint Onto(ChartPoint point) => vertical ? new ChartPoint(point.X + moved, point.Y) : new ChartPoint(point.X, point.Y + moved);
            return Math.Abs(moved) < 8 && Shared((Onto(leg.A), Onto(leg.B)), border) > 1;
        }
    }

    /// <summary>A rank span too large to reserve a lane for falls back to the wrapped layout instead of numbering every rank.</summary>
    [Theory]
    [InlineData(1_000_000_000)]
    [InlineData(int.MaxValue)]
    public void ExcessiveRankSpan_FallsBackToTheWrappedLayout(int span) {
        TopologyChart Chart(TopologyRankPlacement placement) {
            var chart = TopologyChart.Create().LayoutMode(TopologyLayoutMode.Layered).RankPlacement(placement).AddAutoNode("a", "A").AddAutoNode("b", "B").AddEdge("ab", "a", "b");
            chart.Edges[0].MinimumRankSpan = span;
            return chart;
        }
        // The wrapped layout centres its ranks in the viewport; how far they lie apart is what the span decides.
        static IEnumerable<double> Places(TopologyChart chart) => chart.Prepare().LayoutChart.Nodes.Select(node => node.Y);
        Assert.Equal(Places(Chart(TopologyRankPlacement.Wrapped)), Places(Chart(TopologyRankPlacement.Aligned)));
    }

    /// <summary>A label keeps its reserved place through a round trip, and follows its edge when the host moves the nodes afterwards.</summary>
    [Fact]
    public void RestoredLabel_FollowsAnEdgeThatWasMoved() {
        var saved = ((MermaidFlowchartDocument)MermaidRenderer.Render("flowchart TB\nA -->|carries| B").Document!).ToTopologyChart().Prepare();
        var json = saved.ToInterchangeEnvelope().ToJson();
        var unchanged = VisualArtifactInterchangeEnvelope.FromJson(json).ToTopologyChart();
        var expected = Assert.Single(saved.Analyze().EdgeLabels).Bounds; var actual = Assert.Single(unchanged.Prepare().Analyze().EdgeLabels).Bounds;
        Assert.Equal(expected.X, actual.X, 3); Assert.Equal(expected.Y, actual.Y, 3);

        var moved = VisualArtifactInterchangeEnvelope.FromJson(json).ToTopologyChart();
        foreach (var node in moved.Nodes) node.X += 400;
        moved.Edges[0].Waypoints.Clear(); moved.Viewport.Width += 400;
        AssertLabelsNameTheirOwnEdge(moved.Prepare(), "moved");
    }

    /// <summary>A note without a target stays in the gutter, clear of the notes that stand beside what they describe.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GutterNotes_ClearAttachedOnes(bool attachedFirst) {
        var chart = TopologyChart.Create().LayoutMode(TopologyLayoutMode.Layered).RankPlacement(TopologyRankPlacement.Aligned).AddAutoNode("a", "A");
        chart.Annotations.Add(new TopologyAnnotation("free", "Unattached", null, TopologyAnnotationSide.Right));
        chart.Annotations.Insert(attachedFirst ? 0 : 1, new TopologyAnnotation("held", "One\nTwo\nThree\nFour\nFive\nSix", "a", TopologyAnnotationSide.Right));
        var notes = chart.Prepare().Visual.Scene.Regions.Where(region => region.Role == "topology-annotation").ToDictionary(region => region.Id, region => region.Bounds);
        var (free, held) = (notes["free"], notes["held"]);
        Assert.False(free.Left < held.Right && free.Right > held.Left && free.Top < held.Bottom && free.Bottom > held.Top, free + " covers " + held);
    }

    /// <summary>A captioned link can be followed from end to end, because no other link runs on top of it.</summary>
    [Theory]
    [InlineData("er-dense")]
    [InlineData("er-dense-shop")]
    [InlineData("state-classes-dense")]
    [InlineData("state-dense-order")]
    public void CaptionedEdges_NeverShareALine(string fixture) {
        var chart = Assert.IsType<TopologyChart>(MermaidRenderer.Render(File.ReadAllText(Path.Combine(TestRepository.Root, "tests", "mermaid-conformance", "fixtures", fixture + ".mmd"))).Artifact!.Model).Prepare().LayoutChart;
        var routes = chart.Edges.Select(edge => (edge, Legs: Segments(Route(chart, edge)).ToArray())).ToArray();
        var shared = from first in routes.Where(route => !string.IsNullOrEmpty(route.edge.Label)) from second in routes
            where first.edge != second.edge && first.Legs.Any(a => second.Legs.Any(b => Shared(a, b) > 2))
            select first.edge.Label + " / " + (second.edge.Label ?? second.edge.Id);
        Assert.Empty(shared);
    }

    [Fact]
    public void EdgesWithoutCaptions_StillShareTheTrunkOfTheirFan() {
        var chart = Prepared("flowchart TB\nA --> B\nA --> C\nA --> D\nA --> E");
        var bends = chart.Edges.SelectMany(edge => Segments(Route(chart, edge))).Where(leg => Math.Abs(leg.A.Y - leg.B.Y) < .01 && Math.Abs(leg.A.X - leg.B.X) > 1).Select(leg => Math.Round(leg.A.Y, 1));
        Assert.Single(bends.Distinct());
    }

    /// <summary>In every sample source a label lies on its own edge, or beside it and nearer to it than to any other.</summary>
    [Fact]
    public void SampleSources_KeepEveryLabelOnItsOwnEdge() {
        var folders = new[] { Path.Combine("ChartForgeX.Examples", "Assets", "Mermaid"), Path.Combine("tests", "mermaid-conformance", "fixtures") };
        var checkedLabels = 0; var failures = new List<string>();
        foreach (var file in folders.SelectMany(folder => Directory.GetFiles(Path.Combine(TestRepository.Root, folder), "*.mmd")).OrderBy(file => file, StringComparer.Ordinal)) {
            if (MermaidRenderer.Render(File.ReadAllText(file)).Artifact?.Model is not TopologyChart source || source.RankPlacement != TopologyRankPlacement.Aligned
                || Path.GetFileName(file).StartsWith("cynefin", StringComparison.Ordinal)) continue; // A fixed map, whose transitions are curves.
            try { checkedLabels += AssertLabelsNameTheirOwnEdge(source.Prepare(), Path.GetFileName(file)); }
            catch (Xunit.Sdk.XunitException error) { failures.Add(error.Message); }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
        Assert.True(checkedLabels > 40, checkedLabels.ToString());
    }

    private static int AssertLabelsNameTheirOwnEdge(PreparedTopology prepared, string name) {
        // A label with an authored offset stands where its source put it.
        var offset = new HashSet<string>(prepared.LayoutChart.Edges.Where(edge => edge.LabelOffsetX != 0 || edge.LabelOffsetY != 0).Select(edge => edge.Id), StringComparer.Ordinal);
        var report = prepared.Analyze(); var labels = report.EdgeLabels.Where(label => !offset.Contains(label.EdgeId)).ToArray();
        var routes = report.Edges.Where(edge => edge.Points.Count > 1).ToDictionary(edge => edge.Id, edge => Segments(edge.Points).ToArray());
        foreach (var label in labels) {
            var centre = new ChartPoint(label.Bounds.X + label.Bounds.Width / 2, label.Bounds.Y + label.Bounds.Height / 2);
            double From(string edge) => routes[edge].Min(leg => Distance(new ChartRect(centre.X, centre.Y, 0, 0), leg));
            var own = routes[label.EdgeId].Min(leg => Distance(label.Bounds, leg));
            Assert.True(own <= 4, name + ": " + label.EdgeId + "'s label is " + own + " away from it");
            var nearest = routes.Keys.OrderBy(From).First();
            Assert.True(From(label.EdgeId) <= From(nearest) + .01, name + ": " + label.EdgeId + "'s label is nearer to " + nearest);
        }
        // Captions at an edge's ends follow the same rule; the drawing is the only place that states where they landed.
        foreach (var caption in XDocument.Parse(prepared.ToSvg()).Descendants().Where(element => (string?)element.Attribute("data-cfx-role") == "topology-edge-endpoint-label")) {
            var at = new ChartRect((double)caption.Attribute("data-label-x")!, (double)caption.Attribute("data-label-y")!, 0, 0);
            var own = (string)caption.Attribute("data-edge-id")!; var other = routes.Keys.Where(edge => edge != own).Select(edge => routes[edge].Min(leg => Distance(at, leg))).DefaultIfEmpty(double.MaxValue).Min();
            Assert.True(routes[own].Min(leg => Distance(at, leg)) < other - 1, name + ": a caption at an end of " + own + " is as near to another edge");
        }
        return labels.Length;
    }

    private static ChartRect Box(TopologyGroup group) => new(group.X, group.Y, group.Width, group.Height);

    [Fact]
    public void WrappedPlacement_StaysTheDefaultForTopologyCharts() {
        var chart = TopologyChart.Create().Viewport(new TopologyViewport(480, 900, 24)).LayoutMode(TopologyLayoutMode.Layered)
            .LayoutDirection(TopologyLayoutDirection.TopToBottom).AddAutoNode("root", "Root");
        for (var i = 0; i < 9; i++) chart.AddAutoNode("leaf" + i, "Leaf " + i).AddEdge("e" + i, "root", "leaf" + i);

        int Rows() => chart.Prepare().LayoutChart.Nodes.Where(node => node.Id != "root").Select(node => Math.Round(node.Y)).Distinct().Count();
        Assert.True(Rows() > 1);
        chart.RankPlacement = TopologyRankPlacement.Aligned;
        Assert.Equal(1, Rows());
    }

    [Fact]
    public void LargeFlowchart_ExportsToPng() {
        var png = MermaidRenderer.Render(Tree("flowchart TB", 200, 40, 7)).Artifact!.ToPng();

        Assert.Equal(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' }, png.Take(4));
    }

    private static int Depth(int node) { var depth = 0; while (node > 0) { node = (node - 1) / 3; depth++; } return depth; }

    private static string Tree(string header, int nodes, int extraEdges, int seed) {
        var random = new Random(seed);
        var source = new StringBuilder(header).Append('\n');
        for (var i = 1; i < nodes; i++) source.Append($"n{(i - 1) / 3}[Node {(i - 1) / 3}] --> n{i}[Node {i}]\n");
        for (var i = 0; i < extraEdges; i++) {
            var from = random.Next(nodes - 1);
            source.Append($"n{from} --> n{random.Next(from + 1, nodes)}\n");
        }
        return source.ToString();
    }

    private static string ClassTree(int classes) {
        var source = new StringBuilder("classDiagram\n");
        for (var i = 0; i < classes; i++) source.Append($"class C{i} {{\n+int Id\n+Run() void\n}}\n");
        for (var i = 1; i < classes; i++) source.Append($"C{(i - 1) / 3} <|-- C{i}\n");
        return source.ToString();
    }

    private static TopologyChart Prepared(string source) {
        var document = MermaidRenderer.Render(source).Document;
        var chart = document is MermaidClassDocument classes ? classes.ToTopologyChart() : ((MermaidFlowchartDocument)document!).ToTopologyChart();
        return chart.Prepare().LayoutChart;
    }

    private static IReadOnlyList<ChartPoint> Route(TopologyChart chart, TopologyEdge edge) =>
        TopologyRenderPrimitives.EdgePoints(chart, edge, TopologyGroupEndpoints.Resolve(chart));

    private static TopologyNode Node(TopologyChart chart, int index) => chart.Nodes.Single(node => node.Id == "n" + index || node.Id == "C" + index);
    private static double Centre(TopologyChart chart, int index, bool vertical) =>
        Node(chart, index) is var node && vertical ? node.X + node.Width / 2 : node.Y + node.Height / 2;
    private static double Along(TopologyChart chart, int index, bool vertical) =>
        Node(chart, index) is var node && vertical ? node.Y + node.Height / 2 : node.X + node.Width / 2;

    private static IEnumerable<string> Groups(TopologyChart chart, string nodeId) {
        for (var id = chart.Nodes.FirstOrDefault(node => node.Id == nodeId)?.GroupId ?? nodeId; id != null; id = chart.Groups.FirstOrDefault(group => group.Id == id)?.ParentGroupId)
            yield return id;
    }

    private static List<string> NodesHit(TopologyChart chart) {
        var hit = new List<string>();
        foreach (var edge in chart.Edges) {
            var route = Route(chart, edge);
            hit.AddRange(chart.Nodes.Where(node => node.Id != edge.SourceNodeId && node.Id != edge.TargetNodeId
                && Enters(route, new ChartRect(node.X, node.Y, node.Width, node.Height))).Select(node => edge.Id + " -> " + node.Id));
        }
        return hit;
    }

    private static bool Enters(IReadOnlyList<ChartPoint> route, ChartRect box) => Segments(route).Any(leg =>
        Math.Max(leg.A.X, leg.B.X) > box.Left + Tolerance && Math.Min(leg.A.X, leg.B.X) < box.Right - Tolerance
        && Math.Max(leg.A.Y, leg.B.Y) > box.Top + Tolerance && Math.Min(leg.A.Y, leg.B.Y) < box.Bottom - Tolerance);

    private static bool IsOrthogonal(IReadOnlyList<ChartPoint> route) =>
        Segments(route).All(leg => Math.Abs(leg.A.X - leg.B.X) < .01 || Math.Abs(leg.A.Y - leg.B.Y) < .01);

    private static List<string> Crossings(TopologyChart chart) {
        var routes = chart.Edges.Select(edge => (edge, Legs: Segments(Route(chart, edge)).ToArray())).ToArray();
        var crossings = new List<string>();
        for (var i = 0; i < routes.Length; i++)
            for (var j = i + 1; j < routes.Length; j++) {
                // Edges that leave one parent share a trunk on purpose.
                if (new[] { routes[i].edge.SourceNodeId, routes[i].edge.TargetNodeId }.Intersect(new[] { routes[j].edge.SourceNodeId, routes[j].edge.TargetNodeId }).Any()) continue;
                if (routes[i].Legs.Any(a => routes[j].Legs.Any(b => Meets(a, b)))) crossings.Add(routes[i].edge.Id + " x " + routes[j].edge.Id);
            }
        return crossings;
    }

    private static bool Meets((ChartPoint A, ChartPoint B) a, (ChartPoint A, ChartPoint B) b) =>
        Math.Max(a.A.X, a.B.X) >= Math.Min(b.A.X, b.B.X) && Math.Max(b.A.X, b.B.X) >= Math.Min(a.A.X, a.B.X)
        && Math.Max(a.A.Y, a.B.Y) >= Math.Min(b.A.Y, b.B.Y) && Math.Max(b.A.Y, b.B.Y) >= Math.Min(a.A.Y, a.B.Y);

    /// <summary>The gap between a box and an axis-aligned leg.</summary>
    private static double Distance(ChartRect box, (ChartPoint A, ChartPoint B) leg) {
        var x = Math.Max(0, Math.Max(box.Left - Math.Max(leg.A.X, leg.B.X), Math.Min(leg.A.X, leg.B.X) - box.Right));
        var y = Math.Max(0, Math.Max(box.Top - Math.Max(leg.A.Y, leg.B.Y), Math.Min(leg.A.Y, leg.B.Y) - box.Bottom));
        return Math.Sqrt(x * x + y * y);
    }

    /// <summary>How far two legs run on the same line.</summary>
    private static double Shared((ChartPoint A, ChartPoint B) a, (ChartPoint A, ChartPoint B) b) {
        static double Span(double a1, double a2, double b1, double b2) => Math.Min(Math.Max(a1, a2), Math.Max(b1, b2)) - Math.Max(Math.Min(a1, a2), Math.Min(b1, b2));
        double x = Span(a.A.X, a.B.X, b.A.X, b.B.X), y = Span(a.A.Y, a.B.Y, b.A.Y, b.B.Y);
        return Math.Min(x, y) < -1 ? 0 : Math.Max(x, y);
    }

    private static IEnumerable<(ChartPoint A, ChartPoint B)> Segments(IReadOnlyList<ChartPoint> route) => route.Zip(route.Skip(1), (a, b) => (a, b));
}
