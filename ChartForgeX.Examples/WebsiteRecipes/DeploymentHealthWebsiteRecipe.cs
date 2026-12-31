#region imports
using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
#endregion

/// <summary>The executable source for the website's first static chart.</summary>
public static class DeploymentHealthWebsiteRecipe {
    /// <summary>Creates the same chart in either website theme.</summary>
    public static Chart Create(ThemeMode mode = ThemeMode.Light) {
#region chart
        var chart = new Chart()
            .ThemeMode(mode)
            .Title("Deployment health")
            .XAxis(x => x.Title("Run"))
            .YAxis(y => y.Title("Checks"))
            .Size(800, 434)
            .XLabels("Mon", "Tue", "Wed", "Thu", "Fri")
            .SmoothArea("Passed", Points(820, 940, 980, 1040, 1120))
            .SmoothLine("Failed", Points(22, 30, 28, 21, 18),
                ChartColor.FromRgb(248, 113, 113));
#endregion
        return chart;
    }

    /// <summary>Writes the ordinary standalone example outputs.</summary>
    public static void Save(Chart chart) {
#region save
        chart.Save("deployment-health.svg");
        chart.Save("deployment-health.html");
        chart.Save("deployment-health.png");
#endregion
    }

#region points
    static IEnumerable<ChartPoint> Points(params double[] values) {
        for (var index = 0; index < values.Length; index++) {
            yield return new ChartPoint(index + 1, values[index]);
        }
    }
#endregion
}
