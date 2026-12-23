using System.Net;
using System.Text.RegularExpressions;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Mermaid;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using ChartForgeX.VisualArtifacts;
using Xunit;

namespace ChartForgeX.Tests;

/// <summary>Flow and sequence fragments inside a host page: ids, names, frame, size, fonts and the viewer's colour scheme.</summary>
public sealed class InteractiveDiagramFragmentTests {
    [Fact]
    public void AnIdScopeKeepsRepeatedDiagramsApart() {
        foreach (var render in new Func<string, string>[] {
            scope => Reset().ToInteractiveHtmlFragment(configure: options => options.IdScope = scope),
            scope => Release().ToInteractiveHtmlFragment(configure: options => options.IdScope = scope)
        }) {
            var first = Ids(render("first")); var second = Ids(render("second"));
            Assert.NotEmpty(first);
            Assert.Equal(first.Count, second.Count);
            Assert.Empty(first.Intersect(second));
            foreach (var html in new[] { render("first"), render("second") }) {
                var ids = Ids(html);
                foreach (Match reference in Regex.Matches(Svg(html), "(?:url\\(|href=\")#([^)\"]+)")) Assert.Contains(reference.Groups[1].Value, ids);
            }
        }
    }

    [Fact]
    public void TheAccessibleNameComesFromTheOptionThenTheModelThenTheTitle() {
        var sequence = Reset();
        Assert.Equal("Password reset", Name(sequence.ToInteractiveHtmlFragment()));
        sequence.Accessibility.Name = "How a password is reset";
        Assert.Equal("How a password is reset", Name(sequence.ToInteractiveHtmlFragment()));
        var html = sequence.ToInteractiveHtmlFragment(configure: options => options.AccessibleName = "Reset & sign in");
        Assert.Equal("Reset & sign in", Name(html));
        // The SVG is announced with the same name, and the visible heading keeps the title.
        Assert.Matches("<svg[^>]*aria-label=\"Reset &amp; sign in\"|<title[^>]*>Reset &amp; sign in</title>", html);
        Assert.Contains(">Password reset</h2>", html);

        var flow = Release(); flow.Title = string.Empty;
        Assert.Equal("release", Name(flow.ToInteractiveHtmlFragment()));
        Assert.Equal("Release steps", Name(flow.ToInteractiveHtmlFragment(configure: options => options.AccessibleName = "Release steps")));
    }

    [Fact]
    public void AHostCanLeaveOutTheTitleAndTheCard() {
        var html = Reset().ToInteractiveHtmlFragment();
        Assert.Contains("<h2", html);
        Assert.DoesNotContain("data-cfx-diagram-card=", Section(html));

        html = Reset().ToInteractiveHtmlFragment(configure: options => { options.ShowTitle = false; options.ShowCard = false; });
        Assert.DoesNotContain("<h2", html);
        Assert.Contains("data-cfx-diagram-card=\"false\"", Section(html));
        Assert.Equal("Password reset", Name(html));
    }

    [Fact]
    public void ASequenceTallerThanItsAuthoredHeightGrows() {
        var sequence = SequenceArtifact.Create("tall").AddParticipant("a", "A").AddParticipant("b", "B");
        for (var index = 1; index <= 20; index++) sequence.AddMessage("a", "b", "Message " + index);
        sequence.Height = 200;
        var context = new VisualRenderContext(new VisualLayoutOptions(new VisualSize(900, 300)));
        foreach (var html in new[] { sequence.ToInteractiveHtmlFragment(), sequence.ToInteractiveHtmlFragment(context) }) {
            Assert.Contains(">Message 20<", html);
            var height = double.Parse(Regex.Match(html, "<svg[^>]*\\sheight=\"([^\"]+)\"").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            Assert.True(height > 800, "The drawing grew to " + height + ".");
        }
        // A fixed static viewport still reports that the sequence does not fit.
        Assert.Throws<NotSupportedException>(() => sequence.Prepare(context));
    }

    [Fact]
    public void AFontOverThePortableLimitStillDrawsAnInteractiveDiagram() {
        // The same font file the portable document refuses; pages embed only what they draw.
        var path = Path.Combine(Path.GetTempPath(), "cfx-large-font-" + Guid.NewGuid().ToString("N") + ".ttf");
        try {
            var font = File.ReadAllBytes(BundledFont());
            Array.Resize(ref font, 3 * 1024 * 1024);
            File.WriteAllBytes(path, font);
            var context = new VisualRenderContext(new VisualLayoutOptions(new VisualSize(900, 400)), font: new FontSpec { FilePath = path });
            Assert.Throws<NotSupportedException>(() => Release().Prepare(context).ToArtifact("release", VisualArtifactKind.Flow).ToInterchangeEnvelope());
            var html = Release().ToInteractiveHtmlFragment(context);
            Assert.Contains("Publish", Section(html));
            Assert.InRange(html.Length, 1, 2 * 1024 * 1024);
        } finally { File.Delete(path); }
    }

    [Fact]
    public void AnAutoSequenceFollowsThePageAndKeepsAuthoredColours() {
        var sequence = Reset();
        sequence.Participants[0].Fill = ChartColor.FromHex("#FFCC00");
        sequence.Messages[0].Color = VisualTheme.Graphite().Resolve(ThemeMode.Light).Accent;
        var svg = Svg(sequence.ToInteractiveHtmlFragment());
        Assert.Contains("stroke=\"var(--cfx-auto-color-accent-base, #2557D6)\"", svg);
        Assert.Contains("fill=\"var(--cfx-auto-color-text-primary, #16181C)\"", svg);
        Assert.Contains("fill=\"#FFCC00\"", svg);
        // An authored colour stays literal even when it equals a theme colour.
        Assert.Contains("stroke=\"#2557D6\"", svg);

        // The same request through an explicit context follows too; explicit modes write literals.
        var layout = new VisualLayoutOptions(new VisualSize(900, 500));
        Assert.Contains("--cfx-auto-", Svg(sequence.ToInteractiveHtmlFragment(new VisualRenderContext(layout, themeMode: ThemeMode.Auto))));
        foreach (var mode in new[] { ThemeMode.Light, ThemeMode.Dark }) {
            var html = sequence.ToInteractiveHtmlFragment(new VisualRenderContext(layout, themeMode: mode));
            Assert.DoesNotContain("var(", Svg(html));
            Assert.DoesNotContain("data-cfx-auto-theme=", Section(html));
        }
        // Static output has no viewer.
        Assert.DoesNotContain("--cfx-auto-", sequence.ToSvg());
    }

    [Fact]
    public void AnAutoFlowFollowsThePage() {
        var layout = new VisualLayoutOptions(new VisualSize(900, 400));
        var html = Release().ToInteractiveHtmlFragment(new VisualRenderContext(layout, themeMode: ThemeMode.Auto));
        Assert.Contains("data-cfx-auto-theme=", Section(html));
        Assert.Contains("var(--cfx-auto-color-text-primary", Svg(html));
        Assert.DoesNotContain("var(", Svg(Release().ToInteractiveHtmlFragment(new VisualRenderContext(layout, themeMode: ThemeMode.Light))));
        Assert.DoesNotContain("var(", Svg(Release().ToInteractiveHtmlFragment()));
    }

    [Fact]
    public void AnAuthoredFlowColourStaysAsWrittenWhenItEqualsAThemeColour() {
        var accent = VisualTheme.Graphite().Resolve(ThemeMode.Light).Accent;
        var flow = Release(); flow.Steps[0].Color = accent; flow.Connectors[0].Color = accent;
        var context = new VisualRenderContext(new VisualLayoutOptions(new VisualSize(900, 400)), themeMode: ThemeMode.Auto);
        int Following(FlowArtifact model) => Regex.Matches(Svg(model.ToInteractiveHtmlFragment(context)), "var\\(--cfx-auto-color-accent-base").Count;
        Assert.Contains(accent.ToCss() + "\"", Svg(flow.ToInteractiveHtmlFragment(context)), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(Following(Release()), Following(flow));
        var connector = Regex.Match(Svg(flow.ToInteractiveHtmlFragment(context)), "<path[^>]*data-cfx-role=\"topology-edge-line\"[^>]*>").Value;
        Assert.Contains("stroke=\"" + accent.ToCss() + "\"", connector, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("#00000010", "#FFFFFF10", "#000000", true)] // the badge is nearly the colour of the card
    [InlineData("#000099", "#000088", "#FFFFFF", false)] // both fills need white, so the number never switches
    [InlineData("#000099", "#FFEE88", "#FFFFFF", true)]
    public void ANumberIsReadableOnTheAccentOfBothModes(string light, string dark, string ink, bool switches) {
        var sequence = Mermaid(string.Empty);
        sequence.Theme = sequence.Theme.Configure(theme => { theme.Light.Accent = ChartColor.FromHex(light); theme.Dark.Accent = ChartColor.FromHex(dark); });
        var text = Regex.Match(Svg(sequence.ToInteractiveHtmlFragment()), "data-cfx-role=\"sequence-number\".*?</text>", RegexOptions.Singleline).Value;
        Assert.Contains(ink, text);
        Assert.Equal(switches, text.Contains("--cfx-auto-ink-light", StringComparison.Ordinal));
    }

    [Fact]
    public void MermaidColoursStayAsWrittenInAnAutoSequence() {
        var authored = Mermaid("%%{init: {'themeVariables': {'primaryColor': '#ffcc00'}}}%%\n");
        Assert.Equal(ThemeMode.Auto, authored.ThemeMode);
        var svg = Svg(authored.ToInteractiveHtmlFragment());
        Assert.Contains("fill=\"#FFCC00\"", svg);
        Assert.DoesNotContain("#FFCC00)", svg);
        // Text on the fixed yellow boxes and on the fixed rect keeps its dark ink; text on the card follows the page.
        Assert.Matches("data-cfx-ink-line=\"Alice\"[^>]*fill=\"#16181C\"", svg);
        Assert.Matches("data-cfx-ink-line=\"Fine\"[^>]*fill=\"#16181C\"", svg);
        Assert.Matches("data-cfx-ink-line=\"Hello\"[^>]*fill=\"var\\(--cfx-auto-color-text-primary, #16181C\\)\"", svg);

        // A complete named palette suits a light card only, also when the host asks for Auto.
        var forest = Mermaid("%%{init: {'theme': 'forest'}}%%\n"); forest.ThemeMode = ThemeMode.Auto;
        var html = forest.ToInteractiveHtmlFragment();
        Assert.DoesNotContain("var(", Svg(html));
        Assert.DoesNotContain("data-cfx-auto-theme=", Section(html));
    }

    [Fact]
    public void NumberedAndStyledSequencesNameTheirDrawnGroups() {
        var html = Mermaid(string.Empty).ToInteractiveHtmlFragment();
        var model = WebUtility.HtmlDecode(Regex.Match(html, "data-cfx-diagram-model=\"([^\"]*)\"").Groups[1].Value);
        var items = Regex.Matches(model, "\"id\":\"([^\"]+)\",\"kind\":\"[^\"]+\",\"role\":\"([^\"]+)\"");
        Assert.Equal(4, items.Count);
        foreach (Match item in items)
            Assert.Contains("data-cfx-source-id=\"" + item.Groups[1].Value + "\" data-cfx-role=\"" + item.Groups[2].Value + "\"", html);
    }

    private static SequenceArtifact Reset() {
        var sequence = SequenceArtifact.Create("reset").AddParticipant("user", "User").AddParticipant("portal", "Portal").AddParticipant("mail", "Mail")
            .AddMessage("user", "portal", "Forgot password").AddMessage("portal", "mail", "Send link").AddMessage("mail", "user", "Reset link");
        sequence.Title = "Password reset";
        return sequence;
    }

    private static FlowArtifact Release() {
        var flow = FlowArtifact.Create("release").AddStep("write", "Write").AddStep("publish", "Publish").AddConnector("write", "publish", "Approved");
        flow.Title = "Release";
        return flow;
    }

    private static SequenceArtifact Mermaid(string header) => ((MermaidSequenceDocument)new MermaidParser().Parse(header
        + "sequenceDiagram\nautonumber\nparticipant A as Alice\nparticipant B as Bob\nA->>B: Hello\nrect rgb(255, 240, 200)\nB-->>A: Fine\nend").Document!).ToSequenceArtifact();

    private static HashSet<string> Ids(string html) => new(Regex.Matches(html, "\\sid=\"([^\"]+)\"").Select(match => match.Groups[1].Value), StringComparer.Ordinal);
    private static string Section(string html) => Regex.Match(html, "<section class=\"cfx-diagram\".*?</section>", RegexOptions.Singleline).Value;
    private static string Name(string html) => WebUtility.HtmlDecode(Regex.Match(html, "<section class=\"cfx-diagram\"[^>]*?aria-label=\"([^\"]*)\"").Groups[1].Value);
    private static string Svg(string html) => Regex.Match(html, "<svg.*?</svg>", RegexOptions.Singleline).Value;
    private static string BundledFont() {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent) {
            var font = Path.Combine(folder.FullName, "ChartForgeX", "Typography", "Fonts", "Archivo.ttf");
            if (File.Exists(font)) return font;
        }
        throw new FileNotFoundException("The repository's Archivo font was not found.");
    }
}
