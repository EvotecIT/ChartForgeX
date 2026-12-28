using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ChartForgeX.Interactivity.Html;

namespace ChartForgeX.Tests;

/// <summary>Reads the sources that Build/CompactAssets joins and compacts, for tests that review the maintained code.</summary>
internal static class CompactAssetSources {
    private const string Assets = "ChartForgeX.Interactivity.Html/Assets/compact/";

    internal static string GraphScript { get; } = Read("graph-explorer.js");
    internal static string GraphStyleSheet { get; } = Read("graph-explorer.css") + Read("graph-explorer.runtime.css");

    private static readonly (string Compact, string Source)[] Pairs = new[] {
        "graph-explorer.js", "graph-explorer.css", "graph-explorer.runtime.css", "topology-interaction.js", "interactive.css"
    }.Select(name => (ReadFile(Assets + name), Read(name))).ToArray();

    /// <summary>Puts the readable runtimes and stylesheets back in a rendered page.</summary>
    internal static string Expand(string html) {
        foreach (var (compact, source) in Pairs) html = html.Replace(compact, source, StringComparison.Ordinal);
        return html;
    }

    internal static IEnumerable<(string Target, string Source)> All() {
        using var bundles = JsonDocument.Parse(ReadFile("Build/CompactAssets/bundles.json"));
        foreach (var bundle in bundles.RootElement.EnumerateArray()) {
            string Part(string name) => bundle.TryGetProperty(name, out var value) ? value.GetString()! : string.Empty;
            var sources = bundle.GetProperty("sources").EnumerateArray().Select(source => ReadFile(source.GetString()!).TrimEnd('\n'));
            yield return (bundle.GetProperty("target").GetString()!, Part("prefix") + string.Join("\n", sources) + "\n" + Part("suffix"));
        }
    }

    internal static string ReadFile(string path) =>
        File.ReadAllText(Path.Combine(TestRepository.Root, path)).Replace("\r\n", "\n", StringComparison.Ordinal);

    internal static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    private static string Read(string name) => All().Single(bundle => bundle.Target == Assets + name).Source;
}
