using System.Xml.Linq;
using ChartForgeX.Mermaid;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class MermaidGanttSectionTests {
    private const string Source = "gantt\ndateFormat YYYY-MM-DD\nsection Engine\nLayout pass :done, l1, 2026-09-01, 12d\n"
        + "Label placement :active, l2, after l1, 10d\nsection Surfaces\nPNG parity : s1, 2026-09-10, 14d\nEmail preview : s2, after s1, 7d\n";

    [Theory]
    [InlineData(960)] [InlineData(390)]
    public void EachSectionIsNamedOnceBesideItsBandAndRowsKeepTheirTitles(int width) {
        var parsed = new MermaidParser().ParseGantt(Source); Assert.False(parsed.HasErrors);
        var svg = XDocument.Parse(parsed.Document!.ToSvg(new MermaidGanttRenderOptions { Width = width }));
        string Text(XElement element) => string.Concat(element.Descendants().Where(child => child.Name.LocalName == "text").Select(child => child.Value));
        XElement[] Role(string role) => svg.Descendants().Where(element => (string?)element.Attribute("data-cfx-role") == role).ToArray();

        Assert.Equal(new[] { "Engine", "Surfaces" }, Role("gantt-section-label").Select(Text));
        // Wrapped titles paint one line per text element, so compare the words.
        Assert.Equal(new[] { "Layoutpass", "Labelplacement", "PNGparity", "Emailpreview" },
            Role("schedule-row-label").Select(label => Text(label).Replace(" ", string.Empty)));
        var bands = Role("gantt-section-band"); Assert.Equal(2, bands.Length);
        foreach (var label in Role("gantt-section-label").Zip(bands, (label, band) => (label, band))) {
            var text = label.label.Descendants().First(child => child.Name.LocalName == "text");
            var y = double.Parse((string)text.Attribute("y")!, System.Globalization.CultureInfo.InvariantCulture);
            var top = double.Parse((string)label.band.Attribute("y")!, System.Globalization.CultureInfo.InvariantCulture);
            var height = double.Parse((string)label.band.Attribute("height")!, System.Globalization.CultureInfo.InvariantCulture);
            Assert.InRange(y, top, top + height);
        }
    }

    [Theory]
    [InlineData("Prepare", "Prepare")] [InlineData("Infrastructure", "Infra")]
    public void ANarrowChartStillNamesASectionWhoseWordIsWiderThanItsShare(string name, string shown) {
        var source = "gantt\ndateFormat YYYY-MM-DD\nsection " + name + "\nInventory :done, inv, 2026-02-02, 5d\nPilot :active, pilot, after inv, 7d\n"
            + "section Move\nMove file servers :move, after pilot, 10d\n";
        for (var width = 320; width <= 480; width += 10) {
            var svg = XDocument.Parse(new MermaidParser().ParseGantt(source).Document!.ToSvg(new MermaidGanttRenderOptions { Width = width }));
            XElement[] Role(string role) => svg.Descendants().Where(element => (string?)element.Attribute("data-cfx-role") == role).ToArray();
            string Text(XElement element) => string.Concat(element.Descendants().Where(child => child.Name.LocalName == "text").Select(child => child.Value));

            var labels = Role("gantt-section-label").Select(Text).ToArray();
            Assert.True(labels.Length == 2, $"{width}px names {string.Join(", ", labels)}");
            Assert.StartsWith(shown.Substring(0, 3), labels[0]); Assert.Equal("Move", labels[1]);
            if (width >= 390) Assert.StartsWith(shown, labels[0]);
            Assert.All(Role("gantt-section-label"), label => Assert.True(RoomBeside(svg, label) >= 0, $"{Text(label)} is cut off at {width}px"));
            Assert.Equal(3, Role("schedule-row-label").Count(label => Text(label).Length > 0));
        }
    }

    [Theory]
    [InlineData(390)] [InlineData(960)]
    public void ASectionNameHasRoomForABrowserFontThatRunsWider(int width) {
        var svg = XDocument.Parse(new MermaidParser().ParseGantt(Source).Document!.ToSvg(new MermaidGanttRenderOptions { Width = width }));
        var label = svg.Descendants().First(element => (string?)element.Attribute("data-cfx-role") == "gantt-section-label" && element.Value.Contains("Surfaces"));
        Assert.True(RoomBeside(svg, label) >= 4);
    }

    [Fact]
    public void ALargeFontShrinksBeforeASectionNameIsShortened() {
        var chart = new MermaidParser().ParseGantt(Source.Replace("Engine", "Infrastructure")).Document!.ToChart(new MermaidGanttRenderOptions { Width = 640 });
        chart.Options.TickLabelStyle.FontSize = 24;
        var svg = XDocument.Parse(chart.ToSvg());
        var label = svg.Descendants().First(element => (string?)element.Attribute("data-cfx-role") == "gantt-section-label");
        var text = label.Descendants().First(element => element.Name.LocalName == "text");
        Assert.Equal("Infrastructure", text.Value);
        Assert.InRange(Number(text, "font-size"), 10, 23);
        Assert.True(RoomBeside(svg, label) >= 0);
    }

    private static double Number(XElement element, string name) =>
        double.Parse((string)element.Attribute(name)!, System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The space between the end of a label, measured in the font it is drawn in, and the edge that cuts it off.</summary>
    private static double RoomBeside(XDocument svg, XElement label) {
        var clip = label.AncestorsAndSelf().Select(element => (string?)element.Attribute("clip-path")).First(value => value != null)!;
        var clipped = svg.Descendants().Single(element => (string?)element.Attribute("id") == clip.Substring(5, clip.Length - 6)).Elements().Single();
        var text = label.Descendants().First(element => element.Name.LocalName == "text");
        var style = new ChartForgeX.Typography.TextStyle { FontSize = Number(text, "font-size"), Font = new ChartForgeX.Typography.FontSpec {
            Family = (string)text.Attribute("font-family")!, Weight = (int)Number(text, "font-weight") } };
        return Number(clipped, "x") + Number(clipped, "width") - Number(text, "x")
            - ChartForgeX.Typography.TextLayoutEngine.Layout(text.Value, double.MaxValue, style).Metrics.Width;
    }
}
