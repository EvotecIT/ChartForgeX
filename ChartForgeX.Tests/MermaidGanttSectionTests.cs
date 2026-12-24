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
            Assert.Equal(3, Role("schedule-row-label").Count(label => Text(label).Length > 0));
        }
    }
}
