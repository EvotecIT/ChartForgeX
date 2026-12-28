using System;
using System.IO;

namespace ChartForgeX.Interactivity.Html;

internal static class HtmlGraphExplorerAssets {
    // The readable sources and their order are listed in Build/CompactAssets/bundles.json.
    private static readonly Lazy<string> StyleResource = new Lazy<string>(() => ReadResource("graph-explorer.css"));
    private static readonly Lazy<string> RuntimeStyleResource = new Lazy<string>(() => ReadResource("graph-explorer.runtime.css"));
    private static readonly Lazy<string> ScriptResource = new Lazy<string>(() => ReadResource("graph-explorer.js"));
    // Pure physics functions and the worker's message loop: the file a page with asset files loads as its physics worker.
    private static readonly Lazy<string> PhysicsWorkerResource = new Lazy<string>(() => ReadResource("graph-physics-worker.js"));

    internal static string Style => StaticStyle + RuntimeStyleResource.Value;

    /// <summary>Gets the stylesheet for inline output, without the fonts the host supplies. The explorer sets all of its text in Archivo.</summary>
    internal static string StyleFor(System.Collections.Generic.IReadOnlyDictionary<string, string>? hostFontHashes) =>
        ChartForgeX.Typography.ChartFontAssets.StyleSheetForPage(hostFontHashes, monospace: false) + "\n" + StyleResource.Value + RuntimeStyleResource.Value;

    // Script-free SVG and PNG exports never contain runtime-created elements such as hover tooltips.
    internal static string StaticStyle => ChartForgeX.Typography.ChartFontAssets.StyleSheet + "\n" + StyleResource.Value;

    internal static string Script => ScriptResource.Value;

    internal static string PhysicsWorkerScript => PhysicsWorkerResource.Value;

    private static string ReadResource(string name) {
        var resourceName = "ChartForgeX.Interactivity.Html.Assets.compact." + name;
        var assembly = typeof(HtmlGraphExplorerAssets).Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream == null) throw new InvalidOperationException("Embedded graph explorer asset was not found: " + resourceName);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
