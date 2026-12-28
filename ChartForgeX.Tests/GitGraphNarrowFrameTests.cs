using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Typography;
using ChartForgeX.VisualBlocks;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Commits, tags and captions stay inside the frame however narrow it is.</summary>
public sealed class GitGraphNarrowFrameTests {
    public static IEnumerable<object[]> Cases() {
        foreach (var direction in new[] { GitGraphDirection.LeftToRight, GitGraphDirection.TopToBottom, GitGraphDirection.BottomToTop })
            foreach (var width in new[] { 48, 72, 98, 130, 160, 240 })
                foreach (var tilted in new[] { false, true }) yield return new object[] { direction, width, tilted };
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void NothingLeavesANarrowFrame(GitGraphDirection direction, int width, bool tilted) {
        var graph = GitGraphBlock.Create().Direction(direction).RotateCommitLabels(tilted).Size(width, 260)
            .AddBranch("main").AddBranch("feature/checkout").AddCommit("a", "main", label: "Start of everything")
            .AddCommit("b", "feature/checkout", new[] { "a" }, label: "Work").AddCommit("c", "main", new[] { "a" }, tag: "release-2026.12.27");
        var xml = XDocument.Parse(graph.ToSvg()); var frame = (double)xml.Root!.Attribute("width")!;
        Assert.Equal(width, frame);
        var commits = xml.Descendants().Where(node => Role(node) == "git-commit" && node.Attribute("cx") != null).ToArray(); Assert.Equal(3, commits.Length);
        foreach (var commit in commits) Inside(Number(commit, "cx") - Number(commit, "r"), Number(commit, "cx") + Number(commit, "r"), "commit");
        foreach (var tag in xml.Descendants().Where(node => Role(node) == "git-tag")) Inside(Number(tag, "x"), Number(tag, "x") + Number(tag, "width"), "tag");
        foreach (var text in xml.Descendants().Where(node => node.Name.LocalName == "text" && node.Attribute("transform") == null)) {
            var measured = TextLayoutEngine.Measure(text.Value, new TextStyle { Font = new FontSpec { Family = (string)text.Attribute("font-family")!, Weight = (int?)text.Attribute("font-weight") ?? 400 }, FontSize = Number(text, "font-size") }).Width;
            var left = Number(text, "x") - ((string?)text.Attribute("text-anchor") switch { "middle" => measured / 2, "end" => measured, _ => 0 });
            Inside(left, left + measured, Role(text) + " '" + text.Value + "'");
        }
        Assert.NotEmpty(graph.ToPng());

        void Inside(double left, double right, string what) => Assert.True(left >= -.5 && right <= frame + .5, what + " spans " + left + " to " + right + " in " + frame);
    }

    [Theory]
    [InlineData(GitGraphDirection.TopToBottom)]
    [InlineData(GitGraphDirection.BottomToTop)]
    public void ANarrowFrameKeepsTheRoomAboveAndBelowTheCommits(GitGraphDirection direction) {
        var graph = GitGraphBlock.Create().Direction(direction).Size(48, 260).Padding(18, 0, 18, 0).AddBranch("main").AddCommit("a", "main").AddCommit("b", "main", new[] { "a" });
        var commits = XDocument.Parse(graph.ToSvg()).Descendants().Where(node => Role(node) == "git-commit" && node.Attribute("cy") != null).ToArray(); Assert.Equal(2, commits.Length);
        Assert.All(commits, commit => Assert.True(Number(commit, "cy") - Number(commit, "r") >= 0 && Number(commit, "cy") + Number(commit, "r") <= 260, commit.ToString()));
    }

    private static string? Role(XElement node) => (string?)node.Attribute("data-cfx-role");
    private static double Number(XElement node, string name) => double.Parse((string)node.Attribute(name)!, CultureInfo.InvariantCulture);
}
