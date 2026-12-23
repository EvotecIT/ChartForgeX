using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;

namespace ChartForgeX.Topology;

internal static partial class TopologyLayoutEngine {
    // Length of the line between a note and what it describes, and the space between two notes on one side.
    internal const double NoteReach = 36;
    private const double NoteGap = 16;

    /// <summary>
    /// Reserves the place of the notes in one region. Where ranks run down the page a note stands in its item's rank, at the
    /// item's side; where they run across, that side is the flow itself, so the note takes a place in the next or previous rank.
    /// </summary>
    private sealed class AlignedNotes {
        private readonly List<(TopologyAnnotation Note, AlignedRankNode Target, AlignedRankNode? Place, AlignedRankEdge? Leader)> _notes = new();

        internal AlignedNotes(TopologyChart chart, AlignedRankGraph graph, IReadOnlyDictionary<string, AlignedRankNode> placed, bool horizontal, bool reversed) {
            foreach (var note in chart.Annotations) {
                if (note.TargetId == null || note.MeasuredSize is not { } size) continue;
                if (!placed.TryGetValue("node:" + note.TargetId, out var target) && !placed.TryGetValue("group:" + note.TargetId, out target)) continue;
                if (horizontal) {
                    var place = graph.AddNode(size.Y, size.X, Math.Max(0, size.Y / 2 - 6));
                    var follows = note.Side == TopologyAnnotationSide.Right != reversed;
                    _notes.Add((note, target, place, follows ? graph.AddEdge(target, place, 1) : graph.AddEdge(place, target, 1)));
                } else _notes.Add((note, target, null, null));
            }
            foreach (var side in _notes.Where(item => item.Place == null).GroupBy(item => (item.Target, item.Note.Side))) {
                var width = NoteReach + side.Max(item => item.Note.MeasuredSize!.Value.X);
                if (side.Key.Side == TopologyAnnotationSide.Left) side.Key.Target.BesideBefore = width; else side.Key.Target.BesideAfter = width;
                side.Key.Target.MainExtent = Math.Max(side.Key.Target.MainExtent, StackHeight(side.Select(item => item.Note)));
            }
        }

        /// <summary>Hands the placed notes to the region, with a line from the middle of the described side to each.</summary>
        internal void Place(string? region, AlignedRegionRoutes routes, Func<ChartPoint, ChartPoint> at) {
            foreach (var (note, _, place, leader) in _notes) {
                if (place == null) continue;
                var center = at(new ChartPoint(place.Cross, place.Main)); var size = note.MeasuredSize!.Value;
                var points = leader!.Points.Select(at);
                routes.AddNote(region, note, new ChartPoint(center.X - size.X / 2, center.Y - size.Y / 2), ReferenceEquals(leader.Source, place) ? points.Reverse() : points);
            }
            foreach (var side in _notes.Where(item => item.Place == null).GroupBy(item => (item.Target, item.Note.Side))) {
                var target = side.Key.Target; var center = at(new ChartPoint(target.Cross, target.Main));
                var left = side.Key.Side == TopologyAnnotationSide.Left; var sign = left ? -1 : 1;
                var edge = center.X + sign * target.CrossSize / 2;
                // Notes stand clear of an edge that loops at this side.
                var near = center.X + sign * ((left ? target.CrossBefore - target.BesideBefore : target.CrossAfter - target.BesideAfter) + NoteReach);
                // The line leaves above such an edge, not through it.
                var start = !left && target.CrossAfter - target.BesideAfter > target.CrossSize / 2 + .01 ? center.Y - target.MainSize * .36 : center.Y;
                var y = center.Y - StackHeight(side.Select(item => item.Note)) / 2;
                foreach (var (note, _, _, _) in side) {
                    var size = note.MeasuredSize!.Value; var points = new List<ChartPoint>(); var middle = y + size.Y / 2;
                    AlignedRankGraph.AddPoint(points, edge, start);
                    if (start < y || start > y + size.Y) {
                        AlignedRankGraph.AddPoint(points, near - sign * NoteReach / 2, start);
                        AlignedRankGraph.AddPoint(points, near - sign * NoteReach / 2, middle);
                        AlignedRankGraph.AddPoint(points, near, middle);
                    } else AlignedRankGraph.AddPoint(points, near, start);
                    routes.AddNote(region, note, new ChartPoint(left ? near - size.X : near, y), points);
                    y += size.Y + NoteGap;
                }
            }
        }

        private static double StackHeight(IEnumerable<TopologyAnnotation> notes) => notes.Sum(note => note.MeasuredSize!.Value.Y + NoteGap) - NoteGap;
    }
}
