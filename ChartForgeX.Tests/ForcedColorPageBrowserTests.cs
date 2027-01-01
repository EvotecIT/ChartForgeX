using System.Text.Json;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Interactivity.Html;
using Microsoft.Playwright;
using Xunit;
using static ChartForgeX.Tests.InteractiveChartBrowser;

namespace ChartForgeX.Tests;

/// <summary>A page that gives every chart colour the same ink in forced colours still shows its series apart, in both forms a page chart has.</summary>
public sealed class ForcedColorPageBrowserTests {
    private static Chart Create(string kind) {
        var chart = kind switch {
            "gauge" => new Chart().Title("Capacity").Gauge("Used", 72),
            "donut" => new Chart().Title("Share").XLabels("North", "South", "West", "East").Donut("Orders", ChartPoints.FromValues(40, 30, 20, 10)),
            "states" => ChartDataFormLayoutTests.Health(false),
            "scatter" => new Chart().Title("Orders"),
            _ => new Chart().Title("Orders").XLabels("Mon", "Tue", "Wed", "Thu", "Fri")
        };
        chart.Size(700, 320);
        if (kind is "gauge" or "donut" or "states") return chart;
        for (var index = 0; index < 4; index++) {
            var points = ChartPoints.FromValues(6 + 3 * index, 8 + 2 * index, 5 + 4 * index, 9 + 3 * index, 7 + 4 * index);
            _ = kind switch {
                "line" => chart.Line("Site " + index, points),
                "stacked" => chart.StackedArea("Site " + index, points),
                "scatter" => chart.Scatter("Site " + index, points),
                _ => chart.Bar("Site " + index, points)
            };
        }
        return chart;
    }

    [BrowserTheory]
    [InlineData("bar", false)]
    [InlineData("line", false)]
    [InlineData("stacked", false)]
    [InlineData("scatter", false)]
    [InlineData("donut", false)]
    [InlineData("gauge", false)]
    [InlineData("states", false)]
    [InlineData("bar", true)]
    [InlineData("line", true)]
    [InlineData("stacked", true)]
    [InlineData("scatter", true)]
    [InlineData("states", true)]
    public async Task SeriesStayApartWhenThePageHasOneInk(string kind, bool asData) {
        if (!Enabled || Environment.GetEnvironmentVariable(EngineVariable) is "webkit") return; // WebKit has no forced colours.
        var chart = Create(kind);
        var renderer = new HtmlChartRenderer();
        string html;
        if (asData) Assert.True(renderer.TryRenderData(chart, new HtmlWidthSetOptions(), "orders", out html));
        else html = renderer.RenderWidths(chart, "orders", 700, 360);
        // As in a page with a strict style policy: the rules come from a file, and name patterns that stand in the page.
        var strict = HtmlStrictStyles.Extract(html);
        var page = "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><link rel=\"stylesheet\" href=\"data:text/css;base64,"
            + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(strict.StyleSheet)) + "\"></head><body>" + strict.Markup
            + (asData ? "<script>" + HtmlChartDataAssets.ReaderScript.Replace("</", "<\\/") + "</script><script>" + HtmlDataChartAssets.Script.Replace("</", "<\\/") + "</script>" : string.Empty) + "</body></html>";
        await using var session = await OpenAsync(page, 760, 420, configurePageAsync: page => page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active }));
        var looks = await LooksAsync(session.Page);
        Assert.Empty(looks.Missing);
        // A gauge has one value on an open track; the others have as many looks as series, slices or states. The drawn timeline
        // keeps the quiet fourth state as an open outline.
        Assert.Equal(kind switch { "gauge" => 1, "states" when !asData => 3, _ => 4 }, looks.Distinct);
        if (Environment.GetEnvironmentVariable("CFX_BROWSER_CAPTURE_DIRECTORY") is { Length: > 0 } captures) {
            Directory.CreateDirectory(captures);
            await session.Page.ScreenshotAsync(new() { Path = Path.Combine(captures, "forced-page-" + kind + (asData ? "-data" : "-widths") + ".png") });
        }
        // Without forced colours nothing of this shows, also when the reader switches while the page is open.
        await session.Page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.None });
        Assert.Equal(0, (await LooksAsync(session.Page)).Distinct);
        await session.Page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
        Assert.Equal(looks.Distinct, (await LooksAsync(session.Page)).Distinct);
        AssertNoConsoleErrors(session);
    }

    // Each look is an ink with its texture or dash. A reference to a pattern that isn't rendered paints nothing.
    private static async Task<(int Distinct, string[] Missing)> LooksAsync(IPage page) {
        var found = await page.EvaluateAsync<JsonElement>("""
            async () => {
              await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
              const probe = document.body.appendChild(document.createElement('span'));
              probe.style.color = 'CanvasText';
              const ink = getComputedStyle(probe).color; probe.remove();
              const active = matchMedia('(forced-colors: active)').matches, looks = new Set(), missing = [], filled = new Set();
              const svg = [...document.querySelectorAll('svg')].find(node => node.getBoundingClientRect().width > 100);
              for (const node of svg.querySelectorAll('rect,path,ellipse,circle,line')) {
                if (node.closest('defs,clipPath,pattern')) continue;
                const style = getComputedStyle(node), texture = /^url\("?#([^")]+)/.exec(style.fill);
                if (texture) {
                  const pattern = document.getElementById(texture[1]);
                  if (pattern?.localName !== 'pattern') { if (active) missing.push(texture[1]); continue; }
                  if (pattern.firstElementChild.getAttribute('fill') !== 'Canvas') continue; // A state's own hatch.
                  const own = pattern.closest('svg');
                  if (getComputedStyle(own).display === 'none' || own.parentElement.getClientRects().length === 0) missing.push(texture[1]);
                  filled.add(pattern.lastElementChild.getAttribute('d') + pattern.getAttribute('width'));
                } else if (active && style.fill === ink && style.fillOpacity === '1') filled.add('solid');
                if (active && style.fill === 'none' && style.stroke === ink && style.strokeWidth !== '0px') looks.add(style.strokeDasharray);
              }
              const dashes = [...looks].filter(dash => dash !== 'none').length;
              return { distinct: !active ? [...filled].length : dashes > 1 && filled.size <= 1 ? looks.size : filled.size, missing };
            }
            """);
        return (found.GetProperty("distinct").GetInt32(), found.GetProperty("missing").EnumerateArray().Select(item => item.GetString()!).ToArray());
    }
}
