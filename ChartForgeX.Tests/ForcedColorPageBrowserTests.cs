using System.Text.Json;
using ChartForgeX.Primitives;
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
            "quiet" => QuietStates(),
            "scatter" => new Chart().Title("Orders"),
            _ => new Chart().Title("Orders").XLabels("Mon", "Tue", "Wed", "Thu", "Fri")
        };
        chart.Size(700, 320);
        if (kind is "gauge" or "donut" or "states" or "quiet") return chart;
        for (var index = 0; index < 4; index++) {
            var points = ChartPoints.FromValues(6 + 3 * index, 8 + 2 * index, 5 + 4 * index, 9 + 3 * index, 7 + 4 * index);
            _ = kind switch {
                "line" => chart.Line("Site " + index, points),
                "stacked" => chart.StackedArea("Site " + index, points),
                "area" => chart.Area("Site " + index, points),
                "steparea" => chart.StepArea("Site " + index, points),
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
    [InlineData("quiet", false)]
    [InlineData("area", false)]
    [InlineData("steparea", false)]
    [InlineData("bar", true)]
    [InlineData("line", true)]
    [InlineData("stacked", true)]
    [InlineData("scatter", true)]
    [InlineData("states", true)]
    [InlineData("quiet", true)]
    [InlineData("area", true)]
    [InlineData("steparea", true)]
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
        if (Environment.GetEnvironmentVariable("CFX_BROWSER_CAPTURE_DIRECTORY") is { Length: > 0 } captures) {
            Directory.CreateDirectory(captures);
            await session.Page.ScreenshotAsync(new() { Path = Path.Combine(captures, "forced-page-" + kind + (asData ? "-data" : "-widths") + ".png") });
        }
        if (kind is "area" or "steparea") await AssertEveryLineShowsAsync(session.Page);
        // A gauge has one value on an open track; the others have as many looks as series, slices or states.
        Assert.Equal(kind switch { "gauge" => 1, "quiet" => 3, _ => 4 }, looks.Distinct);
        // Without forced colours nothing of this shows, also when the reader switches while the page is open.
        await session.Page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.None });
        Assert.Equal(0, (await LooksAsync(session.Page)).Distinct);
        await session.Page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
        Assert.Equal(looks.Distinct, (await LooksAsync(session.Page)).Distinct);
        AssertNoConsoleErrors(session);
    }

    private static Chart QuietStates() {
        var start = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        ChartStateCategory[] states = {
            new("up", "Up", ChartColor.FromHex("#0CA30C"), emphasis: ChartStateEmphasis.Quiet),
            new("slow", "Slow", ChartColor.FromHex("#EDA100"), emphasis: ChartStateEmphasis.Quiet),
            new("down", "Down", ChartColor.FromHex("#D03B3B"))
        };
        return new Chart().Title("Service health").Size(700, 220).StateCategories(states).StateTimelineLane("API", new[] {
            new ChartStateTimelineSegment(start, start.AddHours(8), "up"), new ChartStateTimelineSegment(start.AddHours(8), start.AddHours(16), "slow"),
            new ChartStateTimelineSegment(start.AddHours(16), start.AddHours(24), "down")
        });
    }

    // Hiding a line has to change the picture clearly along its course, which it doesn't where another series covers it.
    private static async Task AssertEveryLineShowsAsync(IPage page) {
        var lines = await page.EvaluateAsync<int>("""
            () => {
              const svg = [...document.querySelectorAll('svg')].find(node => node.getBoundingClientRect().width > 100);
              window.seriesLines = [...svg.querySelectorAll('path')].filter(node => !node.closest('defs') && node.getBoundingClientRect().width > 200
                && getComputedStyle(node).fill === 'none' && parseFloat(getComputedStyle(node).strokeWidth) === 2);
              return seriesLines.length;
            }
            """);
        Assert.Equal(4, lines);
        var all = Convert.ToBase64String(await page.ScreenshotAsync());
        for (var index = 0; index < lines; index++) {
            await page.EvaluateAsync("index => { seriesLines[index].style.visibility = 'hidden'; }", index);
            var without = Convert.ToBase64String(await page.ScreenshotAsync());
            await page.EvaluateAsync("index => { seriesLines[index].style.visibility = ''; }", index);
            var changed = await page.EvaluateAsync<int>("""
                async pictures => {
                  const [a, b] = await Promise.all(pictures.map(async picture => {
                    const image = new Image(); image.src = 'data:image/png;base64,' + picture; await image.decode();
                    const canvas = Object.assign(document.createElement('canvas'), { width: image.width, height: image.height }), context = canvas.getContext('2d');
                    context.drawImage(image, 0, 0); return context.getImageData(0, 0, image.width, image.height).data;
                  }));
                  let count = 0;
                  for (let at = 0; at < a.length; at += 4) if (Math.abs(a[at] - b[at]) > 80) count++;
                  return count;
                }
                """, new[] { all, without });
            Assert.True(changed > 150, $"Line {index} shows on {changed} pixels only; another series covers it.");
        }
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
                  const last = pattern.lastElementChild;
                  if (last.getAttribute('fill') !== 'CanvasText' && last.getAttribute('stroke') !== 'CanvasText') continue; // A state's own hatch.
                  const own = pattern.closest('svg');
                  if (getComputedStyle(own).display === 'none' || own.parentElement.getClientRects().length === 0) missing.push(texture[1]);
                  filled.add(pattern.lastElementChild.getAttribute('d') + pattern.getAttribute('width'));
                } else if (active && style.fill === ink) filled.add(style.fillOpacity === '1' ? 'solid' : 'tint');
                if (active && style.fill === 'none' && style.stroke === ink && style.strokeWidth !== '0px') looks.add(style.strokeDasharray);
              }
              if (filled.has('tint')) filled.delete('solid'); // The markers on tinted and textured areas are plain ink.
              const dashes = [...looks].filter(dash => dash !== 'none').length;
              return { distinct: !active ? [...filled].length : dashes > 1 && filled.size <= 1 ? looks.size : filled.size, missing };
            }
            """);
        return (found.GetProperty("distinct").GetInt32(), found.GetProperty("missing").EnumerateArray().Select(item => item.GetString()!).ToArray());
    }
}
