using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Topology;

namespace ChartForgeX.VisualArtifacts;

internal static partial class VisualArtifactInterchangeJson {
    private static void NotePlacement(VisualArtifactInterchangeJsonWriter writer, TopologyNotePlacement? placement) {
        if (placement == null) return;
        writer.Property("topologyPlacement");
        writer.StartObject();
        writer.Property("origin");
        Point(writer, Exported(placement.Origin));
        writer.Property("leader");
        writer.StartArray();
        foreach (var point in placement.Leader) Point(writer, Exported(point));
        writer.EndArray();
        writer.EndObject();
    }

    private static TopologyNotePlacement? ReadNotePlacement(Dictionary<string, GeoJsonValue> annotation) {
        if (OptionalObject(annotation, "topologyPlacement") is not { } item) return null;
        if (OptionalObject(item, "origin") is not { } origin) throw new System.ArgumentException("A note placement requires its origin.");
        return new TopologyNotePlacement(Imported(ReadPoint(origin)),
            OptionalArray(item, "leader").Select(point => Imported(ReadPoint(point.AsObject("note leader point")))));
    }

    private static VisualArtifactInterchangePoint Exported(ChartPoint point) => new() { X = point.X, Y = point.Y };
    private static ChartPoint Imported(VisualArtifactInterchangePoint point) => new(point.X, point.Y);
}
