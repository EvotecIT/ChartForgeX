using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;

// One library, scenario and format per process, so no library inherits another's JIT, caches or heap.
if (args.Length < 3 || !Scenario.TryCreate(args[1], out var scenario) || args[2] is not ("png" or "svg")) {
    Console.Error.WriteLine("LibraryComparison <chartforgex|chartforgex-adaptive|scottplot|oxyplot|livecharts> <report|bars|line-1k|line-10k|line-100k|scatter-10k> <png|svg> [output file]");
    return 2;
}
var png = args[2] == "png";
Func<byte[]> render = args[0] switch {
    "chartforgex" => () => ChartForgeXLane.Render(scenario, png, adaptive: false),
    "chartforgex-adaptive" => () => ChartForgeXLane.Render(scenario, png, adaptive: true),
    "scottplot" => () => ScottPlotLane.Render(scenario, png),
    "oxyplot" => () => OxyPlotLane.Render(scenario, png),
    "livecharts" => () => LiveChartsLane.Render(scenario, png),
    _ => throw new ArgumentException("Unknown library: " + args[0])
};

var started = Stopwatch.GetTimestamp();
var output = render();
var first = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
if (args.Length > 3) File.WriteAllBytes(args[3], output);

// A managed renderer reaches its steady speed only after tiered compilation, which needs a few seconds.
var clock = Stopwatch.StartNew();
for (var warm = 0; warm < 3 || clock.ElapsedMilliseconds < 3_000; warm++) render();
GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();

var samples = new List<double>();
var allocated = GC.GetTotalAllocatedBytes(true);
clock.Restart();
while (samples.Count < 5 || clock.ElapsedMilliseconds < 1_000) {
    started = Stopwatch.GetTimestamp();
    render();
    samples.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
}
allocated = (GC.GetTotalAllocatedBytes(true) - allocated) / samples.Count;
samples.Sort();
var size = png ? $"{BinaryPrimitives.ReadInt32BigEndian(output.AsSpan(16))}x{BinaryPrimitives.ReadInt32BigEndian(output.AsSpan(20))}" : "-";
// library, scenario, format, size, output KiB, first ms, median ms, p95 ms, allocated MiB per render, samples
Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{args[0]},{args[1]},{args[2]},{size},{output.Length / 1024.0:F0},{first:F0},{samples[samples.Count / 2]:F2},{samples[(int)(samples.Count * .95)]:F2},{allocated / 1048576.0:F2},{samples.Count}"));
return 0;

internal enum MarkKind { Line, Bar, Scatter }

/// <summary>The same deterministic series for every library.</summary>
internal sealed record Scenario(MarkKind Kind, double[] X, double[][] Y) {
    internal const int Width = 1200, Height = 675;
    internal const string Title = "Latency";

    internal static bool TryCreate(string name, out Scenario scenario) {
        (MarkKind Kind, int Points, int Series) plan = name switch {
            "report" => (MarkKind.Line, 72, 3), "bars" => (MarkKind.Bar, 12, 3), "line-1k" => (MarkKind.Line, 1_000, 1),
            "line-10k" => (MarkKind.Line, 10_000, 1), "line-100k" => (MarkKind.Line, 100_000, 1), "scatter-10k" => (MarkKind.Scatter, 10_000, 1),
            _ => default
        };
        var spike = plan.Points > 999 ? plan.Points * 3 / 7 : -1;
        scenario = new Scenario(plan.Kind, Enumerable.Range(0, plan.Points).Select(i => (double)i).ToArray(),
            Enumerable.Range(1, plan.Series).Select(series => Enumerable.Range(0, plan.Points)
                .Select(i => Math.Abs(Math.Sin(i * .013 * series) * 40 + i % 17 + 20 * series) + (i == spike ? 160 : 0)).ToArray()).ToArray());
        return plan.Points > 0;
    }
}
