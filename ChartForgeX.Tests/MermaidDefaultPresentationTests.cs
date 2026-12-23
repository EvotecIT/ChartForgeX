using System.Xml.Linq;
using ChartForgeX.Mermaid;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>What a source that says nothing about its direction, heading or colours gets.</summary>
public sealed class MermaidDefaultPresentationTests {
    [Theory]
    [InlineData("classDiagram", "A <|-- B", null, TopologyLayoutDirection.TopToBottom)]
    [InlineData("classDiagram", "A <|-- B", "LR", TopologyLayoutDirection.LeftToRight)]
    [InlineData("erDiagram", "A ||--o{ B : has", null, TopologyLayoutDirection.TopToBottom)]
    [InlineData("erDiagram", "A ||--o{ B : has", "LR", TopologyLayoutDirection.LeftToRight)]
    [InlineData("stateDiagram-v2", "A --> B", null, TopologyLayoutDirection.TopToBottom)]
    [InlineData("stateDiagram-v2", "A --> B", "RL", TopologyLayoutDirection.RightToLeft)]
    [InlineData("requirementDiagram", "element A {\ntype: simulation\n}\nelement B {\ntype: simulation\n}\nA - traces -> B", null, TopologyLayoutDirection.TopToBottom)]
    public void Direction_DefaultsToMermaidsUnlessTheSourceStatesOne(string header, string body, string? authored, TopologyLayoutDirection expected) {
        var document = MermaidRenderer.Render(header + "\n" + (authored == null ? "" : "direction " + authored + "\n") + body).Document;
        var chart = document switch {
            MermaidClassDocument classes => classes.ToTopologyChart(),
            MermaidEntityRelationshipDocument entities => entities.ToTopologyChart(),
            MermaidStateDocument states => states.ToTopologyChart(),
            _ => ((MermaidRequirementDocument)document!).ToTopologyChart()
        };

        Assert.Equal(expected, chart.LayoutDirection);
    }

    [Theory]
    [InlineData("flowchart TB\nA --> B", "flowchart")]
    [InlineData("classDiagram\nA <|-- B", "class")]
    [InlineData("sequenceDiagram\nA->>B: Hello", "sequence")]
    [InlineData("pie\n\"One\": 3", "pie")]
    [InlineData("mindmap\n  Root\n    Leaf", "Root")]
    public void UntitledSource_DrawsNoHeadingButKeepsAnAccessibleName(string source, string family) {
        var untitled = Svg(source);
        var titled = Svg("---\ntitle: Quarterly plan\n---\n" + source);

        Assert.DoesNotContain(Texts(untitled), text => text.StartsWith("Mermaid", StringComparison.Ordinal));
        Assert.Contains(family, AccessibleName(untitled), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Quarterly plan", Texts(titled));
        Assert.Contains("Quarterly plan", AccessibleName(titled));
        if (family != "pie") Assert.True(ContentTop(untitled) < ContentTop(titled), "An absent heading still takes up space.");
    }

    [Theory]
    [InlineData(ThemeMode.Light)]
    [InlineData(ThemeMode.Dark)]
    public void SequenceLifelines_AreVisibleAndQuieterThanMessages(ThemeMode mode) {
        var options = new MermaidRenderOptions { Presentation = new MermaidPresentationOptions { ThemeMode = mode } };
        var svg = XDocument.Parse(MermaidRenderer.Render("sequenceDiagram\nAlice->>Bob: Hello", options).Artifact!.ToSvg());
        var canvas = Color(svg.Descendants().First(element => Role(element) == "background"), "fill");
        var lifeline = Line(svg, "sequence-lifeline");
        var message = Line(svg, "sequence-message-line");

        Assert.True(ChartColorMath.ContrastRatio(Color(lifeline, "stroke"), canvas) >= 3, "A lifeline needs 3:1 against its canvas.");
        Assert.True(Width(message) > Width(lifeline), "Messages lead the lifelines.");
    }

    /// <summary>A fill the source states keeps its text readable in both modes; a text colour it states is drawn as written.</summary>
    [Theory]
    [InlineData("flowchart LR\nn1[Pale]\nn2[(Deep)]\nstyle n1 fill:#eef\nstyle n2 fill:#123")]
    [InlineData("%%{init: {'theme': 'dark'}}%%\nflowchart LR\nn1[Pale]\nn2[Deep]\nstyle n1 fill:#eef\nstyle n2 fill:#123")]
    [InlineData("classDiagram\nclass Pale\nclass Deep\nstyle Pale fill:#eef\nstyle Deep fill:#123")]
    [InlineData("stateDiagram-v2\nstate Pale\nstate Deep\nclassDef p fill:#eef\nclassDef d fill:#123\nclass Pale p\nclass Deep d")]
    public void AuthoredFill_KeepsItsLabelReadable(string source) {
        foreach (var mode in new[] { ThemeMode.Light, ThemeMode.Dark }) {
            var svg = XDocument.Parse(Render(source, mode).ToSvg());
            foreach (var (label, fill) in new[] { ("Pale", "#EEEEFF"), ("Deep", "#112233") })
                Assert.True(ChartColorMath.ContrastRatio(Ink(svg, label), ChartColor.FromHex(fill)) >= 4.5, label + " " + mode + " " + Ink(svg, label).ToHex());
        }
        var authored = XDocument.Parse(Render("flowchart LR\nn1[Pale]\nstyle n1 fill:#eef,color:#ccd", ThemeMode.Dark).ToSvg());
        Assert.Equal("#CCCCDD", Ink(authored, "Pale").ToHex(), ignoreCase: true);
    }

    [Fact]
    public void RequirementText_IsShownWholeAndWrapsAtABoundedWidth() {
        const string sentence = "Every user signs in with a second factor before the console shows customer data, and the session ends after fifteen idle minutes.";
        static string Source(string text) => "requirementDiagram\nrequirement login {\n id: \"R-1\"\n text: \"" + text + "\"\n risk: High\n verifymethod: Test\n}";
        foreach (var text in new[] { "Users must authenticate.", sentence, sentence + " " + sentence + " " + sentence }) {
            var drawn = string.Join(" ", Texts(Svg(Source(text))));
            Assert.Contains(text, drawn);
            Assert.DoesNotContain("…", drawn);
            var card = Assert.Single(((MermaidRequirementDocument)MermaidRenderer.Render(Source(text)).Document!).ToTopologyChart().Prepare().LayoutChart.Nodes);
            Assert.InRange(card.Width, 170, 330);
        }
    }

    private static VisualArtifact Render(string source, ThemeMode mode) =>
        MermaidRenderer.Render(source, new MermaidRenderOptions { Presentation = new MermaidPresentationOptions { ThemeMode = mode } }).Artifact!;
    private static ChartColor Ink(XDocument svg, string label) =>
        Color(svg.Descendants().Single(element => element.Name.LocalName == "text" && element.Value == label), "fill");
    private static XElement Line(XDocument svg, string role) =>
        svg.Descendants().First(element => element.AncestorsAndSelf().Any(owner => Role(owner) == role) && element.Attribute("stroke") is { } stroke && stroke.Value.StartsWith('#'));
    private static string? Role(XElement element) => (string?)element.Attribute("data-cfx-role");
    private static double Width(XElement line) => double.Parse(line.Attribute("stroke-width")!.Value, System.Globalization.CultureInfo.InvariantCulture);
    private static ChartColor Color(XElement element, string name) => ChartColor.FromHex(element.Attribute(name)!.Value);

    private static XDocument Svg(string source) => XDocument.Parse(MermaidRenderer.Render(source).Artifact!.ToSvg());
    private static double ContentTop(XDocument svg) => svg.Descendants()
        .Where(element => element.Name.LocalName == "text" && element.Value != "Quarterly plan" && element.Attribute("y") != null)
        .Min(element => double.Parse(element.Attribute("y")!.Value, System.Globalization.CultureInfo.InvariantCulture));
    private static string AccessibleName(XDocument svg) => svg.Root!.Elements().First(element => element.Name.LocalName == "title").Value;
    private static List<string> Texts(XDocument svg) => svg.Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value).ToList();
}
