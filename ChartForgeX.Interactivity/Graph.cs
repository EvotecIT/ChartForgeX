using System;
using ChartForgeX.Interactivity;

namespace ChartForgeX;

/// <summary>Creates graphs for the interactive explorer.</summary>
public static class Graph {
    /// <summary>Creates a graph scene of nodes, edges and clusters.</summary>
    /// <param name="id">A stable scene identifier.</param>
    /// <param name="title">The title.</param>
    /// <param name="configure">Adds the content and sets the options.</param>
    /// <returns>The new scene.</returns>
    public static GraphScene Scene(string id, string title, Action<GraphScene>? configure = null) {
        var scene = new GraphScene(id, title);
        configure?.Invoke(scene);
        return scene;
    }
}
