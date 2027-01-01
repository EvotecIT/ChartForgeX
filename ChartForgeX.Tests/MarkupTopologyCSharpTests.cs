using System.Reflection;
using ChartForgeX.Markup;
using ChartForgeX.Topology;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class MarkupTopologyCSharpTests {
    [Fact]
    public void EmittedCodeWithEverySettingCompilesToTheChartOfTheDocument() {
        var document = new MarkupTopologyDocument();
        var group = Declare(document.Groups, new MarkupTopologyGroup { Id = "zone", Label = "Zone" });
        var first = Declare(document.Nodes, new MarkupTopologyNode { Id = "api", Label = "API", Group = "zone" });
        Declare(document.Nodes, new MarkupTopologyNode { Id = "db", Label = "Line one\nC:\\data \"quoted\"\u2028end", Color = "var(--brand, #10203040)" });
        var edge = Declare(document.Edges, new MarkupTopologyEdge { Id = "link", Source = "api", Target = "db" });

        foreach (var target in new object[] { document, group, first, edge })
            foreach (var property in target.GetType().GetProperties().Where(property => property.CanWrite && !IsIdentity(property.Name))) {
                var before = MarkupTopologyCSharpEmitter.Emit(document);
                property.SetValue(target, Sample(property, property.GetValue(target)));
                Assert.True(MarkupTopologyCSharpEmitter.Emit(document) != before, target.GetType().Name + "." + property.Name + " is missing from the emitted code.");
            }

        var expected = document.ToTopologyChart();
        var actual = Run(MarkupTopologyCSharpEmitter.Emit(document));

        Assert.Equal("4", expected.Nodes.Single(node => node.Id == "api").Badge);
        Assert.Equal(expected.ToSvg(), actual.ToSvg());
    }

    private static T Declare<T>(ICollection<T> list, T item) { list.Add(item); return item; }

    // These link the elements to each other, so they keep the values above.
    private static bool IsIdentity(string name) => name is "Id" or "Label" or "Group" or "Source" or "Target";

    private static object Sample(PropertyInfo property, object? current) {
        var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        if (type.IsEnum) return property.Name == nameof(MarkupTopologyDocument.LayoutMode) ? TopologyLayoutMode.GroupGrid : Enum.GetValues(type).Cast<object>().Last(value => !value.Equals(current));
        if (type == typeof(double)) return (double)current! + 10.0625;
        if (property.Name == "Color") return "rebeccapurple";
        if (property.Name == "Badge") return "4";
        return "Sample " + property.Name;
    }

    internal static TopologyChart Run(string code) {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("emitted-topology",
            new[] { CSharpSyntaxTree.ParseText(code + "Emitted.Chart = topology;\npublic static class Emitted { public static TopologyChart? Chart; }\n") },
            references, new CSharpCompilationOptions(OutputKind.ConsoleApplication, nullableContextOptions: NullableContextOptions.Enable));
        using var image = new MemoryStream();
        var result = compilation.Emit(image);
        Assert.True(result.Success, string.Join("\n", result.Diagnostics.Where(item => item.Severity == DiagnosticSeverity.Error)) + "\n" + code);
        var assembly = Assembly.Load(image.ToArray());
        assembly.EntryPoint!.Invoke(null, new object?[] { Array.Empty<string>() });
        return (TopologyChart)assembly.GetType("Emitted")!.GetField("Chart")!.GetValue(null)!;
    }
}
