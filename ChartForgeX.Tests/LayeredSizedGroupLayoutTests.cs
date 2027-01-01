using System.Xml.Linq;
using ChartForgeX.Markup;
using ChartForgeX.Topology;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class LayeredSizedGroupLayoutTests {
    private const double Tolerance = 0.01;

    public static TheoryData<TopologyLayoutDirection> Directions => new() {
        TopologyLayoutDirection.LeftToRight, TopologyLayoutDirection.RightToLeft,
        TopologyLayoutDirection.TopToBottom, TopologyLayoutDirection.BottomToTop
    };

    [Theory]
    [MemberData(nameof(Directions))]
    public void MarkupGroupsFollowTheirEdgesAsSeparateReadableShells(TopologyLayoutDirection direction) {
        var parsed = new MarkupTopologyParser().Parse("""
            id service-map
            title Service Map
            viewport 1120x620
            layout layered left-to-right

            groups:
            | id | label |
            | --- | --- |
            | data | Data |
            | core | Core |
            | edge | Edge |

            nodes:
            | id | label | kind | group |
            | --- | --- | --- | --- |
            | portal | Portal | application | edge |
            | api | API | service | core |
            | worker | Worker | process | core |
            | db | Database | database | data |

            edges:
            | from | to | label |
            | --- | --- | --- |
            | portal | api | HTTPS |
            | api | worker | async |
            | worker | db | write |
            | api | db | read |
            """);
        Assert.False(parsed.HasErrors);
        var chart = parsed.Document!.ToTopologyChart();
        chart.LayoutDirection = direction;

        var prepared = TopologyLayoutEngine.Prepare(chart, options: new TopologyRenderOptions());

        AssertConsistent(prepared);
        AssertFlow(prepared);
        var groups = prepared.Groups.ToDictionary(group => group.Id, StringComparer.Ordinal);
        AssertShellFollows(groups["edge"], groups["core"], direction);
        AssertShellFollows(groups["core"], groups["data"], direction);
        Assert.All(prepared.Groups, group => Assert.True(group.Width >= 260 && group.Height >= 160, $"Group '{group.Id}' must keep its authored size as a minimum."));

        var svg = XDocument.Parse(chart.ToSvg());
        Assert.All(prepared.Groups, group => Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == group.Label));
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void NestedSizedGroupsStayInsideTheirParents(TopologyLayoutDirection direction) {
        var chart = Create(direction)
            .Group("site", "Site", 0, 0, 260, 160).Group("rack", "Rack", 0, 0, 260, 160)
            .Group("shelf", "Shelf", 0, 0, 300, 180).Group("cloud", "Cloud", 0, 0, 260, 160)
            .Node("router", "Router", n => n.GroupId("site")).Node("switch", "Switch", n => n.GroupId("rack"))
            .Node("disk", "Disk", n => n.GroupId("shelf")).Node("backup", "Backup", n => n.GroupId("cloud"))
            .Edge("a", "router", "switch").Edge("b", "switch", "disk").Edge("c", "disk", "backup");
        chart.Groups.Single(group => group.Id == "rack").ParentGroupId = "site";
        chart.Groups.Single(group => group.Id == "shelf").ParentGroupId = "rack";

        var prepared = TopologyLayoutEngine.Prepare(chart);

        AssertConsistent(prepared);
        AssertFlow(prepared);
        var shelf = prepared.Groups.Single(group => group.Id == "shelf");
        Assert.True(shelf.Width >= 300 && shelf.Height >= 180);
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void AuthoredPositionsHoldWhileAutomaticGroupsMoveAroundThem(TopologyLayoutDirection direction) {
        var chart = Create(direction)
            .Group("pinned", "Pinned", 420, 200, 320, 220)
            .Group("first", "First", 0, 0, 260, 160).Group("inner", "Inner", 0, 0, 200, 120).Group("last", "Last")
            .Node("inside", "Inside", n => n.GroupId("pinned"))
            .Node("a", "A", n => n.GroupId("first")).Node("b", "B", n => n.GroupId("inner")).Node("c", "C", n => n.GroupId("last"))
            .Node("anchor", "Anchor", 60, 480)
            .Edge("one", "a", "b").Edge("two", "b", "c").Edge("three", "a", "inside");
        chart.Groups.Single(group => group.Id == "inner").ParentGroupId = "first";

        var prepared = TopologyLayoutEngine.Prepare(chart);

        AssertConsistent(prepared);
        var pinned = prepared.Groups.Single(group => group.Id == "pinned");
        var anchor = prepared.Nodes.Single(node => node.Id == "anchor");
        Assert.Equal((320d, 220d), (pinned.Width, pinned.Height));
        // The finished drawing may be translated or mirrored as a whole, so the authored distance is what holds.
        var mirroredX = direction == TopologyLayoutDirection.RightToLeft;
        var mirroredY = direction == TopologyLayoutDirection.BottomToTop;
        Assert.Equal(360, mirroredX ? anchor.X + anchor.Width - pinned.X - pinned.Width : pinned.X - anchor.X, 2);
        Assert.Equal(-280, mirroredY ? anchor.Y + anchor.Height - pinned.Y - pinned.Height : pinned.Y - anchor.Y, 2);
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void AutomaticNodesStayOnTheirSideOfAnAuthoredGroup(TopologyLayoutDirection direction) {
        var chart = Create(direction)
            .Group("pinned", "Pinned", 0, 0, 190, 160).Group("next", "Next")
            .Node("source", "Source").Node("member", "Member", n => n.GroupId("pinned"))
            .Node("target", "Target", n => n.GroupId("next")).Node("last", "Last")
            .Edge("in", "source", "member").Edge("out", "member", "target").Edge("on", "target", "last");
        chart.Groups[0].X = 0;

        var prepared = TopologyLayoutEngine.Prepare(chart);

        AssertConsistent(prepared);
        AssertFlow(prepared);
    }

    [Fact]
    public void ContentOfAnAuthoredGroupClearsAChildPinnedBesideItsTitle() {
        var chart = Create(TopologyLayoutDirection.LeftToRight)
            .Group("parent", "Parent", 0, 100, 500, 200).Group("child", "Child", 24, 124, 120, 24)
            .Node("anchor", "Anchor", 340, 200, n => n.GroupId("parent")).Node("member", "Member", n => n.GroupId("parent"));
        chart.Groups[1].ParentGroupId = "parent";

        var prepared = TopologyLayoutEngine.Prepare(chart);

        var child = prepared.Groups.Single(group => group.Id == "child");
        var member = prepared.Nodes.Single(node => node.Id == "member");
        AssertInside(member.Id, member.X, member.Y, member.Width, member.Height, prepared.Groups.Single(group => group.Id == "parent"));
        Assert.True(member.Y >= child.Y + child.Height || member.X >= child.X + child.Width);
    }

    [Theory]
    [InlineData(TopologyLayoutDirection.LeftToRight, true, 0, 100, 600, 192)]
    [InlineData(TopologyLayoutDirection.LeftToRight, false, 500, 100, 280, 192)]
    [InlineData(TopologyLayoutDirection.RightToLeft, true, 0, 100, 600, 192)]
    [InlineData(TopologyLayoutDirection.RightToLeft, false, 500, 100, 280, 192)]
    [InlineData(TopologyLayoutDirection.TopToBottom, true, 250, 0, 470, 230)]
    [InlineData(TopologyLayoutDirection.TopToBottom, false, 250, 300, 470, 206)]
    [InlineData(TopologyLayoutDirection.BottomToTop, true, 250, 0, 470, 230)]
    [InlineData(TopologyLayoutDirection.BottomToTop, false, 250, 300, 470, 206)]
    public void RanksMovedPastAnAuthoredGroupLeaveAuthoredNodesInPlace(
        TopologyLayoutDirection direction, bool behind, double x, double y, double fixedX, double fixedY) {
        var chart = new TopologyChart().Viewport(new TopologyViewport(1000, 448, 24)).LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(direction)
            .Group("shell", "Shell", x, y, 500, 200).Node("member", "Member", n => n.GroupId("shell"))
            .Node("moved", "Moved").Node("fixed", "Fixed", fixedX, fixedY);
        if (behind) chart.Edge("a", "member", "moved").Edge("b", "moved", "fixed");
        else chart.Edge("a", "fixed", "moved").Edge("b", "moved", "member");

        var prepared = TopologyLayoutEngine.Prepare(chart);

        var shell = prepared.Groups.Single();
        var nodes = prepared.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var moved = nodes["moved"]; var held = nodes["fixed"];
        // A reversed direction mirrors the finished drawing, authored positions included.
        Assert.Equal(fixedX - x, direction == TopologyLayoutDirection.RightToLeft ? shell.X + shell.Width - held.X - held.Width : held.X - shell.X, 2);
        Assert.Equal(fixedY - y, direction == TopologyLayoutDirection.BottomToTop ? shell.Y + shell.Height - held.Y - held.Height : held.Y - shell.Y, 2);
        AssertBefore(behind ? nodes["member"] : moved, behind ? moved : nodes["member"], direction);
        Assert.False(moved.X < held.X + held.Width - Tolerance && held.X < moved.X + moved.Width - Tolerance
            && moved.Y < held.Y + held.Height - Tolerance && held.Y < moved.Y + moved.Height - Tolerance, "The moved node covers the authored one.");
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void RanksSpreadForLargeGroupsKeepTheirSideOfAnAuthoredGroup(TopologyLayoutDirection direction) {
        var chart = Create(direction)
            .Group("a", "A", 0, 0, 1000, 700).Group("b", "B", 0, 0, 1000, 700).Group("c", "C", 500, 200, 320, 220)
            .Group("d", "D", 0, 0, 1000, 700).Group("e", "E", 0, 0, 1000, 700)
            .Node("first", "First", n => n.GroupId("a")).Node("second", "Second", n => n.GroupId("b")).Node("third", "Third", n => n.GroupId("c"))
            .Node("fourth", "Fourth", n => n.GroupId("d")).Node("fifth", "Fifth", n => n.GroupId("e")).Node("fixed", "Fixed", 900, 480)
            .Edge("ab", "first", "second").Edge("bc", "second", "third").Edge("cd", "third", "fourth").Edge("de", "fourth", "fifth");

        var prepared = TopologyLayoutEngine.Prepare(chart);

        AssertConsistent(prepared);
        AssertFlow(prepared);
        var shell = prepared.Groups.Single(group => group.Id == "c");
        var held = prepared.Nodes.Single(node => node.Id == "fixed");
        Assert.Equal(400, direction == TopologyLayoutDirection.RightToLeft ? shell.X + 320 - held.X - held.Width : held.X - shell.X, 2);
        Assert.Equal(280, direction == TopologyLayoutDirection.BottomToTop ? shell.Y + 220 - held.Y - held.Height : held.Y - shell.Y, 2);
    }

    [Theory]
    [InlineData(TopologyLayoutDirection.LeftToRight, 1280, 192)]
    [InlineData(TopologyLayoutDirection.RightToLeft, 1130, 192)]
    [InlineData(TopologyLayoutDirection.TopToBottom, 450, 854)]
    [InlineData(TopologyLayoutDirection.BottomToTop, 450, 854)]
    public void RanksSpreadForLargeGroupsLeaveAuthoredNodesInPlace(TopologyLayoutDirection direction, double x, double y) {
        var chart = new TopologyChart().Viewport(new TopologyViewport(1000, 448, 24)).LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(direction)
            .Group("a", "A", 0, 0, 1000, 700).Group("b", "B", 0, 0, 1000, 700)
            .Node("first", "First", n => n.GroupId("a")).Node("second", "Second", n => n.GroupId("b")).Node("moved", "Moved")
            .Node("fixed", "Fixed", x, y).Node("reference", "Reference", 2000, 400)
            .Edge("ab", "first", "second").Edge("on", "second", "moved");
        chart.Legend = null;

        var prepared = TopologyLayoutEngine.Prepare(chart);

        AssertConsistent(prepared);
        AssertFlow(prepared);
        var nodes = prepared.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        Assert.Equal(x - 2000, (nodes["fixed"].X - nodes["reference"].X) * (direction == TopologyLayoutDirection.RightToLeft ? -1 : 1), 2);
        Assert.Equal(y - 400, (nodes["fixed"].Y - nodes["reference"].Y) * (direction == TopologyLayoutDirection.BottomToTop ? -1 : 1), 2);
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void AnExplicitOriginHoldsAGroupWithoutASize(TopologyLayoutDirection direction) {
        var chart = Create(direction).Group("shell", "Shell").Node("member", "Member", n => n.GroupId("shell"))
            .Node("fixed", "Fixed", 700, 500);
        chart.Groups[0].X = 0;

        var prepared = TopologyLayoutEngine.Prepare(chart);

        AssertConsistent(prepared);
        var shell = prepared.Groups.Single();
        var held = prepared.Nodes.Single(node => node.Id == "fixed");
        // Mirroring starts from the authored extent, which is an edge without a size here.
        Assert.Equal(700, direction == TopologyLayoutDirection.RightToLeft ? shell.X - held.X - held.Width : held.X - shell.X, 2);
        Assert.Equal(500, direction == TopologyLayoutDirection.BottomToTop ? shell.Y - held.Y - held.Height : held.Y - shell.Y, 2);
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void MembersPlacedInAnAuthoredGroupLeaveItsAuthoredNodesInPlace(TopologyLayoutDirection direction) {
        var chart = Create(direction).Group("shell", "Shell", 300, 200, 300, 300)
            .Node("fixed", "Fixed", 400, 330, n => n.GroupId("shell")).Node("member", "Member", n => n.GroupId("shell"));

        var prepared = TopologyLayoutEngine.Prepare(chart);

        var shell = prepared.Groups.Single();
        var held = prepared.Nodes.Single(node => node.Id == "fixed");
        Assert.Equal(100, direction == TopologyLayoutDirection.RightToLeft ? shell.X + 300 - held.X - held.Width : held.X - shell.X, 2);
        Assert.Equal(130, direction == TopologyLayoutDirection.BottomToTop ? shell.Y + 300 - held.Y - held.Height : held.Y - shell.Y, 2);
        AssertConsistent(prepared);
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void CyclesBetweenSizedGroupsKeepTheirShellsApart(TopologyLayoutDirection direction) {
        var chart = Create(direction)
            .Group("left", "Left", 0, 0, 260, 160).Group("right", "Right", 0, 0, 260, 160).Group("empty", "Empty", 0, 0, 260, 160)
            .Node("a", "A", n => n.GroupId("left")).Node("b", "B", n => n.GroupId("right"))
            .Node("c", "C", n => n.GroupId("left")).Node("d", "D", n => n.GroupId("right"))
            .Edge("ab", "a", "b").Edge("bc", "b", "c").Edge("ca", "c", "a").Edge("cd", "c", "d");

        var prepared = TopologyLayoutEngine.Prepare(chart);

        AssertConsistent(prepared);
        var nodes = prepared.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        AssertBefore(nodes["c"], nodes["d"], direction);
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void WaypointsDoNotLeaveAutomaticShellsAtTheOrigin(TopologyLayoutDirection direction) {
        var chart = Create(direction)
            .Group("a", "A").Group("b", "B")
            .Node("source", "Source", n => n.GroupId("a")).Node("target", "Target", n => n.GroupId("b"))
            .Edge("link", "source", "target");
        chart.Node("reference", "Reference", 900, 500);
        chart.Edges[0].Waypoints.Add(new ChartForgeX.Primitives.ChartPoint(300, 300));

        var prepared = TopologyLayoutEngine.Prepare(chart);

        AssertConsistent(prepared);
        AssertFlow(prepared);
        var waypoint = Assert.Single(prepared.Edges.Single().Waypoints);
        var reference = prepared.Nodes.Single(node => node.Id == "reference");
        Assert.Equal(600, direction == TopologyLayoutDirection.RightToLeft ? waypoint.X - reference.X - reference.Width : reference.X - waypoint.X, 2);
        Assert.Equal(200, direction == TopologyLayoutDirection.BottomToTop ? waypoint.Y - reference.Y - reference.Height : reference.Y - waypoint.Y, 2);
    }

    [Theory]
    [InlineData(TopologyLayoutDirection.LeftToRight, null, 235)]
    [InlineData(TopologyLayoutDirection.RightToLeft, null, 235)]
    [InlineData(TopologyLayoutDirection.TopToBottom, null, 77)]
    [InlineData(TopologyLayoutDirection.LeftToRight, "Subtitle", 215)]
    [InlineData(TopologyLayoutDirection.RightToLeft, "Subtitle", 215)]
    [InlineData(TopologyLayoutDirection.TopToBottom, "Subtitle", 57)]
    public void MembersRankedJustBelowAnAuthoredTitleMoveClearOfIt(TopologyLayoutDirection direction, string? subtitle, double y) {
        var chart = Create(direction).Group("shell", "Shell", 10, y, 1400, 700).Node("start", "Start")
            .Node("reference", "Reference", 40, 40).Node("member", "Member", n => n.GroupId("shell")).Edge("on", "start", "member");
        chart.Groups[0].Subtitle = subtitle;

        AssertConsistent(TopologyLayoutEngine.Prepare(chart));
    }

    [Theory]
    [InlineData(TopologyLayoutDirection.LeftToRight, 231)]
    [InlineData(TopologyLayoutDirection.TopToBottom, 218)]
    public void AutomaticGroupsMakeRoomForTheirTitleAboveNestedGroups(TopologyLayoutDirection direction, double y) {
        var chart = Create(direction).Group("shell", "Shell").Group("inner", "Inner")
            .Node("start", "Start").Node("reference", "Reference", 40, 40).Node("deep", "Deep", n => n.GroupId("inner"))
            .Node("member", "Member", n => n.GroupId("shell")).Node("held", "Held", 300, y, n => n.GroupId("shell"))
            .Edge("in", "start", "deep").Edge("on", "start", "member");
        chart.Groups[0].Subtitle = "Subtitle";
        chart.Groups[1].ParentGroupId = "shell";

        AssertConsistent(TopologyLayoutEngine.Prepare(chart));
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void AnAutomaticParentMakesRoomForItsTitleAboveAnAuthoredChild(TopologyLayoutDirection direction) {
        foreach (var subtitle in new[] { null, "Subtitle" }) foreach (var sized in new[] { false, true }) foreach (var members in new[] { 0, 2 })
        foreach (var y in new[] { 10d, 40, 80, 120, 200, 320 }) {
            var chart = Create(direction).Group("parent", "Parent", 0, 0, sized ? 420 : 0, sized ? 260 : 0).Group("child", "Child", 120, y, 200, 100)
                .Node("reference", "Reference", 900, 500);
            chart.Groups[0].Subtitle = subtitle;
            chart.Groups[1].ParentGroupId = "parent";
            for (var i = 0; i < members; i++) chart.Node("m" + i, "Member", n => n.GroupId("parent"));
            if (members == 2) chart.Edge("link", "m0", "m1");

            var prepared = TopologyLayoutEngine.Prepare(chart);

            AssertConsistent(prepared);
            AssertAuthoredDistance(prepared, "child", 900 - 120, 500 - y);
        }
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void AnAuthoredChildOnTheTitleOfAnAuthoredParentStaysWhereItWasPut(TopologyLayoutDirection direction) {
        var chart = Create(direction).Group("parent", "Parent", 100, 100, 400, 300)
            .Group("child", "Child", 140, direction == TopologyLayoutDirection.BottomToTop ? 280 : 120, 200, 100)
            .Node("reference", "Reference", 900, 500);
        chart.Groups[1].ParentGroupId = "parent";

        var prepared = TopologyLayoutEngine.Prepare(chart);

        AssertAuthoredDistance(prepared, "parent", 800, 400);
        AssertAuthoredDistance(prepared, "child", 760, 500 - chart.Groups[1].Y);
        Assert.Equal((400d, 300d), (prepared.Groups[0].Width, prepared.Groups[0].Height));
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void ChartsWithoutGroupsFollowTheirEdges(TopologyLayoutDirection direction) {
        var chart = Create(direction)
            .Node("db", "Database", n => n.Kind(TopologyNodeKind.Namespace)).Node("api", "API", n => n.Kind(TopologyNodeKind.Service))
            .Node("portal", "Portal", n => n.Kind(TopologyNodeKind.Endpoint))
            .Edge("a", "portal", "api").Edge("b", "api", "db");

        AssertFlow(TopologyLayoutEngine.Prepare(chart));
    }

    [Theory]
    [InlineData("b")]
    [InlineData("a")]
    public async Task CyclicParentsBesideAnAuthoredGroupAreRejected(string parentOfA) {
        var chart = Create(TopologyLayoutDirection.LeftToRight)
            .Group("pinned", "Pinned", 40, 40, 260, 160).Group("a", "A").Group("b", "B")
            .Node("member", "Member", n => n.GroupId("pinned")).Node("inner", "Inner", n => n.GroupId("a"));
        chart.Groups[1].ParentGroupId = parentOfA;
        chart.Groups[2].ParentGroupId = "a";

        var layout = Task.Run(() => TopologyLayoutEngine.Prepare(chart));

        var exception = await Assert.ThrowsAsync<TopologyValidationException>(() => layout.WaitAsync(TimeSpan.FromSeconds(20)));
        Assert.Contains(exception.Result.Errors, issue => issue.Code == "group-parent-cycle");
    }

    // Settling these trees without the check overflows the stack, which ends the test host.
    [Theory]
    [InlineData("a", "duplicate-group-id", true, true)]
    [InlineData("", "group-id-empty", true, true)]
    [InlineData("a", "duplicate-group-id", false, true)]
    [InlineData("a", "duplicate-group-id", false, false)]
    public void AmbiguousGroupIdsAreRejectedBeforeTheirTreeIsWalked(string lastId, string expected, bool positioned, bool drawGroups) {
        var chart = Create(TopologyLayoutDirection.LeftToRight)
            .Group("pinned", "Pinned", positioned ? 40 : 0, positioned ? 40 : 0, 260, 160).Group("a", "A").Group("b", "B").Group("last", "Last")
            .Node("member", "Member", n => n.GroupId("pinned")).Node("inner", "Inner", n => n.GroupId("b"));
        chart.Groups[2].ParentGroupId = "a";
        chart.Groups[3].ParentGroupId = lastId == "a" ? "b" : null;
        chart.Groups[3].Id = lastId;

        var exception = Assert.Throws<TopologyValidationException>(() =>
            TopologyLayoutEngine.Prepare(chart, null, new TopologyRenderOptions { IncludeGroups = drawGroups }));

        Assert.Contains(exception.Result.Errors, issue => issue.Code == expected);
    }

    private static TopologyChart Create(TopologyLayoutDirection direction) =>
        new TopologyChart().Viewport(new TopologyViewport(1100, 640)).LayoutMode(TopologyLayoutMode.Layered).LayoutDirection(direction);

    // The finished drawing may be translated or mirrored as a whole, so the authored distance is what holds.
    private static void AssertAuthoredDistance(TopologyChart chart, string groupId, double x, double y) {
        var group = chart.Groups.Single(item => item.Id == groupId);
        var reference = chart.Nodes.Single(node => node.Id == "reference");
        Assert.Equal(x, chart.LayoutDirection == TopologyLayoutDirection.RightToLeft ? group.X + group.Width - reference.X - reference.Width : reference.X - group.X, 2);
        Assert.Equal(y, chart.LayoutDirection == TopologyLayoutDirection.BottomToTop ? group.Y + group.Height - reference.Y - reference.Height : reference.Y - group.Y, 2);
    }

    private static void AssertConsistent(TopologyChart chart) {
        var groups = chart.Groups.ToDictionary(group => group.Id, StringComparer.Ordinal);
        for (var i = 0; i < chart.Groups.Count; i++) for (var j = i + 1; j < chart.Groups.Count; j++) {
            var a = chart.Groups[i]; var b = chart.Groups[j];
            if (a.ParentGroupId != b.ParentGroupId) continue;
            Assert.False(a.X < b.X + b.Width - Tolerance && b.X < a.X + a.Width - Tolerance && a.Y < b.Y + b.Height - Tolerance && b.Y < a.Y + a.Height - Tolerance,
                $"Sibling groups '{a.Id}' and '{b.Id}' overlap.");
        }
        for (var i = 0; i < chart.Nodes.Count; i++) for (var j = i + 1; j < chart.Nodes.Count; j++) {
            var a = chart.Nodes[i]; var b = chart.Nodes[j];
            Assert.False(a.X < b.X + b.Width - Tolerance && b.X < a.X + a.Width - Tolerance && a.Y < b.Y + b.Height - Tolerance && b.Y < a.Y + a.Height - Tolerance,
                $"Nodes '{a.Id}' and '{b.Id}' overlap.");
        }
        foreach (var node in chart.Nodes.Where(node => node.GroupId != null)) {
            var group = groups[node.GroupId!];
            AssertInside(node.Id, node.X, node.Y, node.Width, node.Height, group);
            var header = TopologyGroupHeader.ReservedBounds(chart, group, new TopologyRenderOptions());
            Assert.True(node.Y >= header.Bottom - Tolerance, $"Node '{node.Id}' covers the title of '{group.Id}'.");
        }
        foreach (var child in chart.Groups.Where(group => group.ParentGroupId != null)) {
            var parent = groups[child.ParentGroupId!];
            AssertInside(child.Id, child.X, child.Y, child.Width, child.Height, parent);
            Assert.True(child.Y >= TopologyGroupHeader.ReservedBounds(chart, parent, new TopologyRenderOptions()).Bottom - Tolerance, $"Group '{child.Id}' covers the title of '{parent.Id}'.");
        }
    }

    private static void AssertInside(string id, double x, double y, double width, double height, TopologyGroup group) =>
        Assert.True(x >= group.X - Tolerance && y >= group.Y - Tolerance && x + width <= group.X + group.Width + Tolerance && y + height <= group.Y + group.Height + Tolerance,
            $"'{id}' lies outside its group '{group.Id}'.");

    private static void AssertFlow(TopologyChart chart) {
        var nodes = chart.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        foreach (var edge in chart.Edges) AssertBefore(nodes[edge.SourceNodeId], nodes[edge.TargetNodeId], chart.LayoutDirection);
    }

    private static void AssertBefore(TopologyNode source, TopologyNode target, TopologyLayoutDirection direction) =>
        Assert.True(direction switch {
            TopologyLayoutDirection.LeftToRight => source.X + source.Width < target.X,
            TopologyLayoutDirection.RightToLeft => target.X + target.Width < source.X,
            TopologyLayoutDirection.TopToBottom => source.Y + source.Height < target.Y,
            _ => target.Y + target.Height < source.Y
        }, $"'{target.Id}' must follow '{source.Id}'.");

    private static void AssertShellFollows(TopologyGroup first, TopologyGroup second, TopologyLayoutDirection direction) =>
        Assert.True(direction switch {
            TopologyLayoutDirection.LeftToRight => first.X + first.Width < second.X,
            TopologyLayoutDirection.RightToLeft => second.X + second.Width < first.X,
            TopologyLayoutDirection.TopToBottom => first.Y + first.Height < second.Y,
            _ => second.Y + second.Height < first.Y
        }, $"Group '{second.Id}' must follow '{first.Id}'.");
}
