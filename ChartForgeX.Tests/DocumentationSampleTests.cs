using System.Text.RegularExpressions;
using ChartForgeX.Markup;
using ChartForgeX.Topology;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>
/// The C# samples of the README files and docs compile against the current API, so a renamed member can't stay in them.
/// A sample may use names it doesn't declare; the usual ones, such as <c>chart</c>, get their type here so that calls on them
/// are checked too. A fence marked <c>csharp fragment</c> is not C# on its own, as is the older half of a before and after pair, and the 1.0 and 5.0 upgrade pages show those versions.
/// </summary>
public sealed class DocumentationSampleTests {
    private static readonly Regex Fence = new("^```(\\S*)[ \\t]*(.*?)[ \\t]*\\r?\\n(.*?)^```", RegexOptions.Multiline | RegexOptions.Singleline);
    private static readonly string[] UpgradePages = { "docs/1.0-migration.md", "docs/v5/migration.md" };

    // Names a sample leaves to its reader, and what follows from them: a type argument or an overload an unknown name would decide.
    private static readonly string[] ReadersNames = { "CS0103", "CS0246", "CS0121", "CS0411", "CS8917", "CS0841", "CS8197" };

    private static readonly Dictionary<string, string> Known = new(StringComparer.Ordinal) {
        ["chart"] = "Chart", ["grid"] = "ChartGrid", ["topology"] = "TopologyChart", ["flow"] = "FlowArtifact", ["sequence"] = "SequenceArtifact",
        ["context"] = "VisualRenderContext", ["theme"] = "VisualTheme", ["canvas"] = "VisualCanvas"
    };

    [Fact]
    public void SamplesCompileAgainstTheCurrentApi() {
        var root = RepositoryRoot();
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(path => Path.GetFileNameWithoutExtension(path) != "ChartForgeX.Tests").Select(path => MetadataReference.CreateFromFile(path)).ToArray();
        var pages = Directory.GetFiles(root, "README*.md").Concat(Directory.GetFiles(Path.Combine(root, "docs"), "*.md", SearchOption.AllDirectories));
        var count = 0;
        var errors = new List<string>();
        foreach (var page in pages.Select(path => Path.GetRelativePath(root, path).Replace('\\', '/')).Where(page => !UpgradePages.Contains(page)).OrderBy(page => page, StringComparer.Ordinal)) {
            var text = File.ReadAllText(Path.Combine(root, page));
            foreach (Match match in Fence.Matches(text)) {
                if (match.Groups[1].Value != "csharp" || match.Groups[2].Value.Length > 0) continue;
                count++;
                errors.AddRange(Errors(page, text.Take(match.Groups[3].Index).Count(character => character == '\n') + 1, match.Groups[3].Value, references));
            }
        }
        Assert.True(count > 200, "Only " + count + " samples were found.");
        Assert.True(errors.Count == 0, string.Join("\n", errors));
    }

    [Fact]
    public void TopologyMarkupOfTheGuideEmitsCompilingCode() {
        // The page shows each fence inside a longer one, so the outer fence goes first.
        var text = Regex.Replace(File.ReadAllText(Path.Combine(RepositoryRoot(), "docs", "markup.md")), "^````.*$", string.Empty, RegexOptions.Multiline);
        var blocks = VisualMarkupScanner.ExtractBlocks(text).Where(block => block.Kind == VisualMarkupKind.Topology).ToArray();
        Assert.True(blocks.Length >= 2);
        Assert.All(blocks, block => {
            var document = new MarkupTopologyParser().ParseBlock(block).Document;
            Assert.NotNull(document);
            Assert.Equal(document.ToTopologyChart().ToSvg(), MarkupTopologyCSharpTests.Run(MarkupTopologyCSharpEmitter.Emit(document)).ToSvg());
        });
    }

    private static IEnumerable<string> Errors(string page, int line, string sample, MetadataReference[] references) {
        var known = string.Concat(Known.Where(name => !Regex.IsMatch(sample, "(\\w|>|\\?) " + name.Key + "\\b *(=[^>=]|;|\\)| in )") && !Regex.IsMatch(sample, "\\b" + name.Key + " *=>"))
            .Select(name => name.Key == "chart" && page is "docs/topology.md" or "docs/topology-icon-packs.md" or "docs/architecture-diagrams.md" ? "TopologyChart chart = null!; " : name.Value + " " + name.Key + " = null!; "));
        var usings = string.Concat(Regex.Matches(sample, "^using [\\w.]+( = [\\w.]+)?;[^\\n]*$", RegexOptions.Multiline).Select(match => match.Value + " "));
        var body = Regex.Replace(sample, "^using [\\w.]+( = [\\w.]+)?;[^\\n]*$", string.Empty, RegexOptions.Multiline);
        // A script has no using declarations, so they become plain ones.
        body = Regex.Replace(body, "^using (?=\\w+ \\w+ =)", string.Empty, RegexOptions.Multiline);
        var tree = CSharpSyntaxTree.ParseText(Usings + usings + "\nclass Program { } " + known + "\n#line " + line + "\n" + body, new CSharpParseOptions(kind: SourceCodeKind.Script));
        var compilation = CSharpCompilation.CreateScriptCompilation("sample", tree, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Annotations));
        return compilation.GetDiagnostics().Where(item => item.Severity == DiagnosticSeverity.Error && !ReadersNames.Contains(item.Id))
            .Select(item => page + ":" + (item.Location.GetMappedLineSpan().StartLinePosition.Line + 1) + " " + item.Id + " " + item.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
    }

    private const string Usings = "using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Threading; using System.Threading.Tasks; "
        + "using ChartForgeX; using ChartForgeX.Core; using ChartForgeX.Primitives; using ChartForgeX.Rendering; using ChartForgeX.Themes; using ChartForgeX.Topology; using ChartForgeX.Typography; "
        + "using ChartForgeX.VisualBlocks; using ChartForgeX.VisualArtifacts; using ChartForgeX.Composition; using ChartForgeX.Interactivity; using ChartForgeX.Interactivity.Html; using ChartForgeX.Stories; "
        + "using ChartForgeX.Markup; using ChartForgeX.Mermaid; ";

    private static string RepositoryRoot() {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "ChartForgeX.sln"))) return directory.FullName;
        throw new DirectoryNotFoundException("The repository root was not found.");
    }
}
