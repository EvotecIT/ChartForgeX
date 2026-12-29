using System;
using System.Collections.Generic;
using System.Globalization;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;

namespace ChartForgeX.VisualBlocks;

internal static partial class VisualBlockRendering {
    public const int MaximumGitGraphBranches = 128;
    public const int MaximumGitGraphCommits = 10000;

    public static void ValidateGitGraph(GitGraphBlock graph) {
        if (graph.Branches.Count == 0) throw new InvalidOperationException("Git graph blocks must contain at least one branch.");
        if (graph.Branches.Count > MaximumGitGraphBranches) throw new InvalidOperationException("Git graph blocks must contain no more than " + MaximumGitGraphBranches.ToString(CultureInfo.InvariantCulture) + " branches.");
        if (graph.Commits.Count == 0) throw new InvalidOperationException("Git graph blocks must contain at least one commit.");
        if (graph.Commits.Count > MaximumGitGraphCommits) throw new InvalidOperationException("Git graph blocks must contain no more than " + MaximumGitGraphCommits.ToString(CultureInfo.InvariantCulture) + " commits.");

        var branches = new HashSet<string>(StringComparer.Ordinal);
        foreach (var branch in graph.Branches) {
            if (branch.Name.Length == 0) throw new InvalidOperationException("Git graph branches must define names.");
            if (!branches.Add(branch.Name)) throw new InvalidOperationException("Git graph branch names must be unique: " + branch.Name + ".");
        }

        var commits = new HashSet<string>(StringComparer.Ordinal);
        foreach (var commit in graph.Commits) {
            if (commit.Id.Length == 0) throw new InvalidOperationException("Git graph commits must define ids.");
            if (commit.BranchName.Length == 0 || !branches.Contains(commit.BranchName)) throw new InvalidOperationException("Git graph commit branch was not found: " + commit.BranchName + ".");
            if (!commits.Add(commit.Id)) throw new InvalidOperationException("Git graph commit ids must be unique: " + commit.Id + ".");
        }

        foreach (var commit in graph.Commits) {
            foreach (var parentId in commit.ParentIds) {
                if (!commits.Contains(parentId)) throw new InvalidOperationException("Git graph commit parent id was not found: " + parentId + ".");
            }

            if (commit.SourceCommitId.Length > 0 && !commits.Contains(commit.SourceCommitId)) throw new InvalidOperationException("Git graph cherry-pick source id was not found: " + commit.SourceCommitId + ".");

        }
    }

    public static GitGraphLayout BuildGitGraphLayout(GitGraphBlock graph, ChartRect content, double y, double bottomPadding, double totalHeight) {
        if (graph.Direction != GitGraphDirection.LeftToRight) return BuildVerticalGitGraphLayout(graph, content, y, bottomPadding, totalHeight);
        var orderedBranches = OrderedGitGraphBranches(graph);
        var laneYs = new Dictionary<string, double>(StringComparer.Ordinal);
        var availableHeight = Math.Max(32, totalHeight - bottomPadding - y);
        var fontScale = Math.Min(graph.Options.ResolvedTheme.DataLabelFontSize / ResolvedVisualTheme.DefaultDataLabelFontSize, availableHeight / (orderedBranches.Count * 80));
        var markerReserve = 0d;
        foreach (var commit in graph.Commits) {
            var radius = GitCommitRadius(commit, fontScale);
            var extent = commit.Type == GitGraphCommitType.Merge ? radius + 4 + .65 : radius + (commit.Type == GitGraphCommitType.Highlight ? 1.3 : .75);
            markerReserve = Math.Max(markerReserve, extent);
        }
        var labelWidth = graph.ShowBranchLabels ? Math.Min(130, Math.Max(72, content.Width * 0.18)) : 18;
        var rightReserve = graph.ShowCommitLabels ? 38d : 0;
        var columns = GitGraphColumns(graph, out var lastColumn); var tagHalves = new double[graph.Commits.Count];
        for (var index = 0; index < graph.Commits.Count; index++) {
            if (graph.Commits[index].Tag.Length == 0) continue;
            tagHalves[index] = GitTag(fontScale, graph.Options.ResolvedTheme, graph.Commits[index].Tag, 0, 0, 0, GitTagRoom(content)).Bounds.Width / 2;
            rightReserve = Math.Max(rightReserve, tagHalves[index]);
        }
        rightReserve = Math.Max(rightReserve, markerReserve);
        labelWidth = Math.Max(labelWidth, markerReserve);
        if (!graph.ShowBranchLabels) labelWidth = Math.Max(labelWidth, rightReserve);
        // Close columns can leave a wide tag past the frame even after the first commit, so the gutter grows until every tag fits.
        var tagGutter = labelWidth; var tagRoom = content.Width - rightReserve;
        for (var index = 0; index < tagHalves.Length; index++) {
            var along = lastColumn == 0 ? 0 : columns[index] / (double)lastColumn;
            if (tagHalves[index] > 0 && tagHalves[index] <= tagRoom && along < 1) tagGutter = Math.Max(tagGutter, (tagHalves[index] - along * tagRoom) / (1 - along));
        }
        labelWidth = tagGutter;
        // A narrow block gives up the room beside the commits before the commits themselves: tags and captions slide along
        // the lane to stay inside, and branch names shorten.
        var wanted = lastColumn == 0 ? 0 : Math.Min(content.Width * .4, lastColumn * markerReserve * 2);
        var missing = labelWidth + rightReserve + wanted - content.Width;
        if (missing > 0) {
            var fromRight = Math.Min(missing, rightReserve - markerReserve);
            rightReserve -= fromRight; missing -= fromRight;
            labelWidth -= Math.Min(missing, labelWidth - markerReserve);
            var over = labelWidth + rightReserve - content.Width;
            if (over > 0) { labelWidth -= over / 2; rightReserve -= over / 2; }
        }
        var plotX = content.X + labelWidth;
        var plotWidth = Math.Max(0, content.Width - labelWidth - rightReserve);
        var laneGap = orderedBranches.Count <= 1 ? 0 : Math.Min(68 * Math.Max(1, fontScale), Math.Max(34, availableHeight / orderedBranches.Count));
        var startY = y + Math.Max(18, (availableHeight - laneGap * Math.Max(0, orderedBranches.Count - 1)) / 2);
        for (var index = 0; index < orderedBranches.Count; index++) laneYs[orderedBranches[index].Name] = startY + index * laneGap;

        var placements = new List<GitGraphCommitPlacement>(graph.Commits.Count);
        var byId = new Dictionary<string, GitGraphCommitPlacement>(StringComparer.Ordinal);
        var step = lastColumn == 0 ? 0 : plotWidth / lastColumn;
        for (var index = 0; index < graph.Commits.Count; index++) {
            var commit = graph.Commits[index];
            var x = plotX + columns[index] * step;
            var placement = new GitGraphCommitPlacement(commit, index, x, laneYs[commit.BranchName]);
            placements.Add(placement);
            byId[commit.Id] = placement;
        }

        return new GitGraphLayout(orderedBranches, laneYs, placements, byId, plotX, plotX + plotWidth, fontScale, graph.Direction);
    }

    public static double GitCommitRadius(GitGraphCommit commit, double fontScale) => commit.Type switch {
        GitGraphCommitType.Highlight => 8.5,
        GitGraphCommitType.Merge => 7.5,
        GitGraphCommitType.CherryPick => Math.Max(7.5, 7.5 * fontScale),
        _ => 6.5
    };

    public static double GitFontSize(GitGraphLayout layout, ResolvedVisualTheme theme, string text, double defaultSize, double width) =>
        GitFontSize(layout.FontScale, theme, text, defaultSize, width);

    private static double GitFontSize(double fontScale, ResolvedVisualTheme theme, string text, double defaultSize, double width) {
        var preferred = defaultSize * fontScale;
        var style = new TextStyle { Font = new FontSpec { Family = theme.FontFamily, Weight = 700 }, FontSize = preferred, LineHeight = 1 };
        var normalized = SingleLineText(text);
        return ChartTextFitting.FitFontSize(Math.Min(defaultSize, preferred), preferred, size => {
            style.FontSize = size;
            return TextLayoutEngine.Measure(normalized, style).Width <= Math.Max(1, width);
        });
    }

    // Wide enough for a cherry-pick tag, which names the commit it copies.
    internal const double GitTagMaximumWidth = 160;
    internal static double GitTagRoom(ChartRect content) => Math.Max(1, Math.Min(GitTagMaximumWidth, content.Width));

    // The left edge that keeps something centered on a commit inside the block.
    internal static double GitInside(ChartRect content, double center, double width) =>
        Math.Max(content.X, Math.Min(center - width / 2, content.Right - width));

    /// <summary>How much of a tilted caption's 76 pixels fits between a commit and the edges of the frame.</summary>
    internal static double GitTiltedLabelWidth(double x, double radius, double fontSize, double frameWidth) {
        var below = radius + fontSize * 14 / 10.5;
        var right = 2 * ((frameWidth - x) * Math.Sqrt(2) - below - fontSize * .3);
        var left = 2 * (x * Math.Sqrt(2) + below - fontSize);
        return Math.Max(1, Math.Min(76, Math.Min(left, right)));
    }

    public static GitTagMetrics GitTag(GitGraphLayout layout, ResolvedVisualTheme theme, string tag, double x, double y, double radius, double maximumWidth = 96) =>
        GitTag(layout.FontScale, theme, tag, x, y, radius, maximumWidth);

    // The layout reserves room from the same measured badge that is drawn, including its minimum width.
    private static GitTagMetrics GitTag(double fontScale, ResolvedVisualTheme theme, string tag, double x, double y, double radius, double maximumWidth) {
        var font = GitFontSize(fontScale, theme, tag, 9.5, Math.Max(1, maximumWidth - 10));
        var scale = font / 9.5;
        var inset = Math.Min(5, 5 * scale);
        var style = new TextStyle { Font = new FontSpec { Family = theme.FontFamily, Weight = 700 }, FontSize = font, LineHeight = 1 };
        var width = Math.Min(maximumWidth, Math.Max(Math.Min(38, maximumWidth), TextLayoutEngine.Measure(SingleLineText(tag), style).Width + inset * 2));
        var top = y - radius - 24 * scale;
        return new GitTagMetrics(new ChartRect(x - width / 2, top, width, 18 * scale), font, inset, top + 12.5 * scale);
    }

    public readonly struct GitTagMetrics {
        public GitTagMetrics(ChartRect bounds, double fontSize, double inset, double baseline) { Bounds = bounds; FontSize = fontSize; Inset = inset; Baseline = baseline; }
        public ChartRect Bounds { get; }
        public double FontSize { get; }
        public double Inset { get; }
        public double Baseline { get; }
    }

    private static IReadOnlyList<GitGraphBranch> OrderedGitGraphBranches(GitGraphBlock graph) {
        var branches = new List<OrderedGitGraphBranch>(graph.Branches.Count);
        for (var index = 0; index < graph.Branches.Count; index++) branches.Add(new OrderedGitGraphBranch(graph.Branches[index], index));
        branches.Sort((left, right) => {
            var leftOrder = left.Branch.Order ?? int.MaxValue;
            var rightOrder = right.Branch.Order ?? int.MaxValue;
            var order = leftOrder.CompareTo(rightOrder);
            return order != 0 ? order : left.Index.CompareTo(right.Index);
        });

        var ordered = new List<GitGraphBranch>(branches.Count);
        for (var index = 0; index < branches.Count; index++) ordered.Add(branches[index].Branch);
        return ordered;
    }

    private readonly struct OrderedGitGraphBranch {
        public OrderedGitGraphBranch(GitGraphBranch branch, int index) {
            Branch = branch;
            Index = index;
        }

        public GitGraphBranch Branch { get; }
        public int Index { get; }
    }

    public sealed class GitGraphLayout {
        public GitGraphLayout(IReadOnlyList<GitGraphBranch> branches, IReadOnlyDictionary<string, double> laneYs, IReadOnlyList<GitGraphCommitPlacement> placements, IReadOnlyDictionary<string, GitGraphCommitPlacement> placementsById, double plotX, double plotRight, double fontScale, GitGraphDirection direction, double laneSpacing = 0) {
            Branches = branches;
            LaneYs = laneYs;
            Placements = placements;
            PlacementsById = placementsById;
            PlotX = plotX;
            PlotRight = plotRight;
            FontScale = fontScale;
            Direction = direction;
            LaneSpacing = laneSpacing;
        }

        public IReadOnlyList<GitGraphBranch> Branches { get; }
        public IReadOnlyDictionary<string, double> LaneYs { get; }
        public IReadOnlyList<GitGraphCommitPlacement> Placements { get; }
        public IReadOnlyDictionary<string, GitGraphCommitPlacement> PlacementsById { get; }
        public double PlotX { get; }
        public double PlotRight { get; }
        public double FontScale { get; }
        public GitGraphDirection Direction { get; }
        public double LaneSpacing { get; }
        public bool Vertical => Direction != GitGraphDirection.LeftToRight;
    }

    public readonly struct GitGraphCommitPlacement {
        public GitGraphCommitPlacement(GitGraphCommit commit, int index, double x, double y) {
            Commit = commit;
            Index = index;
            X = x;
            Y = y;
        }

        public GitGraphCommit Commit { get; }
        public int Index { get; }
        public double X { get; }
        public double Y { get; }
    }
}
