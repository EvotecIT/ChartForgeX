using System;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class CompactAssetTests {
    [Fact]
    public void CompactFilesMatchTheirSources() {
        using var manifest = JsonDocument.Parse(CompactAssetSources.ReadFile("Build/CompactAssets/manifest.json"));
        var recorded = manifest.RootElement;
        var bundles = CompactAssetSources.All().ToArray();
        Assert.Equal(bundles.Select(bundle => bundle.Target), recorded.EnumerateObject().Select(entry => entry.Name));
        var stale = bundles.Where(bundle => recorded.GetProperty(bundle.Target).GetProperty("source").GetString() != CompactAssetSources.Hash(bundle.Source)
            || recorded.GetProperty(bundle.Target).GetProperty("output").GetString() != CompactAssetSources.Hash(CompactAssetSources.ReadFile(bundle.Target)))
            .Select(bundle => bundle.Target).ToArray();
        Assert.True(stale.Length == 0, "Run \"npm ci && npm run build\" in Build/CompactAssets; out of date: " + string.Join(", ", stale));
    }
}
