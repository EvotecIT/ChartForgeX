using System;
using System.Collections.Generic;
using ChartForgeX.Core;
using ChartForgeX.Topology;

namespace ChartForgeX.VisualArtifacts;

internal static partial class VisualArtifactInterchangeJson {
    private static void GroupHeaderBand(VisualArtifactInterchangeJsonWriter writer, TopologyGroupHeaderBand? band) {
        if (band == null) return;
        writer.Property("headerBand");
        writer.StartObject();
        Number(writer, "thickness", band.Thickness);
        Boolean(writer, "onLeft", band.OnLeft);
        OptionalString(writer, "fill", PathColor(band.Fill));
        Boolean(writer, "drawDivider", band.DrawDivider);
        if (band.WrapLabel) Boolean(writer, "wrapLabel", true);
        Number(writer, "labelPadding", band.LabelPadding);
        writer.EndObject();
    }

    private static TopologyGroupHeaderBand? ReadGroupHeaderBand(Dictionary<string, GeoJsonValue> item) {
        var band = OptionalObject(item, "headerBand");
        if (band == null) return null;
        var fill = ReadPathColor(band, "fill") ?? throw new FormatException("A topology group header band requires a fill color.");
        return new TopologyGroupHeaderBand(RequiredNumber(band, "thickness"), OptionalBool(band, "onLeft") ?? false,
            fill, OptionalBool(band, "drawDivider") ?? true, OptionalBool(band, "wrapLabel") ?? false,
            OptionalNumber(band, "labelPadding") ?? 2);
    }
}
