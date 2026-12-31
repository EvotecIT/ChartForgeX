using ChartForgeX;
using ChartForgeX.Composition;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.VisualBlocks;

internal static class WellnessDashboardExamples {
    private static readonly ChartColor Background = ChartColor.FromHex("#F5F6F8");
    private static readonly ChartColor Card = ChartColor.FromHex("#FFFFFF");
    private static readonly ChartColor Text = ChartColor.FromHex("#252936");
    private static readonly ChartColor Muted = ChartColor.FromHex("#8B8E96");
    private static readonly ChartColor Track = ChartColor.FromHex("#F1F2F6");
    private static readonly ChartColor Orange = ChartColor.FromHex("#FF9F4A");
    private static readonly ChartColor Yellow = ChartColor.FromHex("#FFCD62");
    private static readonly ChartColor Green = ChartColor.FromHex("#BDE765");
    private static readonly ChartColor Cyan = ChartColor.FromHex("#38BDF8");
    private static readonly ChartColor Emerald = ChartColor.FromHex("#34D399");

    public static void Write(string output, ChartRasterScale pngOutputScale) {
        SaveLayeredRadial(output, pngOutputScale);
        WritePowerBgInfoSocialPreview(output, (int)pngOutputScale);
        SaveWeightCard(output, (int)pngOutputScale);
        SaveCaloriesCard(output, (int)pngOutputScale);
        SavePowerBgInfoStatsSection(output, (int)pngOutputScale);
        SaveReportMetricStrip(output, (int)pngOutputScale);
        SaveTransparentReportMetricStrip(output, (int)pngOutputScale);
        SaveWeeklyProgressDashboard(output, (int)pngOutputScale);
    }

    public static void WritePowerBgInfoSocialPreview(string output, int outputScale) {
        var canvas = new VisualCanvas(1200, 630)
            .Title("PowerBGInfo social preview")
            .BackgroundTop(ChartColor.FromHex("#020713")).BackgroundBottom(ChartColor.FromHex("#071A35"))
            .BackdropStyle(VisualCanvasBackdropStyle.TechHorizon)
            .RasterScale(outputScale)
            .InfoTile(48, 92, 300, 82, "PC", "HOSTNAME", "DEV-WKS-01", accent: ChartColor.FromHex("#2F80FF"))
            .InfoTile(48, 190, 300, 82, "IP", "IP ADDRESS", "10.0.0.42", "192.168.1.42", ChartColor.FromHex("#2F80FF"))
            .InfoTile(48, 288, 300, 82, "OS", "OS", "Windows 11", "24H2", ChartColor.FromHex("#2F80FF"))
            .InfoTile(852, 70, 300, 96, "CPU", "CPU", "Intel Core i7", accent: ChartColor.FromHex("#60A5FA"), progress: 0.23)
            .InfoTile(852, 184, 300, 96, "RAM", "RAM", "32.0 GB", accent: ChartColor.FromHex("#60A5FA"), progress: 0.41)
            .InfoTile(852, 298, 300, 82, "USR", "USER", "jdoe", accent: ChartColor.FromHex("#60A5FA"))
            .HeroBadge(538, 157, 124, 88, ">_", ChartColor.FromHex("#22A7FF"))
            .HeroTitle(312, 296, 576, 82, new[] {
                new VisualCanvasTextRun("Power", ChartColor.FromHex("#F8FAFC")),
                new VisualCanvasTextRun("BGInfo", ChartColor.FromHex("#2F80FF"))
            })
            .Text(240, 402, 720, "Desktop background insights for Windows and PowerShell", 24, ChartColor.FromHex("#C6D3EA"), TextAlignment.Center)
            .FeatureStrip(290, 522, 620, 62, new[] {
                new VisualCanvasFeatureItem("PS", "LIGHTWEIGHT"),
                new VisualCanvasFeatureItem("OK", "SECURE"),
                new VisualCanvasFeatureItem("UI", "CUSTOMIZABLE"),
                new VisualCanvasFeatureItem("OS", "OPEN SOURCE")
            });

        canvas.Save(Path.Combine(output, "powerbginfo-social-preview-canvas.svg"));
        canvas.Save(Path.Combine(output, "powerbginfo-social-preview-canvas.html"));
        canvas.Save(Path.Combine(output, "powerbginfo-social-preview-canvas.png"));
    }

    private static void SaveLayeredRadial(string output, ChartRasterScale pngOutputScale) {
        var chart = new Chart()
            .Title("Layered Radial Progress")
            .Subtitle("Generic radial layers with independent radius, stroke, color, and value scale.")
            .Size(600, 600)
            .Padding(48, 48, 48, 48)
            .Theme(WellnessTheme())
            .ShowPlotBackground(false)
            .Legend(false)
            .Raster(p => p.OutputScale((int)pngOutputScale))
            .FormatValuesBy(value => value.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " kcal")
            .LayeredRadial("Calories left", layers => layers
                .Add("Available area", 100, color: Track, configure: layer => layer
                    .RadiusRatio(1.00).StrokeRatio(0.18)
                    .LineCap(ChartRadialLayerCap.Butt))
                .Add("Target ring", 100, color: Yellow, configure: layer => layer
                    .RadiusRatio(0.93).StrokeRatio(0.035)
                    .LineCap(ChartRadialLayerCap.Butt))
                .Add("Current", 1240, maximum: 2700, color: Orange, configure: layer => layer
                    .RadiusRatio(0.93).StrokeRatio(0.14)
                    .StartAngleDegrees(-90).SweepAngleDegrees(360)));

        chart.Save(Path.Combine(output, "wellness-layered-radial-progress.svg"));
        chart.Save(Path.Combine(output, "wellness-layered-radial-progress.html"));
        chart.Save(Path.Combine(output, "wellness-layered-radial-progress.png"));
    }

    private static void SaveWeightCard(string output, int outputScale) {
        var card = new RadialMetricCard()
            .Title("Weight Data")
            .Subtitle("Goal progress as reusable radial metric layers.")
            .Size(600, 450)
            .Theme(WellnessTheme())
            .RasterScale(outputScale)
            .Metric("Current Weight", "78 kg")
            .Layer("Current weight progress", 100, color: Orange, configure: layer => layer
                .RadiusRatio(1.00).StrokeRatio(0.265)
                .StartAngleDegrees(184).SweepAngleDegrees(74))
            .Layer("Remaining weight range", 100, color: Yellow, configure: layer => layer
                .RadiusRatio(1.00).StrokeRatio(0.265)
                .StartAngleDegrees(279).SweepAngleDegrees(77)
                .SeparatorCount(8).SeparatorColor(Card).SeparatorStrokeWidth(3).SeparatorInsetRatio(0));

        card.Save(Path.Combine(output, "wellness-weight-data-gauge.svg"));
        card.Save(Path.Combine(output, "wellness-weight-data-gauge.html"));
        card.Save(Path.Combine(output, "wellness-weight-data-gauge.png"));
    }

    private static void SaveCaloriesCard(string output, int outputScale) {
        var radial = new RadialMetricCard()
            .Title("Calories left")
            .Size(360, 438)
            .Theme(WellnessTheme())
            .Icon(MetricCardIcons.Lightning)
            .Metric("Calories left", "1240 kcal")
            .Layer("Available area", 100, color: Track, configure: layer => layer
                .RadiusRatio(1.00).StrokeRatio(0.18)
                .LineCap(ChartRadialLayerCap.Butt))
            .Layer("Target ring", 100, color: Yellow, configure: layer => layer
                .RadiusRatio(0.93).StrokeRatio(0.035)
                .LineCap(ChartRadialLayerCap.Butt))
            .Layer("Current", 1240, maximum: 2700, color: Orange, configure: layer => layer
                .RadiusRatio(0.93).StrokeRatio(0.14)
                .StartAngleDegrees(-90).SweepAngleDegrees(360));

        var eaten = new MetricCard()
            .Size(360, 210)
            .Theme(WellnessTheme())
            .Icon(MetricCardIcons.ForkKnife)
            .Metric("Eaten calories", "1750 kcal")
            .MiniBars(new[] { 42d, 56d, 49d, 64d, 71d }, maximum: 100, color: Orange, mutedColor: Muted.WithAlpha(72))
            .Caption("Logged intake");

        var burned = new MetricCard()
            .Size(360, 210)
            .Theme(WellnessTheme())
            .Icon(MetricCardIcons.Flame)
            .Metric("Burned calories", "510 kcal")
            .MiniBars(new[] { 22d, 34d, 39d, 32d, 46d }, maximum: 60, color: Green, mutedColor: Muted.WithAlpha(72))
            .Caption("Activity estimate");

        var macros = new Chart()
            .Title("Macro Balance")
            .Size(800, 228)
            .Padding(26, 48, 26, 24)
            .Theme(WellnessTheme())
            .Legend(false)
            .Progress(p => p.ShowValues(true).ShowHandles(false).BarThicknessRatio(0.46))
            .ProgressBars("Macros", new[] {
                new ChartProgressItem("Carbohydrates", 37, Green),
                new ChartProgressItem("Proteins", 93, Orange),
                new ChartProgressItem("Fats", 45, Yellow)
            });

        var grid = new VisualGrid()
            .Title("Calories Intake")
            .Subtitle("Built from public visual blocks, icons, radial layers, and progress bars.")
            .Columns(3)
            .PanelSize(360, 210)
            .Gap(18)
            .Padding(24)
            .Theme(WellnessTheme())
            .RasterScale(outputScale)
            .Add(radial, rowSpan: 2)
            .Add(eaten)
            .Add(burned)
            .Add(macros, columnSpan: 2);

        grid.Save(Path.Combine(output, "wellness-calories-intake-dashboard.svg"));
        grid.Save(Path.Combine(output, "wellness-calories-intake-dashboard.html"));
        grid.Save(Path.Combine(output, "wellness-calories-intake-dashboard.png"));
    }

    private static void SavePowerBgInfoStatsSection(string output, int outputScale) {
        var theme = VisualTheme.Graphite().Configure(builder => {
            builder.Light.Background = builder.Dark.Background = ChartColor.FromHex("#101319");
            builder.Light.ElevatedSurface = builder.Dark.ElevatedSurface = ChartColor.FromHex("#171B22");
            builder.Light.Surface = builder.Dark.Surface = ChartColor.FromHex("#171B22");
            builder.Light.Border = builder.Dark.Border = ChartColor.FromHex("#222834");
            builder.Light.PlotBorder = builder.Dark.PlotBorder = ChartColor.FromHex("#2A3240");
            builder.Light.Foreground = builder.Dark.Foreground = ChartColor.FromHex("#F8FAFC");
            builder.Light.MutedForeground = builder.Dark.MutedForeground = ChartColor.FromHex("#A6ADBB");
            builder.Light.Palette = builder.Dark.Palette = new[] { Emerald, Cyan, Yellow, Orange };
            builder.CardRadius = 18;
            builder.PlotRadius = builder.BarRadius = 10;
        });

        MetricCard Card(string label, string value, string trend, string caption, string symbol, Tone status, double[] history, ChartColor color) =>
            new MetricCard()
                .Size(320, 176)
                .Theme(theme)
                .Metric(label, value)
                .Trend(trend)
                .Caption(caption)
                .Symbol(symbol)
                .BadgePlacement(MetricCardBadgePlacement.TopLeft)
                .Tone(status)
                .MiniBars(history, maximum: 100, color: color, mutedColor: ChartColor.FromHex("#64748B").WithAlpha(112));

        MetricCard SparkCard(string label, string value, string trend, string caption, string symbol, Tone status, double[] history, ChartColor color) =>
            new MetricCard()
                .Size(320, 176)
                .Theme(theme)
                .Metric(label, value)
                .Trend(trend)
                .Caption(caption)
                .Symbol(symbol)
                .BadgePlacement(MetricCardBadgePlacement.TopLeft)
                .Tone(status)
                .MiniSparkline(history, color: color, fillColor: color.WithAlpha(42));

        var cards = new[] {
            SparkCard("CPU Load", "38%", "-6%", "5 minute trend", "CPU", Tone.Success, new[] { 52d, 48d, 44d, 41d, 38d }, Emerald),
            Card("Memory Used", "71%", "+4%", "since boot", "RAM", Tone.Warning, new[] { 55d, 59d, 63d, 68d, 71d }, Yellow),
            Card("Disk Free", "128 GB", "-12 GB", "system volume", "SSD", Tone.Success, new[] { 92d, 87d, 82d, 76d, 71d }, Cyan),
            SparkCard("Network", "842 Mbps", "+18%", "active adapter", "LAN", Tone.Info, new[] { 24d, 48d, 37d, 64d, 82d }, Orange)
        };

        var grid = Visual.MetricStrip("Endpoint Snapshot", cards)
            .Subtitle("PowerBGInfo-style reusable metric cards with embedded micro visuals.")
            .Theme(theme)
            .RasterScale(outputScale);

        grid.Save(Path.Combine(output, "powerbginfo-endpoint-snapshot.svg"));
        grid.Save(Path.Combine(output, "powerbginfo-endpoint-snapshot.html"));
        grid.Save(Path.Combine(output, "powerbginfo-endpoint-snapshot.png"));
    }

    private static void SaveReportMetricStrip(string output, int outputScale) {
        var theme = VisualTheme.Graphite().Configure(builder => {
            builder.Light.Background = builder.Dark.Background = ChartColor.FromHex("#F8FAFC");
            builder.Light.ElevatedSurface = builder.Dark.ElevatedSurface = ChartColor.FromHex("#FFFFFF");
            builder.Light.Surface = builder.Dark.Surface = ChartColor.FromHex("#FFFFFF");
            builder.Light.Border = builder.Dark.Border = ChartColor.FromHex("#EFF4FB");
            builder.Light.PlotBorder = builder.Dark.PlotBorder = ChartColor.FromHex("#D8E1EF");
            builder.Light.Foreground = builder.Dark.Foreground = ChartColor.FromHex("#172033");
            builder.Light.MutedForeground = builder.Dark.MutedForeground = ChartColor.FromHex("#647086");
            builder.Light.Palette = builder.Dark.Palette = ChartPalettes.FromHex("#2563EB", "#14B8A6", "#F59E0B", "#EF4444");
            builder.CardRadius = 14;
            builder.PlotRadius = builder.BarRadius = 8;
        });

        MetricCard Card(string label, string value, string trend, string caption, string symbol, Tone status, double[] history, ChartColor color, bool sparkline) {
            var card = new MetricCard()
                .Size(300, 170)
                .Theme(theme)
                .Metric(label, value)
                .Trend(trend)
                .Caption(caption)
                .Symbol(symbol)
                .BadgePlacement(MetricCardBadgePlacement.TopLeft)
                .Tone(status);
            return sparkline
                ? card.MiniSparkline(history, color: color, fillColor: color.WithAlpha(36))
                : card.MiniBars(history, maximum: 100, color: color, mutedColor: ChartColor.FromHex("#CBD5E1").WithAlpha(160));
        }

        var cards = new[] {
            Card("Patch Rate", "94%", "+4 pp", "last 30 days", "OK", Tone.Success, new[] { 80d, 84d, 88d, 91d, 94d }, ChartColor.FromHex("#2563EB"), true),
            Card("Warnings", "18", "-7", "open controls", "WRN", Tone.Warning, new[] { 72d, 64d, 51d, 42d, 35d }, ChartColor.FromHex("#F59E0B"), false),
            Card("Coverage", "1,284", "+96", "assets scanned", "INV", Tone.Info, new[] { 44d, 58d, 63d, 77d, 86d }, ChartColor.FromHex("#14B8A6"), true)
        };

        var grid = Visual.MetricStrip("Report Summary", cards, g => g.Columns(3).PanelSize(300, 170))
            .Subtitle("Light-theme metric strip for generated reports, email, and document surfaces.")
            .Theme(theme)
            .RasterScale(outputScale);

        grid.Save(Path.Combine(output, "report-summary-metric-strip.svg"));
        grid.Save(Path.Combine(output, "report-summary-metric-strip.html"));
        grid.Save(Path.Combine(output, "report-summary-metric-strip.png"));
    }

    private static void SaveTransparentReportMetricStrip(string output, int outputScale) {
        var theme = VisualTheme.TransparentOverlay().Configure(builder => {
            builder.Light.Background = builder.Dark.Background = ChartColor.Transparent;
            builder.Light.ElevatedSurface = builder.Dark.ElevatedSurface = ChartColor.Transparent;
            builder.Light.Surface = builder.Dark.Surface = ChartColor.Transparent;
            builder.Light.Border = builder.Dark.Border = ChartColor.FromRgba(148, 163, 184, 118);
            builder.Light.PlotBorder = builder.Dark.PlotBorder = ChartColor.FromRgba(148, 163, 184, 82);
            builder.Light.Foreground = builder.Dark.Foreground = ChartColor.FromHex("#F8FAFC");
            builder.Light.MutedForeground = builder.Dark.MutedForeground = ChartColor.FromRgba(226, 232, 240, 222);
            builder.Light.Palette = builder.Dark.Palette = ChartPalettes.FromHex("#2DD4BF", "#60A5FA", "#F59E0B", "#FB7185");
            builder.CardRadius = 14;
            builder.PlotRadius = builder.BarRadius = 8;
            builder.CardShadowOpacity = 0;
        });

        MetricCard Card(string label, string value, string trend, string caption, string symbol, Tone status, double[] history, ChartColor color, bool sparkline) {
            var card = new MetricCard()
                .Size(300, 170)
                .Theme(theme)
                .Metric(label, value)
                .Trend(trend)
                .Caption(caption)
                .Symbol(symbol)
                .BadgePlacement(MetricCardBadgePlacement.TopLeft)
                .Tone(status);
            return sparkline
                ? card.MiniSparkline(history, color: color, fillColor: color.WithAlpha(46))
                : card.MiniBars(history, maximum: 100, color: color, mutedColor: ChartColor.FromRgba(148, 163, 184, 70));
        }

        var cards = new[] {
            Card("Patch Rate", "94%", "+4 pp", "last 30 days", "OK", Tone.Success, new[] { 80d, 84d, 88d, 91d, 94d }, ChartColor.FromHex("#60A5FA"), true),
            Card("Warnings", "18", "-7", "open controls", "WRN", Tone.Warning, new[] { 72d, 64d, 51d, 42d, 35d }, ChartColor.FromHex("#F59E0B"), false),
            Card("Coverage", "1,284", "+96", "assets scanned", "INV", Tone.Info, new[] { 44d, 58d, 63d, 77d, 86d }, ChartColor.FromHex("#2DD4BF"), true)
        };

        var grid = Visual.MetricStrip("Transparent Report Summary", cards, g => g.Columns(3).PanelSize(300, 170))
            .Subtitle("Section and cards render as overlay chrome with transparent surfaces.")
            .Theme(theme)
            .RasterScale(outputScale);

        grid.Save(Path.Combine(output, "transparent-report-summary-metric-strip.svg"));
        grid.Save(Path.Combine(output, "transparent-report-summary-metric-strip.html"));
        grid.Save(Path.Combine(output, "transparent-report-summary-metric-strip.png"));
    }

    private static void SaveWeeklyProgressDashboard(string output, int outputScale) {
        var theme = WellnessTheme().Configure(builder => {
            builder.Light.Background = builder.Dark.Background = ChartColor.FromHex("#F6F7FA");
            builder.Light.ElevatedSurface = builder.Dark.ElevatedSurface = ChartColor.FromHex("#FFFFFF");
            builder.Light.Surface = builder.Dark.Surface = ChartColor.FromHex("#FFFFFF");
            builder.Light.Border = builder.Dark.Border = ChartColor.FromHex("#F0F2F6");
            builder.Light.PlotBorder = builder.Dark.PlotBorder = ChartColor.FromHex("#E4E7EF");
            builder.Light.Palette = builder.Dark.Palette = ChartPalettes.FromHex("#0F83F7", "#FF7A1A", "#E72CEB", "#52C7E9", "#C98A52");
            builder.CardRadius = 28;
            builder.PlotRadius = builder.BarRadius = 18;
            builder.CardShadowOpacity = 0.055;
        });
        var coolActivityTheme = WellnessTheme()
            .Configure(builder => { builder.Light.Background = builder.Dark.Background = ChartColor.FromHex("#F6F7FA"); builder.Light.ElevatedSurface = builder.Dark.ElevatedSurface = ChartColor.FromHex("#F8FBFF"); builder.Light.Surface = builder.Dark.Surface = ChartColor.FromHex("#FFFFFF"); builder.Light.Border = builder.Dark.Border = ChartColor.FromHex("#E9F3FF"); builder.Light.PlotBorder = builder.Dark.PlotBorder = ChartColor.FromHex("#E0EBF7"); })
            .WithPalette(ChartPalettes.FromHex("#0F83F7", "#FF7A1A", "#E72CEB", "#52C7E9", "#C98A52"))
            .Configure(builder => { builder.CardRadius = 28; builder.PlotRadius = builder.BarRadius = 18; })
            .Configure(builder => { builder.CardShadowOpacity = 0.055; });
        var warmTheme = WellnessTheme()
            .Configure(builder => { builder.Light.Background = builder.Dark.Background = ChartColor.FromHex("#F6F7FA"); builder.Light.ElevatedSurface = builder.Dark.ElevatedSurface = ChartColor.FromHex("#FFF9F3"); builder.Light.Surface = builder.Dark.Surface = ChartColor.FromHex("#FFF9F3"); builder.Light.Border = builder.Dark.Border = ChartColor.FromHex("#F2E7DA"); builder.Light.PlotBorder = builder.Dark.PlotBorder = ChartColor.FromHex("#F0E6DA"); })
            .WithPalette(ChartPalettes.FromHex("#FF7A1A", "#0F83F7", "#E72CEB", "#52C7E9", "#C98A52"))
            .Configure(builder => { builder.CardRadius = 28; builder.PlotRadius = builder.BarRadius = 18; })
            .Configure(builder => { builder.CardShadowOpacity = 0.055; });
        var blue = ChartColor.FromHex("#0F83F7");
        var orange = ChartColor.FromHex("#FF7A1A");

        var week = new DateStripBlock()
            .Size(800, 166)
            .Theme(theme)
            .Padding(18)
            .Header("May 9, 2026")
            .Item("s", "9", selected: true, color: blue)
            .Item("s", "10")
            .Item("m", "10")
            .Item("t", "12")
            .Item("w", "13")
            .Item("t", "14")
            .Item("f", "15");

        var water = new MetricCard()
            .Size(360, 140)
            .Theme(theme)
            .Icon(MetricCardIcons.Droplet)
            .BadgePlacement(MetricCardBadgePlacement.TopLeft)
            .MicroVisualSurface(MetricCardMicroVisualSurface.Inset)
            .Metric("Litres of water", "4.5", unit: "Litres");

        var calories = new MetricCard()
            .Size(360, 140)
            .Theme(warmTheme)
            .Icon(MetricCardIcons.Flame)
            .BadgePlacement(MetricCardBadgePlacement.TopLeft)
            .MicroVisualSurface(MetricCardMicroVisualSurface.Inset)
            .Metric("Calories", "2.3k", unit: "Kcal");

        var running = new MetricCard()
            .Size(360, 300)
            .Theme(coolActivityTheme)
            .Metric("Running", "30 mins")
            .MiniSparkline(new[] { 18d, 30d, 34d, 25d, 28d, 43d, 45d, 44d, 48d }, minimum: 0, maximum: 62, color: blue)
            .SecondaryMiniSparkline(new[] { 15d, 27d, 31d, 23d, 25d, 40d, 42d, 41d, 45d }, blue.WithAlpha(210))
            .MiniSparklineStyle(ChartLineAreaForm.Line)
            .MicroVisualPlacement(MetricCardMicroVisualPlacement.Hero)
            .MicroVisualSurface(MetricCardMicroVisualSurface.Inset)
            .Caption("7-day trend");

        var cycling = new MetricCard()
            .Size(360, 300)
            .Theme(warmTheme)
            .Metric("Cycling", "40 mins")
            .MiniSparkline(new[] { 16d, 25d, 28d, 21d, 22d, 35d, 38d, 37d, 42d }, minimum: 0, maximum: 62, color: orange)
            .SecondaryMiniSparkline(new[] { 13d, 22d, 25d, 18d, 19d, 32d, 35d, 34d, 39d }, orange.WithAlpha(210))
            .MiniSparklineStyle(ChartLineAreaForm.Line)
            .MicroVisualPlacement(MetricCardMicroVisualPlacement.Hero)
            .MicroVisualSurface(MetricCardMicroVisualSurface.Inset)
            .Caption("7-day trend");

        var goalsHeader = new SectionHeaderBlock()
            .Title("Today's Goals")
            .Size(800, 46)
            .Theme(theme)
            .Padding(0, 4, 0, 0)
            .TransparentBackground()
            .ShowCard(false);

        var friends = new EntityStripBlock()
            .Title("Duel with friends")
            .Size(800, 152)
            .Theme(theme)
            .Padding(18)
            .Item("Karrem", color: blue)
            .Item("Peter", color: orange)
            .Item("Pasel", color: ChartColor.FromHex("#E72CEB"))
            .Item("Libura", color: ChartColor.FromHex("#52C7E9"))
            .Item("Hakem", color: ChartColor.FromHex("#C98A52"));

        var grid = new VisualGrid()
            .Title("Your Weekly Progress")
            .Columns(2)
            .AdaptiveRowHeights()
            .Gap(20)
            .Padding(30)
            .Theme(theme)
            .RasterScale(outputScale)
            .Add(week, columnSpan: 2)
            .Add(water)
            .Add(calories)
            .Add(goalsHeader, columnSpan: 2)
            .Add(running)
            .Add(cycling)
            .Add(friends, columnSpan: 2);

        grid.Save(Path.Combine(output, "wellness-weekly-progress-dashboard.svg"));
        grid.Save(Path.Combine(output, "wellness-weekly-progress-dashboard.html"));
        grid.Save(Path.Combine(output, "wellness-weekly-progress-dashboard.png"));
    }

    private static VisualTheme WellnessTheme() => VisualTheme.Graphite().Configure(builder => {
            builder.Light.Background = builder.Dark.Background = Background;
            builder.Light.ElevatedSurface = builder.Dark.ElevatedSurface = Card;
            builder.Light.Surface = builder.Dark.Surface = Card;
            builder.Light.Border = builder.Dark.Border = Track;
            builder.Light.PlotBorder = builder.Dark.PlotBorder = Track;
            builder.Light.Foreground = builder.Dark.Foreground = Text;
            builder.Light.MutedForeground = builder.Dark.MutedForeground = Muted;
            builder.Light.Grid = builder.Dark.Grid = Track;
            builder.Light.Axis = builder.Dark.Axis = Track;
            builder.Light.Palette = builder.Dark.Palette = ChartPalettes.FromHex(Orange.ToHex(), Yellow.ToHex(), Green.ToHex(), "#6A7FDB");
            builder.Typography = new VisualTypography(builder.Typography.Family, titleSize: 28, subtitleSize: 14, axisTitleSize: 12, axisSize: 18, legendSize: 20, dataLabelSize: 20);
            builder.CardRadius = 30;
            builder.PlotRadius = builder.BarRadius = 14;
            builder.CardShadowOpacity = 0.03;
        });
}
