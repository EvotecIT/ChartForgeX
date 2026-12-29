using System.Reflection;
using System.Text.Json;
using ChartForgeX.Core;
using ChartForgeX.Mermaid;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Themes;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Protects the one theme mapping shared by every Mermaid family.</summary>
public sealed class MermaidFamilyThemeTests {
    // Each source uses every mark its family's variables can paint, so no supported name can go unused.
    private static readonly Dictionary<MermaidDiagramKind, string> Sources = new() {
        [MermaidDiagramKind.Flowchart] = "flowchart LR\nsubgraph S[Group]\nA[Start] -->|label| B[End]\nend",
        [MermaidDiagramKind.Swimlane] = "swimlane-beta\nsubgraph S[Group]\nA[Start] -->|label| B[End]\nend",
        [MermaidDiagramKind.Class] = "classDiagram\nnamespace N {\nclass A\nclass B\n}\nA --> B : uses",
        [MermaidDiagramKind.State] = "stateDiagram-v2\n[*] --> A : go\nstate P {\nX --> Y\nstate Q {\nZ --> W\n}\n}\nA --> P : next",
        [MermaidDiagramKind.EntityRelationship] = "erDiagram\nsubgraph Domain\nA {\nint id PK\n}\nB {\nint id PK\n}\nend\nA ||--o{ B : has",
        [MermaidDiagramKind.UseCase] = "usecase-beta\nactor Customer\nsystemBoundary Store[Online store]\nBrowse(\"Browse\")\nPay(\"Pay\")\nend\nsystemBoundary Auth[Accounts]\nLogin(\"Log in\")\nend\nCustomer --> Browse\nBrowse ..> : include Login\nBrowse ..> : extend Pay",
        [MermaidDiagramKind.Requirement] = "requirementDiagram\nrequirement r {\nid: 1\ntext: text\n}\nelement e {\ntype: simulation\n}\ne - satisfies -> r",
        [MermaidDiagramKind.C4] = "C4Context\nPerson(a, \"Customer\")\nSystem(b, \"System\")\nRel(a, b, \"Uses\")",
        [MermaidDiagramKind.Architecture] = "architecture-beta\ngroup g(cloud)[API]\nservice a(server)[A] in g\nservice b(database)[B] in g\na:R --> L:b",
        [MermaidDiagramKind.EventModeling] = "eventmodeling\ntf 01 ui Cart\ntf 02 cmd Add\ntf 03 evt Added\ntf 04 rmo View ->> 03\ntf 05 pcr Processor",
        [MermaidDiagramKind.MindMap] = "mindmap\n  root((Root))\n" + string.Concat(Enumerable.Range(0, 12).Select(index => "    Topic" + index + "\n")),
        [MermaidDiagramKind.Kanban] = "kanban\n" + string.Concat(Enumerable.Range(0, 10).Select(index => "  c" + index + "[Column " + index + "]\n    t" + index + "[Task]\n")),
        [MermaidDiagramKind.Timeline] = "timeline\n" + string.Concat(Enumerable.Range(0, 12).Select(index => "  section S" + index + "\n    P" + index + " : Event\n")),
        [MermaidDiagramKind.Treemap] = "treemap-beta\n" + string.Concat(Enumerable.Range(0, 12).Select(index => "\"R" + index + "\"\n  \"Leaf\": 10\n")),
        [MermaidDiagramKind.Radar] = "radar-beta\ntitle T\naxis A, B, C\n" + string.Concat(Enumerable.Range(0, 12).Select(index => "curve c" + index + "{" + (index + 1) + ",9,8}\n")),
        [MermaidDiagramKind.Journey] = "journey\n" + string.Concat(Enumerable.Range(0, 8).Select(index => "section S" + index + "\nTask: 3: Me\n")),
        [MermaidDiagramKind.GitGraph] = "gitGraph\ncommit id: \"m\"\n" + string.Concat(Enumerable.Range(1, 7).Select(index => "branch b" + index + "\ncommit\ncheckout main\n")),
        [MermaidDiagramKind.Pie] = "pie title T\n" + string.Concat(Enumerable.Range(0, 5).Select(index => "\"S" + index + "\" : 10\n")),
        [MermaidDiagramKind.Venn] = "venn-beta\ntitle T\n" + string.Concat(Enumerable.Range(0, 3).Select(index => "set S" + index + " [\"S" + index + "\"] : 10\n")),
        [MermaidDiagramKind.Gantt] = "gantt\ntitle T\ndateFormat YYYY-MM-DD\nexcludes 2026-01-07\nsection S\nPlain : a, 2026-01-01, 5d\nActive : active, b, 2026-01-02, 5d\nDone : done, c, 2026-01-03, 5d\nCritical : crit, d, 2026-01-04, 5d\nMark : vert, v, 2026-01-05, 0d",
        [MermaidDiagramKind.Block] = "block-beta\ncolumns 2\na b\na --> b",
        [MermaidDiagramKind.Packet] = "packet-beta\n0-7: \"A\"\n8-15: \"B\"",
        [MermaidDiagramKind.TreeView] = "treeView-beta\n\"Repository\"\n        \"ChartForgeX\"\n        \"README.md\" :::highlight ## Entry point",
        [MermaidDiagramKind.Railroad] = "railroad-ebnf-beta\nletter = \"a\" | word ;\nword = \"b\" ;",
        [MermaidDiagramKind.Ishikawa] = "ishikawa-beta\nProblem\n  People\n    Handoffs\n  Process",
        [MermaidDiagramKind.Quadrant] = "quadrantChart\ntitle T\nx-axis Low --> High\nquadrant-1 A\nP: [0.2, 0.4]",
        [MermaidDiagramKind.XYChart] = "xychart-beta\ntitle T\nx-axis [Jan, Feb]\ny-axis 0 --> 10\nbar [3, 7]",
        [MermaidDiagramKind.Sankey] = "sankey-beta\nA,B,10\nB,C,5",
        [MermaidDiagramKind.Wardley] = "wardley-beta\ntitle T\nanchor User [0.95, 0.05]\ncomponent API [0.70, 0.45]\nUser -> API",
        [MermaidDiagramKind.Cynefin] = "cynefin-beta\ntitle T\ncomplex\n \"One\"\nclear\n \"Two\"\ncomplex --> clear : \"Learn\""
    };

    private static readonly string[] BaseColors = { "background", "primaryColor", "primaryTextColor", "primaryBorderColor", "secondaryColor", "tertiaryColor", "lineColor", "textColor" };

    public static TheoryData<string> Families() {
        var data = new TheoryData<string>(); foreach (var kind in Sources.Keys) data.Add(kind.ToString()); return data;
    }

    private static MermaidRenderResult Render(string kind, string init, MermaidPresentationOptions? presentation = null) =>
        MermaidRenderer.Render((init.Length == 0 ? string.Empty : "%%{init: " + init + "}%%\n") + Sources[Enum.Parse<MermaidDiagramKind>(kind)],
            // The heading colour needs a heading.
            new MermaidRenderOptions { Presentation = presentation, Treemap = new MermaidTreemapRenderOptions { Title = "Releases" } });

    // The mapping table and resolved roles are internal; these two reads keep the checks exhaustive without widening the API.
    private static IEnumerable<string> SupportedVariables(string kind) =>
        (IEnumerable<string>)typeof(MermaidRenderer).Assembly.GetType("ChartForgeX.Mermaid.MermaidThemeFamilies", true)!
            .GetMethod("Variables", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, new object[] { Enum.Parse<MermaidDiagramKind>(kind) })!;

    private static Dictionary<string, ChartColor> ResolvedRoles(MermaidDocument document, string theme) {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var inputs = typeof(MermaidSourceConfiguration).GetProperty("Preset", flags)!.GetValue(document.Configuration)!;
        var preset = inputs.GetType().GetMethod("Resolve", flags)!.Invoke(inputs, new object[] { ThemeMode.Light, false, theme })!;
        return (Dictionary<string, ChartColor>)preset.GetType().GetField("_colors", flags)!.GetValue(preset)!;
    }

    [Theory]
    [MemberData(nameof(Families))]
    public void EverySupportedVariableChangesTheRender(string kind) {
        // Shared base colours are theme tokens that every family accepts. Task state colours need their own state,
        // a preset-only role needs its preset, and the today line needs a schedule around the current date.
        var unused = new List<string>();
        foreach (var name in SupportedVariables(kind)) {
            if (BaseColors.Contains(name) || name is "darkMode" or "todayLineColor") continue;
            // Small slices fold into Other, so later slice colours are covered by the derived-role check.
            if (name.StartsWith("pie", StringComparison.Ordinal) && int.TryParse(name[3..], out var slice) && slice > 5) continue;
            var dot = name.IndexOf('.');
            string Svg(string? theme, string color) {
                var value = "'" + color + "'";
                var result = Render(kind, (theme == null ? "{" : "{'theme':'" + theme + "',") + "'themeVariables':{" + (dot < 0 ? "'" + name + "':" + value : "'" + name[..dot] + "':{'" + name[(dot + 1)..] + "':" + value + "}") + "}}");
                Assert.DoesNotContain(result.Diagnostics, item => item.Message.Contains(name, StringComparison.Ordinal));
                return result.Artifact!.ToSvg();
            }
            if (new[] { null, "forest", "redux" }.All(theme => Svg(theme, "#8a2be2") == Svg(theme, "#2e8b57"))) unused.Add(name);
        }
        Assert.Empty(unused);
    }

    [Theory]
    [MemberData(nameof(Families))]
    public void ForestChangesTheRenderWithoutWarningsWhileAHostThemeOwnsTheSharedColours(string kind) {
        var plain = Render(kind, string.Empty); var forest = Render(kind, "{'theme':'forest'}");
        Assert.DoesNotContain(forest.Diagnostics, item => item.Code == MermaidDiagnosticCodes.UnsupportedConfiguration);
        Assert.NotEqual(plain.Artifact!.ToSvg(), forest.Artifact!.ToSvg()); Assert.NotEqual(plain.Artifact!.ToPng(), forest.Artifact!.ToPng());

        var host = new MermaidPresentationOptions { Theme = VisualTheme.Graphite().Configure(builder => builder.Light.Foreground = ChartColor.FromHex("#401020")) };
        // The host replaces the preset and the base colours, leaving the same colours as without a source theme.
        var hosted = Render(kind, "{'theme':'forest','themeVariables':{'primaryColor':'#8a2be2'}}", host).Artifact!.ToSvg();
        Assert.DoesNotContain("#8a2be2", hosted, StringComparison.OrdinalIgnoreCase); Assert.DoesNotContain("#cde498", hosted, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Pie", "pie1")]
    [InlineData("GitGraph", "git0")]
    [InlineData("Treemap", "cScale0")]
    [InlineData("Gantt", "critBkgColor")]
    [InlineData("Class", "mainBkg")]
    [InlineData("Railroad", "mainBkg")]
    public void NamedMarksReachSvgAndPngAndStayMoreSpecificThanAHostTheme(string kind, string name) {
        foreach (var host in new[] { null, new MermaidPresentationOptions { Theme = VisualTheme.Graphite() } }) {
            var artifact = Render(kind, "{'themeVariables':{'" + name + "':'#8a2be2'}}", host).Artifact!;
            Assert.Contains("#8a2be2", artifact.ToSvg(), StringComparison.OrdinalIgnoreCase);
            var pixels = RasterImageDecoder.Decode(artifact.ToPng()).Pixels; var found = 0;
            for (var index = 0; index < pixels.Length; index += 4) if (pixels[index] == 0x8a && pixels[index + 1] == 0x2b && pixels[index + 2] == 0xe2) found++;
            Assert.True(found > 20, kind + " painted " + found + " matching pixels");
        }
    }

    [Theory]
    [InlineData("Class")]
    [InlineData("EntityRelationship")]
    [InlineData("Requirement")]
    [InlineData("State")]
    [InlineData("UseCase")]
    [InlineData("GitGraph")]
    [InlineData("Timeline")]
    [InlineData("Venn")]
    public void ColourPresetsCycleAuthoredOutlines(string kind) {
        const string arrays = "'themeVariables':{'borderColorArray':['#8a2be2','#2e8b57']}";
        var cycled = Render(kind, "{'theme':'redux-color'," + arrays + "}");
        Assert.DoesNotContain(cycled.Diagnostics, item => item.Code == MermaidDiagnosticCodes.UnsupportedConfiguration);
        Assert.Contains("#2e8b57", cycled.Artifact!.ToSvg(), StringComparison.OrdinalIgnoreCase);
        // Only the colour presets read the arrays; elsewhere they are reported.
        Assert.Contains(Render(kind, "{'theme':'forest'," + arrays + "}").Diagnostics, item => item.Message.Contains("borderColorArray", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("GitGraph", "redux-color", "git1")]
    [InlineData("GitGraph", "neo", "git0")]
    [InlineData("GitGraph", "redux", "git1")]
    [InlineData("Timeline", "redux-dark-color", "cScale0")]
    [InlineData("MindMap", "redux", "cScale1")]
    public void NamedSlotColoursReplaceThePresetCycle(string kind, string theme, string name) =>
        Assert.Contains("#8a2be2", Render(kind, "{'theme':'" + theme + "','themeVariables':{'" + name + "':'#8a2be2'}}").Artifact!.ToSvg(), StringComparison.OrdinalIgnoreCase);

    [Theory]
    [InlineData("Requirement", "requirementBackground")]
    [InlineData("Requirement", "requirementBorderColor")]
    [InlineData("Class", "mainBkg")]
    [InlineData("EntityRelationship", "nodeBorder")]
    [InlineData("State", "stateBorder")]
    [InlineData("UseCase", "usecaseBoundaryBkg")]
    public void NamedNodeAndGroupColoursReplaceEveryPresetArrayColour(string kind, string name) {
        const string arrays = "'bkgColorArray':['#2e8b57'],'borderColorArray':['#2e8b58']";
        var svg = Render(kind, "{'theme':'redux-color','themeVariables':{" + (kind == "State" ? "'borderColorArray':['#2e8b58']" : arrays) + ",'" + name + "':'#8a2be2'}}").Artifact!.ToSvg();
        Assert.Contains("#8a2be2", svg, StringComparison.OrdinalIgnoreCase);
        var replaced = name.EndsWith("Bkg", StringComparison.Ordinal) || name.EndsWith("Background", StringComparison.Ordinal) ? "#2e8b57" : "#2e8b58";
        Assert.DoesNotContain(replaced, svg, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Packet", "packet.labelColor")]
    [InlineData("TreeView", "treeView.descriptionColor")]
    [InlineData("Venn", "vennTitleTextColor")]
    public void NamedTextAndLineColoursStayAboveAHostTheme(string kind, string name) {
        var parts = name.Split('.'); var value = parts.Length == 1 ? "'" + name + "':'#8a2be2'" : "'" + parts[0] + "':{'" + parts[1] + "':'#8a2be2'}";
        var artifact = Render(kind, "{'themeVariables':{" + value + "}}", new MermaidPresentationOptions { Theme = VisualTheme.Graphite() }).Artifact!;
        Assert.Contains("#8a2be2", artifact.ToSvg(), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("GitGraph", "git1")]
    [InlineData("Timeline", "cScale1")]
    [InlineData("MindMap", "cScale1")]
    public void ANamedSlotColourIsNotRepeatedByAShortPresetCycle(string kind, string name) {
        var model = Render(kind, "{'theme':'redux','themeVariables':{'" + name + "':'#8a2be2'}}").Artifact!.Model;
        var theme = model is TopologyChart topology ? topology.Theme : ((ChartForgeX.VisualBlocks.IVisualBlock)model!).Options.Theme;
        var palette = theme.Resolve(ThemeMode.Light).Palette;
        Assert.Equal(ChartColor.FromHex("#8a2be2"), palette[1]); Assert.Single(palette, color => color == ChartColor.FromHex("#8a2be2"));
    }

    [Fact]
    public void DarkJourneysDrawAuthoredTints() => Assert.Contains("#8a2be2",
        Render("Journey", "{'theme':'redux-dark-color','themeVariables':{'bkgColorArray':['#8a2be2']}}").Artifact!.ToSvg(), StringComparison.OrdinalIgnoreCase);

    [Fact]
    public void AHostThemeReplacesSharedColourArrays() {
        const string arrays = "{'theme':'redux-color','themeVariables':{'bkgColorArray':['#8a2be2'],'borderColorArray':['#2e8b57']}}";
        Assert.Contains("#8a2be2", Render("Class", arrays).Artifact!.ToSvg(), StringComparison.OrdinalIgnoreCase);
        var hosted = Render("Class", arrays, new MermaidPresentationOptions { Theme = VisualTheme.Graphite() }).Artifact!.ToSvg();
        Assert.DoesNotContain("#8a2be2", hosted, StringComparison.OrdinalIgnoreCase); Assert.DoesNotContain("#2e8b57", hosted, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Timeline", "bkgColorArray")]
    [InlineData("State", "bkgColorArray")]
    [InlineData("GitGraph", "bkgColorArray")]
    [InlineData("Venn", "bkgColorArray")]
    [InlineData("Journey", "borderColorArray")]
    public void AnArrayTheFamilyDoesNotDrawIsReported(string kind, string name) =>
        Assert.Contains(Render(kind, "{'theme':'redux-color','themeVariables':{'" + name + "':['#8a2be2']}}").Diagnostics,
            item => item.Code == MermaidDiagnosticCodes.UnsupportedConfiguration && item.Message.Contains(name, StringComparison.Ordinal));

    [Fact]
    public void AuthoredArrayColoursAreNotAdjustedForContrast() {
        var block = Assert.IsType<ChartForgeX.VisualBlocks.TimelineDiagramBlock>(Render("Timeline",
            "{'theme':'redux-color','themeVariables':{'borderColorArray':['#fefefe']}}").Artifact!.Model);
        Assert.Equal(ChartColor.FromHex("#fefefe"), block.Options.Theme.Resolve(ThemeMode.Light).Palette[0]);
    }

    [Fact]
    public void SecondaryColourFillsTheCardOnlyWithoutAnOpaqueBackground() {
        ChartColor Card(string variables) => Assert.IsType<Chart>(Render("Pie", "{'themeVariables':{" + variables + "}}").Artifact!.Model)
            .Options.Theme.Resolve(ThemeMode.Light).ElevatedSurface;
        Assert.Equal(ChartColor.FromHex("#ddeeff"), Card("'secondaryColor':'#ddeeff'"));
        Assert.Equal(ChartColor.FromHex("#fafaf0"), Card("'secondaryColor':'#ddeeff','background':'#fafaf0'"));
    }

    [Fact]
    public void TodayLineColourReachesTheScheduleOptions() {
        var chart = Assert.IsType<Chart>(Render("Gantt", "{'themeVariables':{'todayLineColor':'#8a2be2'}}").Artifact!.Model);
        Assert.Equal(ChartColor.FromHex("#8a2be2"), chart.Options.Gantt.TodayStyle!.Color);
    }

    [Fact]
    public void DerivedRolesMatchTheReferenceRelease() {
        var path = Path.Combine(TestRepository.Root, "ChartForgeX.Tests", "Fixtures", "Mermaid", "theme-roles.expected.json");
        using var expected = JsonDocument.Parse(File.ReadAllText(path)); var differences = new List<string>();
        foreach (var entry in expected.RootElement.EnumerateArray()) {
            var theme = entry.GetProperty("theme").GetString()!; var variables = entry.GetProperty("variables").GetRawText().Replace('"', '\'');
            var document = Render("Pie", "{'theme':'" + theme + "','themeVariables':" + variables + "}").Document!;
            var roles = ResolvedRoles(document, theme);
            foreach (var role in entry.GetProperty("colors").EnumerateObject()) {
                var want = ChartColor.FromHex(role.Value.GetString()!);
                if (!roles.TryGetValue(role.Name, out var actual)) { differences.Add(theme + " " + variables + " " + role.Name + ": missing"); continue; }
                if (Math.Abs(actual.R - want.R) > 1 || Math.Abs(actual.G - want.G) > 1 || Math.Abs(actual.B - want.B) > 1 || Math.Abs(actual.A - want.A) > 1)
                    differences.Add(theme + " " + variables + " " + role.Name + ": " + actual + " instead of " + want);
            }
        }
        Assert.True(differences.Count == 0, differences.Count + "\n" + string.Join("\n", differences));
    }

    [Fact]
    public void AnUnthemedCynefinKeepsItsModeColoursOnATransparentCanvas() {
        const string source = "cynefin-beta\ncomplex\n\"Discover\"\n";
        foreach (var (mode, expected) in new[] { (ThemeMode.Light, "#E8F5E9"), (ThemeMode.Dark, "#1B5E20") }) {
            var result = MermaidRenderer.Render(source, new MermaidRenderOptions { Presentation = new MermaidPresentationOptions { Theme = VisualTheme.TransparentOverlay(), ThemeMode = mode } });
            var domain = Assert.IsType<TopologyChart>(result.Artifact!.Model).PathDecorations.Single(item => item.Id == "cynefin-background-complex");
            Assert.Equal(ChartColor.FromHex(expected), domain.Fill!.Value.WithAlpha(255));
        }
    }

    [Theory]
    [InlineData("Class", "mainBkg")]
    [InlineData("EntityRelationship", "mainBkg")]
    [InlineData("State", "stateBkg")]
    [InlineData("UseCase", "usecaseBkg")]
    [InlineData("Requirement", "requirementBackground")]
    [InlineData("C4", "personBkg")]
    [InlineData("Flowchart", "mainBkg")]
    public void AnAuthoredFillKeepsReadableTextUnderAHostTheme(string kind, string name) {
        var host = new MermaidPresentationOptions { Theme = VisualTheme.Graphite(), ThemeMode = ThemeMode.Dark };
        var chart = Assert.IsType<TopologyChart>(Render(kind, "{'themeVariables':{'" + name + "':'#ffffde','primaryTextColor':'#333333'}}", host).Artifact!.Model);
        var filled = chart.Nodes.Where(node => node.BackgroundColor == ChartColor.FromHex("#ffffde")).ToArray(); Assert.NotEmpty(filled);
        var foreground = chart.Theme.Resolve(ThemeMode.Dark).Foreground;
        Assert.All(filled, node => Assert.True(ChartForgeX.Rendering.ChartColorMath.ContrastRatio(node.LabelColor ?? foreground, node.BackgroundColor!.Value) >= 4.5));
    }

    [Theory]
    [InlineData("Block")]
    [InlineData("Railroad")]
    public void AnAuthoredBlockFillKeepsReadableTextUnderAHostTheme(string kind) {
        var host = new MermaidPresentationOptions { Theme = VisualTheme.Graphite(), ThemeMode = ThemeMode.Dark };
        var svg = Render(kind, "{'themeVariables':{'mainBkg':'#ffffde'}}", host).Artifact!.ToSvg();
        Assert.Contains("#ffffde", svg, StringComparison.OrdinalIgnoreCase);
        var role = kind == "Block" ? "block-layout-node-label" : "railroad-symbol-label";
        Assert.Contains(System.Text.RegularExpressions.Regex.Matches(svg, "<text[^>]*" + role + "[^>]*>"), label => label.Value.Contains("fill=\"" + ChartForgeX.Rendering.ChartColorMath.AccessibleTextOnBackground(ChartColor.FromHex("#ffffde")).ToCss() + "\"", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAuthoredKanbanBorderNeedsNoPreset(bool hosted) {
        var host = hosted ? new MermaidPresentationOptions { Theme = VisualTheme.Graphite() } : null;
        var chart = Assert.IsType<TopologyChart>(Render("Kanban", "{'themeVariables':{'nodeBorder':'#123456'}}", host).Artifact!.Model);
        Assert.NotEmpty(chart.Nodes); Assert.All(chart.Nodes, node => Assert.Equal(ChartColor.FromHex("#123456"), node.BorderColor));
    }

    [Fact]
    public void ATranslucentFillOnATransparentCanvasKeepsTheHostText() {
        var host = new MermaidPresentationOptions { Theme = VisualTheme.TransparentOverlay(), ThemeMode = ThemeMode.Dark };
        var chart = Assert.IsType<TopologyChart>(Render("Class", "{'themeVariables':{'mainBkg':'#ffffff01'}}", host).Artifact!.Model);
        Assert.All(chart.Nodes, node => { Assert.NotNull(node.BackgroundColor); Assert.Null(node.LabelColor); });
    }

    [Fact]
    public void AnAuthoredRailroadTextAndFillPairIsKept() {
        var svg = Render("Railroad", "{'themeVariables':{'mainBkg':'#ffffff','primaryTextColor':'#7a7a7a'}}").Artifact!.ToSvg();
        Assert.Contains(System.Text.RegularExpressions.Regex.Matches(svg, "<text[^>]*railroad-symbol-label[^>]*>"), label => label.Value.Contains("fill=\"#7A7A7A\"", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void AnAuthoredSubgraphFillKeepsAReadableTitleUnderAHostTheme() {
        var host = new MermaidPresentationOptions { Theme = VisualTheme.Graphite(), ThemeMode = ThemeMode.Dark };
        var chart = Assert.IsType<TopologyChart>(Render("EntityRelationship", "{'themeVariables':{'clusterBkg':'#ffffde'}}", host).Artifact!.Model);
        Assert.True(ChartForgeX.Rendering.ChartColorMath.ContrastRatio(Assert.Single(chart.Groups).LabelColor!.Value, ChartColor.FromHex("#ffffde")) >= 4.5);
    }

    [Fact]
    public void ATransparentLightCanvasDarkensDerivedPaletteColours() {
        var chart = Assert.IsType<TopologyChart>(Render("MindMap", "{'theme':'forest','themeVariables':{'background':'transparent'}}").Artifact!.Model);
        Assert.All(chart.Theme.Resolve(ThemeMode.Light).Palette, color => Assert.True(ChartForgeX.Rendering.ChartColorMath.ContrastRatio(color, ChartColor.White) >= 1.95));
    }

    [Fact]
    public void QuadrantPointsStayVisibleOnAuthoredRegions() {
        var chart = Assert.IsType<Chart>(Render("Quadrant", "{'theme':'forest','themeVariables':{'quadrant1Fill':'#101820','quadrant2Fill':'#101820','quadrant3Fill':'#101820','quadrant4Fill':'#101820'}}").Artifact!.Model);
        Assert.True(ChartForgeX.Rendering.ChartColorMath.ContrastRatio(chart.Series[0].Markers.Fill!.Value, ChartColor.FromHex("#101820")) >= 3);
    }

    [Theory]
    [InlineData("Gantt", "taskBkgColor")]
    public void AnInvalidFamilyColourIsAnError(string kind, string name) {
        var result = Render(kind, "{'themeVariables':{'" + name + "':'var(--brand)'}}");
        Assert.Contains(result.Diagnostics, item => item.Code == MermaidDiagnosticCodes.InvalidConfiguration); Assert.Null(result.Artifact);
    }

    [Theory]
    [InlineData("Class", "forest")]
    [InlineData("Timeline", "neo-dark")]
    [InlineData("Pie", "redux-dark")]
    public void DerivedPaletteColoursStayVisibleOnTheirCanvas(string kind, string theme) {
        var model = Render(kind, "{'theme':'" + theme + "'}").Artifact!.Model;
        var colors = model is Chart chart ? chart.Options.Theme.Resolve(chart.Options.ThemeMode) : model is TopologyChart topology
            ? topology.Theme.Resolve(topology.ThemeMode) : ((ChartForgeX.VisualBlocks.IVisualBlock)model!).Options.Theme.Resolve(ThemeMode.Light);
        Assert.All(colors.Palette, color => Assert.True(ChartForgeX.Rendering.ChartColorMath.ContrastRatio(color, colors.ElevatedSurface) >= 1.2));
    }

    [Theory]
    [InlineData("Flowchart", "'look':'classic','layout':'dagre'", null)]
    [InlineData("Class", "'look':'neo','class':{'defaultRenderer':'dagre-wrapper'}", null)]
    [InlineData("MindMap", "'layout':'tidy-tree'", null)]
    [InlineData("Pie", "'look':'handDrawn'", MermaidDiagnosticCodes.UnsupportedConfiguration)]
    [InlineData("Flowchart", "'layout':'elk'", MermaidDiagnosticCodes.UnsupportedLayout)]
    [InlineData("Class", "'layout':'tidy-tree'", MermaidDiagnosticCodes.UnsupportedLayout)]
    [InlineData("State", "'state':{'defaultRenderer':'elk'}", MermaidDiagnosticCodes.UnsupportedLayout)]
    [InlineData("Pie", "'theme':'corporate'", MermaidDiagnosticCodes.UnsupportedConfiguration)]
    [InlineData("Kanban", "'themeVariables':{'cScalePeer1':'red'}", MermaidDiagnosticCodes.UnsupportedConfiguration)]
    public void LookAndLayoutMapToTheNativeDrawingOrAreReported(string kind, string settings, string? code) {
        var plain = Render(kind, string.Empty); var result = Render(kind, "{" + settings + "}");
        Assert.False(result.HasErrors); Assert.Equal(plain.Artifact!.ToPng(), result.Artifact!.ToPng());
        if (code == null) Assert.Empty(result.Diagnostics); else Assert.Equal(code, Assert.Single(result.Diagnostics).Code);
    }
}
