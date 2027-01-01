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
    public void ASavedFileStaysTheSameFile() {
        if (OperatingSystem.IsWindows()) return;
        var target = Path.Combine(_folder, "target.svg");
        var link = Path.Combine(_folder, "link.svg");
        var second = Path.Combine(_folder, "second-name.svg");
        File.WriteAllText(target, "previous");
        File.CreateSymbolicLink(link, target);
        Run("ln", target, second);
        const UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        File.SetUnixFileMode(target, mode);

        new RenderedOutput(OutputFormat.Svg, "<svg/>").Save(target);
        Assert.Equal(mode, File.GetUnixFileMode(target));
        Assert.Equal("<svg/>", File.ReadAllText(second));
        new RenderedOutput(OutputFormat.Svg, "<svg id=\"2\"/>").Save(link);
        Assert.Equal("<svg id=\"2\"/>", File.ReadAllText(target, Encoding.UTF8));
        Assert.Equal(target, new FileInfo(link).LinkTarget);

        File.SetUnixFileMode(target, UnixFileMode.UserRead);
        Assert.Throws<UnauthorizedAccessException>(() => new RenderedOutput(OutputFormat.Svg, "<svg/>").Save(target));
    }

    [Fact]
    public async Task ASaveIntoAPipeReachesItsReader() {
        if (OperatingSystem.IsWindows()) return;
        var pipe = Path.Combine(_folder, "chart.pipe");
        Run("mkfifo", pipe);
        var reader = Task.Run(() => File.ReadAllText(pipe));
        new RenderedOutput(OutputFormat.Svg, "<svg/>").Save(pipe);
        Assert.Equal("<svg/>", await reader.WaitAsync(TimeSpan.FromSeconds(20)));
    }

    [Fact]
    public void AFileNameMayBeAsLongAsTheFolderAllows() {
        var path = Path.Combine(_folder, new string('c', 220) + ".svg");
        new RenderedOutput(OutputFormat.Svg, "<svg/>").Save(path);
        Assert.Equal("<svg/>", File.ReadAllText(path));
    }

    private static void Run(string command, params string[] arguments) {
        using var process = System.Diagnostics.Process.Start(command, arguments);
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }

    public void Dispose() => Directory.Delete(_folder, true);
}
