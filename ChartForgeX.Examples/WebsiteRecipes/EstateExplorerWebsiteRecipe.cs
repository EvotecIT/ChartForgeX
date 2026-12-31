#region imports
using System.IO;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;
#endregion

/// <summary>The executable source for the website's interactive estate explorer.</summary>
public static class EstateExplorerWebsiteRecipe {
    /// <summary>Creates the estate and its initial hierarchical navigation state.</summary>
    public static GraphScene Create() {
#region estate
        var graph = new GraphScene("estate", "Global estate")
            .Node("global", "Global", node => node.BadgeText = "42")
            .Node("europe", "Europe", node => {
                node.ParentId = "global";
                node.SecondaryLabel = "4 sites · 18 workloads";
                node.Status = "warning";
            })
            .Node("americas", "Americas", node => {
                node.ParentId = "global";
                node.SecondaryLabel = "3 sites · 14 workloads";
                node.Status = "healthy";
            })
            .Node("apac", "Asia Pacific", node => {
                node.ParentId = "global";
                node.SecondaryLabel = "2 sites · 10 workloads";
                node.Status = "healthy";
            })
            .Edge("global-europe", "global", "europe",
                configure: edge => edge.Directed = true)
            .Edge("global-americas", "global", "americas",
                configure: edge => edge.Directed = true)
            .Edge("global-apac", "global", "apac",
                configure: edge => edge.Directed = true)
            .Edge("europe-apac", "europe", "apac", "replication",
                edge => edge.Status = "warning");
#endregion
#region sites
        foreach (var (id, label, region) in new[] {
            ("warsaw", "Warsaw", "europe"), ("london", "London", "europe"),
            ("frankfurt", "Frankfurt", "europe"), ("new-york", "New York", "americas"),
            ("toronto", "Toronto", "americas"), ("sydney", "Sydney", "apac"),
            ("singapore", "Singapore", "apac")
        }) {
            graph.Node(id, label, node => node.ParentId = region)
                .Edge(region + "-" + id, region, id,
                    configure: edge => edge.Directed = true);
        }
#endregion
#region layout
        graph.Options.SuperTopologyDefaults();
        graph.Options.Layout.Mode = GraphLayoutMode.Hierarchical;
        graph.Options.Hierarchy.InitialRootNodeId = "global";
        graph.Options.Hierarchy.InitialDepth = 1;
#endregion
        return graph;
    }

    /// <summary>Writes the ordinary self-contained explorer page.</summary>
    public static void Save(GraphScene graph) {
#region save
        var html = graph.ToGraphExplorerHtml(options => {
            options.RenderBackend = HtmlGraphRenderBackend.Svg;
            options.ThemeMode = ThemeMode.Auto;
            options.IncludeThemeToggle = true;
        });

        File.WriteAllText("estate.html", html);
#endregion
    }
}
