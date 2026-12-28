using ChartForgeX.Themes;

public static partial class V2Examples {
    /// <summary>Shows broken, transposed and inverted axes on the line and bar family pages at full and compact widths.</summary>
    private static void WriteAxisBreaks(string output, ICollection<ProofArtifact> artifacts) {
        var recipe = ExampleRecipes.Named("axis-break");
        foreach (var option in AxisBreakRecipe.Options)
            foreach (var mode in new[] { ThemeMode.Light, ThemeMode.Dark })
                foreach (var compact in new[] { false, true }) {
                    var variant = (compact ? "compact-" : "") + option;
                    var (family, kind, title, subtitle) = option switch {
                        "axis-break" => ("bar", "Bar", "Requests with a broken value axis", "The axis skips 120 to 1,100"),
                        "axis-transposed" => ("bar", "HorizontalBar", "The same requests, transposed", "Categories and the break move with their axes"),
                        "axis-break-time" => ("line", "Line", "Inlet temperature around a shutdown", "The axis skips 10 March to 7 June"),
                        _ => ("line", "Line", "Weekly service ranking", "Rank 1 at the top of an inverted axis")
                    };
                    var id = "family-" + family + "-" + variant + "-" + mode.ToString().ToLowerInvariant();
                    WriteModel(output, artifacts, recipe.Create(variant, mode), id, family, title, variant, subtitle, mode,
                        compact ? 360 : 800, compact ? 360 : 440, !compact, recipe, new[] { kind }, compact);
                }
    }
}
