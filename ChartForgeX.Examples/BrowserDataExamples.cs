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
        WriteLongData(output, script);
        WriteLiveConsole(output);
    }

    // A long line and a crowded scatter with values made in the page, and a scatter .NET writes as data: drag to zoom, move over any to read its values.
    private static void WriteLongData(string output, string script) {
        File.WriteAllText(Path.Combine(output, "browser-long-data.html"), """
            <!doctype html><html lang="en"><head><meta charset="utf-8">
            <meta name="viewport" content="width=device-width,initial-scale=1"><title>Long browser data</title><style>
            :root{color-scheme:light dark;--cfx-color-surface:light-dark(#fff,#16181c);--cfx-color-text:light-dark(#334155,#e2e4e7);--cfx-color-border:light-dark(#e2e8f0,#272a30);--cfx-series-1:light-dark(#2a78d6,#4a90ea);--cfx-series-2:light-dark(#0f9f8c,#22b39e)}
            body{font:16px system-ui;margin:24px auto;padding:0 16px;max-width:1100px;color:var(--cfx-color-text);background:light-dark(#f8fafc,#0e1013)}
            section{background:var(--cfx-color-surface);border:1px solid var(--cfx-color-border);border-radius:12px;padding:16px;margin:16px 0}
            [role=button]:focus-visible,svg:focus-visible{outline:2px solid currentColor;outline-offset:2px}__HOVER__</style></head><body>
            <h1>Long browser data</h1><p>Drag across the line to look at a period, or over a scatter to look at an area; double-click to return.</p>
            <section><div id="line" class="chartforgex-data" data-cfx-hover="no data"></div></section>
            <section><div id="scatter" class="chartforgex-data" data-cfx-hover="no data"></div></section>
            <section>__NETSCATTER__</section>
            <script>__READER__</script><script>__HOVERJS__</script><script>__RENDERER__</script><script>
            let seed = 7;
            const random = () => (seed = seed * 16807 % 2147483647) / 2147483647, start = Date.UTC(2026, 0, 1), size = 100000;
            const load = Array.from({ length: size }, (_, i) => i > 42000 && i < 44000 ? null : Math.round((55 + Math.sin(i / 7000) * 20 + random() * 6) * 10) / 10);
            load[61803] = 187.5; // One sample in a hundred thousand.
            ChartForgeXRenderer.create(document.getElementById("line"), { type: "line", label: "Requests per second, one sample a minute",
              categories: load.map((_, i) => ({ id: String(i), label: new Date(start + i * 60000).toISOString().slice(5, 16).replace("T", " "), instant: start + i * 60000 })),
              series: [{ id: "requests", name: "Requests", values: load }] }, { range: true });
            const cloud = (id, name, x, y) => { const points = Array.from({ length: 5000 }, () => [x + (random() + random() + random() - 1.5) * 30, random() + random() + random() - 1.5]);
              return { id, name, x: points.map(point => Math.round(point[0] * 10) / 10), values: points.map(point => Math.round((y + (point[0] - x) * .5 + point[1] * 16) * 10) / 10) }; };
            ChartForgeXRenderer.create(document.getElementById("scatter"), { type: "scatter", label: "Latency by payload size", series: [cloud("dc1", "DC1", 60, 40), cloud("dc2", "DC2", 95, 72)] }, { range: true });
            </script></body></html>
            """.Replace("__HOVER__", HtmlChartDataAssets.HoverStyleSheet).Replace("__READER__", HtmlChartDataAssets.ReaderScript.Replace("</", "<\\/"))
            .Replace("__HOVERJS__", HtmlChartDataAssets.HoverScript.Replace("</", "<\\/")).Replace("__RENDERER__", script)
            .Replace("__NETSCATTER__", NetScatter()));
    }

    private static string NetScatter() {
        var random = new Random(7);
        var chart = Chart.Create().Title("Response time by payload").Size(1040, 420).XAxis(x => x.Title("Payload (MB)")).YAxis(y => y.Title("Response"));
        chart.Options.ValueUnit = "ms";
        foreach (var (name, slope) in new[] { ("Warsaw", 2), ("Berlin", 3) })
            chart.AddScatter(name, Enumerable.Range(0, 50_000).Select(_ => {
                var payload = Math.Round(random.NextDouble() * 64, 2);
                return new ChartPoint(payload, Math.Round(20 + payload * slope + random.NextDouble() * 60, 1));
            }).ToArray());
        if (!new HtmlChartRenderer().TryRenderData(chart, new HtmlWidthSetOptions { Hover = true, RangeNavigation = true }, "payload", out var html))
            throw new InvalidOperationException("The payload scatter was not written as data.");
        return html;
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
