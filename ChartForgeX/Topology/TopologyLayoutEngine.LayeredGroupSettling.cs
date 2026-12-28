using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;
using static ChartForgeX.Topology.TopologyRenderPrimitives;

namespace ChartForgeX.Topology;

internal static partial class TopologyLayoutEngine {
    /// <summary>
    /// Makes the shells of a layered chart consistent from the innermost group outwards: every group holds its nodes
    /// and child groups, and automatic siblings that still overlap move apart across the flow. Authored positions stay.
    /// A chart whose shells are already consistent is left untouched.
    /// </summary>
    private sealed class LayeredGroupSettling {
        private const double Gap = 24;
        private const double Tolerance = 0.001;
        private readonly TopologyChart _chart;
        private readonly TopologyRenderOptions _options;
        private readonly bool _horizontal;
        private readonly HashSet<string> _pinnedNodes;
        private readonly HashSet<string> _pinnedGroups;
        private readonly HashSet<string> _anchored = new(StringComparer.Ordinal);
        private readonly ILookup<string, TopologyNode> _nodes;
        private readonly ILookup<string, TopologyGroup> _children;

        internal LayeredGroupSettling(TopologyChart chart, TopologyChart authored, TopologyRenderOptions options) {
            _chart = chart;
            _options = options;
            _horizontal = chart.LayoutDirection is TopologyLayoutDirection.LeftToRight or TopologyLayoutDirection.RightToLeft;
            _pinnedNodes = new HashSet<string>(authored.Nodes.Where(node => !IsUnset(node.X) || !IsUnset(node.Y)).Select(node => node.Id), StringComparer.Ordinal);
            _pinnedGroups = new HashSet<string>(authored.Groups.Where(HasExplicitGroupPlacement).Select(group => group.Id), StringComparer.Ordinal);
            var ids = new HashSet<string>(chart.Groups.Select(group => group.Id), StringComparer.Ordinal);
            _nodes = chart.Nodes.ToLookup(node => node.GroupId != null && ids.Contains(node.GroupId) ? node.GroupId : string.Empty, StringComparer.Ordinal);
            _children = chart.Groups.ToLookup(group => group.ParentGroupId != null && ids.Contains(group.ParentGroupId) ? group.ParentGroupId : string.Empty, StringComparer.Ordinal);
        }

        internal void Apply() {
            Settle(string.Empty, null);
            if (_pinnedGroups.Count == 0) return;
            // Packing and nested content can carry nodes past an authored shell, so its place in the flow is restored last.
            foreach (var shell in _chart.Groups.Where(group => _pinnedGroups.Contains(group.Id))) {
                var members = _nodes[shell.Id].Where(node => !_pinnedNodes.Contains(node.Id)).ToList();
                if (members.Count > 0) MoveRanksAround(shell, members);
            }
            Settle(string.Empty, null);
        }

        /// <summary>Places automatic nodes in their authored shells first, so no shell grows towards where they were ranked.</summary>
        internal void FillAuthoredShells() {
            foreach (var shell in _chart.Groups.Where(group => _pinnedGroups.Contains(group.Id))) {
                var members = _nodes[shell.Id].Where(node => !_pinnedNodes.Contains(node.Id)).ToList();
                if (members.Count == 0) continue;
                MoveInside(shell, members.Select(node => new Item(this, node)).ToList());
                ClearAuthoredNodes(members, shell);
                MoveRanksAround(shell, members);
            }
        }

        // An authored shell keeps its place, so whole ranks leading to its members move ahead of it and ranks following them behind it.
        private void MoveRanksAround(TopologyGroup shell, List<TopologyNode> members) {
            var outside = _chart.Nodes.Where(node => !_pinnedNodes.Contains(node.Id) && !InAuthoredShell(node.GroupId)).ToList();
            var upstream = Linked(members, forward: false);
            var downstream = Linked(members, forward: true);
            var leading = outside.Where(node => upstream.Contains(node.Id) && !downstream.Contains(node.Id)).Select(GetLayer).DefaultIfEmpty(int.MinValue).Max();
            var following = outside.Where(node => downstream.Contains(node.Id) && !upstream.Contains(node.Id)).Select(GetLayer).DefaultIfEmpty(int.MaxValue).Min();
            if (leading >= following) {
                // Ranks interleaved with the members cannot all pass; only those entirely before or after them move.
                leading = Math.Min(leading, members.Min(GetLayer) - 1);
                following = Math.Max(following, members.Max(GetLayer) + 1);
            }
            var reversed = _chart.LayoutDirection is TopologyLayoutDirection.RightToLeft or TopologyLayoutDirection.BottomToTop;
            var shellBounds = new ChartRect(shell.X, shell.Y, shell.Width, shell.Height);
            var block = Union(members.Select(node => new Item(this, node).Bounds));
            var first = Math.Min(Along(shellBounds).Start, Along(block).Start - Gap);
            var last = Math.Max(Along(shellBounds).End, Along(block).End + Gap);
            var before = outside.Where(node => leading != int.MinValue && GetLayer(node) <= leading).ToList();
            var after = outside.Where(node => following != int.MaxValue && GetLayer(node) >= following).ToList();
            if (before.Count > 0) Shift(before, Math.Min(0, first - before.Max(node => Along(new Item(this, node).Bounds).End + Clearance(node, atStart: false))));
            if (after.Count > 0) Shift(after, Math.Max(0, last - after.Min(node => Along(new Item(this, node).Bounds).Start - Clearance(node, atStart: true))));
            ClearAuthoredNodes(before.Concat(after), null);

            (double Start, double End) Along(ChartRect bounds) {
                var start = Start(bounds, along: true); var end = start + Length(bounds, along: true);
                return reversed ? (-end, -start) : (start, end);
            }
            // A grouped node also needs room for its own shell, and for the title where the flow meets it.
            double Clearance(TopologyNode node, bool atStart) {
                var group = node.GroupId == null ? null : _chart.Groups.FirstOrDefault(candidate => candidate.Id == node.GroupId);
                return group == null ? Gap : Gap * 2 + (!_horizontal && atStart != reversed ? AutomaticShellHeader(_chart, group, _options) : 0);
            }
            void Shift(List<TopologyNode> nodes, double distance) {
                if (Math.Abs(distance) <= Tolerance) return;
                var delta = reversed ? -distance : distance;
                foreach (var node in nodes) if (_horizontal) node.X += delta; else node.Y += delta;
            }
        }

        // Row spacing would push an authored node away from an automatic one that landed on it, so the automatic one steps aside.
        internal void ClearAuthoredNodes(IEnumerable<TopologyNode> moved, TopologyGroup? container) {
            const double gap = TopologyLayoutNormalizer.NodeGap;
            foreach (var peers in moved.GroupBy(node => _nodes[node.GroupId ?? string.Empty])) {
                var authored = peers.Key.Where(node => _pinnedNodes.Contains(node.Id)).Select(node => new Item(this, node)).ToList();
                if (peers.Any(node => authored.Any(item => Overlaps(new Item(this, node).Bounds, item.Bounds, gap))))
                    Separate(peers.Key.Select(node => new Item(this, node)).ToList(), container, gap);
            }
        }

        private bool InAuthoredShell(string? groupId) {
            while (groupId != null) {
                if (_pinnedGroups.Contains(groupId)) return true;
                groupId = _chart.Groups.FirstOrDefault(group => group.Id == groupId)?.ParentGroupId;
            }
            return false;
        }

        private HashSet<string> Linked(IEnumerable<TopologyNode> members, bool forward) {
            var links = _chart.Edges.ToLookup(edge => forward ? RankSource(edge) : RankTarget(edge), edge => forward ? RankTarget(edge) : RankSource(edge), StringComparer.Ordinal);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var pending = new Stack<string>(members.Select(node => node.Id));
            while (pending.Count > 0) foreach (var id in links[pending.Pop()]) if (seen.Add(id)) pending.Push(id);
            return seen;
        }

        private void Settle(string containerId, TopologyGroup? container) {
            foreach (var child in _children[containerId]) Settle(child.Id, child);
            var items = _children[containerId].Select(group => new Item(this, group)).Concat(_nodes[containerId].Select(node => new Item(this, node))).ToList();
            if (items.Any(item => item.Anchored) || container != null && _pinnedGroups.Contains(containerId)) _anchored.Add(containerId);
            if (items.Count == 0) return;
            if (container != null && _pinnedGroups.Contains(containerId)) MoveInside(container, items);
            Separate(items, container);
            if (container != null) Fit(container, items);
        }

        // Members of an authored shell are placed as one block, which keeps their order along the flow.
        private void MoveInside(TopologyGroup shell, List<Item> items) {
            var movable = items.Where(item => !item.Anchored).ToList();
            if (movable.Count == 0) return;
            var block = Union(movable.Select(item => item.Bounds));
            var content = Content(shell);
            if (block.Left >= shell.X - Tolerance && block.Top >= HighestContent(shell) - Tolerance
                && block.Right <= shell.X + shell.Width + Tolerance && block.Bottom <= shell.Y + shell.Height + Tolerance) return;
            var x = content.Left + Math.Max(0, (content.Width - block.Width) / 2);
            var y = content.Top + Math.Max(0, (content.Height - block.Height) / 2);
            foreach (var item in movable) item.Move(x - block.Left, y - block.Top);
        }

        // Moving only across the flow keeps every node on its rank.
        private void Separate(List<Item> items, TopologyGroup? container, double clearance = 0) {
            var floor = container != null && _pinnedGroups.Contains(container.Id)
                ? _horizontal ? Content(container).Top : Content(container).Left : double.NegativeInfinity;
            var placed = items.Where(item => item.Anchored).Select(item => item.Bounds).ToList();
            foreach (var item in items.Where(item => !item.Anchored).OrderBy(item => item.IsNode).ThenBy(item => Start(item.Bounds, along: true))) {
                var bounds = item.Bounds;
                if (placed.Any(other => Overlaps(bounds, other, clearance))) {
                    var length = Length(bounds, along: false);
                    var origin = Start(bounds, along: false);
                    var gap = item.IsNode ? TopologyLayoutNormalizer.NodeGap : Gap;
                    var neighbours = placed.Where(other => Start(bounds, true) < Start(other, true) + Length(other, true) + gap - Tolerance
                        && Start(bounds, true) + Length(bounds, true) + gap - Tolerance > Start(other, true)).ToArray();
                    var target = neighbours.SelectMany(other => new[] { Start(other, false) - gap - length, Start(other, false) + Length(other, false) + gap })
                        .Concat(double.IsNegativeInfinity(floor) ? Array.Empty<double>() : new[] { floor })
                        .Where(start => start >= floor - Tolerance && neighbours.All(other => start + length <= Start(other, false) - gap + Tolerance
                            || start >= Start(other, false) + Length(other, false) + gap - Tolerance))
                        .OrderBy(start => Math.Abs(start - origin)).ThenByDescending(start => start).First();
                    item.Move(_horizontal ? 0 : target - origin, _horizontal ? target - origin : 0);
                }
                placed.Add(item.Bounds);
            }
        }

        private void Fit(TopologyGroup shell, List<Item> items) {
            var content = Union(items.Select(item => item.Bounds));
            var available = Content(shell);
            var top = available.Top - shell.Y;
            var pinned = _pinnedGroups.Contains(shell.Id);
            // A shell that has not been placed yet starts at its content instead of stretching there from the origin.
            // Growing an authored shell cannot clear its title, so only an automatic one reacts to content in it.
            var highest = pinned ? available.Top - Gap : HighestContent(shell);
            var contained = content.Left >= shell.X - Tolerance && content.Top >= highest - Tolerance
                && content.Right <= shell.X + shell.Width + Tolerance && content.Bottom <= shell.Y + shell.Height + Tolerance;
            if (contained) return;
            if (!pinned) {
                var width = Math.Max(Math.Max(TopologyLayoutNormalizer.MinimumAutoGroupWidth, shell.Width), content.Width + Gap * 2);
                var height = Math.Max(shell.Height, content.Height + top + Gap);
                shell.X = content.Left - Gap - (width - content.Width - Gap * 2) / 2;
                shell.Y = content.Top - top - (height - content.Height - top - Gap) / 2;
                shell.Width = width; shell.Height = height;
            } else {
                shell.Width = Math.Max(shell.Width, content.Right + Gap - shell.X);
                shell.Height = Math.Max(shell.Height, content.Bottom + Gap - shell.Y);
            }
        }

        private ChartRect Content(TopologyGroup shell) {
            var top = shell.Y + Gap;
            if (TopologyGroupHeader.IsDrawn(_options))
                top = Math.Max(top, TopologyGroupHeader.ReservedBounds(_chart, shell, _options).Bottom + TopologyLayoutNormalizer.GroupHeaderBottomGap);
            return new ChartRect(shell.X + Gap, top, Math.Max(0, shell.Width - Gap * 2), Math.Max(0, shell.Y + shell.Height - Gap - top));
        }

        /// <summary>Content may use the padding of its shell, but not the area its title reserves.</summary>
        private double HighestContent(TopologyGroup shell) => TopologyGroupHeader.IsDrawn(_options)
            ? Math.Max(shell.Y, TopologyGroupHeader.ReservedBounds(_chart, shell, _options).Bottom) : shell.Y;

        private double Start(ChartRect bounds, bool along) => along == _horizontal ? bounds.Left : bounds.Top;
        private double Length(ChartRect bounds, bool along) => along == _horizontal ? bounds.Width : bounds.Height;
        private static bool Overlaps(ChartRect first, ChartRect second, double gap) =>
            first.Left < second.Right + gap - Tolerance && first.Right + gap - Tolerance > second.Left
            && first.Top < second.Bottom + gap - Tolerance && first.Bottom + gap - Tolerance > second.Top;

        private static ChartRect Union(IEnumerable<ChartRect> bounds) {
            var all = bounds.ToArray();
            var left = all.Min(item => item.Left); var top = all.Min(item => item.Top);
            return new ChartRect(left, top, all.Max(item => item.Right) - left, all.Max(item => item.Bottom) - top);
        }

        private void Shift(TopologyGroup group, double dx, double dy) {
            group.X += dx; group.Y += dy;
            foreach (var node in _nodes[group.Id]) { node.X += dx; node.Y += dy; }
            foreach (var child in _children[group.Id]) Shift(child, dx, dy);
        }

        private sealed class Item {
            private readonly LayeredGroupSettling _owner;
            private readonly TopologyGroup? _group;
            private readonly TopologyNode? _node;

            internal Item(LayeredGroupSettling owner, TopologyGroup group) {
                _owner = owner; _group = group; Anchored = owner._anchored.Contains(group.Id);
            }

            internal Item(LayeredGroupSettling owner, TopologyNode node) {
                _owner = owner; _node = node; Anchored = owner._pinnedNodes.Contains(node.Id);
            }

            internal bool IsNode => _node != null;
            /// <summary>An authored position, or a group holding one, never moves.</summary>
            internal bool Anchored { get; }
            internal ChartRect Bounds => _group != null ? new ChartRect(_group.X, _group.Y, _group.Width, _group.Height)
                : TopologyNodeFootprint.ExplicitOccupiedBounds(_node!, _owner._options) ?? new ChartRect(_node!.X, _node.Y, _node.Width, _node.Height);

            internal void Move(double dx, double dy) {
                if (_group != null) _owner.Shift(_group, dx, dy);
                else { _node!.X += dx; _node.Y += dy; }
            }
        }
    }

    private static void SettleLayeredGroups(TopologyChart chart, TopologyChart authored, TopologyRenderOptions? options,
        IReadOnlyDictionary<TopologyEdge, TopologyEdge> authoredEdges, bool authoredShellsOnly = false) {
        var before = chart.Nodes.Select(node => new ChartPoint(node.X, node.Y)).ToArray();
        var settling = new LayeredGroupSettling(chart, authored, options ?? new TopologyRenderOptions());
        if (authoredShellsOnly) settling.FillAuthoredShells(); else settling.Apply();
        if (!chart.Nodes.Where((node, index) => Math.Abs(node.X - before[index].X) > .001 || Math.Abs(node.Y - before[index].Y) > .001).Any()) return;
        ReplanMovedRoutes(chart, authoredEdges, chart.LayoutDirection is TopologyLayoutDirection.LeftToRight or TopologyLayoutDirection.RightToLeft,
            membersMoved: true, resetHierarchyRoutes: true);
    }

    /// <summary>Spreads the ranks of a chart with sized groups so shells that follow each other fit along the flow.</summary>
    private static void SpreadRanksForSizedGroups(TopologyChart chart, IReadOnlyList<TopologyGroup> groups,
        IReadOnlyDictionary<string, List<TopologyNode>> members, ISet<string> movable, TopologyRenderOptions? options, bool horizontal) {
        if (groups.All(group => group.Width <= 0 && group.Height <= 0)) return;
        var reversed = chart.LayoutDirection is TopologyLayoutDirection.RightToLeft or TopologyLayoutDirection.BottomToTop;
        var ranks = chart.Nodes.Where(node => movable.Contains(node.Id)).GroupBy(GetLayer).OrderBy(rank => rank.Key).ToList();
        if (ranks.Count == 0) return;
        double Start(TopologyNode node) => horizontal ? reversed ? -node.X - node.Width : node.X : reversed ? -node.Y - LayeredNodeHeight(chart, node) : node.Y;
        double End(TopologyNode node) => Start(node) + (horizontal ? node.Width : LayeredNodeHeight(chart, node));
        var starting = groups.ToLookup(group => members[group.Id].Min(GetLayer));
        var ending = groups.ToLookup(group => members[group.Id].Max(GetLayer));
        // Between shells a caption needs the rank gap without the padding both shells already add to it.
        var shellGap = Math.Max(24, Math.Ceiling(LayeredRankGap(chart, options, horizontal, reserveGroups: false)) - 24);
        var clear = double.NegativeInfinity;
        var shift = 0d;
        var starts = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var rank in ranks) {
            var rankStart = rank.Min(Start) + shift;
            foreach (var group in starting[rank.Key]) {
                var (before, _) = ShellReserve(group);
                shift += Math.Max(0, Math.Ceiling(clear + shellGap + before - rankStart));
                rankStart = rank.Min(Start) + shift;
            }
            foreach (var node in rank) {
                if (horizontal) node.X += reversed ? -shift : shift; else node.Y += reversed ? -shift : shift;
            }
            foreach (var group in ending[rank.Key]) {
                var (_, after) = ShellReserve(group);
                clear = Math.Max(clear, rank.Max(End) + after);
            }
        }

        (double Before, double After) ShellReserve(TopologyGroup group) {
            var header = horizontal ? 0 : AutomaticShellHeader(chart, group, options);
            var before = 24 + (reversed ? 0 : header); var after = 24 + (reversed ? header : 0);
            // Measured on the ranks as laid out: later spreading inside the group only makes the shell longer.
            var length = members[group.Id].Max(End) - members[group.Id].Min(Start) + before + after;
            var extra = Math.Max(0, Math.Max(horizontal ? TopologyLayoutNormalizer.MinimumAutoGroupWidth : 80, horizontal ? group.Width : group.Height) - length);
            return (before + extra / 2, after + extra / 2);
        }
    }

    private static double AutomaticShellHeader(TopologyChart chart, TopologyGroup group, TopologyRenderOptions? options) =>
        options == null || TopologyGroupHeader.IsDrawn(options)
            ? Math.Max(0, TopologyGroupHeader.ReservedBounds(chart, group, options ?? new TopologyRenderOptions()).Height
                + TopologyLayoutNormalizer.GroupHeaderBottomGap - TopologyLayoutNormalizer.GroupPadding) : 0;
}
