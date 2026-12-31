using System.Collections.Generic;
using System.Globalization;

namespace ChartForgeX.Rendering;

internal sealed partial class ChartStackLayout {
    /// <summary>Writes the same compiled contribution facts for every stack renderer.</summary>
    internal static void AddMetadata(IDictionary<string, string> metadata, ChartStackPoint stack) {
        metadata["data-cfx-base"] = Number(stack.Base);
        if (!stack.IsStacked) return;
        metadata["data-cfx-rendered-y"] = Number(stack.Value);
        metadata["data-cfx-stack-end"] = Number(stack.End);
        metadata["data-cfx-stack-total"] = Number(stack.Total);
        metadata["data-cfx-stack-source-total"] = Number(stack.SourceTotal);
        metadata["data-cfx-stack-group"] = stack.Group ?? string.Empty;
        AddPosition(metadata, stack.Position);
        if (stack.NormalizedTo.HasValue) metadata["data-cfx-normalized-to"] = Number(stack.NormalizedTo.Value);
    }

    /// <summary>Names a stack position whose raw X does not identify it, so a saved page groups the bars native layout grouped.</summary>
    internal static void AddPosition(IDictionary<string, string> metadata, int? position) {
        if (position.HasValue) metadata["data-cfx-stack-position"] = position.Value.ToString(CultureInfo.InvariantCulture);
    }

    private static string Number(double value) => value.ToString("G17", CultureInfo.InvariantCulture);
}
