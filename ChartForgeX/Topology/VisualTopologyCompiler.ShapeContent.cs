using System;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;
using static ChartForgeX.Topology.TopologyRenderPrimitives;

namespace ChartForgeX.Topology;

internal sealed partial class VisualTopologyCompiler {
    private sealed class ShapeContentLayout {
        internal ChartRect Bounds;
        internal double Size, TitleHeight, SubtitleHeight, DetailHeight, FooterHeight, FooterWidth, GlyphWidth, TableHeight, RequiredHeight, SpacingScale;
        internal int TitleRows, SubtitleRows;
        internal bool Complete;
        internal double BodyHeight => Math.Max(0, Bounds.Height - FooterHeight - (FooterHeight > 0 ? 4 * SpacingScale : 0));
    }

    private string ShapeTitle(TopologyNode node) => node.MaximumLabelCharacters.HasValue ? TrimTo(node.Label, node.MaximumLabelCharacters.Value) : node.Label;

    private static bool UsesEndAlignedContent(TopologyNode node) =>
        node.ContentVerticalAlignment is TopologyLabelVerticalAlignment.Top or TopologyLabelVerticalAlignment.Bottom
        && node.Shape is TopologyNodeShape.TextBlock or TopologyNodeShape.Rectangle or TopologyNodeShape.Rounded;

    private ChartRect ShapeContentBounds(TopologyNode node, double requiredHeight, double spacing) {
        // Imported text cells already describe the caption area.
        var full = _options.UseFullTextBlockBounds && node.Shape == TopologyNodeShape.TextBlock;
        if (UsesEndAlignedContent(node)) {
            // Use the full-height inset to keep end-aligned rows clear of rounded corners.
            var area = full ? new ChartRect(node.X, node.Y, node.Width, node.Height)
                : TopologyNodeShapeGeometry.CaptionBounds(node, node.Height, spacing);
            var height = Math.Min(requiredHeight, area.Height);
            var y = node.ContentVerticalAlignment == TopologyLabelVerticalAlignment.Top
                ? area.Y : area.Y + area.Height - height;
            return new ChartRect(area.X, y, area.Width, height);
        }
        return full
            ? new ChartRect(node.X, node.Y + Math.Max(0, node.Height - requiredHeight) / 2, node.Width, Math.Min(node.Height, requiredHeight))
            : TopologyNodeShapeGeometry.CaptionBounds(node, requiredHeight, spacing);
    }

    // Card subtitle and detail rows follow the caption size, but never below the readable floor of a readable dense layout
    // (zero elsewhere). Measuring and drawing both use these, so the card grows to fit what it draws.
    private double CardSubtitleSize(double size) => Math.Max(size * .85, _options.ResolvedMinimumReadableTextSize);
    private double CardDetailSize(double size) => Math.Max(size * .8, _options.ResolvedMinimumReadableTextSize);

    private ShapeContentLayout ShapeContent(TopologyNode node, double size) {
        var title = ShapeTitle(node);
        var spacing = ShapeContentSpacingScale(node);
        var padding = (node.ContentPadding ?? 0) * spacing;
        var showText = _options.IncludeNodeLabels && node.ShowLabel;
        var subtitle = showText && !string.IsNullOrWhiteSpace(node.Subtitle);
        var chip = _options.CardSubtitleMode == TopologyCardSubtitleMode.Chip;
        var titleLine = showText ? CaptionLineHeight(NodeCaptionContent(node), size * _scale) / _scale : 0;
        var subtitleLine = subtitle ? MeasureRoleText("Ag", RoleTextSize(CardSubtitleSize(size), node.SubtitleTextStyle) * _scale, chip ? 700 : 400, node.SubtitleTextStyle).LineHeight / _scale : 0;
        var detailLine = Math.Max(CardDetailSize(size) * 1.4, MeasurePolicyText("Ag", CardDetailSize(size) * _scale, 400).LineHeight / _scale);
        foreach (var detail in node.Details) if (DetailContent(detail).IsStructured || detail.TextStyle?.HasOverrides == true)
            detailLine = Math.Max(detailLine, CaptionLineHeight(DetailContent(detail), CardDetailSize(size) * _scale, detail.TextStyle) / _scale);
        var badge = !string.IsNullOrWhiteSpace(node.Badge);
        var status = _options.IncludeStatusBadges && node.ShowStatusBadge;
        var footer = (badge ? 18d : status ? 6 : 0) * spacing;
        var footerWidth = ((badge ? NodeBadgeWidth(node, _options) : 0) + (status ? badge ? 10 : 6 : 0)) * spacing;
        var glyph = HasInlineNodeGlyph(node, EffectiveNodeDisplayMode(node, _options), _options) ? 32d : 0;
        var textLimit = TextWidthLimit(node, size, spacing);
        ShapeContentLayout? best = null; var retained = -1;
        var maximumTitle = showText ? Math.Max(1, _options.MaxNodeLabelLines) : 1;
        var maximumSubtitle = subtitle && !chip ? Math.Max(1, _options.MaxNodeSubtitleLines) : 1;
        var detailHeight = showText && node.Details.Count > 0 ? 8 + DetailRowsHeight(node, CardDetailSize(size), detailLine) + node.Details.Count(detail => detail.StartsSection) * 8 * spacing : 0;
        var tableHeight = TableHeight(node, size);
        // An embedded grid must also fit across the body at this size, not only down it.
        var tableWidth = node.TableContent == null ? 0 : NativeTablePaintPlan.PreferredWidth(TableData(node, new ChartRect(0, 0, 1, 1), size));
        detailHeight += tableHeight;
        // Candidate row allocations repeatedly use the same measured width. Retain
        // every candidate and its order, but fit each exact title/subtitle cell once.
        // These caches belong only to this node/font-size evaluation, never a later render.
        var titleFits = new Dictionary<(double Width, int Rows), (int Count, bool Overflow)>();
        var subtitleFits = new Dictionary<(double Width, int Rows), (int Count, bool Overflow)>();
        var detailFits = new Dictionary<double, (int Count, bool Overflow)>();
        for (var titleRows = 1; titleRows <= maximumTitle; titleRows++) for (var subtitleRows = 1; subtitleRows <= maximumSubtitle; subtitleRows++) {
            var titleHeight = titleRows * titleLine;
            var subtitleHeight = subtitle ? subtitleRows * subtitleLine + (chip ? 4 * spacing : 0) : 0;
            var bodyHeight = Math.Max(titleHeight + subtitleHeight + detailHeight, glyph > 0 ? 26 : 0);
            var totalHeight = bodyHeight + footer + (footer > 0 ? 4 * spacing : 0);
            var bounds = ShapeContentBounds(node, totalHeight + 2 * padding + 1e-8, spacing);
            if (textLimit is { } limit && bounds.Width > limit + glyph + 2 * padding)
                bounds = new ChartRect(bounds.X + (bounds.Width - limit - glyph - 2 * padding) / 2,
                    bounds.Y, limit + glyph + 2 * padding, bounds.Height);
            if (node.ContentPadding.HasValue) { var inset = padding; bounds = new ChartRect(bounds.X + inset, bounds.Y + inset,
                Math.Max(0, bounds.Width - 2 * inset), Math.Max(0, bounds.Height - 2 * inset)); }
            var width = Math.Max(0, bounds.Width - glyph);
            var count = 0;
            var complete = bounds.Height + 1e-8 >= totalHeight && bounds.Width >= footerWidth && width > 0 && tableWidth <= width + 1e-8;
            if (showText) {
                var titleKey = (width, titleRows);
                if (!titleFits.TryGetValue(titleKey, out var titleFit)) {
                    var content = node.LabelContent.IsStructured ? NodeCaptionContent(node) : ChartForgeX.Typography.TextContent.Plain(title);
                    var lines = CaptionLines(content, width * _scale, size * _scale, 600, titleRows, out var overflow, wrapLabel: node.WrapPrimaryLabel);
                    titleFit = (lines.Sum(line => line.Length), overflow);
                    titleFits.Add(titleKey, titleFit);
                }
                count += titleFit.Count; complete &= !titleFit.Overflow;
                if (subtitle) {
                    var subtitleKey = (width, subtitleRows);
                    if (!subtitleFits.TryGetValue(subtitleKey, out var subtitleFit)) {
                        var lines = FitTextLines(node.Subtitle!, Math.Max(0, width - (chip ? 12 * spacing : 0)) * _scale, CardSubtitleSize(size) * _scale,
                            chip ? 700 : 400, subtitleRows, false, false, out var overflow, node.SubtitleTextStyle);
                        subtitleFit = (lines.Sum(line => line.Length), overflow);
                        subtitleFits.Add(subtitleKey, subtitleFit);
                    }
                    count += subtitleFit.Count; complete &= !subtitleFit.Overflow;
                }
                if (!detailFits.TryGetValue(width, out var detailFit)) {
                    var detailCount = 0; var detailOverflow = false;
                    foreach (var detail in node.Details) {
                        var reserve = (!string.IsNullOrWhiteSpace(detail.IconId) || detail.Status.HasValue ? 14 : 0) + (detail.BadgeStyle?.HorizontalPadding * 2 ?? 0);
                        var lines = CaptionLines(DetailContent(detail), Math.Max(0, width - reserve) * _scale,
                            CardDetailSize(size) * _scale, 400, TopologyTextLayout.AuthoredRowCount(NodeDetailText(detail), _options.AllowMultilineNodeLabels), out var overflow, detail.TextStyle);
                        detailCount += lines.Sum(line => line.Length); detailOverflow |= overflow;
                    }
                    detailFit = (detailCount, detailOverflow);
                    detailFits.Add(width, detailFit);
                }
                count += detailFit.Count; complete &= !detailFit.Overflow;
            }
            var candidate = new ShapeContentLayout { Bounds = bounds, Size = size, TitleHeight = titleHeight,
                SubtitleHeight = subtitleHeight, DetailHeight = detailLine, FooterHeight = Math.Min(footer, bounds.Height),
                FooterWidth = footerWidth, GlyphWidth = glyph, TitleRows = titleRows, SubtitleRows = subtitleRows, TableHeight = tableHeight, RequiredHeight = totalHeight, SpacingScale = spacing, Complete = complete };
            if (complete) return candidate;
            if (best == null || count > retained) { best = candidate; retained = count; }
        }
        return best!;
    }

    private void GrowAlignedWidth(TopologyNode node, double required, double spacing) {
        if (!UsesEndAlignedContent(node) || ShapeContentBounds(node, node.Height, spacing).Width >= required) return;

        // A rounded corner can grow with the width, and text blocks can have
        // proportional margins. Only bisect after observing a fit in the painter.
        var lower = node.Width;
        var upper = Math.Max(lower, required + 20 * spacing);
        for (var attempt = 0; attempt < 48; attempt++) {
            if (upper <= lower) upper = lower * 2;
            if (double.IsInfinity(upper)) break;
            node.Width = upper;
            if (ShapeContentBounds(node, node.Height, spacing).Width >= required) {
                for (var step = 0; step < 48 && upper - lower > 1e-6; step++) {
                    node.Width = lower + (upper - lower) / 2;
                    if (ShapeContentBounds(node, node.Height, spacing).Width >= required) upper = node.Width;
                    else lower = node.Width;
                }
                node.Width = upper;
                return;
            }
            lower = upper;
        }
    }

    /// <summary>Gets the widest a card's text may be before it wraps. Detail rows keep the lines they were written in, so a longer one raises it.</summary>
    private double? TextWidthLimit(TopologyNode node, double size, double spacing) {
        if (!node.MaximumTextWidth.HasValue) return null;
        var limit = node.MaximumTextWidth.Value * spacing;
        if (_options.IncludeNodeLabels) foreach (var detail in node.Details)
            limit = Math.Max(limit, CaptionNaturalWidth(DetailContent(detail), CardDetailSize(size), detail.TextStyle) + DetailGlyphReserve(detail) + (detail.BadgeStyle?.HorizontalPadding * 2 ?? 0));
        // A name without a space to break at stays whole too.
        foreach (var word in ShapeTitle(node).Split(' ', '\n')) limit = Math.Max(limit, Math.Min(MaximumWordWidth * spacing, MeasurePolicyText(word, size, 600).Width));
        return limit;
    }

    private const double MaximumWordWidth = 640;

    /// <summary>Grows minimum dimensions before layout and routing, using the painter's complete content contract.</summary>
    private void GrowShapeContent(TopologyNode node) {
        var height = node.Height;
        FitShapeContent(node);
        if (!_options.IncludeNodeLabels || node.Shape is not (TopologyNodeShape.Rectangle or TopologyNodeShape.Rounded)) return;
        // A width measured to the last digit can still round to one that wraps the title's last character.
        var size = ShapeContentFontSize(node); var spacing = ShapeContentSpacingScale(node);
        var written = TopologyTextLayout.AuthoredRowCount(ShapeTitle(node), _options.AllowMultilineNodeLabels);
        var title = CaptionNaturalWidth(NodeCaptionContent(node), size);
        if (ShapeContent(node, size).TitleRows > written && node.Width + .5 * spacing >= title + 20 * spacing
            && !(TextWidthLimit(node, size, spacing) < title)) {
            node.Width += .5 * spacing; node.Height = height;
            FitShapeContent(node);
        }
    }

    private void FitShapeContent(TopologyNode node) {
        var size = ShapeContentFontSize(node);
        var spacing = ShapeContentSpacingScale(node);
        var padding = (node.ContentPadding ?? 0) * spacing;
        GrowTableWidth(node, size);
        var glyph = HasInlineNodeGlyph(node, EffectiveNodeDisplayMode(node, _options), _options) ? 32d : 0;
        double Width(string text, double fontSize, int weight, ChartForgeX.Typography.TextStyleOverride? role = null) {
            fontSize = RoleTextSize(fontSize, role);
            var source = text.Replace("\r\n", "\n").Replace('\r', '\n');
            if (!_options.AllowMultilineNodeLabels) source = source.Replace('\n', ' ');
            return source.Split('\n').Max(line => MeasureRoleText(line, fontSize, weight, role).Width);
        }
        var width = _options.IncludeNodeLabels ? (node.LabelContent.IsStructured ? CaptionNaturalWidth(NodeCaptionContent(node), size) : Width(ShapeTitle(node), size, 600)) + glyph : glyph;
        if (_options.IncludeNodeLabels && !string.IsNullOrWhiteSpace(node.Subtitle)) width = Math.Max(width,
            Width(node.Subtitle!, CardSubtitleSize(size), _options.CardSubtitleMode == TopologyCardSubtitleMode.Chip ? 700 : 400, node.SubtitleTextStyle)
                + glyph + (_options.CardSubtitleMode == TopologyCardSubtitleMode.Chip ? 12 * spacing : 0));
        if (_options.IncludeNodeLabels) foreach (var detail in node.Details) width = Math.Max(width,
            (DetailContent(detail).IsStructured ? CaptionNaturalWidth(DetailContent(detail), CardDetailSize(size), detail.TextStyle) : Width(NodeDetailText(detail), CardDetailSize(size), 400, detail.TextStyle)) + glyph + (detail.BadgeStyle?.HorizontalPadding * 2 ?? 0)
                + (!string.IsNullOrWhiteSpace(detail.IconId) || detail.Status.HasValue ? 14 : 0));
        if (!string.IsNullOrWhiteSpace(node.Badge)) width = Math.Max(width, (NodeBadgeWidth(node, _options)
            + (_options.IncludeStatusBadges && node.ShowStatusBadge ? 10 : 0)) * spacing);
        if (TextWidthLimit(node, size, spacing) is { } limit && (node.WrapPrimaryLabel ?? _options.WrapNodeLabels)) {
            // Text is measured by the same fitter the painter will use. The configured width
            // is a line-allocation limit, not a new font floor or an arbitrary caption margin.
            // Short content keeps its natural width; only longer rows wrap at the limit.
            var cap = limit + glyph + 20 * spacing + 2 * padding;
            node.Width = Math.Max(node.Width, Math.Min(cap, width + 20 * spacing + 2 * padding));
            for (var attempt = 0; attempt < 128; attempt++) {
                if (node.Shape is TopologyNodeShape.Circle or TopologyNodeShape.DoubleCircle) node.Width = node.Height = Math.Max(node.Width, node.Height);
                GrowAlignedWidth(node, Math.Min(width, limit + glyph) + 2 * padding, spacing);
                if (ShapeContent(node, size).Complete) return;
                // Widen toward the wrapping limit before adding rows, so a caption that
                // nearly fits does not wrap inside a card that could still grow.
                if (node.Width < cap - 1e-6) node.Width = Math.Min(cap, node.Width + 4 * spacing);
                else node.Height += Math.Max(1, MeasurePolicyText("Ag", size, 600).LineHeight);
            }
            return; // The existing overflow diagnostic still describes exhausted explicit row ceilings.
        }
        node.Width = Math.Max(node.Width, width + 20 * spacing + 2 * padding);
        // Fit the measured vertical stack before expanding curved shapes. Growing both axes
        // from a small minimum card otherwise multiplies its already sufficient text width.
        node.Height = Math.Max(node.Height, ShapeContent(node, size).RequiredHeight + 20 * spacing + 2 * padding);
        for (var attempt = 0; attempt < 32; attempt++) {
            if (node.Shape is TopologyNodeShape.Circle or TopologyNodeShape.DoubleCircle)
                node.Width = node.Height = Math.Max(node.Width, node.Height);
            GrowAlignedWidth(node, width + 2 * padding, spacing);
            var content = ShapeContent(node, size);
            if (content.Complete) return;
            // Explicit paragraph/line ceilings remain authoritative. Once every source
            // paragraph fits its cell width, extra node size cannot restore forbidden rows.
            var titleRows = Math.Min(Math.Max(1, _options.MaxNodeLabelLines), _options.AllowMultilineNodeLabels
                ? ShapeTitle(node).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Length : 1);
            var subtitleRows = Math.Min(Math.Max(1, _options.MaxNodeSubtitleLines), _options.AllowMultilineNodeLabels
                ? (node.Subtitle ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Length : 1);
            var intendedHeight = (_options.IncludeNodeLabels ? titleRows * CaptionLineHeight(NodeCaptionContent(node), size) : 0)
                + (_options.IncludeNodeLabels && !string.IsNullOrWhiteSpace(node.Subtitle)
                    ? subtitleRows * MeasureRoleText("Ag", RoleTextSize(CardSubtitleSize(size), node.SubtitleTextStyle), _options.CardSubtitleMode == TopologyCardSubtitleMode.Chip ? 700 : 400, node.SubtitleTextStyle).LineHeight
                        + (_options.CardSubtitleMode == TopologyCardSubtitleMode.Chip ? 4 * spacing : 0) : 0)
                + (_options.IncludeNodeLabels && node.Details.Count > 0 ? 8 + DetailRowsHeight(node, CardDetailSize(size), content.DetailHeight) + node.Details.Count(detail => detail.StartsSection) * 8 * spacing : 0)
                + content.TableHeight;
            var footerHeight = (!string.IsNullOrWhiteSpace(node.Badge) ? 18 : _options.IncludeStatusBadges && node.ShowStatusBadge ? 6 : 0) * spacing;
            intendedHeight = Math.Max(intendedHeight, glyph > 0 ? 26 : 0) + footerHeight + (footerHeight > 0 ? 4 * spacing : 0);
            var intended = ShapeContentBounds(node, intendedHeight + 2 * padding, spacing);
            if (intended.Width + 1e-8 >= width + 2 * padding && intended.Height + 1e-8 >= intendedHeight + 2 * padding) return;
            // Growing both axes retains a useful aspect ratio for diamonds and curved surfaces.
            node.Width *= 1.1; node.Height *= 1.1;
        }
    }

    private void BuildShapeContent(TopologyNode node, ChartColor accent, bool active, SvgColorRole glyphRole) {
        var preferred = ShapeContentFontSize(node);
        var spacing = ShapeContentSpacingScale(node);
        var size = ChartTextFitting.FitFontSize(Math.Min(CaptionFitFloor(11), preferred), preferred,
            candidate => ShapeContent(node, candidate).Complete);
        var layout = ShapeContent(node, size);
        if (!layout.Complete) _builder.AddDiagnostic(new VisualDiagnostic("topology.shape-content-overflow",
            "A fixed topology shape cannot contain every complete content row; full source text remains in semantic interchange. Enable FitLabelToContent or enlarge the node."));
        var area = layout.Bounds;
        var glyphWidth = Math.Min(layout.GlyphWidth, area.Width);
        var text = new ChartRect(area.X + glyphWidth, area.Y, Math.Max(0, area.Width - glyphWidth), layout.BodyHeight);
        if (glyphWidth > 0 && layout.BodyHeight > 0) {
            var glyphScale = Math.Min(1, Math.Min(glyphWidth / 32, layout.BodyHeight / 26));
            BuildGlyph(node, area.X + glyphWidth / 2, area.Y + layout.BodyHeight / 2, accent, glyphScale, glyphRole);
        }
        var y = text.Top;
        if (_options.IncludeNodeLabels && node.ShowLabel) {
            var labelColor = BodyInk(node, node.LabelColor, _colors.Foreground);
            var title = Row(layout.TitleHeight);
            Text(node.LabelContent.IsStructured ? NodeCaptionContent(node) : ChartForgeX.Typography.TextContent.Plain(ShapeTitle(node)), Project(title), size, Highlight(labelColor, active), 600, "topology-node-label", layout.TitleRows,
                centered: true, id: node.Id + "-label", opacity: HighlightFactor(active),
                paint: BodyInkPaint(node, node.LabelColor, Highlight(labelColor, active), active), wrapLabel: node.WrapPrimaryLabel, labelAlignment: node.PrimaryLabelAlignment);
            if (!string.IsNullOrWhiteSpace(node.Subtitle)) {
                var subtitle = Row(layout.SubtitleHeight);
                var chip = _options.CardSubtitleMode == TopologyCardSubtitleMode.Chip;
                if (chip && subtitle.Height > 0) {
                    var fill = ChartColorMath.WithOpacity(accent, .1); var stroke = ChartColorMath.WithOpacity(accent, .45);
                    _builder.Rect(Project(subtitle), fill, stroke, _context.Theme.AxisStrokeWidth * spacing * _scale, subtitle.Height * _scale / 2,
                        "topology-subtitle-chip", paint: new VisualScenePaintBinding(NodeAccentPaint(node, fill, active, .1), NodeAccentPaint(node, stroke, active, .45)));
                    subtitle = new ChartRect(subtitle.X + Math.Min(6 * spacing, subtitle.Width / 2), subtitle.Y + Math.Min(2 * spacing, subtitle.Height / 2),
                        Math.Max(0, subtitle.Width - 12 * spacing), Math.Max(0, subtitle.Height - 4 * spacing));
                }
                Text(node.Subtitle!, Project(subtitle), CardSubtitleSize(size), NodeSubtitleColor(node, active, onBody: true), chip ? 700 : 400,
                    chip ? "topology-subtitle-chip-text" : "topology-node-subtitle", layout.SubtitleRows, centered: true,
                    paint: NodeSubtitlePaint(node, active, onBody: true), textStyle: node.SubtitleTextStyle);
            }
            if (node.Details.Count > 0) {
                Divider(y + 4 * spacing);
                y = Math.Min(text.Bottom, y + 8 * spacing);
            }
            foreach (var detail in node.Details) {
                if (detail.StartsSection) {
                    Divider(y + 4 * spacing);
                    y = Math.Min(text.Bottom, y + 8 * spacing);
                }
                var row = Row(DetailRowHeight(detail, CardDetailSize(size), layout.DetailHeight));
                var reserve = !string.IsNullOrWhiteSpace(detail.IconId) || detail.Status.HasValue ? Math.Min(14, row.Width) : 0;
                var color = Highlight(Color(detail.Color, detail.Status.HasValue ? Status(detail.Status.Value) : _colors.Foreground), active);
                if (reserve > 0 && row.Height > 0) {
                    var factor = Math.Min(1, Math.Min(row.Height / 14, reserve / 14));
                    if (!string.IsNullOrWhiteSpace(detail.IconId)) {
                        var glyph = new TopologyNode { IconId = detail.IconId, Color = detail.Color, Status = detail.Status ?? TopologyHealthStatus.Unknown };
                        var fallback = detail.Status.HasValue ? Status(detail.Status.Value) : _colors.Foreground;
                        var authored = (detail.Color ?? ResolveNodeIcon(glyph, _options)?.Color).ToText();
                        BuildGlyph(glyph, row.X + reserve / 2, row.Y + row.Height / 2, Highlight(Color(authored, fallback), active),
                            .4 * factor, !string.IsNullOrWhiteSpace(authored) ? SvgColorRole.Any : detail.Status.HasValue ? SvgColorRole.Status : SvgColorRole.Text,
                            artworkOpacity: HighlightFactor(active), sourceFallback: fallback);
                    }
                    else using (PinnedState()) {
                        var center = Point(new ChartPoint(row.X + reserve / 2, row.Y + row.Height / 2));
                        _builder.Ellipse(center.X, center.Y, 2.5 * factor * _scale, 2.5 * factor * _scale, color, role: "topology-detail-status",
                            paint: new VisualScenePaintBinding(SourcePaint(detail.Color.ToText() ?? (detail.Status.HasValue ? _svgTheme?.StatusColor(detail.Status.Value) : _svgTheme?.Foreground),
                                color, AccentRole(detail.Color), HighlightFactor(active), detail.Status.HasValue ? Status(detail.Status.Value) : _colors.Foreground)));
                    }
                }
                BuildDetailBadgeOrText(detail, Project(new ChartRect(row.X + reserve, row.Y,
                    Math.Max(0, row.Width - reserve), row.Height)), CardDetailSize(size), active, node);
            }
        }
        if (node.TableContent != null) BuildTableContent(node, new ChartRect(text.X, y, text.Width, Math.Min(layout.TableHeight, Math.Max(0, text.Bottom - y))), size, active);
        var footer = new ChartRect(area.X, area.Bottom - layout.FooterHeight, area.Width, layout.FooterHeight);
        var status = _options.IncludeStatusBadges && node.ShowStatusBadge;
        var badge = !string.IsNullOrWhiteSpace(node.Badge);
        var footerWidth = Math.Min(area.Width, layout.FooterWidth);
        var left = area.X + (area.Width - footerWidth) / 2;
        if (status && footer.Height >= 6 * spacing && footerWidth >= 6 * spacing) {
            var color = Highlight(Status(node.Status), active);
            var center = Point(new ChartPoint(left + 3 * spacing, footer.Y + footer.Height / 2));
            using (_builder.PushGroup(node.Id + "-status", "topology-node-status", new Dictionary<string, string> { ["data-node-id"] = node.Id })) using (PinnedState())
                _builder.Ellipse(center.X, center.Y, 3 * spacing * _scale, 3 * spacing * _scale, color, role: "topology-status",
                    paint: new VisualScenePaintBinding(StatusPaint(node.Status, color, HighlightFactor(active))));
            left += (badge ? 10 : 6) * spacing;
        }
        if (badge && footer.Height > 0 && area.Right > left) {
            var badgeBounds = Project(new ChartRect(left, footer.Y, Math.Max(0, Math.Min(NodeBadgeWidth(node, _options) * spacing, area.Right - left)), footer.Height));
            var paint = NodeAccentPaint(node, accent, active);
            _builder.Rect(badgeBounds, accent, radius: Math.Min(4 * spacing * _scale, badgeBounds.Height / 2), role: "topology-node-badge-surface",
                paint: new VisualScenePaintBinding(paint));
            var ink = ChartColorMath.AccessibleTextOnBackground(accent);
            Text(NodeBadge(node), badgeBounds, preferred * .75, ink, 600, "topology-node-badge", centered: true,
                paint: SvgPaint.Contrast(accent, paint), fitSingleLine: true, verticallyCentered: true);
        }
        ChartRect Row(double height) {
            var result = new ChartRect(text.X, y, text.Width, Math.Min(height, Math.Max(0, text.Bottom - y)));
            y += result.Height; return result;
        }
        ChartRect Project(ChartRect bounds) => Bounds(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        void Divider(double lineY) {
            var center = new ChartPoint(node.X + node.Width / 2, lineY);
            var left = TopologyNodeShapeGeometry.FilledBoundaryPoint(node, center, new ChartPoint(node.X - 1, lineY));
            var right = TopologyNodeShapeGeometry.FilledBoundaryPoint(node, center, new ChartPoint(node.X + node.Width + 1, lineY));
            var bounds = Project(new ChartRect(left.X, lineY, Math.Max(0, right.X - left.X), 0));
            var ink = Highlight(_colors.Border, active);
            _builder.Line(bounds.X, bounds.Y, bounds.Right, bounds.Y, ink, _context.Theme.AxisStrokeWidth * spacing * _scale,
                "topology-node-detail-separator", paint: new VisualScenePaintBinding(stroke: BorderPaint(ink, HighlightFactor(active))));
        }
    }
}
