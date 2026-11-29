using Xunit;

namespace ChartForgeX.Tests;

public sealed class RepositoryQualityTests {
    private const int MaximumSourceLines = 800;

    private static readonly string[] SourceExtensions = [".cs", ".js", ".mjs", ".cjs", ".ts", ".css"];

    // Build output, package folders, vendored code and the website are not hand-written ChartForgeX source.
    private static readonly HashSet<string> ExcludedDirectoryNames = new(StringComparer.OrdinalIgnoreCase) {
        "bin", "obj", "node_modules", "out", "dist", "artifacts", "Ignore", "ThirdParty", "BenchmarkDotNet.Artifacts"
    };

    private static readonly string[] ExcludedRootPaths = [
        "Website/",
        "ChartForgeX.Markup.VSCode/tools/"
    ];

    // Bundles written by Build/Sync-InteractiveAssets.ps1 from the *.source, *.features and *.entries fragments.
    private static readonly string[] GeneratedAssets = [
        "ChartForgeX.Interactivity.Html/Assets/interactive.js",
        "ChartForgeX.Interactivity.Html/Assets/interactive.core.js",
        "ChartForgeX.Interactivity.Html/Assets/interactive.standalone.js",
        "ChartForgeX.Interactivity.Html/Assets/topology-interaction.js",
        "ChartForgeX.Interactivity.Html/Assets/diagram-interaction.js"
    ];

    private const string GeneratedFeaturePrefix = "ChartForgeX.Interactivity.Html/Assets/interactive.feature.";

    // Hand-written files that were already over the limit when the check was added. Split them and remove the entry;
    // the test fails once an entry is back under the limit so the list only shrinks.
    private static readonly Dictionary<string, string> KnownOversizedSources = new(StringComparer.Ordinal) {
        ["ChartForgeX.Interactivity.Html/Assets/graph-explorer.css"] = "Graph explorer stylesheet; split by surface like graph-explorer.chrome.css.",
        ["ChartForgeX.Interactivity.Html/Assets/interactive.css"] = "Interactive chart stylesheet; split by feature like interactive.schedule.css."
    };

    [Fact]
    public void HandWrittenSourceFilesStayUnderTheLineLimit() {
        var root = TestRepository.Root;
        var oversized = new List<string>();
        var shrunk = new List<string>();
        var scanned = 0;
        foreach (var relative in EnumerateHandWrittenSources(root)) {
            scanned++;
            var lines = CountLines(Path.Combine(root, relative));
            var allowed = KnownOversizedSources.ContainsKey(relative);
            if (lines > MaximumSourceLines && !allowed) oversized.Add(relative + " (" + lines + " lines)");
            if (lines <= MaximumSourceLines && allowed) shrunk.Add(relative);
        }

        Assert.True(scanned > 1000, "Expected to scan the repository sources but found only " + scanned + " files under " + root);
        Assert.True(oversized.Count == 0,
            "Source files exceed " + MaximumSourceLines + " lines; split them by responsibility:" + Environment.NewLine + string.Join(Environment.NewLine, oversized));
        Assert.True(shrunk.Count == 0,
            "Remove these files from KnownOversizedSources, they are now within the limit:" + Environment.NewLine + string.Join(Environment.NewLine, shrunk));
    }

    [Fact]
    public void KnownOversizedSourcesStillExist() {
        var root = TestRepository.Root;
        var missing = KnownOversizedSources.Keys.Where(relative => !File.Exists(Path.Combine(root, relative))).ToArray();
        Assert.True(missing.Length == 0, "Remove deleted files from KnownOversizedSources: " + string.Join(", ", missing));
    }

    private static IEnumerable<string> EnumerateHandWrittenSources(string root) {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0) {
            var directory = pending.Pop();
            foreach (var child in Directory.EnumerateDirectories(directory)) {
                var name = Path.GetFileName(child);
                if (name.StartsWith(".", StringComparison.Ordinal) || ExcludedDirectoryNames.Contains(name)) continue;
                var relativeDirectory = ToRelative(root, child) + "/";
                if (ExcludedRootPaths.Any(path => relativeDirectory.StartsWith(path, StringComparison.OrdinalIgnoreCase))) continue;
                pending.Push(child);
            }

            foreach (var file in Directory.EnumerateFiles(directory)) {
                if (!SourceExtensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase)) continue;
                var relative = ToRelative(root, file);
                if (GeneratedAssets.Contains(relative, StringComparer.Ordinal) || relative.StartsWith(GeneratedFeaturePrefix, StringComparison.Ordinal)) continue;
                yield return relative;
            }
        }
    }

    private static string ToRelative(string root, string path) => path.Substring(root.Length).TrimStart('/', '\\').Replace('\\', '/');

    private static int CountLines(string path) => File.ReadLines(path).Count();
}
