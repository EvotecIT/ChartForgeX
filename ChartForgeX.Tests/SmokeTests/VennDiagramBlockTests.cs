using System;
using ChartForgeX;
using ChartForgeX.VisualBlocks;

namespace ChartForgeX.Tests;

internal static partial class SmokeTests {
    private static void VennDiagramBlockRendersStaticSvgAndPng() {
        var block = new VennDiagramBlock()
            .Title("Capability Overlap")
            .Size(720, 420)
            .Set("API", "API", 60)
            .Set("UI", "UI", 55)
            .Set("Ops", "Ops", 45)
            .Intersection(new[] { "API", "UI" }, "Shared UX", 18)
            .Intersection(new[] { "API", "UI", "Ops" }, "Platform", 5);

        var svg = block.ToSvg();
        var png = block.ToPng();

        Assert(svg.Contains("data-cfx-role=\"venn-set\"", StringComparison.Ordinal), "Venn diagram SVG should expose set roles.");
        Assert(svg.Contains("data-set-id=\"API\"", StringComparison.Ordinal), "Venn diagram SVG should expose set ids.");
        Assert(svg.Contains("Shared UX", StringComparison.Ordinal), "Venn diagram SVG should render intersection labels.");
        Assert(png.Length > 64 && png[0] == 0x89 && png[1] == 0x50 && png[2] == 0x4E && png[3] == 0x47, "Venn diagram PNG rendering should emit a valid PNG.");
    }

    private static void VennDiagramBlockRejectsUnknownIntersections() {
        var block = new VennDiagramBlock()
            .Set("A", "A")
            .Intersection(new[] { "A", "B" }, "Missing");

        AssertThrows<InvalidOperationException>(() => block.ToSvg(), "Venn diagram intersections should reject unknown set ids instead of silently dropping labels.");
    }
}
