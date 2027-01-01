using System;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Topology;
using Xunit;

namespace ChartForgeX.Tests;

public sealed class ChartFactoryTests {
    [Fact]
    public void KindFactory_GivesEverySeriesItsKind() {
        var chart = Chart.Bar("Orders", c => c
            .Series("Completed", ChartPoints.FromValues(28, 34))
            .Series("Returned", ChartPoints.FromValues(2, 3))
            .Line("Target", ChartPoints.FromValues(30, 30)));
        Assert.Equal("Orders", chart.Title);
        Assert.Equal(new[] { ChartSeriesKind.Bar, ChartSeriesKind.Bar, ChartSeriesKind.Line }, chart.Series.Select(series => series.Kind));
    }

    [Fact]
    public void Series_WithoutADeclaredKindThrowsInsteadOfGuessing() {
        var chart = Chart.Create("Orders");
        Assert.Throws<InvalidOperationException>(() => chart.Series("Completed", ChartPoints.FromValues(28, 34)));
        Assert.Empty(chart.Series);
    }

    [Fact]
    public void TopologyChild_JoinsTheDiagramOnlyAfterItsCallbackSucceeds() {
        var topology = new TopologyChart();
        Assert.Throws<FormatException>(() => topology.Node("db", "Orders", _ => throw new FormatException()));
        Assert.Empty(topology.Nodes);
        topology.Node("db", "Orders", node => node.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Healthy));
        Assert.Equal(TopologyNodeKind.Database, Assert.Single(topology.Nodes).Kind);
    }
}
