using System.Collections.Generic;
using ChartForgeX.Core;

namespace ChartForgeX.VisualArtifacts;

internal static partial class VisualArtifactInterchangeJson {
    private static void ArtifactSemantics(VisualArtifactInterchangeJsonWriter writer, VisualArtifactInterchangeEnvelope envelope) {
        Railroad(writer, envelope.Railroad);
        TreeView(writer, envelope.TreeView);
        Journey(writer, envelope.Journey);
        Timeline(writer, envelope.Timeline);
        Waterfall(writer, envelope.Waterfall);
        if (envelope.Topology != null) {
            writer.Property("topology");
            writer.StartObject();
            String(writer, "layoutMode", envelope.Topology.LayoutMode.ToString());
            String(writer, "layoutDirection", envelope.Topology.LayoutDirection.ToString());
            if (envelope.Topology.PreserveManualGeometry) Boolean(writer, "preserveManualGeometry", true);
            ViewportPadding(writer, envelope.Topology.ViewportPadding);
            ContentClip(writer, envelope.Topology.ContentClip);
            TopologyHierarchy(writer, envelope.Topology.Hierarchy);
            TopologyAlignments(writer, envelope.Topology.Alignments);
            TopologyPaths(writer, envelope.Topology.PathDecorations);
            CrossingPaint(writer, envelope.Topology.CrossingPaint);
            writer.EndObject();
        }
        if (envelope.Flow != null) {
            writer.Property("flow");
            writer.StartObject();
            String(writer, "layoutMode", envelope.Flow.LayoutMode.ToString());
            String(writer, "layoutDirection", envelope.Flow.LayoutDirection.ToString());
            ViewportPadding(writer,envelope.Flow.ViewportPadding);OptionalNumber(writer,"exportFormats",envelope.Flow.ExportFormats.HasValue?(int)envelope.Flow.ExportFormats.Value:(int?)null);
            writer.EndObject();
        }
        if (envelope.Sequence != null) {
            writer.Property("sequence");
            writer.StartObject();
            SequencePresentation(writer, envelope.Sequence);
            writer.EndObject();
        }
    }

    private static void Presentation(VisualArtifactInterchangeJsonWriter writer, VisualArtifactInterchangePresentation? presentation) {
        if (presentation == null) return;
        writer.Property("presentation");
        writer.StartObject();
        Theme(writer, presentation.Theme);
        MapViewport(writer, presentation.MapViewport);
        Legend(writer, presentation.Legend);
        CapturedEffects(writer, presentation.CapturedEffects);
        TurbulenceSource(writer, presentation.TurbulenceSource);
        TopologyCaptions(writer, presentation.TopologyCaptions);
        DiagramContext(writer,presentation);
        writer.EndObject();
    }

    private static void Theme(VisualArtifactInterchangeJsonWriter writer, VisualArtifactInterchangeTheme? theme) {
        if (theme == null) return;
        writer.Property("theme");
        writer.StartObject();
        String(writer, "background", theme.Background);
        String(writer, "foreground", theme.Foreground);
        String(writer, "mutedForeground", theme.MutedForeground);
        String(writer, "card", theme.Card);
        String(writer, "surface", theme.Surface);
        String(writer, "border", theme.Border);
        String(writer, "accent", theme.Accent);
        String(writer, "healthy", theme.Healthy);
        String(writer, "warning", theme.Warning);
        String(writer, "critical", theme.Critical);
        String(writer, "unknown", theme.Unknown);
        String(writer, "disabled", theme.Disabled);
        String(writer, "fontFamily", theme.FontFamily);
        OptionalNumber(writer, "titleSize", theme.TitleSize);
        OptionalNumber(writer, "dataLabelSize", theme.DataLabelSize);
        OptionalNumber(writer, "subtitleSize", theme.SubtitleSize);
        OptionalNumber(writer, "legendSize", theme.LegendSize);
        if (theme.Definition != null) String(writer, "themeJson", theme.Definition.ToJson());
        if (theme.Mode.HasValue) String(writer, "themeMode", theme.Mode.Value.ToString());
        writer.EndObject();
    }

    private static void MapViewport(VisualArtifactInterchangeJsonWriter writer, VisualArtifactInterchangeMapViewport? viewport) {
        if (viewport == null) return;
        writer.Property("mapViewport");
        writer.StartObject();
        OptionalString(writer, "name", viewport.Name);
        String(writer, "projection", viewport.Projection);
        Number(writer, "minimumLongitude", viewport.MinimumLongitude);
        Number(writer, "maximumLongitude", viewport.MaximumLongitude);
        Number(writer, "minimumLatitude", viewport.MinimumLatitude);
        Number(writer, "maximumLatitude", viewport.MaximumLatitude);
        writer.EndObject();
    }

    private static void Legend(VisualArtifactInterchangeJsonWriter writer, VisualArtifactInterchangeLegend? legend) {
        if (legend == null) return;
        writer.Property("legend");
        writer.StartObject();
        OptionalString(writer, "title", legend.Title);
        writer.Property("items");
        writer.StartArray();
        foreach (var item in legend.Items) {
            writer.StartObject();
            String(writer, "label", item.Label);
            String(writer, "kind", item.Kind.ToString());
            OptionalEnum(writer, "status", item.Status);
            OptionalEnum(writer, "nodeKind", item.NodeKind);
            OptionalEnum(writer, "edgeKind", item.EdgeKind);
            OptionalString(writer, "symbol", item.Symbol);
            OptionalString(writer, "iconId", item.IconId);
            OptionalString(writer, "color", item.Color);
            OptionalString(writer, "backgroundColor", item.BackgroundColor);
            String(writer, "lineStyle", item.LineStyle.ToString());
            writer.EndObject();
        }
        writer.EndArray();
        writer.EndObject();
    }

    private static void TopologyGroup(VisualArtifactInterchangeJsonWriter writer, VisualArtifactInterchangeTopologyGroup? topology) {
        if (topology == null) return;
        writer.Property("topology");
        writer.StartObject();
        SurfacePaint(writer,topology.StrokeWidth,topology.Opacity,topology.SurfaceOpacity,topology.DashPattern);
        GroupHeaderBand(writer, topology.HeaderBand);
        CaptionRuns(writer, "labelRuns", topology.LabelContent);
        DetailTextStyle(writer, topology.TextStyle);
        OptionalString(writer, "parentGroupId", topology.ParentGroupId);
        if (!topology.ShowLabel) Boolean(writer, "showLabel", false);
        if (topology.Presentation != ChartForgeX.Topology.TopologyGroupPresentation.Container)
            String(writer, "presentation", topology.Presentation.ToString());
        OptionalString(writer, "layoutDirection", topology.LayoutDirection?.ToString());
        String(writer, "status", topology.Status.ToString());
        String(writer, "layoutPolicy", topology.LayoutPolicy.ToString());
        String(writer, "appliedLayoutPolicy", topology.AppliedLayoutPolicy.ToString());
        OptionalNumber(writer, "longitude", topology.Longitude);
        OptionalNumber(writer, "latitude", topology.Latitude);
        OptionalString(writer, "iconId", topology.IconId);
        OptionalString(writer, "symbol", topology.Symbol);
        writer.EndObject();
    }

    private static void TopologyNode(VisualArtifactInterchangeJsonWriter writer, VisualArtifactInterchangeTopologyNode? topology) {
        if (topology == null) return;
        writer.Property("topology");
        writer.StartObject();
        OptionalEnum(writer, "captionPlacement", topology.CaptionPlacement);
        OptionalEnum(writer, "captionSurface", topology.CaptionSurface);
        OptionalNumber(writer, "captionGap", topology.CaptionGap);
        OptionalNumber(writer, "glyphScale", topology.GlyphScale);
        OptionalNumber(writer, "cornerRadius", topology.CornerRadius);
        DetailTextStyle(writer, topology.CaptionTextStyle, "captionTextStyle");
        OptionalString(writer, "borderColor", topology.BorderColor);
        PreparedNodeBasis(writer, topology.PreparedNodeBasis);
        SurfaceElements(writer, topology.SurfaceElementAppearance);
        TopologyPaths(writer, topology.SurfacePaths, "surfacePaths");
        SurfacePaint(writer,topology.StrokeWidth,topology.Opacity,topology.SurfaceOpacity,topology.DashPattern);
        CaptionRuns(writer, "labelRuns", topology.LabelContent);
        DetailTextStyle(writer, topology.SubtitleTextStyle, "subtitleTextStyle");
        DetailTextStyle(writer, topology.TextStyle);
        String(writer, "kind", topology.Kind.ToString());
        OptionalNumber(writer, "paletteIndex", topology.PaletteIndex);
        String(writer, "status", topology.Status.ToString());
        String(writer, "displayMode", topology.DisplayMode.ToString());
        OptionalString(writer, "shape", topology.Shape?.ToString());
        OptionalString(writer, "iconShape", topology.IconShape?.ToString());
        if (topology.FitLabelToContent) Boolean(writer, "fitLabelToContent", true);
        OptionalNumber(writer, "longitude", topology.Longitude);
        OptionalNumber(writer, "latitude", topology.Latitude);
        Boolean(writer, "showStatusBadge", topology.ShowStatusBadge);
        if (topology.ShowHealthRing) Boolean(writer, "showHealthRing", true);
        OptionalString(writer, "accessibleName", topology.AccessibleName);
        if (!topology.ShowLabel) Boolean(writer, "showLabel", false);
        OptionalNumber(writer, "maximumLabelCharacters", topology.MaximumLabelCharacters);
        OptionalNumber(writer, "maximumTextWidth", topology.MaximumTextWidth);
        OptionalString(writer, "contentVerticalAlignment", topology.ContentVerticalAlignment?.ToString());
        OptionalString(writer, "primaryLabelAlignment", topology.PrimaryLabelAlignment?.ToString());
        if (topology.WrapPrimaryLabel is bool wrap) Boolean(writer, "wrapPrimaryLabel", wrap);
        OptionalNumber(writer, "contentPadding", topology.ContentPadding);
        Artwork(writer, topology.Artwork);
        TableContent(writer, topology.TableContent);
        writer.EndObject();
    }

    private static void Artwork(VisualArtifactInterchangeJsonWriter writer, VisualArtifactInterchangeArtwork? artwork) {
        if (artwork == null) return;
        writer.Property("artwork");
        writer.StartObject();
        String(writer, "status", artwork.Status.ToString());
        OptionalString(writer, "svgViewBox", artwork.SvgViewBox);
        OptionalString(writer, "preserveAspectRatio", artwork.PreserveAspectRatio);
        OptionalString(writer, "svgBody", artwork.SvgBody);
        OptionalString(writer, "svgPath", artwork.SvgPath);
        OptionalString(writer, "previewPath", artwork.PreviewPath);
        OptionalString(writer, "imageHref", artwork.ImageHref);
        writer.EndObject();
    }

    private static void TopologyEdge(VisualArtifactInterchangeJsonWriter writer, VisualArtifactInterchangeTopologyEdge? topology) {
        if (topology == null) return;
        writer.Property("topology");
        writer.StartObject();
        OptionalString(writer, "labelBackgroundColor", topology.LabelBackgroundColor);
        CaptionRuns(writer, "labelRuns", topology.LabelContent);
        DetailTextStyle(writer, topology.TextStyle);
        PathGeometry(writer, topology.PathGeometry);
        OptionalEnum(writer, "interpolation", topology.Interpolation); OptionalNumber(writer, "interpolationCornerBlendLength", topology.InterpolationCornerBlendLength);
        PreparedEdgePlan(writer, topology.PreparedEdgePlan);
        LabelPosition(writer, topology.LabelPosition);
        MarkerStyle(writer, "sourceMarkerStyle", topology.SourceMarkerStyle); MarkerStyle(writer, "targetMarkerStyle", topology.TargetMarkerStyle);
        String(writer, "kind", topology.Kind.ToString());
        OptionalNumber(writer, "paletteIndex", topology.PaletteIndex);
        String(writer, "status", topology.Status.ToString());
        String(writer, "direction", topology.Direction.ToString());
        String(writer, "sourcePort", topology.SourcePort.ToString());
        String(writer, "targetPort", topology.TargetPort.ToString());
        String(writer, "lineStyle", topology.LineStyle.ToString());
        String(writer, "routing", topology.Routing.ToString());
        String(writer, "emphasis", topology.Emphasis.ToString());
        OptionalEnum(writer, "sourceMarker", topology.SourceMarker);
        OptionalEnum(writer, "targetMarker", topology.TargetMarker);
        OptionalNumber(writer, "strokeWidth", topology.StrokeWidth);
        OptionalNumber(writer, "opacity", topology.Opacity);
        writer.Property("dashPattern");
        writer.StartArray();
        foreach (double value in topology.DashPattern) writer.Number(value);
        writer.EndArray();
        writer.Property("waypoints");
        writer.StartArray();
        foreach (var point in topology.Waypoints) Point(writer, point);
        writer.EndArray();
        Boolean(writer, "muted", topology.IsMuted);
        Number(writer, "routingPriority", topology.RoutingPriority);
        OptionalNumber(writer, "routeLane", topology.RouteLane);
        Number(writer, "labelOffsetX", topology.LabelOffsetX);
        Number(writer, "labelOffsetY", topology.LabelOffsetY);
        if (topology.LabelCenter != null) {
            writer.Property("labelCenter");
            Point(writer, topology.LabelCenter);
        }
        if (topology.LabelAnchor != null) {
            writer.Property("labelAnchor");
            Point(writer, topology.LabelAnchor);
        }
        OptionalString(writer, "labelAnchorNodeId", topology.LabelAnchorNodeId);
        String(writer, "layoutInference", topology.LayoutInference.ToString());
        OptionalNumber(writer, "preferredLength", topology.PreferredLength);
        Number(writer, "minimumRankSpan", topology.MinimumRankSpan);
        writer.EndObject();
    }

    private static void Point(VisualArtifactInterchangeJsonWriter writer, VisualArtifactInterchangePoint point) {
        writer.StartObject();
        Number(writer, "x", point.X);
        Number(writer, "y", point.Y);
        writer.EndObject();
    }

    private static void FlowNode(VisualArtifactInterchangeJsonWriter writer, VisualArtifactInterchangeFlowNode? flow) {
        if (flow == null) return;
        writer.Property("flow");
        writer.StartObject();
        String(writer, "kind", flow.Kind.ToString());
        Boolean(writer, "fitLabelToContent", flow.FitLabelToContent);
        OptionalNumber(writer,"authoredWidth",flow.AuthoredWidth);OptionalNumber(writer,"authoredHeight",flow.AuthoredHeight);
        writer.EndObject();
    }

    private static void FlowEdge(VisualArtifactInterchangeJsonWriter writer, VisualArtifactInterchangeFlowEdge? flow) {
        if (flow == null) return;
        writer.Property("flow");
        writer.StartObject();
        String(writer, "kind", flow.Kind.ToString());
        String(writer, "direction", flow.Direction.ToString());
        writer.EndObject();
    }

    private static void SequenceNode(VisualArtifactInterchangeJsonWriter writer, VisualArtifactInterchangeSequenceNode? sequence) {
        if (sequence == null) return;
        writer.Property("sequence");
        writer.StartObject();
        SequenceCard(writer, sequence.Card);
        OptionalString(writer,"stereotype",sequence.Stereotype);OptionalString(writer,"symbol",sequence.Symbol);
        OptionalNumber(writer,"minimumWidth",sequence.MinimumWidth);OptionalString(writer,"fill",sequence.Fill);
        DropShadow(writer,"surfaceShadow",sequence.SurfaceShadow);
        OptionalString(writer,"border",sequence.Border);OptionalString(writer,"activationFill",sequence.ActivationFill);OptionalString(writer,"activationBorder",sequence.ActivationBorder);
        String(writer, "kind", sequence.Kind.ToString());
        Number(writer, "order", sequence.Order);
        SequenceNavigation(writer,sequence.NavigationLinks);
        Boolean(writer, "implicit", sequence.IsImplicit);
        OptionalNumber(writer, "createdAtMessageIndex", sequence.CreatedAtMessageIndex);
        OptionalNumber(writer, "destroyedAtMessageIndex", sequence.DestroyedAtMessageIndex);
        writer.EndObject();
    }

    private static void SequenceEdge(VisualArtifactInterchangeJsonWriter writer, VisualArtifactInterchangeSequenceEdge? sequence) {
        if (sequence == null) return;
        writer.Property("sequence");
        writer.StartObject();
        String(writer, "kind", sequence.Kind.ToString());
        String(writer, "lineStyle", sequence.LineStyle.ToString());
        Boolean(writer, "activatesTarget", sequence.ActivatesTarget);
        Boolean(writer, "deactivates", sequence.Deactivates);
        writer.EndObject();
    }

    private static void SequenceAnnotation(VisualArtifactInterchangeJsonWriter writer, VisualArtifactInterchangeSequenceAnnotation? sequence) {
        if (sequence == null) return;
        writer.Property("sequence");
        writer.StartObject();
        if (sequence.ActivationState.HasValue) Boolean(writer, "activationState", sequence.ActivationState.Value);
        OptionalEnum(writer, "notePlacement", sequence.NotePlacement);
        OptionalEnum(writer, "blockKind", sequence.BlockKind);
        OptionalEnum(writer, "parentBlockKind", sequence.ParentBlockKind);
        OptionalString(writer, "branchKind", sequence.BranchKind);
        Number(writer, "depth", sequence.Depth);
        Boolean(writer, "empty", sequence.IsEmpty);
        writer.EndObject();
    }

    private static VisualArtifactInterchangeTopologyArtifact? ReadTopologyArtifact(Dictionary<string, GeoJsonValue> root) {
        Dictionary<string, GeoJsonValue>? item = OptionalObject(root, "topology");
        if (item == null) return null;
        var result = new VisualArtifactInterchangeTopologyArtifact {
            LayoutMode = RequiredEnum<ChartForgeX.Topology.TopologyLayoutMode>(item, "layoutMode"),
            PreserveManualGeometry = OptionalBool(item, "preserveManualGeometry") ?? false,
            LayoutDirection = RequiredEnum<ChartForgeX.Topology.TopologyLayoutDirection>(item, "layoutDirection"),
            ViewportPadding = ReadViewportPadding(item),
            ContentClip = ReadContentClip(item),
            Hierarchy = ReadTopologyHierarchy(item),
            CrossingPaint = ReadCrossingPaint(item)
        };
        ReadTopologyAlignments(item, result.Alignments);
        ReadTopologyPaths(item, result.PathDecorations);
        return result;
    }

    private static VisualArtifactInterchangeFlowArtifact? ReadFlowArtifact(Dictionary<string, GeoJsonValue> root) {
        Dictionary<string, GeoJsonValue>? item = OptionalObject(root, "flow");
        return item == null ? null : new VisualArtifactInterchangeFlowArtifact {
            LayoutMode = RequiredEnum<FlowArtifactLayoutMode>(item, "layoutMode"),
            LayoutDirection = RequiredEnum<FlowArtifactDirection>(item, "layoutDirection"), ViewportPadding=ReadViewportPadding(item),
            ExportFormats=OptionalInt(item,"exportFormats") is int formats?(VisualArtifactExportFormat)formats:null
        };
    }

    private static VisualArtifactInterchangeSequenceArtifact? ReadSequenceArtifact(Dictionary<string, GeoJsonValue> root) {
        var item = OptionalObject(root, "sequence");
        return item == null ? null : new VisualArtifactInterchangeSequenceArtifact {
            LifelineStroke=ReadSequenceLifelineStroke(item), ShowNavigationLinks = OptionalBool(item, "showNavigationLinks") == true,
            NoteShadow = ReadDropShadow(item,"noteShadow"),
            FragmentTabShadow = ReadDropShadow(item,"fragmentTabShadow"),
            BackgroundShadow = ReadDropShadow(item,"backgroundShadow"), Layout = ReadSequenceLayout(item), Typography = ReadSequenceTypography(item),
            Theme = OptionalString(item,"themeJson") is string theme ? ChartForgeX.Themes.VisualTheme.FromJson(theme) : null,
            ThemeMode = OptionalEnum<ChartForgeX.ThemeMode>(item,"themeMode") };
    }

    private static VisualArtifactInterchangePresentation? ReadPresentation(Dictionary<string, GeoJsonValue> root) {
        Dictionary<string, GeoJsonValue>? item = OptionalObject(root, "presentation");
        if (item == null) return null;
        var presentation = new VisualArtifactInterchangePresentation {
            TurbulenceSource = ReadTurbulenceSource(item),
            Theme = ReadTheme(item),
            MapViewport = ReadMapViewport(item),
            Legend = ReadLegend(item), TopologyCaptions = ReadTopologyCaptions(item), Frame = null
        };
        ReadDiagramContext(item,presentation);
        ReadCapturedEffects(item, presentation.CapturedEffects);
        return presentation;
    }

    private static VisualArtifactInterchangeTheme? ReadTheme(Dictionary<string, GeoJsonValue> root) {
        Dictionary<string, GeoJsonValue>? item = OptionalObject(root, "theme");
        if (item == null) return null;
        return new VisualArtifactInterchangeTheme {
            Definition = OptionalString(item, "themeJson") is string definition ? ChartForgeX.Themes.VisualTheme.FromJson(definition) : null,
            Mode = OptionalEnum<ChartForgeX.ThemeMode>(item, "themeMode"),
            Background = RequiredString(item, "background"), Foreground = RequiredString(item, "foreground"),
            MutedForeground = RequiredString(item, "mutedForeground"), Card = RequiredString(item, "card"),
            Surface = RequiredString(item, "surface"), Border = RequiredString(item, "border"), Accent = RequiredString(item, "accent"),
            Healthy = RequiredString(item, "healthy"), Warning = RequiredString(item, "warning"), Critical = RequiredString(item, "critical"),
            Unknown = RequiredString(item, "unknown"), Disabled = RequiredString(item, "disabled"), FontFamily = RequiredString(item, "fontFamily"), TitleSize = OptionalNumber(item, "titleSize"), DataLabelSize = OptionalNumber(item, "dataLabelSize"), SubtitleSize = OptionalNumber(item, "subtitleSize"), LegendSize = OptionalNumber(item, "legendSize")
        };
    }

    private static VisualArtifactInterchangeMapViewport? ReadMapViewport(Dictionary<string, GeoJsonValue> root) {
        Dictionary<string, GeoJsonValue>? item = OptionalObject(root, "mapViewport");
        if (item == null) return null;
        return new VisualArtifactInterchangeMapViewport {
            Name = OptionalString(item, "name"), Projection = RequiredString(item, "projection"),
            MinimumLongitude = RequiredNumber(item, "minimumLongitude"),
            MaximumLongitude = RequiredNumber(item, "maximumLongitude"),
            MinimumLatitude = RequiredNumber(item, "minimumLatitude"),
            MaximumLatitude = RequiredNumber(item, "maximumLatitude")
        };
    }

    private static VisualArtifactInterchangeLegend? ReadLegend(Dictionary<string, GeoJsonValue> root) {
        Dictionary<string, GeoJsonValue>? item = OptionalObject(root, "legend");
        if (item == null) return null;
        var legend = new VisualArtifactInterchangeLegend { Title = OptionalString(item, "title") };
        foreach (GeoJsonValue value in OptionalArray(item, "items")) {
            var legendItem = value.AsObject("legend item");
            legend.Items.Add(new VisualArtifactInterchangeLegendItem {
                Label = RequiredString(legendItem, "label"),
                Kind = RequiredEnum<ChartForgeX.Topology.TopologyLegendItemKind>(legendItem, "kind"),
                Status = OptionalEnum<ChartForgeX.Topology.TopologyHealthStatus>(legendItem, "status"),
                NodeKind = OptionalEnum<ChartForgeX.Topology.TopologyNodeKind>(legendItem, "nodeKind"),
                EdgeKind = OptionalEnum<ChartForgeX.Topology.TopologyEdgeKind>(legendItem, "edgeKind"),
                Symbol = OptionalString(legendItem, "symbol"), IconId = OptionalString(legendItem, "iconId"),
                Color = OptionalString(legendItem, "color"), BackgroundColor = OptionalString(legendItem, "backgroundColor"),
                LineStyle = RequiredEnum<ChartForgeX.Topology.TopologyEdgeLineStyle>(legendItem, "lineStyle")
            });
        }
        return legend;
    }

    private static VisualArtifactInterchangeTopologyGroup? ReadTopologyGroup(Dictionary<string, GeoJsonValue> root) {
        Dictionary<string, GeoJsonValue>? item = OptionalObject(root, "topology");
        if (item == null) return null;
        var result=new VisualArtifactInterchangeTopologyGroup {
            StrokeWidth=OptionalNumber(item,"strokeWidth"),Opacity=OptionalNumber(item,"opacity"),SurfaceOpacity=OptionalNumber(item,"surfaceOpacity"),
            HeaderBand = ReadGroupHeaderBand(item),
            LabelContent = ReadCaptionRuns(item, "labelRuns"),
            TextStyle = ReadDetailTextStyle(item),
            ParentGroupId = OptionalString(item, "parentGroupId"),
            ShowLabel = OptionalBool(item, "showLabel") ?? true,
            Presentation = OptionalEnum<ChartForgeX.Topology.TopologyGroupPresentation>(item, "presentation") ?? ChartForgeX.Topology.TopologyGroupPresentation.Container,
            LayoutDirection = OptionalEnum<ChartForgeX.Topology.TopologyLayoutDirection>(item, "layoutDirection"),
            Status = RequiredEnum<ChartForgeX.Topology.TopologyHealthStatus>(item, "status"),
            LayoutPolicy = RequiredEnum<ChartForgeX.Topology.TopologyGroupLayoutPolicy>(item, "layoutPolicy"),
            AppliedLayoutPolicy = RequiredEnum<ChartForgeX.Topology.TopologyGroupLayoutPolicy>(item, "appliedLayoutPolicy"),
            Longitude = OptionalNumber(item, "longitude"), Latitude = OptionalNumber(item, "latitude"),
            IconId = OptionalString(item, "iconId"), Symbol = OptionalString(item, "symbol")
        };
        ReadSurfaceDash(item,result.DashPattern);return result;
    }

    private static VisualArtifactInterchangeTopologyNode? ReadTopologyNode(Dictionary<string, GeoJsonValue> root) {
        Dictionary<string, GeoJsonValue>? item = OptionalObject(root, "topology");
        if (item == null) return null;
        var result=new VisualArtifactInterchangeTopologyNode {
            CaptionPlacement = OptionalEnum<ChartForgeX.Topology.TopologyCaptionPlacement>(item, "captionPlacement"),
            CaptionSurface = OptionalEnum<ChartForgeX.Topology.TopologyCaptionSurface>(item, "captionSurface"),
            BorderColor = OptionalString(item, "borderColor"),
            CaptionTextStyle = ReadDetailTextStyle(item, "captionTextStyle"),
            CaptionGap = OptionalNumber(item, "captionGap"), GlyphScale = OptionalNumber(item, "glyphScale"), CornerRadius = OptionalNumber(item, "cornerRadius"),
            StrokeWidth=OptionalNumber(item,"strokeWidth"),Opacity=OptionalNumber(item,"opacity"),SurfaceOpacity=OptionalNumber(item,"surfaceOpacity"),
            PreparedNodeBasis = ReadPreparedNodeBasis(item),
            SurfaceElementAppearance = ReadSurfaceElements(item),
            LabelContent = ReadCaptionRuns(item, "labelRuns"),
            SubtitleTextStyle = ReadDetailTextStyle(item, "subtitleTextStyle"),
            TableContent = ReadTableContent(item),
            TextStyle = ReadDetailTextStyle(item),
            Kind = RequiredEnum<ChartForgeX.Topology.TopologyNodeKind>(item, "kind"),
            PaletteIndex = OptionalInt(item, "paletteIndex"),
            Status = RequiredEnum<ChartForgeX.Topology.TopologyHealthStatus>(item, "status"),
            DisplayMode = RequiredEnum<ChartForgeX.Topology.TopologyNodeDisplayMode>(item, "displayMode"),
            Shape = OptionalEnum<ChartForgeX.Topology.TopologyNodeShape>(item, "shape"),
            IconShape = OptionalEnum<ChartForgeX.Topology.TopologyIconShape>(item, "iconShape"),
            FitLabelToContent = OptionalBool(item, "fitLabelToContent") ?? false,
            Longitude = OptionalNumber(item, "longitude"), Latitude = OptionalNumber(item, "latitude"),
            ShowStatusBadge = OptionalBool(item, "showStatusBadge") ?? true,
            ShowHealthRing = OptionalBool(item, "showHealthRing") ?? false,
            AccessibleName = OptionalString(item, "accessibleName"),
            ShowLabel = OptionalBool(item, "showLabel") ?? true,
            MaximumLabelCharacters = OptionalInt(item, "maximumLabelCharacters"), MaximumTextWidth = OptionalNumber(item, "maximumTextWidth"), ContentPadding = OptionalNumber(item, "contentPadding"), Artwork = ReadArtwork(item),
            ContentVerticalAlignment = OptionalEnum<ChartForgeX.Topology.TopologyLabelVerticalAlignment>(item, "contentVerticalAlignment"),
            PrimaryLabelAlignment = OptionalEnum<ChartForgeX.Typography.TextAlignment>(item, "primaryLabelAlignment"),
            WrapPrimaryLabel = OptionalBool(item, "wrapPrimaryLabel")
        };
        ReadTopologyPaths(item, result.SurfacePaths, "surfacePaths");
        ReadSurfaceDash(item,result.DashPattern);return result;
    }

    private static VisualArtifactInterchangeArtwork? ReadArtwork(Dictionary<string, GeoJsonValue> root) {
        Dictionary<string, GeoJsonValue>? item = OptionalObject(root, "artwork");
        if (item == null) return null;
        return new VisualArtifactInterchangeArtwork {
            Status = RequiredEnum<VisualArtifactInterchangeArtworkStatus>(item, "status"),
            SvgViewBox = OptionalString(item, "svgViewBox"), PreserveAspectRatio = OptionalString(item, "preserveAspectRatio"),
            SvgBody = OptionalString(item, "svgBody"), SvgPath = OptionalString(item, "svgPath"),
            PreviewPath = OptionalString(item, "previewPath"), ImageHref = OptionalString(item, "imageHref")
        };
    }

    private static VisualArtifactInterchangeTopologyEdge? ReadTopologyEdge(Dictionary<string, GeoJsonValue> root) {
        Dictionary<string, GeoJsonValue>? item = OptionalObject(root, "topology");
        if (item == null) return null;
        var result = new VisualArtifactInterchangeTopologyEdge {
            LabelBackgroundColor = OptionalString(item, "labelBackgroundColor"),
            PathGeometry = ReadPathGeometry(item), PreparedEdgePlan = ReadPreparedEdgePlan(item),
            Interpolation = OptionalEnum<ChartForgeX.Topology.TopologyEdgeInterpolation>(item, "interpolation"), InterpolationCornerBlendLength = OptionalNumber(item, "interpolationCornerBlendLength"),
            LabelPosition = ReadLabelPosition(item),
            SourceMarkerStyle = ReadMarkerStyle(item, "sourceMarkerStyle"), TargetMarkerStyle = ReadMarkerStyle(item, "targetMarkerStyle"),
            LabelContent = ReadCaptionRuns(item, "labelRuns"),
            TextStyle = ReadDetailTextStyle(item),
            Kind = RequiredEnum<ChartForgeX.Topology.TopologyEdgeKind>(item, "kind"),
            PaletteIndex = OptionalInt(item, "paletteIndex"),
            Status = RequiredEnum<ChartForgeX.Topology.TopologyHealthStatus>(item, "status"),
            Direction = RequiredEnum<ChartForgeX.Primitives.VisualLinkDirection>(item, "direction"),
            SourcePort = RequiredEnum<ChartForgeX.Topology.TopologyEdgePort>(item, "sourcePort"),
            TargetPort = RequiredEnum<ChartForgeX.Topology.TopologyEdgePort>(item, "targetPort"),
            LineStyle = RequiredEnum<ChartForgeX.Topology.TopologyEdgeLineStyle>(item, "lineStyle"),
            Routing = RequiredEnum<ChartForgeX.Topology.TopologyEdgeRouting>(item, "routing"),
            Emphasis = RequiredEnum<ChartForgeX.Topology.TopologyEdgeEmphasis>(item, "emphasis"),
            SourceMarker = OptionalEnum<ChartForgeX.Topology.TopologyMarkerKind>(item, "sourceMarker"),
            TargetMarker = OptionalEnum<ChartForgeX.Topology.TopologyMarkerKind>(item, "targetMarker"),
            StrokeWidth = OptionalNumber(item, "strokeWidth"), Opacity = OptionalNumber(item, "opacity"),
            IsMuted = OptionalBool(item, "muted") ?? false, RoutingPriority = OptionalInt(item, "routingPriority") ?? 0,
            RouteLane = OptionalNumber(item, "routeLane"), LabelOffsetX = OptionalNumber(item, "labelOffsetX") ?? 0,
            LabelOffsetY = OptionalNumber(item, "labelOffsetY") ?? 0, LabelAnchorNodeId = OptionalString(item, "labelAnchorNodeId"),
            LayoutInference = RequiredFlagsEnum<ChartForgeX.Topology.TopologyEdgeLayoutInference>(item, "layoutInference"),
            PreferredLength = OptionalNumber(item, "preferredLength"), MinimumRankSpan = OptionalInt(item, "minimumRankSpan") ?? 0
        };
        foreach (GeoJsonValue value in OptionalArray(item, "dashPattern")) result.DashPattern.Add(value.AsNumber("dash pattern value"));
        foreach (GeoJsonValue value in OptionalArray(item, "waypoints")) result.Waypoints.Add(ReadPoint(value.AsObject("waypoint")));
        Dictionary<string, GeoJsonValue>? anchor = OptionalObject(item, "labelAnchor");
        if (anchor != null) result.LabelAnchor = ReadPoint(anchor);
        Dictionary<string, GeoJsonValue>? center = OptionalObject(item, "labelCenter");
        if (center != null) result.LabelCenter = ReadPoint(center);
        return result;
    }

    private static VisualArtifactInterchangePoint ReadPoint(Dictionary<string, GeoJsonValue> item) => new() {
        X = RequiredNumber(item, "x"),
        Y = RequiredNumber(item, "y")
    };

    private static VisualArtifactInterchangeFlowNode? ReadFlowNode(Dictionary<string, GeoJsonValue> root) {
        Dictionary<string, GeoJsonValue>? item = OptionalObject(root, "flow");
        return item == null ? null : new VisualArtifactInterchangeFlowNode {
            Kind = RequiredEnum<FlowArtifactStepKind>(item, "kind"), FitLabelToContent = OptionalBool(item, "fitLabelToContent") ?? true,
            AuthoredWidth=OptionalNumber(item,"authoredWidth"),AuthoredHeight=OptionalNumber(item,"authoredHeight")
        };
    }

    private static VisualArtifactInterchangeFlowEdge? ReadFlowEdge(Dictionary<string, GeoJsonValue> root) {
        Dictionary<string, GeoJsonValue>? item = OptionalObject(root, "flow");
        return item == null ? null : new VisualArtifactInterchangeFlowEdge {
            Kind = RequiredEnum<FlowArtifactConnectorKind>(item, "kind"),
            Direction = RequiredEnum<ChartForgeX.Primitives.VisualLinkDirection>(item, "direction")
        };
    }

    private static VisualArtifactInterchangeSequenceNode? ReadSequenceNode(Dictionary<string, GeoJsonValue> root) {
        Dictionary<string, GeoJsonValue>? item = OptionalObject(root, "sequence");
        if(item==null)return null;
        var node=new VisualArtifactInterchangeSequenceNode {
            Card = ReadSequenceCard(item),
            Stereotype=OptionalString(item,"stereotype"),Symbol=OptionalString(item,"symbol"),MinimumWidth=OptionalNumber(item,"minimumWidth"),Fill=OptionalString(item,"fill"),
            SurfaceShadow = ReadDropShadow(item,"surfaceShadow"),Border=OptionalString(item,"border"),ActivationFill=OptionalString(item,"activationFill"),ActivationBorder=OptionalString(item,"activationBorder"),
            Kind = RequiredEnum<SequenceArtifactParticipantKind>(item, "kind"),
            Order = OptionalInt(item, "order") ?? 0,
            IsImplicit = OptionalBool(item, "implicit") ?? false,
            CreatedAtMessageIndex = OptionalInt(item, "createdAtMessageIndex"),
            DestroyedAtMessageIndex = OptionalInt(item, "destroyedAtMessageIndex")
        };
        ReadSequenceNavigation(item,node.NavigationLinks);
        return node;
    }

    private static VisualArtifactInterchangeSequenceEdge? ReadSequenceEdge(Dictionary<string, GeoJsonValue> root) {
        Dictionary<string, GeoJsonValue>? item = OptionalObject(root, "sequence");
        return item == null ? null : new VisualArtifactInterchangeSequenceEdge {
            Kind = RequiredEnum<SequenceArtifactMessageKind>(item, "kind"),
            LineStyle = RequiredEnum<SequenceArtifactMessageLineStyle>(item, "lineStyle"),
            ActivatesTarget = OptionalBool(item, "activatesTarget") ?? false,
            Deactivates = OptionalBool(item, "deactivates") ?? false
        };
    }

    private static VisualArtifactInterchangeSequenceAnnotation? ReadSequenceAnnotation(Dictionary<string, GeoJsonValue> root) {
        Dictionary<string, GeoJsonValue>? item = OptionalObject(root, "sequence");
        return item == null ? null : new VisualArtifactInterchangeSequenceAnnotation {
            ActivationState = OptionalBool(item, "activationState"),
            NotePlacement = OptionalEnum<SequenceArtifactNotePlacement>(item, "notePlacement"),
            BlockKind = OptionalEnum<SequenceArtifactBlockKind>(item, "blockKind"),
            ParentBlockKind = OptionalEnum<SequenceArtifactBlockKind>(item, "parentBlockKind"),
            BranchKind = OptionalString(item, "branchKind"), Depth = OptionalInt(item, "depth") ?? 0,
            IsEmpty = OptionalBool(item, "empty") ?? false
        };
    }

    private static Dictionary<string, GeoJsonValue>? OptionalObject(Dictionary<string, GeoJsonValue> values, string name) {
        return values.TryGetValue(name, out GeoJsonValue? value) && !value.IsNull ? value.AsObject(name) : null;
    }

    private static void OptionalEnum<TEnum>(VisualArtifactInterchangeJsonWriter writer, string name, TEnum? value) where TEnum : struct, System.Enum {
        if (value.HasValue) String(writer, name, value.Value.ToString() ?? string.Empty);
    }
}
