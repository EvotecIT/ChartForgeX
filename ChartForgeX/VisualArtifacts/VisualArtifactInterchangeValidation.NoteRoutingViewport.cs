using System;
using System.Linq;
using ChartForgeX.Topology;

namespace ChartForgeX.VisualArtifacts;

internal static partial class VisualArtifactInterchangeValidation {
    private static void ValidateNotePlacement(VisualArtifactInterchangeAnnotation note, VisualArtifactInterchangeEnvelope envelope) {
        if (note.TopologyPlacement is not { } placement) return;
        if (envelope.Family != VisualArtifactInterchangeFamily.Topology || note.Kind != "TopologyNote" || note.TargetIds.Count != 1
            || placement.Leader.Count < 2 || placement.Leader.Count > MaximumWaypointsPerEdge)
            throw new ArgumentException("A placed note requires an attached native TopologyNote and a line of at least two points.");
        foreach (var point in placement.Leader.Concat(new[] { placement.Origin })) foreach (var coordinate in new[] { point.X, point.Y })
            if (double.IsNaN(coordinate) || double.IsInfinity(coordinate) || Math.Abs(coordinate) > TopologyPathGeometry.MaximumCoordinate)
                throw new ArgumentException("Placed notes require finite bounded coordinates.");
    }

    private static void ValidateNoteRoutingViewport(VisualArtifactInterchangeAnnotation note, VisualArtifactInterchangeEnvelope envelope) {
        if (note.TopologyRoutingViewport is not {} value) return;
        if (envelope.Family != VisualArtifactInterchangeFamily.Topology || note.Kind != "TopologyNote" || note.TargetIds.Count != 1
            || note.TopologyDefaultUnits == null || note.TopologyDefaultUnits == 1)
            throw new ArgumentException("A captured note routing viewport requires an attached nonunit native TopologyNote.");
        foreach (var coordinate in new[] { value.X, value.Y, value.Width, value.Height, value.Right, value.Bottom })
            if (double.IsNaN(coordinate) || double.IsInfinity(coordinate) || Math.Abs(coordinate) > TopologyPathGeometry.MaximumCoordinate)
                throw new ArgumentException("Captured note routing viewports require finite bounded coordinates and extents.");
        if (value.Width < 0 || value.Height < 0) throw new ArgumentException("Captured note routing viewports require nonnegative extents; zero retains a legacy constant clamp domain.");
    }
}
