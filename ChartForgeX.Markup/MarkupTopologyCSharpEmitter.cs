using System;
using System.Globalization;
using System.Text;
using ChartForgeX.Topology;

namespace ChartForgeX.Markup;

/// <summary>
/// Emits C# builder code for topology markup documents.
/// </summary>
public static class MarkupTopologyCSharpEmitter {
    /// <summary>
    /// Emits fluent C# code that rebuilds a topology document.
    /// </summary>
    /// <param name="document">The topology document.</param>
    /// <returns>C# source code.</returns>
    public static string Emit(MarkupTopologyDocument document) {
        if (document == null) throw new ArgumentNullException(nameof(document));
        var sb = new StringBuilder();
        sb.AppendLine("using ChartForgeX.Primitives;");
        sb.AppendLine("using ChartForgeX.Topology;");
        sb.AppendLine();
        sb.AppendLine("var topology = new TopologyChart()");
        sb.Append("    .Viewport(new TopologyViewport(").Append(Number(document.Width)).Append(", ").Append(Number(document.Height)).Append(", ").Append(Number(document.Padding)).AppendLine("))");
        sb.Append("    .LayoutMode(TopologyLayoutMode.").Append(document.LayoutMode).AppendLine(")");
        sb.Append("    .LayoutDirection(TopologyLayoutDirection.").Append(document.LayoutDirection).AppendLine(")");
        if (!string.IsNullOrWhiteSpace(document.Id)) sb.Append("    .Id(").Append(Literal(document.Id!)).AppendLine(")");
        if (!string.IsNullOrWhiteSpace(document.Title)) sb.Append("    .Title(").Append(Literal(document.Title!)).AppendLine(")");
        if (!string.IsNullOrWhiteSpace(document.Subtitle)) sb.Append("    .Subtitle(").Append(Literal(document.Subtitle!)).AppendLine(")");

        foreach (var group in document.Groups) {
            sb.Append("    .Group(").Append(Literal(group.Id)).Append(", ").Append(Literal(group.Label)).Append(", 0, 0, ").Append(Number(group.Width)).Append(", ").Append(Number(group.Height));
            AppendSettings(sb, "g", Status(group.Status), Setting("Subtitle", group.Subtitle), Setting("Color", group.Color), Setting("IconId", group.Icon));
        }

        foreach (var node in document.Nodes) {
            sb.Append("    .Node(").Append(Literal(node.Id)).Append(", ").Append(Literal(node.Label));
            AppendSettings(sb, "n",
                node.Kind == TopologyNodeKind.Generic ? null : ".Kind(TopologyNodeKind." + node.Kind + ")", Status(node.Status),
                Setting("GroupId", node.Group), Setting("Subtitle", node.Subtitle), Setting("Width", node.Width, 120), Setting("Height", node.Height, 64),
                Setting("Symbol", node.Symbol), Setting("Color", node.Color), Setting("IconId", node.Icon), Setting("Badge", node.Badge),
                node.Display.HasValue ? ".DisplayMode(TopologyNodeDisplayMode." + node.Display.Value + ")" : null);
        }

        foreach (var edge in document.Edges) {
            sb.Append("    .Edge(").Append(Literal(edge.Id)).Append(", ").Append(Literal(edge.Source)).Append(", ").Append(Literal(edge.Target));
            if (edge.Label != null) sb.Append(", ").Append(Literal(edge.Label));
            AppendSettings(sb, "e", ".Kind(TopologyEdgeKind." + edge.Kind + ")", Status(edge.Status),
                ".Direction(VisualLinkDirection." + edge.Direction + ")", ".Routing(TopologyEdgeRouting." + edge.Routing + ")");
        }

        sb.Length -= Environment.NewLine.Length;
        sb.AppendLine(";");
        return sb.ToString();
    }

    // Closes the child call, with a callback when anything beyond its identity is set.
    private static void AppendSettings(StringBuilder sb, string variable, params string?[] settings) {
        var written = string.Concat(settings);
        if (written.Length > 0) sb.Append(", ").Append(variable).Append(" => ").Append(variable).Append(written);
        sb.AppendLine(")");
    }

    private static string? Status(TopologyHealthStatus status) => status == TopologyHealthStatus.Unknown ? null : ".Status(TopologyHealthStatus." + status + ")";
    private static string? Setting(string name, string? value) => string.IsNullOrWhiteSpace(value) ? null : "." + name + "(" + Literal(value!) + ")";
    private static string? Setting(string name, double value, double defaultValue) => Math.Abs(value - defaultValue) < 0.000001 ? null : "." + name + "(" + Number(value) + ")";
    private static string Literal(string value) => "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    private static string Number(double value) => value.ToString("0.########", CultureInfo.InvariantCulture);
}
