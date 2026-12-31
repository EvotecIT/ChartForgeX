# Common charts and diagrams

Short answers to what people look for first. Every sample needs `using ChartForgeX;`
and `using ChartForgeX.Core;`; add `using ChartForgeX.Primitives;` for `ChartPoint`.

## Dates on an axis

Build the points from `DateTime` values. An axis nobody configured then uses the time
scale and writes dates:

```csharp
var orders = Chart.Line("Orders by week", c => c
    .Series("Orders", new[] {
        new ChartPoint(new DateTime(2026, 1, 5), 28),
        new ChartPoint(new DateTime(2026, 1, 12), 34),
        new ChartPoint(new DateTime(2026, 1, 19), 41)
    }));

orders.XAxis(x => x.TickStep(new ChartTimeTickInterval(ChartTimeTickUnit.Week)));
```

`ChartPoint.X` stays a `double`, so a point built from a number is a number: one such
point anywhere on the axis keeps the whole axis numeric. A scale, value format, numeric
tick step or label of your own also wins. `x.TimeScale()` asks for dates in every case,
and `x.Scale(ChartScaleKind.Linear)` for numbers.

## Stacked bars

```csharp
var tickets = Chart.Bar("Tickets by team", c => c
    .XLabels("North", "South", "East")
    .Bars(b => b.Stacked())
    .Series("Open", ChartPoints.FromValues(12, 9, 14))
    .Series("Closed", ChartPoints.FromValues(31, 27, 22)));
```

`HorizontalBar` series stack the same way.

## Trend line

A trend line is a series of its own, calculated from the points you give it:

```csharp
var readings = ChartPoints.FromValues(12, 15, 14, 19, 22, 21);
var load = Chart.Create("Load", c => c
    .Scatter("Measured", readings)
    .TrendLine("Trend", readings));
```

## Gantt

```csharp
var plan = Chart.Create("Release plan", c => c
    .GanttTask("Design", new DateTime(2026, 1, 1), new DateTime(2026, 1, 15), progress: 1)
    .GanttTask("Build", new DateTime(2026, 1, 11), new DateTime(2026, 2, 15), progress: .5, dependsOn: c.Series[0])
    .GanttMilestone("Ship", new DateTime(2026, 3, 1)));
```

## Gauge

```csharp
var disk = Chart.Create("Disk", c => c.Gauge("Used", 72));
var response = Chart.Create("Response", c => c.Gauge("Median", 240, min: 0, max: 500));
```

## Diagrams

`Diagram` starts every diagram. Flow and sequence diagrams take an ID before the title,
and every step, node and participant takes its ID first, then its label:

```csharp
using ChartForgeX.Topology;
using ChartForgeX.VisualArtifacts;

var services = Diagram.Topology("Services", d => d
    .Node("api", "API", n => n.Kind(TopologyNodeKind.Service))
    .Node("db", "Orders", n => n.Kind(TopologyNodeKind.Database))
    .Edge("api-db", "api", "db", "reads"));

var approval = Diagram.Flow("approval", "Invoice approval", d => d
    .Step("received", "Received")
    .Step("approved", "Approved")
    .Connector("received", "approved", "under 500"));

var signIn = Diagram.Sequence("sign-in", "Sign in", d => d
    .Participant("user", "User")
    .Participant("site", "Site")
    .Message("user", "site", "Open"));
```

## One file, two libraries

ChartForgeX, HtmlForgeX and CanopyX each have their own `Tone`, `ThemeMode` and `Icon`.
In a file that uses two of them, name the one you mean:

```csharp
using Tone = ChartForgeX.Tone;
using ThemeMode = ChartForgeX.ThemeMode;
```

The members have the same names, so text converts between them:
`ChartForgeX.Tone.Parse(other.ToString())`.
