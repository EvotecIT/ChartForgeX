using System;
using System.Collections.Generic;
using System.Linq;

namespace ChartForgeX.Topology;

internal sealed partial class AlignedRankGraph {
    // Bounds the rank search on very large graphs; the ranks found so far already satisfy every edge.
    private const double MaximumRankWork = 4e7;

    /// <summary>Reverses the edges that return to a node still being followed, in declaration order.</summary>
    internal void BreakCycles() {
        var outgoing = new List<AlignedRankEdge>[_nodes.Count];
        for (var i = 0; i < outgoing.Length; i++) outgoing[i] = new List<AlignedRankEdge>();
        foreach (var edge in _edges) if (!edge.IsLoop) outgoing[edge.Source.Index].Add(edge);
        var state = new byte[_nodes.Count];
        var cursor = new int[_nodes.Count];
        var stack = new Stack<int>();
        for (var root = 0; root < state.Length; root++) {
            if (state[root] != 0) continue;
            stack.Push(root); state[root] = 1;
            while (stack.Count > 0) {
                var node = stack.Peek();
                if (cursor[node] == outgoing[node].Count) { state[node] = 2; stack.Pop(); continue; }
                var edge = outgoing[node][cursor[node]++];
                var target = edge.Target.Index;
                if (state[target] == 1) edge.IsReversed = true;
                else if (state[target] == 0) { state[target] = 1; stack.Push(target); }
            }
        }
    }

    /// <summary>Gives every node the rank that keeps the edges shortest in total (network simplex, per connected part).</summary>
    private void AssignRanks() {
        var incident = new List<AlignedRankEdge>[_nodes.Count];
        for (var i = 0; i < incident.Length; i++) incident[i] = new List<AlignedRankEdge>();
        foreach (var path in _paths) { incident[path.Edge.Low.Index].Add(path.Edge); incident[path.Edge.High.Index].Add(path.Edge); }
        RankFromSources(incident);
        var tree = new RankTree(_nodes, incident);
        foreach (var node in _nodes) if (!tree.Contains(node)) tree.SettleComponent(node);
    }

    // Every border point has a single edge, so it can move out past all nodes without upsetting their ranks.
    private void PlaceBorders() {
        if (_nodes.All(node => node.Border == 0)) return;
        var first = int.MaxValue; var last = 0;
        foreach (var node in _nodes) if (node.Border == 0) { first = Math.Min(first, node.Rank); last = Math.Max(last, node.Rank); }
        var before = _nodes.Any(node => node.Border < 0) ? 1 : 0;
        foreach (var node in _nodes) node.Rank = node.Border < 0 ? 0 : (node.Border > 0 ? last + 1 : node.Rank) - first + before;
    }

    private void RankFromSources(List<AlignedRankEdge>[] incident) {
        var waiting = new int[_nodes.Count];
        foreach (var path in _paths) waiting[path.Edge.High.Index]++;
        var ready = new Queue<AlignedRankNode>();
        foreach (var node in _nodes) if (waiting[node.Index] == 0) ready.Enqueue(node);
        while (ready.Count > 0) {
            var node = ready.Dequeue();
            foreach (var edge in incident[node.Index]) {
                if (!ReferenceEquals(edge.Low, node)) continue;
                edge.High.Rank = Math.Max(edge.High.Rank, node.Rank + edge.MinimumSpan);
                if (--waiting[edge.High.Index] == 0) ready.Enqueue(edge.High);
            }
        }
    }

    private static int Slack(AlignedRankEdge edge) => edge.High.Rank - edge.Low.Rank - edge.MinimumSpan;

    /// <summary>A spanning tree of edges at their shortest length. Swapping an edge that wants to grow for the shortest one that
    /// can replace it shortens the total until no such edge is left.</summary>
    private sealed class RankTree {
        private readonly List<AlignedRankNode> _nodes;
        private readonly List<AlignedRankEdge>[] _incident;
        private readonly bool[] _member;
        private readonly HashSet<AlignedRankEdge> _tree = new();
        private readonly AlignedRankEdge?[] _parent;
        private readonly int[] _enter;
        private readonly int[] _leave;
        private readonly int[] _balance;

        internal RankTree(List<AlignedRankNode> nodes, List<AlignedRankEdge>[] incident) {
            _nodes = nodes; _incident = incident; _member = new bool[nodes.Count];
            _parent = new AlignedRankEdge?[nodes.Count]; _enter = new int[nodes.Count]; _leave = new int[nodes.Count]; _balance = new int[nodes.Count];
        }

        internal bool Contains(AlignedRankNode node) => _member[node.Index];

        internal void SettleComponent(AlignedRankNode root) {
            var component = new List<AlignedRankNode>();
            var edges = new List<AlignedRankEdge>();
            BuildTightTree(root, component, edges);
            var swaps = Math.Max(50, (int)(MaximumRankWork / (component.Count + edges.Count + 1)));
            for (var swap = 0; swap < swaps && ShortenOnce(root, component, edges); swap++) { }
            var first = int.MaxValue;
            foreach (var node in component) first = Math.Min(first, node.Rank);
            foreach (var node in component) node.Rank -= first;
        }

        private void BuildTightTree(AlignedRankNode root, List<AlignedRankNode> component, List<AlignedRankEdge> edges) {
            _member[root.Index] = true; component.Add(root);
            for (var next = 0; ;) {
                for (; next < component.Count; next++) {
                    foreach (var edge in _incident[component[next].Index]) {
                        if (Slack(edge) != 0) continue;
                        var other = Other(edge, component[next]);
                        if (_member[other.Index]) continue;
                        _member[other.Index] = true; component.Add(other); _tree.Add(edge);
                    }
                }
                AlignedRankEdge? closest = null;
                foreach (var node in component) foreach (var edge in _incident[node.Index])
                    if (!_member[Other(edge, node).Index] && (closest == null || Slack(edge) < Slack(closest))) closest = edge;
                if (closest == null) break;
                var shift = _member[closest.Low.Index] ? Slack(closest) : -Slack(closest);
                foreach (var node in component) node.Rank += shift;
                next = 0;
            }
            foreach (var node in component) foreach (var edge in _incident[node.Index]) if (ReferenceEquals(edge.Low, node)) edges.Add(edge);
        }

        private bool ShortenOnce(AlignedRankNode root, List<AlignedRankNode> component, List<AlignedRankEdge> edges) {
            Traverse(root, component, edges);
            // The edges leaving a subtree minus those entering it tell which way that subtree wants to move.
            AlignedRankNode? moving = null; var gain = 0;
            foreach (var node in component) {
                if (_parent[node.Index] is not { } edge) continue;
                var value = ReferenceEquals(edge.Low, node) ? _balance[node.Index] : -_balance[node.Index];
                if (value < gain) { gain = value; moving = node; }
            }
            if (moving == null) return false;
            var leaving = _parent[moving.Index]!;
            var lowInside = ReferenceEquals(leaving.Low, moving);
            AlignedRankEdge? entering = null;
            foreach (var edge in edges) {
                if (Inside(moving, edge.Low) == lowInside || Inside(moving, edge.High) != lowInside) continue;
                if (entering == null || Slack(edge) < Slack(entering)) entering = edge;
            }
            if (entering == null) return false;
            var shift = lowInside ? -Slack(entering) : Slack(entering);
            foreach (var node in component) if (Inside(moving, node)) node.Rank += shift;
            _tree.Remove(leaving); _tree.Add(entering);
            return true;
        }

        private bool Inside(AlignedRankNode subtree, AlignedRankNode node) =>
            _enter[node.Index] >= _enter[subtree.Index] && _enter[node.Index] <= _leave[subtree.Index];

        private void Traverse(AlignedRankNode root, List<AlignedRankNode> component, List<AlignedRankEdge> edges) {
            foreach (var node in component) _balance[node.Index] = 0;
            foreach (var edge in edges) { _balance[edge.Low.Index]++; _balance[edge.High.Index]--; }
            var order = new List<AlignedRankNode>(component.Count);
            var stack = new Stack<AlignedRankNode>();
            stack.Push(root); _parent[root.Index] = null;
            while (stack.Count > 0) {
                var node = stack.Pop();
                _enter[node.Index] = _leave[node.Index] = order.Count; order.Add(node);
                foreach (var edge in _incident[node.Index]) {
                    if (ReferenceEquals(edge, _parent[node.Index]) || !_tree.Contains(edge)) continue;
                    var child = Other(edge, node);
                    _parent[child.Index] = edge; stack.Push(child);
                }
            }
            for (var i = order.Count - 1; i > 0; i--) {
                var node = order[i]; var parent = Other(_parent[node.Index]!, node);
                _leave[parent.Index] = Math.Max(_leave[parent.Index], _leave[node.Index]);
                _balance[parent.Index] += _balance[node.Index];
            }
        }

        private static AlignedRankNode Other(AlignedRankEdge edge, AlignedRankNode node) => ReferenceEquals(edge.Low, node) ? edge.High : edge.Low;
    }
}
