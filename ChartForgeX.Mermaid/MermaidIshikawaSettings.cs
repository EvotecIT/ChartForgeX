using System;

namespace ChartForgeX.Mermaid;

/// <summary>Projects the pinned Ishikawa family's supported configuration into existing native roles.</summary>
internal sealed class MermaidIshikawaSettings {
    internal double? Padding { get; private set; }
    internal bool? UseMaxWidth { get; private set; }
    internal static bool IsScalarPath(string path) => path == "ishikawa.diagramPadding" || path == "ishikawa.useMaxWidth";
    internal bool Handles(string path) => IsScalarPath(path) || path.StartsWith("ishikawa.diagramPadding.", StringComparison.Ordinal)
        || path.StartsWith("ishikawa.useMaxWidth.", StringComparison.Ordinal);
    internal static MermaidIshikawaSettings Read(MermaidSourceConfiguration source, Action<MermaidConfigurationSetting, string> error) {
        var result = new MermaidIshikawaSettings(); var padding = source.Last("ishikawa.diagramPadding");
        if (padding != null) {
            if (padding.TryGetNumber(out var value) && value >= 0) result.Padding = value;
            else error(padding, "Mermaid configuration 'ishikawa.diagramPadding' must be finite and non-negative.");
        }
        var maximum = source.Last("ishikawa.useMaxWidth");
        if (maximum != null) {
            if (!maximum.IsString && bool.TryParse(maximum.Value, out var value)) result.UseMaxWidth = value;
            else error(maximum, "Mermaid configuration 'ishikawa.useMaxWidth' must be a boolean.");
        }
        return result;
    }
}
