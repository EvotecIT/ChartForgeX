using System;
using System.Collections.Generic;
using ChartForgeX.Core;
using ChartForgeX.Effects;
using ChartForgeX.Primitives;
using ChartForgeX.VisualArtifacts;

namespace ChartForgeX.Themes;

public sealed partial class VisualTheme {
    private static VisualThemeEffects ReadEffects(Dictionary<string, GeoJsonValue> root, string mode) {
        var path = mode + ".effects";
        if (!Object(root, mode, "theme").TryGetValue("effects", out var value) || value.IsNull) return VisualThemeEffects.None;
        var source = value.AsObject(path);
        return new VisualThemeEffects(
            Slot("cardElevation", ReadElevation), Slot("tileElevation", ReadElevation),
            Slot("glow", (item, at) => new VisualGlow(Number(item, "radius", at), Number(item, "opacity", at), EffectColor(item, at))),
            Slot("textHalo", (item, at) => new VisualTextHalo(Number(item, "width", at), Number(item, "opacity", at), EffectColor(item, at))),
            Slot("glass", (item, at) => new VisualGlass(Number(item, "sigma", at), Number(item, "tintOpacity", at), EffectColor(item, at), Number(item, "edgeOpacity", at))),
            Slot("grain", (item, at) => new VisualGrain(Number(item, "opacity", at), Whole(item, "seed", at))),
            Slot("vignette", (item, at) => new VisualVignette(Number(item, "opacity", at), Number(item, "start", at), EffectColor(item, at))));

        T? Slot<T>(string name, Func<Dictionary<string, GeoJsonValue>, string, T> read) where T : class =>
            source.TryGetValue(name, out var item) && !item.IsNull ? read(item.AsObject(path + "." + name), path + "." + name) : null;
    }

    private static VisualDropShadow ReadElevation(Dictionary<string, GeoJsonValue> source, string path) =>
        new(EffectColor(source, path) ?? ChartColor.Black, Whole(source, "offsetX", path), Whole(source, "offsetY", path),
            Number(source, "sigma", path), spread: Whole(source, "spread", path), opacity: Number(source, "opacity", path),
            orderedDither: !source.TryGetValue("orderedDither", out var dither) || dither.AsBoolean(path + ".orderedDither"));

    private static ChartColor? EffectColor(Dictionary<string, GeoJsonValue> source, string path) =>
        source.TryGetValue("color", out var color) && !color.IsNull ? Hex(color.AsString(path + ".color"), path + ".color") : null;

    private static int Whole(Dictionary<string, GeoJsonValue> source, string name, string path) {
        var value = OptionalNumber(source, name, path, 0);
        if (value != Math.Floor(value) || value < int.MinValue || value > int.MaxValue)
            throw new ArgumentException("Theme requires a whole number for '" + path + "." + name + "'.");
        return (int)value;
    }

    // Written only when a slot is set, so documents without effects stay as they were.
    private static void WriteEffects(VisualArtifactInterchangeJsonWriter writer, VisualThemeEffects effects) {
        if (effects.IsEmpty) return;
        writer.Property("effects"); writer.StartObject();
        WriteElevation(writer, "cardElevation", effects.CardElevation);
        WriteElevation(writer, "tileElevation", effects.TileElevation);
        if (effects.Glow is { } glow) WriteSlot("glow", glow.Color, ("radius", glow.Radius), ("opacity", glow.Opacity));
        if (effects.TextHalo is { } halo) WriteSlot("textHalo", halo.Color, ("width", halo.Width), ("opacity", halo.Opacity));
        if (effects.Glass is { } glass) WriteSlot("glass", glass.Tint, ("sigma", glass.Sigma), ("tintOpacity", glass.TintOpacity), ("edgeOpacity", glass.EdgeOpacity));
        if (effects.Grain is { } grain) WriteSlot("grain", null, ("opacity", grain.Opacity), ("seed", grain.Seed));
        if (effects.Vignette is { } vignette) WriteSlot("vignette", vignette.Color, ("opacity", vignette.Opacity), ("start", vignette.Start));
        writer.EndObject();

        void WriteSlot(string name, ChartColor? color, params (string Name, double Value)[] numbers) {
            writer.Property(name); writer.StartObject();
            foreach (var number in numbers) WriteNumber(writer, number.Name, number.Value);
            if (color.HasValue) WriteColor(writer, "color", color);
            writer.EndObject();
        }
    }

    private static void WriteElevation(VisualArtifactInterchangeJsonWriter writer, string name, VisualDropShadow? shadow) {
        if (shadow == null) return;
        writer.Property(name); writer.StartObject();
        WriteColor(writer, "color", shadow.Color);
        WriteNumber(writer, "offsetX", shadow.OffsetX); WriteNumber(writer, "offsetY", shadow.OffsetY);
        WriteNumber(writer, "sigma", shadow.SigmaX); WriteNumber(writer, "spread", shadow.Spread);
        WriteNumber(writer, "opacity", shadow.Opacity);
        writer.Property("orderedDither"); writer.Boolean(shadow.OrderedDither);
        writer.EndObject();
    }
}
