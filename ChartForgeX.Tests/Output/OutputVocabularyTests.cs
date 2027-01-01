using System;
using System.IO;
using System.Linq;
using System.Text;
using ChartForgeX.Core;
using ChartForgeX.Topology;
using Xunit;

namespace ChartForgeX.Tests.Output;

public sealed class OutputVocabularyTests {
    [Fact]
    public void Save_CreatesTheFolderAndWritesTheFormatOfTheExtension() {
        var root = Path.Combine(Path.GetTempPath(), "cfx-output-" + Guid.NewGuid().ToString("N"));
        var chart = Chart.Line("CPU", c => c.Size(320, 200).Series("web-01", ChartPoints.FromValues(1, 3, 2)));
        try {
            byte[] Write(string name) {
                var path = Path.Combine(root, "new", Path.GetExtension(name).Trim('.'), name);
                chart.Save(path);
                return File.ReadAllBytes(path);
            }

            // Text starts with markup, not with a byte order mark.
            Assert.Equal((byte)'<', Write("cpu.svg")[0]);
            Assert.StartsWith("<!doctype html>", Encoding.UTF8.GetString(Write("cpu.html")), StringComparison.OrdinalIgnoreCase);
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, Write("cpu.png").Take(4));
            Assert.Equal(new byte[] { 0xFF, 0xD8 }, Write("cpu.jpg").Take(2));
            Assert.Equal(new byte[] { 0x42, 0x4D }, Write("cpu.bmp").Take(2));
        } finally {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Save_ToAStreamWritesTheNamedFormatAndLeavesTheStreamOpen() {
        var topology = Diagram.Topology("Services", d => d.Node("api", "API").Node("db", "Orders").Edge("reads", "api", "db"));
        using var stream = new MemoryStream();
        topology.Save(stream, OutputFormat.Svg);
        Assert.True(stream.CanWrite);
        Assert.Equal(topology.ToSvg(), Encoding.UTF8.GetString(stream.ToArray()));
    }

    [Fact]
    public void Save_RejectsAnUnknownExtensionBeforeTouchingTheDisk() {
        var folder = Path.Combine(Path.GetTempPath(), "cfx-output-" + Guid.NewGuid().ToString("N"));
        Assert.Throws<ArgumentException>(() => new Chart().Line("a", ChartPoints.FromValues(1, 2)).Save(Path.Combine(folder, "cpu.docx")));
        Assert.False(Directory.Exists(folder));
    }
}
