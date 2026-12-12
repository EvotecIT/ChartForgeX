---
description: "Render tables, lists, metric cards and timelines as native SVG, PNG or HTML, then compose exact facts with charts in a visual grid."
---

# Visual Blocks

`ChartGrid` remains a chart-only composition surface in core. Install `ChartForgeX.Visuals` and use the `ChartForgeX.VisualBlocks` namespace for tables, lists, metric cards, status panels, and infographic snippets.

Core also provides `TreeViewBlock` for static directory trees. It uses immutable `TreeViewItem` rows, stable parent IDs, measured captions/descriptions, native file/folder icons and shared SVG/PNG geometry. Class names and external icon references remain inert metadata. This diagram owner is available without the Visuals package; it does not read a filesystem or collect host data.

```csharp
using ChartForgeX.VisualBlocks;

var tree = TreeViewBlock.Create()
    .Title("Build inputs")
    .AddItem("root", "Source/")
    .AddItem("engine", "Engine.cs", "root", "Native rendering")
    .AddItem("docs", "README.md", "root", "Public usage");
tree.ShowIcons = true;
tree.NaturalSize(520, 300);
```

Typed artifacts serialize through the existing `VisualArtifactInterchangeEnvelope` TreeView family and import with `ToTreeViewBlock()`. The envelope retains authoring identity and extension metadata; the imported block retains editable rows, native presentation and accessibility. Wire IDs obey the existing 512-character limit and are never silently rewritten. Older readers without TreeView support reject the new family.

Rows use contiguous preorder and parents precede descendants. Explicit file rows reject children. Call `NaturalSize` after changing data, padding or typography. Native bounds are 10,000 rows, 128 levels and 8,192 pixels per axis; small explicit frames reject rather than omitting rows. Captions can shorten while full labels and descriptions remain in the model and SVG row titles.

Current Visuals primitives:

- `ChartTable` for structured rows, columns, headers, alignment, formattable values, row striping, status columns, conditional row/cell colors, dense mode, table-cell badges/chips, mini bars/sparklines, transparent backgrounds, and SVG/PNG/HTML export.
- `ChartList` for bullets, numbered lists, key/value rows, checklists, status lists, and compact inventory summaries.
- `MetricCard` for one KPI with label, value, trend, status, optional comparison/supporting text, and embedded mini bars or sparklines for compact history/current-state cards.
- `SegmentedMetricBlock` for fixed-count progress rows, ordered funnel columns, balanced capsule loops, part-to-whole strips, and distribution rows using one generic item model and a `SegmentedMetricStyle` visual-treatment enum.
- `HeatmapInsightCard` for dashboard matrix cards with a reporting period, value cells, a right-side insight rail, and a color key.
- `WorkloadListBlock` for staff, ranked people, or merchant rows with avatar/initial slots, progress rails, status notes, and right-aligned values.
- `ActivityTimelineBlock` for static SVG/PNG timeline overlays with section labels, status nodes, connector spines, nested checklist rows, hidden-item summaries, timestamps, badges, compact event rows, and node symbols.
- [`WeekCalendarBlock`](#week-calendar) for timed events and all-day spans in a static week view.
- `ScheduleTimelineBlock` for dense time-of-day swimlanes with rounded event pills, status stripes, current-time markers, clipped-event metadata, badges, and avatar stacks.
- `VisualGrid` for composing charts and visual blocks side by side without forcing non-chart content into `ChartGrid`.

Visual blocks render structured facts with a bounded layout:

- no spreadsheet engine
- no arbitrary HTML renderer
- no region-specific assumptions
- no dependency on `System.Drawing` or external table/list libraries
- static SVG/HTML/PNG output by default
- shared `VisualTheme`, explicit light/dark mode, `ChartColor`, `ChartPalettes`, transparent background, and PNG density concepts
- Wardley component outlines, evolution arrows, accelerator markers and icon curves share their geometry between SVG and PNG. Theme colours and authored transparency apply to both outputs; font coverage and curved-edge antialiasing can still differ.

Table and list body text and row heights scale with `VisualTheme.Typography.DataLabelSize`; dense mode keeps its smaller proportions. Their title and subtitle sizes remain independent. Compact lists and metric cards keep the positions assigned by their own row and card layouts, including when padding is zero. A metric symbol badge reserves space above inline history and uses the selected theme's foreground ink.

Packet, block-layout, Git graph, Wardley, Venn and fishbone body text follows `VisualTheme.Typography.DataLabelSize`. Each native text role retains its proportion to the default body size; title and subtitle sizes control headings independently. Set the body size to change node labels, relationship labels and small annotations together in SVG and PNG. Existing fixed layout bounds can shorten long text at larger sizes.

Example:

```csharp
using ChartForgeX;
using ChartForgeX.Themes;
using ChartForgeX.Typography;
using ChartForgeX.VisualBlocks;

var table = ChartTable.Create()
    .Title("Drive Summary")
    .Theme(VisualTheme.TransparentOverlay()).ThemeMode(ThemeMode.Dark)
    .TransparentBackground()
    .AddColumn("Drive")
    .AddColumn("Used", TextAlignment.Right, format: "0%")
    .AddColumn("Free", TextAlignment.Right)
    .AddColumn("Status")
    .AddRow("C:", 0.72, "128 GB", "OK")
    .AddRow("D:", 0.91, "34 GB", "Warning")
    .StatusColumn("Status")
    .Dense();

table.SaveSvg("drives.svg");
table.SaveHtml("drives.html");
table.SavePng("drives.png");
```

Themes are immutable snapshots shared by charts, diagrams, blocks and canvases. `Theme(theme).ThemeMode(mode)` selects one palette, and `ThemeMode(mode)` alone changes it without replacing the theme. `Theme(builder => ...)` creates and assigns a new snapshot for the block:

```csharp
table.Theme(builder => {
    builder.Dark.Accent = ChartColor.FromHex("#60A5FA");
    builder.Typography = new VisualTypography(dataLabelSize: 14);
});
```

A `VisualGrid` has its own theme and mode for its frame and headings; it starts with Graphite in light mode. Configure each child when the whole composition should share a palette. Adding a child does not change the grid's theme. Use block options such as `ShowCard(false)` and grid frame settings to control local framing.

Table cells can host bounded badges, chips, and microvisuals for dashboard tables without embedding full charts in each row:

```csharp
var vacancies = ChartTable.Create()
    .Title("Recent Vacancies")
    .Dense()
    .Columns("Company", "Job Title", "Applications", "New", "Trend")
    .AddRow("Google", "Software Engineer", "92", "", "")
    .AddRow("Microsoft", "Software Engineer", "92", "", "")
    .UpdateRow(0, row => {
        row.Cells[3].Badge("22 new", Tone.Info, ChartColor.FromHex("#7C3AED"));
        row.Cells[4].Sparkline(new[] { 12d, 16d, 13d, 19d, 22d }, color: ChartColor.FromHex("#7C3AED"));
    })
    .UpdateRow(1, row => {
        row.Cells[3].Badge("12 new", Tone.Info, ChartColor.FromHex("#7C3AED"));
        row.Cells[4].MiniBars(new[] { 10d, 14d, 12d, 11d, 12d }, color: ChartColor.FromHex("#7C3AED"));
    });
```

Metric cards can carry a short micro bar history without becoming a full chart:

```csharp
var cpu = MetricCard.Create()
    .Metric("CPU Load", "38%")
    .Trend("-6%")
    .Caption("5 minute trend")
    .Symbol("CPU")
    .BadgePlacement(MetricCardBadgePlacement.TopLeft)
    .Tone(Tone.Success)
    .MiniBars(new[] { 48d, 52d, 44d, 41d, 38d }, maximum: 100);
```

Use a mini sparkline when the shape of recent movement matters more than discrete columns:

```csharp
var latency = MetricCard.Create()
    .Metric("Latency", "18 ms")
    .Trend("-12 ms")
    .Caption("last samples")
    .Tone(Tone.Info)
    .MiniSparkline(new[] { 42d, 36d, 31d, 28d, 24d, 18d });
```

Metric strips provide a reusable section preset for PowerBGInfo-style card rows:

```csharp
var section = VisualGrid.CreateMetricStrip("Endpoint Snapshot", new[] {
    MetricCard.Create().Metric("CPU Load", "38%").Symbol("CPU").BadgePlacement(MetricCardBadgePlacement.TopLeft).MiniSparkline(new[] { 52d, 48d, 44d, 41d, 38d }),
    MetricCard.Create().Metric("Memory Used", "71%").MiniBars(new[] { 55d, 59d, 63d, 68d, 71d }, maximum: 100)
});
```

## Native journey and categorical timeline diagrams

The dependency-free core namespace `ChartForgeX.VisualBlocks` includes `JourneyDiagramBlock` and `TimelineDiagramBlock`. They render through the same native SVG scene and PNG raster owner as the other core diagrams. Journey tasks have stable identities, a one-to-five score, optional section identity and actor membership. Timeline periods have ordered text events and optional section identity; reading direction is explicit and period labels are never inferred to be durations.

```csharp
var journey = JourneyDiagramBlock.Create()
    .AddSection("resolve", "Resolve")
    .AddTask("diagnose", "Diagnose", 3, new[] { "Customer", "Agent" }, "resolve")
    .AddTask("recover", "Recover", 5, new[] { "Agent" }, "resolve");
var timeline = TimelineDiagramBlock.Create()
    .AddSection("delivery", "Delivery")
    .AddPeriod("launch", "Before launch", new[] { "Interview users", "Review findings" }, "delivery");
```

## Terminal Presentations

`TerminalStory`, in `ChartForgeX.Stories`, creates a deterministic console presentation from structured commands and output. It does not execute commands. That separation makes the same renderer suitable for authored product demos, documentation, release evidence, and transcripts captured by a caller-controlled script:

```csharp
using ChartForgeX.Terminal;
using ChartForgeX.Themes;

var results = TerminalTable.Create()
    .Columns("CHECK", "STATUS")
    .AddRow("Restore", "PASS")
    .AddRow("Tests", "PASS");

var console = TerminalStory.Create()
    .Title(@"pwsh - C:\OpenSource")
    .Dialect(TerminalDialect.PowerShell)
    .Theme(TerminalThemes.PowerShell()).ThemeMode(ThemeMode.Dark)
    .WindowStyle(TerminalWindowStyle.WindowsTerminal)
    .WorkingDirectory(@"C:\OpenSource")
    .Command(@".\Invoke-Validation.ps1")
    .Output("Running release validation...", Tone.Muted)
    .Table(results)
    .Output("Ready", Tone.Success);

console.SaveSvg("validation.svg");
console.SaveGif("validation.gif");
```

Available dialects are PowerShell, Bash, command prompt, Python, C#, and custom prompts. Dialect, palette, and window chrome are independent: a PowerShell prompt can use any theme with macOS, Windows Terminal, minimal, or no title-bar chrome. The structured model also supports blank lines, bounded pauses, semantic output tones, progress bars, and compact monospace tables. `PlaybackSpeed` applies a coherent Slow, Normal, or Fast pace, while `InitialDelaySeconds`, `CharactersPerSecond`, `LineDelaySeconds` and `TabHoldSeconds` independently tune code typing and the minimum reading time before a tab switch. SVG and HTML animate without JavaScript. GIF and APNG reuse the exact terminal timeline for portable chat, issue, and documentation embeds. PNG, print, and `prefers-reduced-motion` expose the same completed transcript immediately.

Use `TerminalStoryAnimationOptions` when a host needs a different frame rate, single-play output, a longer completed-state hold, a denser raster, or a different frame budget. The default 10 FPS, one-times-density GIF is intentionally suitable for Discord-style sharing without turning the export into a browser recording.

Use `InitialTab`, `DeclareTab`, and `SelectTab` for an explicit multi-shell walkthrough. `OpenTab` is the shorter declare-and-select operation. Tabs preserve their own transcript buffers, prompts, directories, semantic icons, and palettes. The default initial session is named `main`; static and reduced-motion output show the completed active tab, while accessible transcript text includes every session.

## Generic source-to-result stories

Use `VisualStory` when the presentation contains more than a terminal transcript. Each scene contains named source, terminal, media, or text panels, while each declared outcome points at the panel that proves the promised result. The last scene must contain every outcome panel. This makes “code creates a chart,” “request returns this response,” and “filter produces this image” enforceable story contracts instead of captions that can drift from the rendered demo.

Stories accepts exact `StorySourceText` plus optional renderer-neutral syntax spans. It does not execute source or depend on PowerShell, Roslyn, Tree-sitter, or regex coloring. Hosts can implement `IStorySourceTokenizer`; production tooling can execute an explicitly trusted producer before it hands ChartForgeX the resolved artifacts.

## Script-Free Visual Stories

`VisualMotionTimeline` and `VisualMotionPresentation`, in `ChartForgeX.Stories`, add a deterministic presentation to a static `VisualGrid` without JavaScript. Assign stable target IDs when adding panels, then sequence restrained entrances or emphasis cues:

```csharp
using ChartForgeX.Motion;
using System.IO;

var motion = VisualMotionTimeline.Create()
    .Reveal("title", durationSeconds: 0.65)
    .Fade("subtitle", delaySeconds: 0.12, durationSeconds: 0.5)
    .Cascade(new[] { "projects", "users", "releases" }, initialDelaySeconds: 0.28)
    .Rise("portfolio", delaySeconds: 0.72);

var grid = VisualGrid.Create()
    .Title("Engineering Portfolio")
    .Subtitle("A reusable story for profiles, releases, reports, or dashboards")
    .Columns(3)
    .Add("projects", projectsCard)
    .Add("users", usersCard)
    .Add("releases", releasesCard)
    .Add("portfolio", portfolioTable, columnSpan: 3);
var story = VisualMotionPresentation.Create(grid, motion);

File.WriteAllText("portfolio.svg", story.ToSvg());
File.WriteAllText("portfolio.html", story.ToHtmlPage());
File.WriteAllBytes("portfolio.png", story.ToPng());
```

Motion applies to SVG and complete HTML-page output. PNG always renders the exact completed state. The generated CSS also exposes that completed state for `prefers-reduced-motion` and print, so motion stays decorative rather than becoming a content dependency.

Action buttons, menus, checkboxes, and navigation belong in the host or an interaction adapter. Static blocks retain factual labels and values.

The mini bar and mini sparkline geometry is shared by the SVG and PNG visual-block renderers, so improvements to compact line/bar polish can be applied once instead of redoing each output format separately.

Heatmaps can be tuned for dashboard matrix cards without hand-editing renderer output:

```csharp
var appointmentVolume = Chart.Create()
    .Title("Appointment Volume")
    .Heatmap(h => h.CellGap(5).CellRadius(7).ValueTextMode(ChartHeatmapValueTextMode.Always))
    .Heatmap(heatmap => heatmap.ColorDimension(options => options.ShowLegend = false))
    .XLabels("Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat")
    .AddHeatmapRows(new[] {
        ChartHeatmapRow.Create("9 AM", 9, 3, 2, 6, 4, 4, 12),
        ChartHeatmapRow.Create("10 AM", 11, 2, 4, 6, 7, 6, 9)
    });
```

Point-color ranges keep compact peak-window bar cards readable without one call per highlighted point:

```csharp
var peakHours = Chart.Create()
    .DashboardBarPanelStyle()
    .HighlightXAxisRange(7.5, 11.5, ChartColor.FromHex("#DE442F"), opacity: 0.08, label: "review-peak-window")
    .AddBar("Reviews", new[] { 3d, 1, 3, 1, 0, 0, 0, 9, 10, 9, 7 }, ChartColor.FromHex("#D9DCE3"));

peakHours.Series[0].PointColorRange(7, 4, ChartColor.FromHex("#DE442F"));
```

Stacked horizontal row cards can use a dashboard preset for department or status splits:

```csharp
var departments = Chart.Create()
    .Title("Employer by Department")
    .DashboardStackedRowStyle(showTotals: true)
    .XLabels("Engineering", "Maintenance", "Human Resources", "IT")
    .AddHorizontalBar("All employee", new[] { 68d, 62, 65, 70 }, ChartColor.FromHex("#7057E6"))
    .AddHorizontalBar("Terminated", new[] { 25d, 28, 27, 25 }, ChartColor.FromHex("#5FD3D9"))
    .AddHorizontalBar("New hires", new[] { 14d, 12, 13, 15 }, ChartColor.FromHex("#FFB05C"));
```

Multi-line trend cards can pair premium strokes with a reusable focus marker:

```csharp
var attendance = Chart.Create()
    .Title("Attendance Rate")
    .DashboardTrendPanelStyle(showLegend: true)
    .XLabels("Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul")
    .AddSmoothLine("On-time", new[] { 21d, 23, 25, 37, 31, 28, 47 }, ChartColor.FromHex("#7057E6"))
    .AddSmoothLine("Late attend", new[] { 24d, 20, 28, 22, 30, 34, 39 }, ChartColor.FromHex("#FFB05C"))
    .AddSmoothLine("Absent", new[] { 18d, 22, 17, 14, 23, 20, 31 }, ChartColor.FromHex("#5FD3D9"))
    .DashboardTrendFocus(4, 37, "Apr", ChartColor.FromHex("#7057E6"), ChartDataLabelPlacement.Right);
```

Segmented metric blocks provide fixed-count progress rows, exact-value performance rows, capsule loops, part-to-whole status strips, funnel columns, and distribution rows without domain-specific card APIs. Items use the theme palette by default; provide a color or semantic status only when a specific item needs one. Filled and empty segments use the shared palette and borders in SVG and PNG:

`HeaderSymbol(symbol)` adds a compact identity badge to progress rows, capsule loops, funnel columns, composition strips, and distribution rows.

```csharp
var progress = SegmentedMetricBlock.Create(SegmentedMetricStyle.ProgressRows)
    .Title("Project Progress")
    .Subtitle("Overall completion rate all projects.")
    .HeaderSymbol("%")
    .AddItem("Performing Progress", 89, segments: 44, delta: "+10.2%", tone: Tone.Success)
    .AddItem("Target Sales", 67, segments: 44, delta: "+2.2%", tone: Tone.Info)
    .Caption("Up by 6% compared to last week");
```

When an item needs several options, pass a callback or a prebuilt `SegmentedMetricItem` instead of relying on more domain-specific overloads:

```csharp
var progressWithConfiguredRows = SegmentedMetricBlock.Create()
    .AddItem("Revenue Growth", 87, item => {
        item.Maximum = 100;
        item.Segments = 35;
        item.Delta = "+4.3%";
        item.Tone = Tone.Success;
    })
    .AddItem(new SegmentedMetricItem("Operational Costs", 58)
        .Maximum(100).Segments(35)
        .Delta("-6.4%")
        .Tone(Tone.Danger));
```

Set `DisplayValue` when progress rows should show exact values instead of derived percentages. The row can still use `Value` and `Maximum` for filled segment geometry. `DisplayValue` accepts ordinary values plus an optional format, so callers do not need to pre-format simple counts or currency strings:

```csharp
var performance = SegmentedMetricBlock.Create(SegmentedMetricStyle.ProgressRows)
    .Title("Content Performance")
    .AddItem(new SegmentedMetricItem("Posts", 86)
        .Maximum(100).Segments(44)
        .DisplayValue(132034, "N0")
        .Delta("+4.3%")
        .Tone(Tone.Success));
```

Part-to-whole strips are the same model again: a calmer visual treatment for certificate counts, sales platforms, checks, inventory states, or any other split:

```csharp
var certificates = SegmentedMetricBlock.Create(SegmentedMetricStyle.CompositionStrip)
    .Title("Certificate Count")
    .Subtitle("Inventory split by lifecycle state.")
    .Metric("Certificates", 277)
    .AddItem("Valid", 164, displayValue: "164")
    .AddItem("Expiring", 48, displayValue: "48")
    .AddItem("Revoked", 24, displayValue: "24")
    .AddItem("Unknown", 41, displayValue: "41");
```

Use `CapsuleLoop` for intentionally balanced compact part-to-whole compositions. Skewed inventory and count data should use `CompositionStrip` or `DistributionRows` so exact values stay calm and readable.

```csharp
var channels = SegmentedMetricBlock.Create(SegmentedMetricStyle.CapsuleLoop)
    .Title("Channel Share")
    .AddItem("Direct", 40, displayValue: "24,000")
    .AddItem("Partner", 35, displayValue: "21,000")
    .AddItem("Referral", 15, displayValue: "9,000")
    .AddItem("Other", 10, displayValue: "6,000");
```

Ordered stage visuals use the same item model. `segments` controls the compact vertical tick count for each stage:

```csharp
var funnel = SegmentedMetricBlock.Create(SegmentedMetricStyle.FunnelColumns)
    .Title("Conversion Funnel")
    .AddItem("Clicks", 82000, segments: 24, displayValue: "82,000")
    .AddItem("Added to Cart", 7200, segments: 16, displayValue: "7,200")
    .AddItem("Payment", 1230, segments: 12, displayValue: "1,230")
    .AddItem("Abandoned Cart", 5970, segments: 15, displayValue: "5,970");
```

Heatmap insight cards cover the appointment-volume pattern where the matrix needs a reusable right rail instead of an ordinary legend:

```csharp
var appointmentVolume = HeatmapInsightCard.Create()
    .Title("Appointment Volume")
    .PeriodLabel("Jan 7 - Jan 13, 2024")
    .Columns("S", "M", "T", "W", "T", "F", "S")
    .Minimum(0).Maximum(12).LowColor(ChartColor.FromHex("#D7F5F7")).HighColor(ChartColor.FromHex("#08798C"))
    .AddRow("9 AM", 9, 3, 2, 6, 4, 4, 12)
    .AddRow("10 AM", 11, 2, 4, 6, 7, 6, 9)
    .AddInsight("Fri, 5 PM - 6 PM", "16 appointments")
    .AddInsight("Mon, 7 PM - 9 PM", "12 appointments");
```

Composition strips use the same `SegmentedMetricBlock` surface with a different visual treatment:

```csharp
var tasks = SegmentedMetricBlock.Create(SegmentedMetricStyle.CompositionStrip)
    .Title("Overall Tasks")
    .Metric("Tasks", 23, "Task")
    .AddItem("On Going", 12, pattern: ChartFillPattern.DiagonalForward)
    .AddItem("Under Review", 6)
    .AddItem("Finish", 4);
```

Distribution rows also use `SegmentedMetricBlock`; the optional symbol/display-value fields stay generic:

```csharp
var currencies = SegmentedMetricBlock.Create(SegmentedMetricStyle.DistributionRows)
    .Title("Net Earning")
    .Metric("Net earning", "EUR 56,980.00", caption: "Last month")
    .AddItem("Euro (EUR)", 38.48, color: ChartColor.FromHex("#1389F2"), symbol: "EUR", displayValue: "EUR 20.23")
    .AddItem("United States Dollar (USD)", 14.11, color: ChartColor.FromHex("#24D47B"), symbol: "USD", displayValue: "EUR 12.00")
    .AddItem("British Pound Sterling (GBP)", 12.55, color: ChartColor.FromHex("#5FD3D9"), symbol: "GBP", displayValue: "EUR 10.00");
```

Workload list blocks cover staff-capacity rows and ranked people lists:

```csharp
var workload = WorkloadListBlock.Create()
    .Title("Today Staff Workload")
    .AddPerson("Panji Dwi", "Zumba Trainer", 4, 8, Tone.Neutral, "PD", "4/8")
    .AddPerson("Raihan Fikri", "Aerobik Trainer", 10, 8, Tone.Danger, "RF", "10/8", note: "Overload")
    .AddPerson("Mufti Hidayat", "Massage Specialist", 6, 8, Tone.Success);
```

Activity timelines provide the chart-like vertical event-spine pattern without flattening nested checklist rows into a generic list. App chrome such as tabs, notes, and action buttons belongs in semantic HTML/interactivity rather than this static SVG/PNG block:

```csharp
var timeline = ActivityTimelineBlock.Create()
    .TransparentBackground()
    .ShowCard(false)
    .ShowEventSurfaces(false)
    .AddSection("In-progress")
    .AddEvent("Shipment", tone: Tone.Info, detail: "Delivery by Royal Mail Standard", symbol: "S")
    .AddEvent("Shipment 1", tone: Tone.Neutral, symbol: "1")
    .AddChecklistItem("Carrier confirmed", completed: true, muted: true)
    .AddChecklistItem("Packing in progress", completed: false)
    .AddHiddenSummary(6, "items hidden")
    .AddSection("Completed")
    .AddEvent("Order created", tone: Tone.Success, symbol: "OK");
```

Schedule timelines cover planner-style time-of-day swimlanes:

```csharp
var schedule = ScheduleTimelineBlock.Create()
    .Title("Project Timeline")
    .Start(8).End(17).TickInterval(1)
    .CurrentTime(14.2)
    .Subtitle("12 Feb 2025")
    .AddEvent("Meeting Brief Project", 8, 10, lane: 0, color: ChartColor.FromHex("#5EA2F6"), avatars: new[] { "AM", "RF", "PD" })
    .AddEvent("Research Analyze Content", 9, 11, lane: 1, color: ChartColor.FromHex("#8B5CF6"), avatars: new[] { "SC", "MR" })
    .AddEvent("Report Review", 16, 17.2, lane: 0, color: ChartColor.FromHex("#5EA2F6"), badge: "Report");
```

### Week calendar

Use `WeekCalendarBlock` from `ChartForgeX.Visuals` for a static schedule on a wallpaper, in a report or in an email.
The first date starts the week. Each visible day has a column and the days share one vertical clock.

```csharp
using System;
using System.IO;
using ChartForgeX;
using ChartForgeX.VisualBlocks;

var monday = new DateTime(2026, 12, 7);
var week = WeekCalendarBlock.Create(monday)
    .Title("Operations")
    .Size(960, 540)
    .VisibleDays(DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
        DayOfWeek.Thursday, DayOfWeek.Friday)
    .VisibleHours(TimeSpan.FromHours(7), TimeSpan.FromHours(18))
    .WorkingHours(new TimeSpan(8, 30, 0), new TimeSpan(17, 30, 0))
    .CurrentTime(monday.AddHours(12))
    .AddAllDayEvent("On call", monday, monday.AddDays(3), Tone.Success)
    .AddEvent("Planning", monday.AddHours(9), monday.AddHours(11))
    .AddEvent("Review", monday.AddHours(10), monday.AddHours(12), Tone.Warning, outlined: true)
    .AddEvent("Migration", monday.AddHours(16), monday.AddDays(1).AddHours(10));

File.WriteAllText("week.svg", week.ToSvg());
File.WriteAllBytes("week.png", week.ToPng());
```

The on-call strip covers Monday through Wednesday. Every end is exclusive. A meeting ending at midnight
leaves the following morning clear. The migration appears twice, once on each side of midnight.
An ellipsis at a time boundary means the event continues outside that day's visible hours.
Overlapping meetings share the day column until the last meeting in their group ends.

Supply wall times in one display zone. Convert instants and expand recurring events before adding them.
A repeated hour shares the same vertical space. End times must follow starts on that clock.
The marker appears only when you supply `CurrentTime`. Set `Culture` for weekday labels.
The default view shows seven days from 08:00 to 18:00. Working-hour shading is optional and defaults
to Monday through Friday when enabled. Pass weekdays after the two times to change the work week.

Short events retain their actual height. Narrow or short events may have no caption. The SVG description
keeps the original names and intervals of visible events. For a dense PNG, increase the size or select
fewer days. Leave room for all-day rows above the hour grid.

Visual blocks are exercised through real host-surface contracts as well as isolated component examples. The generated gallery includes a compact 584-pixel email summary, report strips, and a transparent overlay; those artifacts share the same SVG/PNG numeric baseline as charts, topology, wallpapers, and social previews.

Further extension points should continue to be driven by real PowerBGInfo, ImagePlayground, email, Word, and wallpaper scenarios:

- richer table/list style presets
- optional small icon symbols for status cells and list markers
- reusable status palettes
- compact infographic snippets that reuse shared primitive layout/styling, not arbitrary markup
- additional host-sized fixtures when a new reusable layout contract lands
