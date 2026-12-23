using System.Text;
using ChartForgeX.Mermaid;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Keeps long Gantt plans cheap to read and small to embed.</summary>
[Collection(nameof(RenderingBudgetCollection))]
public sealed class LargeGanttExportTests {
    // Task IDs used to be tried against several hundred date layouts, which allocated about 850 KB for each task.
    [Fact, Trait("Category", "Performance")]
    public void ReadingAMermaidPlanAllocatesLittleForEachTask() {
        const int tasks = 200;
        var source = Plan(tasks);
        var parser = new MermaidParser();
        Assert.False(parser.Parse(source).HasErrors);
        var before = GC.GetAllocatedBytesForCurrentThread();
        parser.Parse(source);
        var each = (GC.GetAllocatedBytesForCurrentThread() - before) / tasks;
        Assert.True(each <= 40_000, $"Each task allocated {each} bytes while parsing.");
    }

    // Every ID and reference repeats the drawing's name, so a longer name grows each row several times over.
    [Fact]
    public void AMermaidPlanStaysSmallForEachTask() {
        const int tasks = 200;
        var svg = MermaidRenderer.Render(Plan(tasks)).Artifact!.ToSvg();
        var each = Encoding.UTF8.GetByteCount(svg) / tasks;
        Assert.True(each <= 2_150, $"Each task takes {each} bytes of SVG.");
    }

    [Fact]
    public void ALinkSeesEveryMarkItPasses() {
        // Uneven heights: one tall mark starts far above the rows it still covers.
        var marks = Enumerable.Range(0, 60).Select(index => new ChartRect(index * 7 % 50, index * 11.3 % 400, 5, index == 13 ? 260 : 4 + index % 9)).ToArray();
        var surfaces = new VisualScheduleCompiler.DependencySurfaces((ChartRect[])marks.Clone());
        Assert.Equal(marks.Max(mark => mark.Right), surfaces.Right);
        for (var top = -20.0; top < 420; top += 6.5)
            foreach (var height in new[] { 0.5, 18, 170 }) {
                var expected = marks.Where(mark => mark.Top < top + height && mark.Bottom > top).OrderBy(mark => mark.Top).ThenBy(mark => mark.Left);
                Assert.Equal(expected, surfaces.Between(top, top + height).OrderBy(mark => mark.Top).ThenBy(mark => mark.Left));
            }
    }

    private static string Plan(int tasks) {
        var source = new StringBuilder("gantt\n title Plan\n dateFormat YYYY-MM-DD\n");
        for (var index = 0; index < tasks; index++) {
            if (index % 20 == 0) source.Append(" section Phase ").Append(index / 20 + 1).Append('\n');
            source.Append(" Task ").Append(index).Append(" :t").Append(index).Append(", ")
                .Append(new DateTime(2026, 1, 1).AddDays(index).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)).Append(", 5d\n");
        }
        return source.ToString();
    }
}
