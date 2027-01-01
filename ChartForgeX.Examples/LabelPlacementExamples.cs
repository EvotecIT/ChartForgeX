using ChartForgeX;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Topology;

/// <summary>Dense chart fixtures shared by the gallery and rendering correctness checks.</summary>
public static class LabelPlacementExamples {
    /// <summary>Creates bullet, funnel, gauge, route-map and Sankey panels in the requested theme.</summary>
    public static IReadOnlyList<(string Name, Chart Chart)> Charts(bool dark) {
        var theme = VisualTheme.Graphite();
        var mode = dark ? ThemeMode.Dark : ThemeMode.Light;
        var bullet = new Chart().Title("Control targets").Size(600, 338).Theme(theme).ThemeMode(mode)
            .FormatValuesBy(v => v.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "%")
            .Bullet("DMARC enforcement", 88, 95, 0, 100, new[] { 60d, 80d })
            .Bullet("DNSSEC coverage", 74, 90, 0, 100, new[] { 55d, 78d })
            .Bullet("MTA-STS deployment", 63, 85, 0, 100, new[] { 50d, 75d });
        var funnel = new Chart().Title("Remediation funnel").Size(600, 394).Theme(theme).ThemeMode(mode).DataLabels()
            .XLabels("Discovered", "Verified", "Prioritized", "Remediated", "Monitored")
            .Funnel("Domains", Points(420, 318, 174, 96, 72));
        var gauge = new Chart().Title("Policy readiness").Size(600, 425).Theme(theme).ThemeMode(mode)
            .Gauge("Policy readiness", 86, 0, 100);
        var map = new Chart().Title("European routes").Size(800, 484).Theme(theme).ThemeMode(mode).DataLabels().Legend(false)
            .Map(m => m.Viewport(ChartMapViewport.Europe()))
            .DottedMap("Places", new[] {
                new ChartMapPoint("Madrid", -3.7038, 40.4168), new ChartMapPoint("Paris", 2.3522, 48.8566),
                new ChartMapPoint("London", -0.1278, 51.5074), new ChartMapPoint("Warsaw", 21.0122, 52.2297),
                new ChartMapPoint("Berlin", 13.4050, 52.5200), new ChartMapPoint("Rome", 12.4964, 41.9028)
            }).MapConnectorBetweenPoints("Madrid to Paris", "Madrid", "Paris")
            .MapConnectorBetweenPoints("London to Warsaw", "London", "Warsaw")
            .MapConnectorBetweenPoints("Berlin to Rome", "Berlin", "Rome");
        var sankey = new Chart().Title("Finding flow").Size(800, 484).Theme(theme).ThemeMode(mode).DataLabels()
            .Sankey("Findings", new[] { new ChartNode("Discovered", "Discovered"), new ChartNode("Validated", "Validated"), new ChartNode("Accepted risk", "Accepted risk"), new ChartNode("Remediation", "Remediation"), new ChartNode("Monitoring", "Monitoring"), new ChartNode("Closed", "Closed"), new ChartNode("Retesting", "Retesting") }, new[] {
                new ChartFlowLink("flow-1", "Discovered", "Validated", 72), new ChartFlowLink("flow-2", "Discovered", "Accepted risk", 18),
                new ChartFlowLink("flow-3", "Validated", "Remediation", 48), new ChartFlowLink("flow-4", "Validated", "Monitoring", 24),
                new ChartFlowLink("flow-5", "Remediation", "Closed", 34), new ChartFlowLink("flow-6", "Remediation", "Retesting", 14)
            });
        return new[] { ("bullet", bullet), ("funnel", funnel), ("gauge", gauge), ("europe-routes", map), ("sankey", sankey) };
    }

    /// <summary>Creates a dashboard with dense labels at the target PNG density.</summary>
    public static ChartGrid Scorecard(bool dark) {
        var panels = Charts(dark);
        return new ChartGrid().Title("Measured control scorecards").Columns(2).RasterScale(2)
            .Add(panels[2].Chart).Add(panels[0].Chart).Add(panels[1].Chart).Add(panels[3].Chart);
    }

    /// <summary>Creates a topology with close captions, multiline nodes and labelled routes.</summary>
    public static TopologyChart Topology(bool dark) => new TopologyChart().Viewport(new TopologyViewport(1000, 500))
        .Theme(VisualTheme.Graphite()).ThemeMode(dark ? ThemeMode.Dark : ThemeMode.Light).Title("Measured service topology")
        .Node("gateway", "Regional gateway", 70, 170, n => n.Subtitle("Traffic and routing").Width(180).Height(96))
        .Node("identity", "Identity service", 380, 120, n => n.Subtitle("Authentication").Width(190).Height(96))
        .Node("policy", "Policy evaluation", 380, 290, n => n.Subtitle("Control checks").Width(190).Height(96))
        .Node("reports", "Reporting service", 730, 190, n => n.Subtitle("Measured output").Width(190).Height(96))
        .Edge("auth", "gateway", "identity", "Authentication traffic")
        .Edge("controls", "gateway", "policy", "Policy checks")
        .Edge("identity-report", "identity", "reports", "Identity results")
        .Edge("policy-report", "policy", "reports", "Control results");

    internal static void Write(string output) {
        foreach (var dark in new[] { false, true }) {
            var suffix = dark ? "dark" : "light";
            foreach (var (name, chart) in Charts(dark)) {
                chart.Raster(p => p.OutputScale(2));
                var chartPath = Path.Combine(output, "label-placement-" + name + "-" + suffix);
                chart.Save(chartPath + ".svg"); chart.Save(chartPath + ".png"); chart.Save(chartPath + ".html");
            }
            ExampleArtifactWriter.SaveGrid(Scorecard(dark), output, "label-placement-scorecards-" + suffix, ChartRasterScale.Retina);
            var path = Path.Combine(output, "label-placement-topology-" + suffix);
            var topology = Topology(dark); var options = new TopologyRenderOptions { IncludeLegend = false, RasterScale = 2 };
            File.WriteAllText(path + ".svg", topology.ToSvg(options)); File.WriteAllBytes(path + ".png", topology.ToPng(options));
            File.WriteAllText(path + ".html", topology.ToHtml(options));
        }
    }
    private static ChartPoint[] Points(params double[] values) => values.Select((v, i) => new ChartPoint(i + 1, v)).ToArray();
}
