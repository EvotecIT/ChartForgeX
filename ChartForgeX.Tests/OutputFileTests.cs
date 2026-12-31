using System.Text;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class OutputFileTests : IDisposable {
    private readonly string _folder = Directory.CreateTempSubdirectory("cfx-output-").FullName;

    [Fact]
    public void ASaveThatTheEncoderRefusesKeepsTheExistingFile() {
        var path = Path.Combine(_folder, "chart.jpg");
        File.WriteAllText(path, "previous");
        var refused = new RenderedOutput(OutputFormat.Jpeg, stream => { stream.WriteByte(1); throw new NotSupportedException("Too wide."); });

        Assert.Throws<NotSupportedException>(() => refused.Save(path));

        Assert.Equal("previous", File.ReadAllText(path));
        Assert.Equal(new[] { path }, Directory.GetFiles(_folder));
    }

    [Fact]
    public void AReplacedFileKeepsItsLinkAndPermissions() {
        if (OperatingSystem.IsWindows()) return;
        var target = Path.Combine(_folder, "target.svg");
        var link = Path.Combine(_folder, "link.svg");
        File.WriteAllText(target, "previous");
        File.CreateSymbolicLink(link, target);
        const UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        File.SetUnixFileMode(target, mode);

        new RenderedOutput(OutputFormat.Svg, "<svg/>").Save(target);
        Assert.Equal(mode, File.GetUnixFileMode(target));
        new RenderedOutput(OutputFormat.Svg, "<svg id=\"2\"/>").Save(link);
        Assert.Equal("<svg id=\"2\"/>", File.ReadAllText(target, Encoding.UTF8));
        Assert.Equal(target, new FileInfo(link).LinkTarget);

        File.SetUnixFileMode(target, UnixFileMode.UserRead);
        Assert.Throws<UnauthorizedAccessException>(() => new RenderedOutput(OutputFormat.Svg, "<svg/>").Save(target));
    }

    public void Dispose() => Directory.Delete(_folder, true);
}
