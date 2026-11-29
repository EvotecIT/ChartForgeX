using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Interactivity;
using ChartForgeX.Topology;

namespace ChartForgeX.Interactivity.Html;

/// <summary>
/// Provides the interactive runtimes as shared asset files for bundles that reference them through
/// <see cref="HtmlAssetReferences"/> instead of inlining one copy per page.
/// </summary>
public static class HtmlInteractiveAssetFiles {
    private static readonly Lazy<HtmlAssetFile> ChartStyleFile = new(() => new HtmlAssetFile("cfx-interactive", "css", HtmlInteractiveAssets.Style));
    private static readonly Lazy<HtmlAssetFile> ChartFrameAlignmentStyleFile = new(() =>
        new HtmlAssetFile("cfx-frame-alignment", "css", HtmlInteractiveAssets.AlignmentStyle));
    private static readonly Lazy<HtmlAssetFile> ChartScriptFile = new(() => new HtmlAssetFile("cfx-interactive", "js", HtmlInteractiveAssets.Script));
    private static readonly Lazy<HtmlAssetFile[]> StandaloneChartScripts = new(() => new[] {
        ChartScriptFor(HtmlChartRuntime.Standalone, ChartInteractionFeatures.Tooltips),
        ChartScriptFor(HtmlChartRuntime.Standalone, ChartInteractionFeatures.Export)
    });
    private static readonly Lazy<IReadOnlyList<HtmlAssetFile>> FeatureScriptFiles = new(() => Array.ConvertAll(HtmlInteractiveAssets.FeatureBundles,
        bundle => new HtmlAssetFile("cfx-feature-" + bundle.Name, "js", HtmlInteractiveAssets.FeatureScript(bundle.Name))));
    private static readonly Lazy<HtmlAssetFile> NativeTextScriptFile = new(() => new HtmlAssetFile("cfx-native-text", "js", HtmlInteractiveAssets.NativeTextScript));
    private static readonly Lazy<HtmlAssetFile> GraphStyleFile = new(() => new HtmlAssetFile("cfx-graph-explorer", "css", HtmlGraphExplorerAssets.Style));
    private static readonly Lazy<HtmlAssetFile> DefaultTopologyScriptFile = new(() => CreateTopologyScript(null));
    private static readonly Lazy<HtmlAssetFile> GraphScriptFile = new(() => new HtmlAssetFile("cfx-graph-explorer", "js", HtmlGraphExplorerRenderer.WrappedInteractionScript()));
    private static readonly Lazy<HtmlAssetFile> GraphPhysicsWorkerFile = new(() => new HtmlAssetFile("cfx-graph-physics-worker", "js", HtmlGraphExplorerAssets.PhysicsWorkerScript));

    /// <summary>Gets the stylesheet used by interactive chart and dashboard pages.</summary>
    public static HtmlAssetFile ChartStyle => ChartStyleFile.Value;

    /// <summary>Gets the stylesheet for hosts that render asset-free chart sections with frame alignment.</summary>
    /// <remarks>Register after the chart stylesheet when the host can supply aligned sections, including on-demand drill-down.</remarks>
    public static HtmlAssetFile ChartFrameAlignmentStyle => ChartFrameAlignmentStyleFile.Value;

    /// <summary>Gets the runtime used by interactive chart and dashboard pages.</summary>
    public static HtmlAssetFile ChartScript => ChartScriptFile.Value;

    /// <summary>Gets the runtime matching an offline reader's declared features or the full host API contract.</summary>
    /// <param name="runtime">The runtime contract required by the page.</param>
    /// <param name="features">The union of interaction features declared by its charts.</param>
    /// <param name="adaptive">Whether any chart uses separately prepared adaptive drawings.</param>
    /// <returns>A content-addressed script file suitable for shared assets.</returns>
    public static HtmlAssetFile ChartScriptFor(HtmlChartRuntime runtime,
        ChartForgeX.Interactivity.ChartInteractionFeatures features, bool adaptive = false) => ChartScriptFor(runtime, features, adaptive, false);

    internal static HtmlAssetFile ChartScriptFor(HtmlChartRuntime runtime,
        ChartForgeX.Interactivity.ChartInteractionFeatures features, bool adaptive, bool drilldown) =>
        runtime == HtmlChartRuntime.Full ? ChartScript
            : new HtmlAssetFile("cfx-interactive", "js", HtmlInteractiveAssets.ScriptFor(runtime, features, adaptive, drilldown));

    internal static bool IsChartRuntime(HtmlAssetFile file) => ReferenceEquals(ChartScript, file) || StandaloneChartScripts.Value.Contains(file);

    internal static bool IsChartRuntimeSource(string source) {
        bool Matches(HtmlAssetFile file) => source == file.FileName || source.EndsWith("/" + file.FileName, StringComparison.Ordinal);
        return Matches(ChartScript) || StandaloneChartScripts.Value.Any(Matches);
    }

    internal static HtmlAssetFile? MatchChartScript(string content) {
        if (ChartScript.Content == content) return ChartScript;
        return ChartFeatureScripts.Concat(StandaloneChartScripts.Value).FirstOrDefault(file => file.Content == content);
    }

    /// <summary>Gets the optional chart feature bundles. Pages fetch the bundles they declare
    /// on first use or while the browser is idle; hosts that register <see cref="ChartScript"/> themselves can add these files beside it.</summary>
    public static IReadOnlyList<HtmlAssetFile> ChartFeatureScripts => FeatureScriptFiles.Value;

    /// <summary>Gets the shared binary font registration and captured-text export adapter without loading a chart runtime.</summary>
    public static HtmlAssetFile NativeTextScript => NativeTextScriptFile.Value;

    /// <summary>Gets the stylesheet used by graph explorer pages.</summary>
    public static HtmlAssetFile GraphExplorerStyle => GraphStyleFile.Value;

    /// <summary>Gets the runtime used by graph explorer pages.</summary>
    public static HtmlAssetFile GraphExplorerScript => GraphScriptFile.Value;

    /// <summary>Gets the graph explorer's same-origin physics worker file for policies with <c>worker-src 'self'</c>.</summary>
    public static HtmlAssetFile GraphExplorerPhysicsWorker => GraphPhysicsWorkerFile.Value;

    /// <summary>
    /// Gets the topology interaction runtime for the given render options. The runtime is specialised to the CSS class
    /// prefix, so each prefix produces its own file name.
    /// </summary>
    /// <param name="options">The topology render options used for the pages; null uses the defaults.</param>
    /// <returns>The topology runtime file.</returns>
    public static HtmlAssetFile TopologyScript(TopologyRenderOptions? options = null) {
        return options == null ? DefaultTopologyScriptFile.Value : CreateTopologyScript(options);
    }

    private static HtmlAssetFile CreateTopologyScript(TopologyRenderOptions? options) {
        var script = HtmlInteractiveTopologyRenderer.Script(HtmlInteractiveTopologyRenderer.Prepare(options));
        return new HtmlAssetFile("cfx-topology", "js", script);
    }

    /// <summary>Returns the files referenced by interactive chart and dashboard pages.</summary>
    public static IReadOnlyList<HtmlAssetFile> Charts() => new[] { ChartStyle, ChartScript }
        .Concat(ChartFeatureScripts).Append(ChartFrameAlignmentStyle).ToArray();

    /// <summary>Returns the shared files for an interactive chart page, including the reader selected by its X navigator.</summary>
    /// <param name="options">The same options used to render the page.</param>
    /// <returns>The stylesheet, matching runtime and feature bundles to write to the shared asset directory.</returns>
    public static IReadOnlyList<HtmlAssetFile> Charts(HtmlChartInteractionOptions options) {
        if (options == null) throw new ArgumentNullException(nameof(options));
        var files = ChartFilesFor(options.Runtime, options.ReaderFeatures, options.ResponsiveLayout == HtmlChartResponsiveLayout.Adaptive, options.Drilldown.Enabled,
            options.FrameAlignment != HtmlChartFrameAlignment.Center || options.Drilldown.Enabled);
        // With no chart to check, include assets for both supported and unsupported editing targets.
        return options.ScheduleEditing.Enabled
            ? files.Concat(new[] { ChartScript }).Concat(ChartFeatureScripts).Distinct().ToArray()
            : files;
    }

    /// <summary>Returns the shared files matching a page's declared runtime and chart features.</summary>
    /// <param name="runtime">The same runtime contract used to render the page.</param>
    /// <param name="features">The union of interaction features declared by its charts.</param>
    /// <param name="adaptive">Whether any chart uses separately prepared adaptive drawings.</param>
    /// <returns>The stylesheet, matching runtime and any feature bundles to write to the shared asset directory.</returns>
    /// <remarks>For readout-only features the list includes both offline readers. Pages may enable X navigation separately
    /// from their feature flags. Use <see cref="Charts(HtmlChartInteractionOptions)"/> to select assets for one page.</remarks>
    public static IReadOnlyList<HtmlAssetFile> Charts(HtmlChartRuntime runtime,
        ChartForgeX.Interactivity.ChartInteractionFeatures features, bool adaptive = false) => Charts(runtime, features, adaptive, false);

    /// <summary>Returns shared assets for pages that may open child charts.</summary>
    /// <param name="runtime">The same runtime contract used to render the page.</param>
    /// <param name="features">The union of interaction features declared by its charts.</param>
    /// <param name="adaptive">Whether the parent chart uses separately prepared adaptive drawings.</param>
    /// <param name="drilldown">Whether the page has category drill-down targets.</param>
    /// <returns>The stylesheet, matching runtimes and feature bundles to write to the shared asset directory.</returns>
    public static IReadOnlyList<HtmlAssetFile> Charts(HtmlChartRuntime runtime,
        ChartForgeX.Interactivity.ChartInteractionFeatures features, bool adaptive, bool drilldown) {
        if (runtime == HtmlChartRuntime.Standalone && !adaptive && !drilldown && HtmlInteractiveAssets.UsesCoreReader(features)) {
            return new[] { ChartStyle, ChartScriptFor(runtime, features),
                ChartScriptFor(runtime, features | ChartForgeX.Interactivity.ChartInteractionFeatures.Zoom) }
                .Concat(ChartFeatureScripts).Append(ChartFrameAlignmentStyle).ToArray();
        }
        return ChartFilesFor(runtime, features, adaptive, drilldown, includeAlignment: true);
    }

    private static IReadOnlyList<HtmlAssetFile> ChartFilesFor(HtmlChartRuntime runtime,
        ChartForgeX.Interactivity.ChartInteractionFeatures features, bool adaptive, bool drilldown, bool includeAlignment) {
        var files = new List<HtmlAssetFile> { ChartStyle, ChartScriptFor(runtime, features, adaptive, drilldown) };
        if (drilldown && runtime == HtmlChartRuntime.Standalone && !adaptive)
            files.Add(ChartScript); // A child can require the full runtime.
        if (HtmlInteractiveAssets.FeatureBundlesFor(runtime, features, adaptive, true, true, drilldown: drilldown) != HtmlChartFeatureBundles.None)
            files.AddRange(ChartFeatureScripts);
        if (includeAlignment) files.Add(ChartFrameAlignmentStyle);
        return files.ToArray();
    }

    /// <summary>Returns the shared assets for a chart and its full HTML options, including opt-in schedule editing.</summary>
    /// <param name="chart">The chart rendered by the page.</param>
    /// <param name="options">The options used to render the page.</param>
    /// <returns>The stylesheet, effective runtime and feature bundles.</returns>
    public static IReadOnlyList<HtmlAssetFile> Charts(Chart chart, HtmlChartInteractionOptions options) {
        if (chart == null) throw new ArgumentNullException(nameof(chart));
        if (options == null) throw new ArgumentNullException(nameof(options));
        return ChartFilesFor(HtmlInteractiveAssets.RuntimeFor(options, chart), options.ReaderFeatures,
            options.ResponsiveLayout == HtmlChartResponsiveLayout.Adaptive, options.Drilldown.Enabled,
            options.FrameAlignment != HtmlChartFrameAlignment.Center || options.Drilldown.Enabled);
    }

    /// <summary>Returns the files referenced by graph explorer pages.</summary>
    public static IReadOnlyList<HtmlAssetFile> GraphExplorer() => new[] { GraphExplorerStyle, GraphExplorerScript, GraphExplorerPhysicsWorker };

    /// <summary>
    /// Writes asset files into <paramref name="directory"/> (created when missing). Files that already exist with the
    /// same content are left untouched, so repeated report runs keep one copy per bundle. New content is written to a
    /// temporary file and moved into place, so readers never see a partially written runtime and concurrent runs that
    /// write the same content succeed.
    /// </summary>
    /// <param name="directory">The bundle's asset folder, matching <see cref="HtmlAssetReferences.BasePath"/>.</param>
    /// <param name="files">The files to write.</param>
    /// <returns>The full paths of the asset files, including the default fonts when publishing the OfficeIMO adapter.</returns>
    public static IReadOnlyList<string> WriteTo(string directory, IEnumerable<HtmlAssetFile> files) {
        if (string.IsNullOrWhiteSpace(directory)) throw new ArgumentException("Asset directory must not be empty.", nameof(directory));
        if (files == null) throw new ArgumentNullException(nameof(files));
        directory = Path.GetFullPath(directory);
        Directory.CreateDirectory(directory);
        var paths = new List<string>();
        var companions = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in files) {
            if (file == null) throw new ArgumentException("Asset files must not contain null entries.", nameof(files));
            foreach (var companion in file.CompanionFiles)
                if (companions.Add(companion.FileName)) Write(companion.FileName, companion.GetBytes());
            Write(file.FileName, file.GetBytes());
        }

        return paths;

        void Write(string name, byte[] bytes) {
            var path = Path.Combine(directory, name);
            if (!HasContent(path, bytes)) WriteAtomically(path, bytes);
            paths.Add(path);
        }
    }

    internal static void WriteStylesheet(HtmlMarkupWriter writer, HtmlAssetReferences assets, HtmlAssetFile file, bool graphExplorer = false) {
        writer.StartElement("link").Attribute("rel", "stylesheet").Attribute("href", assets.Href(file));
        if (graphExplorer) writer.Attribute("data-cfx-graph-assets", "true");
        WriteIntegrity(writer, assets, file);
        writer.EndVoidElement().Line();
    }

    internal static void WriteScript(HtmlMarkupWriter writer, HtmlAssetReferences assets, HtmlAssetFile file, string? nonce,
        HtmlChartFeatureBundles features = HtmlChartFeatureBundles.None, HtmlChartFeatureBundles deferred = HtmlChartFeatureBundles.None) {
        writer.StartElement("script").Attribute("src", assets.Href(file)).Attribute("nonce", nonce);
        WriteIntegrity(writer, assets, file);
        writer.Attribute("data-cfx-features", FeatureSourcesJson(assets, features, deferred));
        writer.EndStartElement().EndElement();
    }

    // The runtime fetches a named bundle lazily; integrity follows the page's asset policy.
    internal static string? FeatureSourcesJson(HtmlAssetReferences assets, HtmlChartFeatureBundles features, HtmlChartFeatureBundles deferred = HtmlChartFeatureBundles.None) {
        if ((features | deferred) == HtmlChartFeatureBundles.None) return null;
        var json = new System.Text.StringBuilder("{");
        for (var index = 0; index < HtmlInteractiveAssets.FeatureBundles.Length; index++) {
            var bundle = HtmlInteractiveAssets.FeatureBundles[index];
            if (((features | deferred) & bundle.Bundle) == 0) continue;
            var file = ChartFeatureScripts[index];
            if (json.Length > 1) json.Append(',');
            json.Append(HtmlJsonString.Encode(bundle.Name)).Append(":{\"src\":").Append(HtmlJsonString.Encode(assets.Href(file)));
            if (assets.IncludeIntegrity) json.Append(",\"integrity\":").Append(HtmlJsonString.Encode(file.Integrity));
            if ((features & bundle.Bundle) == 0) json.Append(",\"deferred\":true");
            json.Append('}');
        }
        return json.Append('}').ToString();
    }

    private static void WriteIntegrity(HtmlMarkupWriter writer, HtmlAssetReferences assets, HtmlAssetFile file) {
        if (!assets.IncludeIntegrity) return;
        writer.Attribute("integrity", file.Integrity).Attribute("crossorigin", "anonymous");
    }

    private static void WriteAtomically(string path, byte[] bytes) {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try {
            File.WriteAllBytes(temporary, bytes);
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        } catch (IOException) when (HasContent(path, bytes)) {
            // Another run wrote the same content first.
        } catch (UnauthorizedAccessException) when (HasContent(path, bytes)) {
            // The target is being replaced by a concurrent run with identical content.
        } finally {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static bool HasContent(string path, byte[] bytes) {
        try {
            return File.Exists(path) && SameContent(path, bytes);
        } catch (IOException) {
            return false;
        }
    }

    private static bool SameContent(string path, byte[] bytes) {
        var existing = File.ReadAllBytes(path);
        if (existing.Length != bytes.Length) return false;
        for (var i = 0; i < bytes.Length; i++) {
            if (existing[i] != bytes[i]) return false;
        }

        return true;
    }
}
