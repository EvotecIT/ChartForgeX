using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ChartForgeX.Html;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using ChartForgeX.VisualArtifacts;

namespace ChartForgeX.Interactivity.Html;

/// <summary>Composes native script-free flow and sequence SVG with the adapter's exploration runtime.</summary>
/// <remarks>Geometry, text and identities come from one native preparation. The runtime only reads the captured
/// facts emitted beside the SVG and paints highlight state; it never recomputes layout.</remarks>
internal sealed class HtmlInteractiveDiagramRenderer {
    internal HtmlInteractiveDiagramOptions Options { get; } = new();
    private HtmlChartLocalization Localization => Options.Localization;
    private string? Nonce => string.IsNullOrWhiteSpace(Options.Nonce) ? null : Options.Nonce!.Trim();

    internal string Render(FlowArtifact flow, VisualRenderContext? context, bool page) {
        if (flow == null) throw new ArgumentNullException(nameof(flow));
        context ??= VisualExportRequest.ForFlow(flow).Context;
        var auto = AutoThemeStyle.ForDiagram(context.Theme, context.FollowsViewer);
        var prepared = flow.Prepare(new VisualRenderContext(context.Layout, context.Theme, context.ThemeMode, CardFrame, context.Font), auto?.Variables);
        return Render(prepared, "flow", FlowModel(Facts(prepared), prepared), flow.Id, null, context.Frame.Title ?? flow.Title,
            context.Frame.Subtitle ?? flow.Subtitle, context, page, auto);
    }

    internal string Render(SequenceArtifact sequence, VisualRenderContext? context, bool page) {
        if (sequence == null) throw new ArgumentNullException(nameof(sequence));
        var layout = context?.Layout;
        context ??= new VisualRenderContext(new VisualLayoutOptions(new VisualSize(sequence.Width, sequence.Height), sequence.Padding), sequence.Theme, sequence.ThemeMode);
        var auto = AutoThemeStyle.ForDiagram(context.Theme, context.FollowsViewer);
        var prepared = SequencePreparedCompiler.PrepareEmbedded(sequence, layout, auto == null ? context.Theme : AutoThemeStyle.Bind(context.Theme),
            context.ThemeMode, CardFrame, context.Font);
        return Render(prepared, "sequence", SequenceModel(Facts(prepared), prepared), sequence.Id, sequence.Accessibility.Name,
            context.Frame.Title ?? sequence.Title, context.Frame.Subtitle ?? sequence.Subtitle, context, page, auto);
    }

    // The page owns the Graphite card and its title band, so the drawing is prepared without its own heading or background.
    private static readonly VisualFrame CardFrame = new(string.Empty, string.Empty, showLegend: false, transparentBackground: true);

    // Only labels and connections are read here. The portable interchange document would also carry the fonts, which it limits in size.
    private static VisualArtifactInterchangeEnvelope Facts(PreparedVisual prepared) => prepared.CapturedSemanticSnapshot!;

    private string Render(PreparedVisual prepared, string family, string model, string id, string? modelName, string? title, string? subtitle,
        VisualRenderContext context, bool page, AutoThemeStyle? auto = null) {
        var language = Localization.ResolveLanguage(prepared.Accessibility.Language);
        var theme = context.Theme; var mode = context.ThemeMode; var transparent = context.Frame.TransparentBackground;
        var name = new[] { Options.AccessibleName, modelName, title }.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim() ?? id;
        var fontFamily = string.IsNullOrWhiteSpace(context.Font.Family) ? theme.Typography.Family : context.Font.Family;
        var svg = CropToContent(prepared, auto != null, out var width);
        string Scheme(ThemeMode schemeMode) => "color-scheme:" + (schemeMode == ThemeMode.Dark ? "dark" : "light")
            + HtmlInteractiveChartRenderer.ThemeInteractionTokens(theme, schemeMode, transparent);
        string Background(ThemeMode backgroundMode) => transparent ? "transparent" : theme.Resolve(backgroundMode).Background.ToCss();
        auto?.WithRule("&", Scheme);
        var pageTheme = page ? AutoThemeStyle.ForHtml(theme, auto == null ? mode : ThemeMode.Auto, null)?.WithPageBackground(Background) : null;
        var captured = new HtmlMarkupWriter();
        HtmlCapturedFontAssets.Write(captured, svg.Fonts);
        // Shared records name the page's family, so they also show which faces single roles use.
        var fonts = page ? HtmlPageFonts.Share(captured.Build()) : captured.Build();
        var writer = new HtmlMarkupWriter();
        if (page) {
            writer.Doctype().Line()
                .StartElement("html").Attribute("lang", language).Attribute("dir", Localization.DirectionAttribute).EndStartElement().Line()
                .StartElement("head").EndStartElement().Line();
            // A full page registers the product faces for its HTML heading, as chart pages do; fragments leave fonts to the host.
            // The heading takes the drawing's font and the tooltip the theme's.
            HtmlChartRenderer.WriteDocumentHead(writer, name, HtmlPageFonts.StyleSheet(svg.Svg + fonts, fontFamily + "," + theme.Typography.Family, Options.HostFontHashes) + HtmlDiagramAssets.Style
                + "body{margin:0;background:" + (pageTheme == null ? Background(mode) : AutoThemeStyle.Var(AutoThemeStyle.PageBackground, Background(mode)))
                + ";" + HtmlSurfacePolish.BrowserTextPolishCss + "}" + pageTheme?.StyleSheet);
            writer.EndElement().Line()
                .StartElement("body").Attribute(ChartForgeX.Themes.AutoThemeStyle.ScopeAttribute, pageTheme?.Id)
                .Attribute(AutoThemeStyle.Attribute, pageTheme == null ? null : AutoThemeStyle.AttributeValue).EndStartElement().Line()
                .StartElement("main").Attribute("class", "cfx-diagram-shell").EndStartElement().Line();
        } else {
            writer.StartElement("style").EndStartElement().RawTrusted(HtmlDiagramAssets.Style).EndElement().Line();
        }

        writer.StartElement("section").Attribute("class", "cfx-diagram").Attribute(ChartForgeX.Themes.AutoThemeStyle.ScopeAttribute, auto?.Id)
            .Attribute(AutoThemeStyle.Attribute, auto == null ? null : AutoThemeStyle.AttributeValue).Attribute("data-cfx-look", "graphite")
            .Attribute("data-cfx-diagram", family).Attribute("data-cfx-diagram-card", Options.ShowCard ? null : "false").Attribute("role", "group").Attribute("aria-label", name)
            .Attribute("lang", page ? null : language).Attribute("dir", page ? null : Localization.DirectionAttribute)
            .Attribute("data-cfx-ui", Localization.ToDiagramJson()).Attribute("data-cfx-diagram-model", model)
            .Attribute("style", "--cfx-diagram-width:" + Number(width) + "px;--cfx-diagram-min-width:" + Number(width * MinimumTextScale) + "px;--cfx-diagram-font:" + HtmlChartRenderer.CssFontFamily(fontFamily)
                + ";--cfx-diagram-title-size:" + Number(theme.Typography.TitleSize * 1.2) + "px;--cfx-diagram-subtitle-size:" + Number(theme.Typography.SubtitleSize * 1.15)
                + "px" + (auto == null ? ";" + Scheme(mode) : string.Empty))
            .EndStartElement().Line();
        if (auto != null) writer.RawTrusted(auto.StyleElement).Line();
        if (Options.ShowTitle && (!string.IsNullOrWhiteSpace(title) || !string.IsNullOrWhiteSpace(subtitle))) {
            writer.StartElement("header").Attribute("class", "cfx-diagram-heading").EndStartElement();
            if (!string.IsNullOrWhiteSpace(title)) writer.StartElement("h2").Attribute("class", "cfx-diagram-title").EndStartElement().Text(title!).EndElement();
            if (!string.IsNullOrWhiteSpace(subtitle)) writer.StartElement("p").Attribute("class", "cfx-diagram-subtitle").EndStartElement().Text(subtitle!).EndElement();
            writer.EndElement().Line();
        }
        writer.StartElement("div").Attribute("class", "cfx-diagram-stage").Attribute("data-cfx-diagram-stage", "true").EndStartElement()
            .RawTrusted(svg.Svg).EndElement().Line();
        writer.RawTrusted(fonts);
        if (family == "sequence") WritePlayback(writer);
        // Without the runtime the static SVG stays a complete image; the hint appears once exploration is available.
        writer.StartElement("p").Attribute("class", "cfx-diagram-readout").Attribute("data-cfx-diagram-readout", "true")
            .Attribute("role", "status").Attribute("aria-live", "polite").BooleanAttribute("hidden", true).EndStartElement()
            .Text(Localization[HtmlChartText.DiagramHint]).EndElement().Line();
        writer.EndElement().Line();
        writer.StartElement("script").Attribute("nonce", Nonce).EndStartElement().RawTrusted(HtmlDiagramAssets.Script).EndElement().Line();
        if (page) writer.EndElement().Line().EndElement().Line().EndElement().Line();
        return HtmlStrictStyles.Apply(writer.Build(), Nonce);
    }

    // Layout fills the requested viewport; the card shows only the drawn content so no empty bands sit above or below it.
    // Only the root viewBox changes: native geometry and identities are untouched.
    private (string Svg, VisualSvgFontResources? Fonts) CropToContent(PreparedVisual prepared, bool followsPage, out double width) {
        var options = HtmlCapturedFontAssets.Apply(prepared.DefaultSvgOptions, Options.TextPresentation, followsPage);
        if (VisualSvgOptions.NamespaceFromExternalId(Options.IdScope) is { } scope) options = options.WithIdPrefix(scope);
        var emission = prepared.ExportSvgEmission(options, string.IsNullOrWhiteSpace(Options.AccessibleName) ? null : Options.AccessibleName!.Trim());
        var size = prepared.Size; width = size.Width;
        if (prepared.Regions.Count == 0) return (emission.Svg, emission.Fonts);
        const double margin = 12;
        var left = Math.Max(0, prepared.Regions.Min(region => region.Bounds.X) - margin);
        var top = Math.Max(0, prepared.Regions.Min(region => region.Bounds.Y) - margin);
        var right = Math.Min(size.Width, prepared.Regions.Max(region => region.Bounds.X + region.Bounds.Width) + margin);
        var bottom = Math.Min(size.Height, prepared.Regions.Max(region => region.Bounds.Y + region.Bounds.Height) + margin);
        if (right <= left || bottom <= top) return (emission.Svg, emission.Fonts);
        var svg = emission.Svg; var end = svg.IndexOf('>');
        if (!svg.StartsWith("<svg", StringComparison.Ordinal) || end < 0) return (svg, emission.Fonts);
        var root = svg.Substring(0, end);
        root = Replace(root, "width", Number(right - left));
        root = Replace(root, "height", Number(bottom - top));
        root = Replace(root, "viewBox", Number(left) + " " + Number(top) + " " + Number(right - left) + " " + Number(bottom - top));
        width = right - left;
        return (root + svg.Substring(end), emission.Fonts);
        static string Replace(string tag, string name, string value) =>
            System.Text.RegularExpressions.Regex.Replace(tag, "\\s" + name + "=\"[^\"]*\"", " " + name + "=\"" + value + "\"");
    }
    private void WritePlayback(HtmlMarkupWriter writer) {
        writer.StartElement("div").Attribute("class", "cfx-diagram-toolbar").Attribute("role", "toolbar")
            .Attribute("aria-label", Localization[HtmlChartText.DiagramPlayback]).BooleanAttribute("hidden", true).EndStartElement();
        Button(writer, "previous", HtmlChartText.Previous, HtmlChartText.PreviousStep);
        writer.StartElement("button").Attribute("type", "button").Attribute("data-cfx-diagram-step", "play")
            .Attribute("aria-pressed", "false").EndStartElement().Text(Localization[HtmlChartText.Play]).EndElement();
        Button(writer, "next", HtmlChartText.Next, HtmlChartText.NextStep);
        writer.StartElement("span").Attribute("class", "cfx-diagram-progress").Attribute("data-cfx-diagram-progress", "true").EndStartElement().EndElement();
        writer.EndElement().Line();
    }

    private void Button(HtmlMarkupWriter writer, string action, HtmlChartText text, HtmlChartText name) =>
        writer.StartElement("button").Attribute("type", "button").Attribute("data-cfx-diagram-step", action)
            .Attribute("aria-label", Localization[name]).EndStartElement().Text(Localization[text]).EndElement();

    // Traversal walks each step and then the connectors that leave it, so arrow keys read the flow in its authored order.
    private static string FlowModel(VisualArtifactInterchangeEnvelope envelope, PreparedVisual prepared) {
        var regions = RegionRoles(prepared);
        var lanes = envelope.Groups.ToDictionary(group => group.Id, group => group.Label, StringComparer.Ordinal);
        var edges = envelope.Edges.Where(edge => regions.ContainsKey(edge.Id)).OrderBy(edge => edge.Order).ToList();
        var items = new List<string>();
        var written = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in envelope.Nodes.Where(node => regions.ContainsKey(node.Id))) {
            items.Add(Item(node.Id, "step", regions[node.Id], node.Label, node.Subtitle,
                node.GroupId != null && lanes.TryGetValue(node.GroupId, out var lane) ? lane : null));
            foreach (var edge in edges.Where(edge => edge.SourceId == node.Id && written.Add(edge.Id)))
                items.Add(Item(edge.Id, "connector", regions[edge.Id], edge.Label ?? string.Empty, null, null, edge.SourceId, edge.TargetId, LabelPart(regions, edge.Id)));
        }
        foreach (var edge in edges.Where(edge => written.Add(edge.Id)))
            items.Add(Item(edge.Id, "connector", regions[edge.Id], edge.Label ?? string.Empty, null, null, edge.SourceId, edge.TargetId, LabelPart(regions, edge.Id)));
        return "{\"items\":[" + string.Join(",", items) + "]}";
    }

    private static string SequenceModel(VisualArtifactInterchangeEnvelope envelope, PreparedVisual prepared) {
        // A styled lifeline or a number badge adds regions of its own under the same id, so the drawn groups are named by role.
        const string participant = "sequence-participant", message = "sequence-message";
        var drawn = new HashSet<string>(prepared.Regions.Where(region => region.Role == participant || region.Role == message)
            .Select(region => region.Role + ":" + region.Id), StringComparer.Ordinal);
        var items = envelope.Nodes.Where(node => node.Role == VisualArtifactInterchangeNodeRole.SequenceParticipant && drawn.Contains(participant + ":" + node.Id))
            .OrderBy(node => node.Sequence?.Order ?? 0)
            .Select(node => Item(node.Id, "participant", participant, node.Label, null, null)).ToList();
        var messages = envelope.Edges.Where(edge => edge.Role == VisualArtifactInterchangeEdgeRole.SequenceMessage && drawn.Contains(message + ":" + edge.Id))
            .OrderBy(edge => edge.Order).ToList();
        items.AddRange(messages.Select(edge => Item(edge.Id, "message", message, edge.Label ?? string.Empty, null, null, edge.SourceId, edge.TargetId)));
        return "{\"items\":[" + string.Join(",", items) + "]}";
    }

    private static Dictionary<string, string> RegionRoles(PreparedVisual prepared) {
        var roles = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var region in prepared.Regions) if (!roles.ContainsKey(region.Id)) roles[region.Id] = region.Role;
        return roles;
    }

    // Connector captions are separate native groups; they share the connector's hover and highlight.
    private static string? LabelPart(Dictionary<string, string> regions, string id) => regions.ContainsKey(id + "-label") ? id + "-label" : null;

    private static string Item(string id, string kind, string role, string label, string? detail, string? group,
        string? source = null, string? target = null, string? part = null) {
        var json = new StringBuilder("{\"id\":").Append(HtmlJsonString.Encode(id))
            .Append(",\"kind\":").Append(HtmlJsonString.Encode(kind))
            .Append(",\"role\":").Append(HtmlJsonString.Encode(role))
            .Append(",\"label\":").Append(HtmlJsonString.Encode(label));
        if (!string.IsNullOrWhiteSpace(detail)) json.Append(",\"detail\":").Append(HtmlJsonString.Encode(detail!));
        if (!string.IsNullOrWhiteSpace(group)) json.Append(",\"group\":").Append(HtmlJsonString.Encode(group!));
        if (source != null) json.Append(",\"source\":").Append(HtmlJsonString.Encode(source));
        if (target != null) json.Append(",\"target\":").Append(HtmlJsonString.Encode(target));
        if (part != null) json.Append(",\"part\":").Append(HtmlJsonString.Encode(part));
        return json.Append('}').ToString();
    }

    // A narrow host scrolls the drawing sideways before its text gets smaller than this share, as topology pages do.
    private const double MinimumTextScale = 0.875;

    private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
