using ChartForgeX;
using ChartForgeX.Core;
using ChartForgeX.Html;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.Primitives;

internal static class BrowserDataExamples {
    internal static void Write(string output) {
        var script = HtmlDataChartAssets.Script.Replace("</", "<\\/");
        var page = """
            <!doctype html><html lang="en"><head><meta charset="utf-8">
            <meta name="viewport" content="width=device-width,initial-scale=1">
            <title>Orders by region</title><style>
            body{font:16px system-ui;margin:32px auto;padding:0 20px;max-width:960px;color:#334155;background:#f8fafc}
            main{background:white;border:1px solid #e2e8f0;border-radius:12px;padding:20px}
            nav{display:flex;gap:12px;align-items:center;flex-wrap:wrap}select,button{font:inherit;padding:6px 10px}
            #chart{width:100%;margin-top:16px}[role=button]:focus-visible{outline:2px solid currentColor;outline-offset:2px}
            </style></head><body><h1>Orders by region</h1><main><nav><label>Chart type <select id="kind">
            <option>line</option><option>area</option><option>bar</option><option selected>column</option>
            <option>stacked</option><option>win-loss</option><option>bullet</option></select></label>
            <button id="update">Show next period</button></nav><div id="chart"></div>
            <p id="selected" role="status">Select a mark to inspect its raw value.</p></main><script>
            __RENDERER__
            const data={type:'column',label:'Orders by region',categories:[{id:'north',label:'North'},
              {id:'south',label:'South'},{id:'west',label:'West'}],series:[
              {id:'open',name:'Open',values:[12,8,-2]},{id:'closed',name:'Closed',values:[6,10,4]}]};
            const chart=ChartForgeXRenderer.create(document.getElementById('chart'),data,{onSelect:mark=>{
              document.getElementById('selected').textContent=mark.categoryId+' · '+mark.seriesId+' · '+mark.value;
            }});
            const refresh=()=>{chart.update(data);document.getElementById('selected').textContent='Select a mark to inspect its raw value.';};
            document.getElementById('kind').onchange=event=>{data.type=event.target.value;refresh();};
            document.getElementById('update').onclick=()=>{data.series[0].values=data.series[0].values.map(value=>value+1);refresh();};
            </script></body></html>
            """;
        File.WriteAllText(Path.Combine(output, "browser-data-charts.html"), page.Replace("__RENDERER__", script));
        WriteLiveConsole(output);
    }

    // A monitoring page: .NET writes the first hour as data, the page appends results, and both charts show the same period.
    private static void WriteLiveConsole(string output) {
        var start = new DateTime(2026, 9, 21, 8, 0, 0, DateTimeKind.Utc);
        var latency = Chart.Create().Title("Response time").Size(800, 300).XAxis(x => x.TimeScale()).YAxis(y => y.Title("ms"))
            .AddLine("DC1", Enumerable.Range(0, 3600).Select(second => new ChartPoint(start.AddSeconds(second), Math.Round(40 + Math.Sin(second / 90d) * 12 + second % 7, 1))).ToArray())
            .AddLine("DC2", Enumerable.Range(0, 3600).Select(second => new ChartPoint(start.AddSeconds(second), Math.Round(55 + Math.Cos(second / 140d) * 15 + second % 5, 1))).ToArray())
            .AddHorizontalLine(80, "Limit");
        var health = Chart.Create().Title("Service health").Size(800, 260)
            .StateCategories(new ChartStateCategory("up", "Up", ChartColor.FromHex("#2F9E44")), new ChartStateCategory("down", "Down", ChartColor.FromHex("#D6336C"), ChartStatePattern.Hatched))
            .AddLaneGroup("eu", "Europe").AddLaneGroup("eu/dc", "Domain controllers", "eu")
            .AddStateTimelineLane("DC1", new[] { new ChartStateTimelineSegment(start, start.AddMinutes(60), "up") }, "eu/dc", "100%")
            .AddStateTimelineLane("DC2", new[] { new ChartStateTimelineSegment(start, start.AddMinutes(20), "up"), new ChartStateTimelineSegment(start.AddMinutes(20), start.AddMinutes(26), "down", "Restart"),
                new ChartStateTimelineSegment(start.AddMinutes(26), start.AddMinutes(60), "up") }, "eu/dc", "90%");
        var options = new HtmlWidthSetOptions { Hover = true, LiveMaximumPoints = 3600, RangeNavigation = true, RangeGroup = "servers" };
        var renderer = new HtmlChartRenderer();
        var charts = new[] { latency, health }.Select((chart, index) => renderer.TryRenderData(chart, options, "live-" + index, out var html) ? html
            : throw new InvalidOperationException("The live example must be written as data."));
        static string Inline(string source) => "<script>" + source.Replace("</", "<\\/") + "</script>";
        File.WriteAllText(Path.Combine(output, "browser-live-console.html"), "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\">"
            + "<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>Live response times</title><style>:root{color-scheme:light dark}body{font:16px system-ui;margin:24px auto;padding:0 16px;max-width:960px}"
            + HtmlChartDataAssets.HoverStyleSheet + "</style></head><body><h1>Live response times</h1><p>Drag across a chart to look at a period. Both charts follow.</p>" + string.Concat(charts)
            + Inline(HtmlChartDataAssets.ReaderScript) + Inline(HtmlChartDataAssets.HoverScript) + Inline(HtmlDataChartAssets.Script) + Inline("""
                addEventListener('DOMContentLoaded', () => {
                  const chart = ChartForgeXRenderer.get(document.querySelector('.chartforgex-data'));
                  let second = 3600;
                  setInterval(() => {
                    const instant = new Date(Date.UTC(2026, 8, 21, 8) + second * 1000).toISOString();
                    chart.append({ categories: [{ id: instant, label: instant.slice(11, 19), instant }],
                      values: { __KEYS__ } });
                    second++;
                  }, 200);
                });
                """.Replace("__KEYS__", "'" + latency.Series[0].Id.Value + "': [Math.round((40 + Math.sin(second / 90) * 12 + second % 7) * 10) / 10], '" + latency.Series[1].Id.Value + "': [Math.round((55 + Math.cos(second / 140) * 15 + second % 5) * 10) / 10]"))
            + "</body></html>");
    }
}
