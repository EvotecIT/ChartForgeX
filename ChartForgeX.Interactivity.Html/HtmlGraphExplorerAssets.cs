using System;
using System.IO;

namespace ChartForgeX.Interactivity.Html;

internal static class HtmlGraphExplorerAssets {
    private static readonly string[] StyleResourceNames = {
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.css",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.chrome.css",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.editor.css",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.print.css"
    };
    private static readonly string[] ScriptResourceNames = {
        "ChartForgeX.Interactivity.Html.Assets.adapter-lifetime.js",
        "ChartForgeX.Interactivity.Html.Assets.adapter-shared.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.00-core.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.00-lifetime.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.01-document.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.02-geometry.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.02-edge-labels.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.02-label-obstacles.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.03-canvas-nodes.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.03-canvas-details.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.03-canvas-clusters.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.03-canvas-edges.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.04-webgl-geometry.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.04-webgl-details.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.04-webgl-nodes.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.04-webgl-cache.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.04-webgl.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.05-viewport.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.06-theme.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.09-performance.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.09-edge-bundles.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.10-layout.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.10-layout-frames.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.10-cluster-selection.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.10-neighborhood-plan.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.10-neighborhood.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.11-state-sync.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.12-overview.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.13-hierarchy.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.14-state-history.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.15-edge-hit-index.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.15-hit-testing.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.17-physics-profile.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.18-structural-physics.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.19-physics-telemetry.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.20-physics.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.21-physics-worker.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.21-physics-runtime.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.21-physics-main.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.22-layout-progress.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.25-layout-metrics.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.25-layout-quality.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.26-box-selection.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.27-pointer-interactions.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.28-svg-export.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.29-export-styles.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.29-selection.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.29-print.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.31-physics-configurator.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.31-physics-settings.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.32-manipulation.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.36-host-commands.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.37-hover-tip.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.39-patch-validation.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.40-api.js",
        "ChartForgeX.Interactivity.Html.Assets.graph-explorer.30-bindings.js"
    };

    private static readonly Lazy<string> StyleResource = new Lazy<string>(() => ReadResources(StyleResourceNames));
    private static readonly Lazy<string> RuntimeStyleResource = new Lazy<string>(() => ReadResource("ChartForgeX.Interactivity.Html.Assets.graph-explorer.runtime.css"));
    // Pure physics functions and the worker's message loop: the file a page with asset files loads as its physics worker.
    private static readonly string[] PhysicsWorkerFragments = { "17-physics-profile", "18-structural-physics", "20-physics", "21-physics-worker" };
    private static readonly Lazy<string> ScriptResource = new Lazy<string>(() => ReadResources(ScriptResourceNames));
    private static readonly Lazy<string> PhysicsWorkerResource = new Lazy<string>(() => "(() => {\n"
        + ReadResources(Array.FindAll(ScriptResourceNames, name => Array.Exists(PhysicsWorkerFragments, fragment => name.EndsWith(".graph-explorer." + fragment + ".js", StringComparison.Ordinal))))
        + "  installGraphPhysicsWorker(self);\n})();\n");

    internal static string Style => StaticStyle + RuntimeStyleResource.Value;

    // Script-free SVG and PNG exports never contain runtime-created elements such as hover tooltips.
    internal static string StaticStyle => ChartForgeX.Typography.ChartFontAssets.StyleSheet + "\n" + StyleResource.Value;

    internal static string Script => ScriptResource.Value;

    internal static string PhysicsWorkerScript => PhysicsWorkerResource.Value;

    private static string ReadResources(string[] resourceNames) {
        var parts = new string[resourceNames.Length];
        for (var i = 0; i < resourceNames.Length; i++) parts[i] = ReadResource(resourceNames[i]).TrimEnd('\r', '\n');
        return string.Join("\n", parts) + "\n";
    }

    private static string ReadResource(string resourceName) {
        var assembly = typeof(HtmlGraphExplorerAssets).Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream == null) throw new InvalidOperationException("Embedded graph explorer asset was not found: " + resourceName);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
