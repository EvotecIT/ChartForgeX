using ChartForgeX;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Interactivity.Html;
using ChartForgeX.VisualBlocks;
using System.Text;

/// <summary>Reproducible examples of the approved look in both output formats and themes.</summary>
internal static class GraphiteExamples {
    internal static void Write(string output, ChartRasterScale scale) {
        var gallery = new StringBuilder("<!doctype html><html><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'><title>Graphite gallery</title><style>body{margin:24px;background:#f2f3f4;font-size:14px}section{margin-bottom:24px}h2{font-size:17px} .pair{display:grid;grid-template-columns:1fr 1fr;gap:16px}img{width:100%;height:auto} .dark{background:#0c0d10;color:#f2f3f5;padding:16px}</style></head><body><h1>ChartForgeX Graphite</h1>");
        foreach (var dark in new[] { false, true }) {
            var suffix = dark ? "dark" : "light";
            gallery.Append("<section class='").Append(suffix).Append("'><h2>").Append(suffix).Append("</h2>");
            var lifecycleName = "graphite-" + suffix + "-chart-lifecycle.html";
            HtmlChartLifecycleExamples.Write(output, dark);
            gallery.Append("<p><a href='").Append(lifecycleName).Append("'>Update measurements and retain chart identity</a></p>");
            var localizedName = "graphite-" + suffix + "-localized-controls.html";
            File.WriteAllText(Path.Combine(output, localizedName), HtmlLocalizedChartExamples.CreatePage(dark));
            gallery.Append("<p><a href='").Append(localizedName).Append("'>Polish controls and comparison tray</a></p>");
            var drilldownName = "graphite-" + suffix + "-drilldown.html";
            File.WriteAllText(Path.Combine(output, drilldownName), HtmlDrilldownExamples.CreatePage(dark));
            gallery.Append("<p><a href='").Append(drilldownName).Append("'>Drill from sites into domain controllers and back</a></p>");
            LinkedChartViewsExamples.Write(output, dark);
            gallery.Append("<p><a href='graphite-").Append(suffix).Append("-linked-chart-views.html'>Brush dates and highlight services across two charts</a></p>");
            var navigatorName = "graphite-" + suffix + "-saved-navigator.html";
            File.WriteAllText(Path.Combine(output, navigatorName), HtmlSavedNavigatorExamples.CreatePage(dark));
            gallery.Append("<p><a href='").Append(navigatorName).Append("'>Saved report navigator with range presets</a></p>");
            var sharedLegendName = "graphite-" + suffix + "-shared-legend.html";
            File.WriteAllText(Path.Combine(output, sharedLegendName), SharedLegendExamples.CreateDashboard(dark));
            gallery.Append("<p><a href='").Append(sharedLegendName).Append("'>One legend that shows or hides series across a dashboard</a></p>");
            var listenName = "graphite-" + suffix + "-listen.html";
            File.WriteAllText(Path.Combine(output, listenName), HtmlSonificationExamples.CreatePage(dark));
            gallery.Append("<p><a href='").Append(listenName).Append("'>Listen to line, column, scatter and bar charts</a></p>");
            foreach (var anchor in Enum.GetValues<HtmlChartTooltipAnchor>()) {
                var name = "graphite-" + suffix + "-tooltip-" + anchor.ToString().ToLowerInvariant();
                File.WriteAllText(Path.Combine(output, name + ".html"), HtmlTooltipPositionExamples.CreatePage(anchor, dark));
                gallery.Append("<p><a href='").Append(name).Append(".html'>").Append(anchor).Append(" tooltip placement</a></p>");
            }
            foreach (var lineStyle in Enum.GetValues<HtmlChartCrosshairLineStyle>()) {
                var name = "graphite-" + suffix + "-crosshair-" + lineStyle.ToString().ToLowerInvariant();
                File.WriteAllText(Path.Combine(output, name + ".html"), HtmlCrosshairExamples.CreatePage(lineStyle, dark));
                gallery.Append("<p><a href='").Append(name).Append(".html'>").Append(lineStyle).Append(" crosshair lines</a></p>");
            }
            foreach (var kind in HtmlInteractionShowcaseExamples.Kinds) {
                var name = "graphite-" + suffix + "-reader-" + kind.ToString().ToLowerInvariant();
                File.WriteAllText(Path.Combine(output, name + ".html"), HtmlInteractionShowcaseExamples.CreatePage(kind, dark));
                gallery.Append("<p><a href='").Append(name).Append(".html'>").Append(kind).Append(" saved reader: motion, export, menu items and isolation</a></p>");
            }
            foreach (var item in Create(dark)) {
                var name = "graphite-" + suffix + "-" + item.Key;
                item.Value.Raster(p => p.OutputScale((int)scale));
                item.Value.SaveSvg(Path.Combine(output, name + ".svg"));
                item.Value.SavePng(Path.Combine(output, name + ".png"));
                item.Value.SaveHtml(Path.Combine(output, name + ".html"));
                if (item.Key == "line") item.Value.SaveInteractiveHtml(Path.Combine(output,name+"-interactive.html"),
                    options => {
                        options.Tooltip.Mode = HtmlChartTooltipMode.SharedX;
                        options.Tooltip.DelayMilliseconds = 360;
                        options.Crosshair.ShowLabel = false;
                    });
                var nativeWidth = item.Value.Options.Size.Width;
                gallery.Append("<h2>").Append(item.Key).Append("</h2><div class='pair'><img alt='SVG' style='max-width:").Append(nativeWidth).Append("px' src='").Append(name).Append(".svg'><img alt='PNG' style='max-width:").Append(nativeWidth).Append("px' src='").Append(name).Append(".png'></div>");
                if (item.Key == "line") gallery.Append("<p><a href='").Append(name).Append("-interactive.html'>Explore pointer tooltips with a 360 ms delay</a></p>");
            }
            var theme = VisualTheme.Graphite();
            var mode = dark ? ThemeMode.Dark : ThemeMode.Light;
            var metric=MetricCard.Create().Size(300,260).Theme(theme).ThemeMode(mode).Metric("Coverage","98.4%").Caption("Assets reporting")
                .MiniSparkline(new[]{92d,94,95,97,98.4},color:theme.Resolve(mode).Palette[0]);
            var table=ChartTable.Create().Size(300,260).Theme(theme).ThemeMode(mode).Title("Controls").AddColumn("Control").AddColumn("Actual")
                .AddRow("TLS","92%").AddRow("DNSSEC","74%");
            var dashboard=VisualGrid.Create().Theme(theme).ThemeMode(mode).Title("Control overview").Columns(2).PanelSize(300,260)
                .RasterScale((int)scale).Add(metric).Add(table).Add(Create(dark)["bar"].Size(300,260)).Add(Create(dark)["line"].Size(300,260));
            var dashboardName="graphite-"+suffix+"-dashboard";
            dashboard.SaveSvg(Path.Combine(output,dashboardName+".svg")); dashboard.SavePng(Path.Combine(output,dashboardName+".png")); dashboard.SaveHtml(Path.Combine(output,dashboardName+".html"));
            gallery.Append("<h2>Dashboard and KPI</h2><div class='pair'><img alt='SVG dashboard' src='").Append(dashboardName).Append(".svg'><img alt='PNG dashboard' src='").Append(dashboardName).Append(".png'></div>");
            gallery.Append("</section>");
        }
        gallery.Append("</body></html>");
        File.WriteAllText(Path.Combine(output,"graphite-gallery.html"),ExampleTypography.EmbedInHost(gallery.ToString()));
        Console.WriteLine("Graphite gallery: " + output);
    }

    internal static Dictionary<string, Chart> Create(bool dark) {
        Chart Frame(string title,string subtitle,int width=596,int height=338) => Chart.Create().Size(width,height).Theme(VisualTheme.Graphite()).ThemeMode(dark ? ThemeMode.Dark : ThemeMode.Light).Title(title).Subtitle(subtitle);
        var bar=Frame("Findings by severity","Current and previous run").XLabels("Critical","High","Medium","Low","Info").DataLabels()
            .AddBar("Current",Points(6,30,82,124,208)).AddBar("Previous",Points(9,39,95,116,186));
        bar.Options.YAxis.Max=250; bar.Options.YAxis.TickCount=6;
        var passed = new ChartSeries(new ChartSeriesId("passed"), "Passed", ChartSeriesKind.Line, Points(820,940,980,1041,1120,1180,1230)).StateRole(ChartSeriesState.Quiet);
        var warnings = new ChartSeries(new ChartSeriesId("warnings"), "Warnings", ChartSeriesKind.Line, Points(120,138,131,112,98,86,72)).StateRole(ChartSeriesState.Warning);
        var failed = new ChartSeries(new ChartSeriesId("failed"), "Failed", ChartSeriesKind.Line, Points(22,30,27,31,18,14,11)).StateRole(ChartSeriesState.Danger);
        var line=Frame("Check results over time","Healthy checks recede; failures remain visible").XLabels("Mon","Tue","Wed","Thu","Fri","Sat","Sun")
            .AddSeries(passed).AddSeries(warnings).AddSeries(failed);
        line.Options.YAxis.Max=1400; line.Options.YAxis.TickCount=8;
        var donut=Frame("Findings by control","Largest slices first",600,316).XLabels("Mail authentication","TLS","DNSSEC","Policy","Monitoring","Other")
            .AddDonut("Findings",Points(356,268,214,188,142,116));
        var gauge=Frame("Control readiness","Target 90",396,294)
            .AddSeries(ChartSeries.CreateGauge(new ChartSeriesId("readiness"), "Readiness", new ChartGaugeValue(87, targets: new[] { new ChartGaugeTarget(90) }))).Gauge(o=> {
            o.Caption="3 below target";
            o.Bands.Add(new(0,60,ChartSeriesState.Danger)); o.Bands.Add(new(60,80,ChartSeriesState.Warning)); o.Bands.Add(new(80,100,ChartSeriesState.Quiet));
        });
        var needle=Frame("Readiness needle","Explicit target and bands",396,294)
            .AddSeries(ChartSeries.CreateGauge(new ChartSeriesId("readiness"), "Readiness", new ChartGaugeValue(74, targets: new[] { new ChartGaugeTarget(90) }))).Gauge(o=> { o.Form=ChartGaugeForm.Needle; o.Bands.Add(new(0,60,ChartSeriesState.Danger)); o.Bands.Add(new(60,80,ChartSeriesState.Warning)); o.Bands.Add(new(80,100,ChartSeriesState.Quiet)); });
        var linear=Frame("Linear readiness","Explicit target and bands",600,232)
            .AddSeries(ChartSeries.CreateGauge(new ChartSeriesId("readiness"), "Readiness", new ChartGaugeValue(87, targets: new[] { new ChartGaugeTarget(90) }))).Gauge(o=> { o.Form=ChartGaugeForm.Linear; o.Bands.Add(new(0,60,ChartSeriesState.Danger)); o.Bands.Add(new(60,80,ChartSeriesState.Warning)); o.Bands.Add(new(80,100,ChartSeriesState.Quiet)); });
        var bullet=Frame("Control coverage","Actual values and targets",600,317).FormatValuesBy(value=>value.ToString("0",System.Globalization.CultureInfo.InvariantCulture)+"%").AddBullet("DMARC",88,95).AddBullet("DNSSEC",74,90).AddBullet("MTA-STS",63,85).AddBullet("TLS",92,80);
        var funnel=Frame("Remediation stages","Percentage of the first stage",600,350).DataLabels().XLabels("Detected","Triaged","Assigned","Fixed","Verified").AddFunnel("Findings",Points(1284,1012,744,521,466));
        var sankey=Frame("Remediation flow","Source-coloured links",600,350).AddSankey("Flow", new[] { new ChartNode("Assessment", "Assessment"), new ChartNode("Remediated", "Remediated"), new ChartNode("In progress", "In progress"), new ChartNode("Overdue", "Overdue"), new ChartNode("Monitoring", "Monitoring"), new ChartNode("GPO", "GPO") }, new[] {
            new ChartFlowLink("flow-1", "Assessment","Remediated",360),new("flow-2", "Assessment","In progress",110),new("flow-3", "Assessment","Overdue",50),new("flow-4", "Monitoring","Remediated",170),new("flow-5", "Monitoring","In progress",90),new("flow-6", "Monitoring","Overdue",50),new("flow-7", "GPO","Remediated",80),new("flow-8", "GPO","In progress",50),new("flow-9", "GPO","Overdue",40)
        });
        sankey.Series[0].NodeState("Remediated",ChartSeriesState.Neutral).NodeState("In progress",ChartSeriesState.Warning).NodeState("Overdue",ChartSeriesState.Danger);
        var heat=Frame("Activity by hour","Sequential ramp; zero is neutral",600,296).XLabels(Enumerable.Range(0,24).Select(i=>new[]{0,6,12,18,23}.Contains(i)?i.ToString("00"):"").ToArray());
        var days=new[]{"Mon","Tue","Wed","Thu","Fri","Sat","Sun"};
        for(var d=0;d<7;d++)heat.AddHeatmapRow(days[d],Enumerable.Range(0,24).Select(h=>new ChartPoint(h+1,HeatLevel(d,h))));
        heat.Options.Heatmap.RelativeScale=true;
        var results=new Dictionary<string,Chart> { ["bar"]=bar,["line"]=line,["donut"]=donut,["gauge"]=gauge,["needle"]=needle,["linear"]=linear,["bullet"]=bullet,["sankey"]=sankey,["funnel"]=funnel,["heat"]=heat };
        results["stacked"]=Frame("Stacked composition","Surface separators and square baselines").Bars(b => b.Stacked()).XLabels("A","B","C").AddBar("First",Points(20,30,-15)).AddBar("Second",Points(12,14,-8));
        results["scatter"]=Frame("Scatter","6 px markers and surface outlines").AddScatter("Observations",Points(20,40,28,60,37));
        results["area"]=Frame("Single area","Flat 12 percent fill").AddArea("Volume",Points(20,40,28,60,37));
        results["narrow-donut"]=Frame("Findings","List beneath the donut",360,510).XLabels("Mail","TLS","DNSSEC","Policy","Monitoring","Other").AddDonut("Findings",Points(356,268,214,188,142,116));
        results["horizontal"]=Frame("Horizontal counts","Square baselines and value-end corners").XLabels("One","Two","Three").DataLabels().AddHorizontalBar("Counts",Points(50,30,20));
        results["treemap"]=Frame("Storage distribution","Flat tiles with readable ink").DataLabels().AddTreemap("Files",new[]{new ChartHierarchyItem("One", "One", value: 50),new("Two", "Two", value: 30),new("Three", "Three", value: 20)});
        results["tree"]=Frame("Hierarchy","Shared flat surfaces and labels").DataLabels().AddTree("Structure", new[] { new ChartNode("Root", "Root"), new ChartNode("One", "One"), new ChartNode("Two", "Two"), new ChartNode("Three", "Three") }, new[]{new ChartTreeLink("Root","One"),new("Root","Two"),new("One","Three")});
        results["timeline"]=Frame("Delivery timeline","Flat intervals").AddTimelineItem("Plan", 1, 3).AddTimelineItem("Build", 3, 7).AddTimelineItem("Review", 6, 9);
        results["gantt"]=Frame("Delivery schedule","Flat tasks and progress").AddGanttTask("Plan",1,3,1).AddGanttTask("Build",3,7,.65).AddGanttTask("Review",6,9,.2);
        var schedule = results["gantt"];
        schedule.AddGanttDependency(schedule.Series[0], schedule.Series[1]).AddGanttDependency(schedule.Series[1], schedule.Series[2]);
        results["bubble"]=Frame("Bubble observations","70 percent fill with surface outline").AddBubble("Samples",new[]{new ChartBubble(1,20,12),new(2,50,30),new(3,38,20)});
        results["multi-area"]=Frame("Multiple area series","Lines without overlapping fills").AddArea("One",Points(20,30,40)).AddArea("Two",Points(15,25,35));
        results["waterfall"]=Frame("Changes","Flat increments and total").XLabels("Start","Added","Removed","Final").DataLabels().AddWaterfall("Changes",Points(60,20,-10,70));
        results["host-frame"]=Frame("Host-framed counts","No chart surface or outer padding").HostOwnsFrame().XLabels("One","Two","Three").DataLabels().AddBar("Counts",Points(50,30,20));
        var alert = new ChartSeries(new ChartSeriesId("alert"), "Alert", ChartSeriesKind.Bar, Points(40,24,16)).StateRole(ChartSeriesState.Danger);
        results["inside-bar"]=Frame("Inside bar labels","Contrasting ink for categorical and state fills").XLabels("One","Two","Three")
            .DataLabels().DataLabels(dataLabels => dataLabels.Placement(ChartDataLabelPlacement.Inside)).AddBar("Observed",Points(50,30,20)).AddSeries(alert);
        return results;
    }

    private static double HeatLevel(int day,int hour) {
        var level=(hour>=8&&hour<=17&&day<5?3:1)+((hour*7+day*13)%5==0?2:0)+(day==2&&hour==3?4:0)-((hour*3+day)%4==0?1:0);
        return day>=5&&hour%3==0?0:Math.Max(0,Math.Min(5,level));
    }

    private static ChartPoint[] Points(params double[] values) => values.Select((v,i)=>new ChartPoint(i+1,v)).ToArray();
}
