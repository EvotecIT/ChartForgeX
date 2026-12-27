using System;
using System.Runtime.CompilerServices;
using ChartForgeX.Primitives;

namespace ChartForgeX.Topology;

internal static partial class TopologyDenseRoutePlanner {
    /// <summary>
    /// How far, in cost, a state may lie above the cheapest route and still be searched. It is far larger than the
    /// rounding of a summed route cost, so every state that ties with the cheapest route is always kept.
    /// </summary>
    private const double CostTolerance = 1e-3;

    /// <summary>
    /// Measures backwards from the route ends what a route still costs at least from each grid point.
    /// </summary>
    /// <remarks>
    /// The forward search has to expand states in one exact order, because that order decides between routes of equal cost,
    /// and in a crowded grid it would visit most of the grid before it reaches an end. This pass only needs costs, so it
    /// takes states from coarse cost buckets in any order and corrects a cost when a cheaper one turns up. It also keeps
    /// only the axis of arrival instead of the direction. Ignoring that a move cannot reverse can only make a cost too
    /// low; the forward search notices that and asks for a higher limit, and the pass continues where it stopped.
    /// </remarks>
    private sealed class RemainingCosts {
        // MethodImplOptions.AggressiveOptimization, which net472 and netstandard2.0 do not name. The first chart of a process
        // spends most of its time in this loop, so it should not start with unoptimized code. Runtimes without it ignore it.
        private const MethodImplOptions OptimizeAtOnce = (MethodImplOptions)512;

        private readonly Grid _grid;
        private readonly RemainingNode[] _nodes;
        private readonly CostBuckets _buckets;
        private readonly int _search;
        private readonly double _sharedRunCost;
        private readonly SearchOrigin[] _origins;

        public RemainingCosts(Grid grid, int search, SearchOrigin[] origins, double sharedRunCost) {
            _grid = grid;
            _nodes = grid.Buffers.Remaining;
            _buckets = grid.Buffers.Buckets;
            _search = search;
            _origins = origins;
            _sharedRunCost = sharedRunCost;
            _buckets.Reset(Math.Max(8, (grid.Xs[grid.Width - 1] - grid.Xs[0] + grid.Ys[grid.Height - 1] - grid.Ys[0]) / 512));
        }

        /// <summary>The cost of the cheapest route found so far; infinity when no start can reach an end.</summary>
        public double Cheapest { get; private set; } = double.PositiveInfinity;

        /// <summary>Adds a route end that is entered in the given direction; <paramref name="cost"/> is what ending there costs.</summary>
        public void AddEnd(int cell, int inward, double cost) => Offer(cell, inward >> 1, cost);

        /// <summary>
        /// Settles every state that a route of at most the given cost can pass, and of at most the cheapest cost in any
        /// case. The cost stored for any other state is missing or puts every route through it above the limit.
        /// </summary>
        [MethodImpl(OptimizeAtOnce)]
        public void Settle(double limit) {
            var grid = _grid;
            var nodes = _nodes;
            var width = grid.Width;
            var height = grid.Height;
            var usedRight = grid.UsedRight;
            var usedDown = grid.UsedDown;
            var gapX = grid.GapX;
            var gapY = grid.GapY;
            while (_buckets.TryTake(Math.Max(limit, Cheapest + CostTolerance), out var state)) {
                ref var node = ref nodes[state];
                if (!node.Open) continue;
                node.Open = false;
                var cost = node.Cost;
                if (node.IsOrigin) UpdateCheapest(state, cost);

                // The same step costs as the forward search, seen from the point a move arrives at.
                var cell = state >> 1;
                var row = cell / width;
                var column = cell - row * width;
                if ((state & 1) == 0) {
                    var arrival = cost + Math.Min(MaximumSharedRoutes, Math.Max(row > 0 ? usedDown[cell - width] : 0, usedDown[cell])) * CrossingCost;
                    if (column > 0) StepRight(cell - 1, cell - 1, gapX[column - 1], arrival);
                    if (column + 1 < width) StepRight(cell + 1, cell, gapX[column], arrival);
                } else {
                    var arrival = cost + Math.Min(MaximumSharedRoutes, Math.Max(column > 0 ? usedRight[cell - 1] : 0, usedRight[cell])) * CrossingCost;
                    if (row > 0) StepDown(cell - width, cell - width, gapY[row - 1], arrival);
                    if (row + 1 < height) StepDown(cell + width, cell, gapY[row], arrival);
                }
            }
        }

        /// <summary>Offers the cost of a move along a horizontal grid segment, in either direction, to the point it starts from.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void StepRight(int from, int segment, double length, double arrival) {
            var flags = _grid.Flags[segment];
            // Every segment that touches a blocked point is closed itself, so the point the move starts from needs no check.
            if ((flags & Grid.NoRightFlag) != 0) return;
            var total = arrival + StepCost(length, _grid.UsedRight[segment], (flags & Grid.BorderRightFlag) != 0, _grid.CrossRight[segment]);
            Offer(from, 0, total);
        }

        /// <summary>Offers the cost of a move along a vertical grid segment, in either direction, to the point it starts from.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void StepDown(int from, int segment, double length, double arrival) {
            var flags = _grid.Flags[segment];
            if ((flags & Grid.NoDownFlag) != 0) return;
            var total = arrival + StepCost(length, _grid.UsedDown[segment], (flags & Grid.BorderDownFlag) != 0, _grid.CrossDown[segment]);
            Offer(from, 1, total);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private double StepCost(double length, int shared, bool border, int crossed) =>
            length * (1 + _sharedRunCost * Math.Min(MaximumSharedRoutes, shared) + (border ? BorderRunCost : 0)) + Math.Min(MaximumSharedRoutes, crossed) * CrossingCost;

        // A point reached along the other axis has to bend first. Both costs of a point are always offered together, so
        // when the straight one is no improvement the one with the bend is none either.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void Offer(int cell, int axis, double cost) {
            var state = cell * 2 + axis;
            ref var straight = ref _nodes[state];
            ref var bent = ref _nodes[state ^ 1];
            if (straight.Stamp != _search) Prepare(cell);
            else if (cost >= straight.Cost) return;
            straight.Cost = cost;
            straight.Open = true;
            _buckets.Add(state, cost + straight.LeastBefore);
            cost += BendPenalty;
            if (cost >= bent.Cost) return;
            bent.Cost = cost;
            bent.Open = true;
            _buckets.Add(state ^ 1, cost + bent.LeastBefore);
        }

        [MethodImpl(OptimizeAtOnce)]
        private void Prepare(int cell) {
            var width = _grid.Width;
            var row = cell / width;
            var x = _grid.Xs[cell - row * width];
            var y = _grid.Ys[row];
            var node = new RemainingNode { Cost = double.PositiveInfinity, LeastBefore = double.PositiveInfinity, Stamp = _search };
            var other = node;
            foreach (var origin in _origins) {
                var least = origin.LeastCostTo(x, y, out var bendsAlong, out var bendsAcross);
                ref var along = ref (origin.Direction < 2 ? ref node : ref other);
                ref var across = ref (origin.Direction < 2 ? ref other : ref node);
                along.LeastBefore = Math.Min(along.LeastBefore, least + bendsAlong * BendPenalty);
                across.LeastBefore = Math.Min(across.LeastBefore, least + bendsAcross * BendPenalty);
                along.IsOrigin |= origin.Cell == cell;
            }

            _nodes[cell * 2] = node;
            _nodes[cell * 2 + 1] = other;
        }

        private void UpdateCheapest(int state, double cost) {
            foreach (var origin in _origins) if (origin.Cell * 2 + (origin.Direction >> 1) == state) Cheapest = Math.Min(Cheapest, origin.Cost + cost);
        }
    }

    /// <summary>Where a route can start, and the least it costs to get from there to a point: length and unavoidable bends.</summary>
    private readonly struct SearchOrigin {
        private readonly double _x;
        private readonly double _y;

        public SearchOrigin(int cell, ChartPoint stub, int direction, double cost) {
            Cell = cell;
            Direction = direction;
            Cost = cost;
            _x = stub.X;
            _y = stub.Y;
        }

        public int Cell { get; }
        public int Direction { get; }
        /// <summary>What a route costs before it leaves the start point.</summary>
        public double Cost { get; }

        /// <summary>
        /// The cost of the distance to a point, and the bends a route needs to arrive there along the axis it started on
        /// and across it.
        /// </summary>
        public double LeastCostTo(double x, double y, out int bendsAlong, out int bendsAcross) {
            var dx = x - _x;
            var dy = y - _y;
            var ahead = Direction switch { 0 => dx, 1 => -dx, 2 => dy, _ => -dy };
            bendsAlong = ahead >= 0 && (Direction < 2 ? dy : dx) == 0 ? 0 : 2;
            bendsAcross = ahead >= 0 ? 1 : 3;
            return Cost + Math.Abs(dx) + Math.Abs(dy);
        }
    }

    /// <summary>The least cost from a grid point, reached along one axis, to a route end.</summary>
    internal struct RemainingNode {
        public double Cost;
        /// <summary>The least any route costs before it reaches this point.</summary>
        public double LeastBefore;
        public int Stamp;
        /// <summary>The cost changed since the state was last taken from its bucket.</summary>
        public bool Open;
        public bool IsOrigin;
    }

    /// <summary>States grouped by coarse cost. States of one bucket come out in any order.</summary>
    internal sealed class CostBuckets {
        private const int MaximumBuckets = 65_536;
        private int[] _heads = new int[256];
        private int[] _states = new int[1024];
        private int[] _next = new int[1024];
        private int _entries;
        private int _free;
        private int _used;
        private int _current;
        private double _size = 1;

        public void Reset(double size) {
            for (var i = 0; i < _heads.Length; i++) _heads[i] = -1;
            _entries = 0;
            _free = -1;
            _used = 0;
            _current = 0;
            _size = size;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(int state, double cost) {
            // Everything past the last bucket shares it; a cost already passed goes into the bucket being emptied.
            var position = cost / _size;
            var bucket = position < MaximumBuckets - 1 ? Math.Max(_current, (int)position) : MaximumBuckets - 1;
            if (bucket >= _heads.Length) {
                var size = _heads.Length;
                while (size <= bucket) size *= 2;
                var old = _heads.Length;
                Array.Resize(ref _heads, size);
                for (var i = old; i < size; i++) _heads[i] = -1;
            }

            if (bucket >= _used) _used = bucket + 1;
            int entry;
            if (_free >= 0) {
                entry = _free;
                _free = _next[entry];
            } else {
                if (_entries == _states.Length) {
                    Array.Resize(ref _states, _entries * 2);
                    Array.Resize(ref _next, _entries * 2);
                }

                entry = _entries++;
            }

            _states[entry] = state;
            _next[entry] = _heads[bucket];
            _heads[bucket] = entry;
        }

        /// <summary>Takes a state of the lowest bucket, or returns false when only costs above the limit are left.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryTake(double limit, out int state) {
            state = 0;
            while (_current < _used && _heads[_current] < 0) _current++;
            if (_current >= _used || _current * _size > limit) return false;
            var entry = _heads[_current];
            _heads[_current] = _next[entry];
            _next[entry] = _free;
            _free = entry;
            state = _states[entry];
            return true;
        }
    }
}
