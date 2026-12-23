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
