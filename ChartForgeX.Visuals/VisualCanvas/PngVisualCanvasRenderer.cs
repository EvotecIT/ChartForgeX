using System;
using System.Collections.Generic;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Rendering;

namespace ChartForgeX.Composition;

/// <summary>
/// Renders visual canvases to dependency-free PNG images.
/// </summary>
internal sealed partial class PngVisualCanvasRenderer {
    /// <summary>Renders a visual canvas to PNG bytes.</summary>
    public byte[] Render(VisualCanvas canvas) => PngWriter.WriteRgba(RenderImage(canvas));

    internal RgbaImage RenderImage(VisualCanvas canvas) {
        var source = RenderCanvas(canvas).ToRgbaImage();
        if (!canvas.IsResponsive) return source;

        var scale = canvas.RasterScale;
        var background = canvas.BackdropStyle == VisualCanvasBackdropStyle.Transparent ? ChartColor.Transparent : canvas.BackgroundBottom;
        return ImageComposition.Create(canvas.Width * scale, canvas.Height * scale, background)
            .DrawImage(source, 0, 0, canvas.Width * scale, canvas.Height * scale, canvas.ResponsiveFit)
            .ToRgbaImage();
    }

    internal RgbaCanvas RenderCanvas(VisualCanvas canvas) {
        if (canvas == null) throw new ArgumentNullException(nameof(canvas));
        VisualCanvas.ValidateEnum(canvas.BackdropStyle, nameof(canvas.BackdropStyle));
        return PaintCanvas(canvas, canvas.ResolveStyle(), canvas.RasterScale, canvas.Layers.Count, null);
    }

    /// <summary>Paints the first <paramref name="count"/> layers. With <paramref name="surfaces"/>, also captures the backdrop of every glass tile up to that index.</summary>
    private static RgbaCanvas PaintCanvas(VisualCanvas canvas, ResolvedVisualCanvasStyle theme, int scale, int count, IDictionary<int, VisualCanvasGlassSurface>? surfaces, int supersampling = 2) {
        var width = canvas.DesignWidth;
        var height = canvas.DesignHeight;
        var output = new RgbaCanvas(width, height, supersampling, null, scale);
        output.Clear(ChartColor.Transparent);
        if (canvas.BackdropStyle != VisualCanvasBackdropStyle.Transparent) {
            output.FillRoundedRectVerticalGradient(0, 0, width, height, 0, canvas.BackgroundTop, canvas.BackgroundBottom);
        }
        if (canvas.BackdropStyle == VisualCanvasBackdropStyle.TechHorizon) RenderTechBackdrop(output, width, height, theme);
        var backdropLayers = VisualCanvasEffects.BackdropLayers(canvas);
        var blurWork = RasterEffectPreflight.MaximumWorkSamples;
        for (var index = 0; index <= count; index++) {
            if (index == backdropLayers) DrawBackdropEffects(output, canvas, theme);
            if (index == canvas.Layers.Count) break;
            VisualCanvasGlassSurface? glass = null;
            if (canvas.Layers[index] is VisualCanvasInfoTileLayer tile && VisualCanvasEffects.UsesGlass(tile, theme)) {
                var bounds = TileBounds(tile, theme);
                // An SVG shows linked pictures that are missing here. Later tiles then have to see this one solid, as the SVG draws it.
                glass = surfaces != null && VisualCanvasEffects.HasUnreadableBackdrop(canvas, index, bounds, theme.Effects.Glass!.Sigma)
                    ? VisualCanvasEffects.SolidGlass(bounds, theme) : VisualCanvasEffects.CaptureGlass(output, width, height, bounds, theme, ref blurWork);
                if (surfaces != null) surfaces[index] = glass;
            }
            if (surfaces != null && VisualCanvasEffects.IsInvisibleLink(canvas.Layers[index])) continue;
            if (index < count) RenderLayer(output, canvas.Layers[index], theme, glass);
        }
        return output;
    }

    private static void RenderLayer(RgbaCanvas canvas, VisualCanvasLayer layer, ResolvedVisualCanvasStyle theme, VisualCanvasGlassSurface? glass) {
        if (layer is VisualCanvasTextLayer text) {
            if (VisualCanvasStyledText.Requested(text.TextStyle)) {
                VisualSceneRasterRenderer.PaintPreparedTextScene(canvas, VisualCanvasStyledText.Plain(text, theme), text.X, text.Y); return;
            }
            var face = VisualCanvasTextFace.Resolve(theme.FontFamily, text.Emphasized ? VisualCanvasFontWeights.Emphasized : VisualCanvasFontWeights.Regular, theme.TextMeasurementMode);
            DrawText(canvas, text.X, text.Y, text.Width, text.Text, text.FontSize, text.ResolveColor(theme), text.Alignment, face, theme);
        } else if (layer is VisualCanvasHeroTitleLayer hero) {
            DrawHeroTitle(canvas, hero, theme);
        } else if (layer is VisualCanvasKeyValueBlockLayer keyValue) {
            DrawKeyValueBlock(canvas, keyValue, theme);
        } else if (layer is VisualCanvasInfoTileLayer tile) {
            DrawInfoTile(canvas, tile, theme, glass);
        } else if (layer is VisualCanvasHeroBadgeLayer badge) {
            DrawHeroBadge(canvas, badge, theme);
        } else if (layer is VisualCanvasImageLayer image) {
            DrawImage(canvas, image, theme);
        } else if (layer is VisualCanvasFeatureStripLayer strip) {
            DrawFeatureStrip(canvas, strip, theme);
        } else if (layer is VisualCanvasStrokeLayer stroke) {
            DrawStroke(canvas, stroke);
        } else {
            throw new NotSupportedException("Unsupported visual canvas layer: " + layer.GetType().FullName);
        }
    }

    private static void RenderTechBackdrop(RgbaCanvas canvas, double width, double height, ResolvedVisualCanvasStyle theme) {
        var accent = theme.SecondaryAccent;
        for (var i = 0; i < 56; i++) {
            var x = (width * ((i * 37) % 101)) / 100.0;
            var y = height * (0.05 + (((i * 19) % 67) / 100.0) * 0.44);
            var opacity = 0.14 + ((i % 5) * 0.035);
            canvas.DrawCircle(x, y, i % 11 == 0 ? 4.2 : 1.8, accent.WithOpacity(opacity));
        }

        for (var i = 0; i < 10; i++) {
            var y = height * (0.18 + i * 0.045);
            DrawCurve(canvas, width * 0.08, y, width * 0.28, y - 80, width * 0.48, y + 120, width * 0.68, y - 10, accent.WithOpacity(0.11), 1.1);
        }

        canvas.FillContours(VisualCanvasBackdropGeometry.HorizonContours(width, height, canvas.PixelsPerUnit), theme.TechHorizonFill);
    }

    // The same family and weight the SVG renderer writes, fitted, measured, and drawn with one face.
    private static void DrawText(RgbaCanvas canvas, double x, double y, double width, string text, double fontSize, ChartColor color, TextAlignment alignment, VisualCanvasTextFace face, ResolvedVisualCanvasStyle? halo = null) {
        var fitted = face.Fit(text, fontSize, Math.Max(4, width));
        var drawX = AlignedX(x, width, face.DrawAdvance(fitted, fontSize), alignment);
        if (halo != null) face.DrawHalo(canvas, drawX, y, fitted, fontSize, halo);
        face.Draw(canvas, drawX, y, fitted, color, fontSize);
    }

    private static void DrawHeroTitle(RgbaCanvas canvas, VisualCanvasHeroTitleLayer hero, ResolvedVisualCanvasStyle theme) {
        if (VisualCanvasStyledText.Requested(hero.TextStyle)) {
            VisualSceneRasterRenderer.PaintPreparedTextScene(canvas, VisualCanvasStyledText.Hero(hero, theme), hero.X, hero.Y); return;
        }
        var face = VisualCanvasTextFace.Resolve(theme.FontFamily, VisualCanvasFontWeights.HeroTitle, theme.TextMeasurementMode);
        var fontSize = hero.FittedFontSize(face);
        var totalWidth = 0.0;
        foreach (var run in hero.Runs) totalWidth += face.DrawAdvance(run.Text, fontSize);
        var x = AlignedX(hero.X, hero.Width, totalWidth, hero.Alignment);
        // A title shrunk to fit stays centered on the line it was placed on.
        var y = hero.Y + (hero.FontSize - fontSize) / 2;
        if (theme.TextHaloColor.HasValue) {
            var start = x;
            foreach (var run in hero.Runs) { face.DrawHalo(canvas, start, y, run.Text, fontSize, theme); start += face.DrawAdvance(run.Text, fontSize); }
        }
        foreach (var run in hero.Runs) {
            face.Draw(canvas, x, y, run.Text, run.Color, fontSize);
            x += face.DrawAdvance(run.Text, fontSize);
        }
    }

    private static void DrawKeyValueBlock(RgbaCanvas canvas, VisualCanvasKeyValueBlockLayer block, ResolvedVisualCanvasStyle theme) {
        var layout = VisualCanvasKeyValueBlockLayout.Build(block, theme);
        var labelFace = block.LabelFace(theme);
        var valueFace = block.ValueFace(theme);
        var defaultLabel = block.LabelColorOverride ?? theme.TileLabelColor;
        var defaultValue = block.ValueColorOverride ?? theme.TileValueColor;
        foreach (var row in layout.Rows) {
            var labelColor = row.Item.LabelColor ?? defaultLabel;
            labelFace.DrawHalo(canvas, row.LabelX, row.Y, row.LabelText, block.LabelFontSize, theme);
            labelFace.Draw(canvas, row.LabelX, row.Y, row.LabelText, labelColor, block.LabelFontSize);
            if (row.LabelOnly) continue;

            var valueColor = row.Item.ValueColor ?? defaultValue;
            for (var i = 0; i < row.ValueLines.Count; i++) {
                var lineY = row.Y + row.ValueLineHeight * i;
                valueFace.DrawHalo(canvas, row.ValueX, lineY, row.ValueLines[i], block.ValueFontSize, theme);
                valueFace.Draw(canvas, row.ValueX, lineY, row.ValueLines[i], valueColor, block.ValueFontSize);
            }
        }
    }

    private static void DrawInfoTile(RgbaCanvas canvas, VisualCanvasInfoTileLayer tile, ResolvedVisualCanvasStyle theme, VisualCanvasGlassSurface? glass) {
        VisualCanvas.ValidateEnum(tile.SurfaceStyle, nameof(tile.SurfaceStyle));
        VisualCanvas.ValidateEnum(tile.MiniChartKind, nameof(tile.MiniChartKind));
        VisualCanvas.ValidateEnum(tile.TextFitPolicy, nameof(tile.TextFitPolicy));
        var layout = VisualCanvasInfoTileTextLayout.CalculateLayout(tile, theme);
        var metrics = layout.Metrics;
        var x = metrics.X;
        var y = metrics.Y;
        var width = metrics.Width;
        var height = metrics.Height;
        var radius = Math.Min(16, height * 0.18);
        var isRaised = tile.SurfaceStyle == VisualCanvasInfoTileSurfaceStyle.Raised;
        var isFilled = tile.SurfaceStyle == VisualCanvasInfoTileSurfaceStyle.Glass || isRaised;
        var accent = tile.Accent ?? theme.Accent;
        if (isRaised) {
            canvas.FillRoundedRect(x + 10, y + 13, width, height, radius + 2, ChartColor.Black.WithOpacity(0.42));
            canvas.FillRoundedRect(x + 4, y + 6, width, height, radius + 1, ChartColor.Black.WithOpacity(0.24));
            canvas.FillRoundedRect(x - 5, y - 5, width + 10, height + 10, radius + 5, accent.WithOpacity(0.11));
            canvas.FillRoundedRect(x - 2, y - 2, width + 4, height + 4, radius + 2, accent.WithOpacity(0.13));
        }
        if (isFilled && !isRaised) DrawElevation(canvas, theme, new ChartRect(x, y, width, height), radius);
        if (glass != null) {
            DrawGlass(canvas, glass, new ChartRect(x, y, width, height), radius);
        } else if (isFilled) {
            canvas.FillRoundedRectVerticalGradient(x, y, width, height, radius, theme.TileGlassTop, theme.TileGlassBottom);
        }
        if (isRaised) {
            canvas.FillRoundedRectVerticalGradient(x + 2, y + 2, Math.Max(1, width - 4), Math.Max(1, height * 0.52), Math.Max(1, radius - 2), ChartColor.White.WithOpacity(0.20), ChartColor.White.WithOpacity(0.03));
            canvas.StrokeRoundedRect(x - 2, y - 2, width + 4, height + 4, radius + 2, accent.WithOpacity(0.42), 3.2);
            canvas.DrawLine(x + radius, y + 3, x + width - radius, y + 3, ChartColor.White.WithOpacity(0.28), 1.4);
            canvas.DrawLine(x + radius, y + height - 2, x + width - radius, y + height - 2, accent.WithOpacity(0.48), 1.6);
        }
        canvas.StrokeRoundedRect(x + 0.5, y + 0.5, Math.Max(1, width - 1), Math.Max(1, height - 1), radius, accent.WithOpacity(isRaised ? 0.92 : 0.72), isRaised ? 2.2 : 1.4);
        if (isFilled) {
            canvas.StrokeRoundedRect(x + 2.5, y + 2.5, Math.Max(1, width - 5), Math.Max(1, height - 5), Math.Max(1, radius - 2), glass != null ? ChartColor.White.WithOpacity(theme.Effects.Glass!.EdgeOpacity) : theme.TileInnerStroke, 1);
        }
        var padX = metrics.PadX;
        var iconBox = metrics.IconBox;
        var iconX = metrics.IconX;
        var iconY = metrics.IconY;
        var iconRadius = Math.Min(13, iconBox * 0.25);
        if (isFilled) {
            canvas.FillRoundedRect(iconX, iconY, iconBox, iconBox, iconRadius, accent.WithOpacity(isRaised ? 0.25 : 0.18));
            if (isRaised) canvas.StrokeRoundedRect(iconX + 0.5, iconY + 0.5, iconBox - 1, iconBox - 1, iconRadius, accent.WithOpacity(0.32), 1);
        } else {
            canvas.StrokeRoundedRect(iconX, iconY, iconBox, iconBox, iconRadius, accent.WithOpacity(0.38), 1);
        }
        DrawTileIcon(canvas, tile.Glyph, tile.IconText, iconX, iconY, iconBox, accent, theme.FontFamily, theme.TextMeasurementMode);
        var textX = metrics.TextX;
        var chartW = metrics.ChartWidth;
        var chartX = metrics.ChartX;
        var textLayout = layout.Text;
        foreach (var line in textLayout.Lines) {
            VisualCanvasTextFace.Resolve(theme.FontFamily, line.Weight, theme.TextMeasurementMode).Draw(canvas, line.X, line.Y, line.Text, TileTextColor(line.Role, theme), line.FontSize);
        }
        if (tile.Progress.HasValue) {
            var railX = textX;
            var railY = metrics.ProgressRailY;
            var railHeight = metrics.ProgressRailHeight;
            var railW = metrics.TextMax;
            canvas.FillRoundedRect(railX, railY, railW, railHeight, railHeight / 2, theme.TileProgressTrackColor);
            canvas.FillRoundedRect(railX, railY, railW * tile.Progress.Value, railHeight, railHeight / 2, accent);
        }
        if (metrics.HasMiniChart) {
            DrawTileMiniChart(canvas, tile, theme, accent, chartX, metrics.ChartY, chartW, metrics.ChartHeight);
        }
    }

    private static ChartColor TileTextColor(VisualCanvasInfoTileTextRole role, ResolvedVisualCanvasStyle theme) {
        switch (role) {
            case VisualCanvasInfoTileTextRole.Label: return theme.TileLabelColor;
            case VisualCanvasInfoTileTextRole.Detail: return theme.TileDetailColor;
            default: return theme.TileValueColor;
        }
    }

    private static void DrawTileMiniChart(RgbaCanvas canvas, VisualCanvasInfoTileLayer tile, ResolvedVisualCanvasStyle theme, ChartColor accent, double x, double y, double width, double height) {
        canvas.FillRoundedRect(x, y, width, height, Math.Min(8, height * 0.24), theme.TileMiniChartTrackColor.WithOpacity(0.20));
        canvas.DrawLine(x + 4, y + height * 0.72, x + width - 4, y + height * 0.72, theme.TileMiniChartTrackColor, 1);
        canvas.DrawLine(x + 4, y + height * 0.38, x + width - 4, y + height * 0.38, theme.TileMiniChartTrackColor.WithOpacity(0.62), 1);

        var data = tile.GetSparklineData();
        var values = data.Values;

        var plotX = x + 7;
        var plotY = y + 6;
        var plotW = Math.Max(1, width - 14);
        var plotH = Math.Max(1, height - 12);
        var baseY = plotY + plotH;
        if (tile.MiniChartKind == VisualCanvasInfoTileMiniChartKind.Bars) {
            var gap = values.Count > 1 ? Math.Min(Math.Max(1, plotW * 0.035), plotW / (values.Count * 3.0)) : 0;
            var barW = (plotW - gap * (values.Count - 1)) / values.Count;
            for (var i = 0; i < values.Count; i++) {
                if (!values[i].HasValue) continue;
                var ratio = data.Ratio(values[i]!.Value);
                var barH = Math.Max(2, plotH * ratio);
                canvas.FillRoundedRect(plotX + i * (barW + gap), baseY - barH, barW, barH, Math.Min(4, barW * 0.42), accent.WithOpacity(0.82));
            }
            return;
        }

        var points = SparklineLayout.Project(data, new ChartRect(plotX, plotY, plotW, plotH), centerSingle: true);

        if (tile.MiniChartKind == VisualCanvasInfoTileMiniChartKind.Area && points.Length > 1) {
            foreach (var segment in ChartPointSegments.Split(points)) canvas.FillPolygon(SparklineLayout.Area(segment, baseY), theme.TileMiniChartFillColor);
        }

        for (var i = 1; i < points.Length; i++) {
            if (points[i].BreakBefore) continue;
            canvas.DrawLine(points[i - 1].X, points[i - 1].Y, points[i].X, points[i].Y, accent, 2.2);
        }
        foreach (var segment in ChartPointSegments.Split(points)) if (segment.Count == 1) canvas.DrawCircle(segment[0].X, segment[0].Y, 1.1, accent);
    }

    private static void DrawTileIcon(RgbaCanvas canvas, VisualCanvasInfoTileIconKind kind, string text, double x, double y, double size, ChartColor color, string fontFamily, TextMeasurementMode mode = TextMeasurementMode.PortableEstimate) {
        if (kind == VisualCanvasInfoTileIconKind.Text) {
            var iconFont = VisualCanvasInfoTileTextLayout.IconFontSize(text, size, fontFamily, mode);
            // Baselines match the SVG output: DrawText takes the top of the em box, one font size above the baseline.
            DrawText(canvas, x, y + size / 2 + iconFont * 0.36 - iconFont, size, text, iconFont, color, TextAlignment.Center, VisualCanvasTextFace.Resolve(fontFamily, VisualCanvasFontWeights.Emphasized, mode));
            return;
        }

        var cx = x + size / 2;
        var cy = y + size / 2;
        var left = x + size * 0.24;
        var right = x + size * 0.76;
        var top = y + size * 0.24;
        var bottom = y + size * 0.76;
        var thick = Math.Max(1.6, size * 0.045);
        switch (kind) {
            case VisualCanvasInfoTileIconKind.Computer:
            case VisualCanvasInfoTileIconKind.OperatingSystem:
                canvas.StrokeRoundedRect(left, top, size * 0.52, size * 0.36, 3, color, thick);
                canvas.DrawLine(cx, top + size * 0.36, cx, bottom - size * 0.08, color, thick);
                canvas.DrawLine(cx - size * 0.16, bottom - size * 0.08, cx + size * 0.16, bottom - size * 0.08, color, thick);
                if (kind == VisualCanvasInfoTileIconKind.OperatingSystem) {
                    canvas.DrawLine(cx, top, cx, top + size * 0.36, color.WithOpacity(0.75), 1);
                    canvas.DrawLine(left, top + size * 0.18, right, top + size * 0.18, color.WithOpacity(0.75), 1);
                }
                break;
            case VisualCanvasInfoTileIconKind.Network:
                canvas.DrawCircleOutline(cx, cy, size * 0.27, color, thick);
                canvas.DrawLine(cx - size * 0.27, cy, cx + size * 0.27, cy, color, thick);
                canvas.DrawLine(cx, cy - size * 0.27, cx, cy + size * 0.27, color, thick);
                canvas.DrawCircleOutline(cx, cy, size * 0.12, color.WithOpacity(0.65), 1);
                break;
            case VisualCanvasInfoTileIconKind.Cpu:
                canvas.StrokeRoundedRect(x + size * 0.31, y + size * 0.31, size * 0.38, size * 0.38, 4, color, thick);
                for (var i = 0; i < 4; i++) {
                    var p = y + size * (0.24 + i * 0.17);
                    canvas.DrawLine(x + size * 0.22, p, x + size * 0.31, p, color, thick);
                    canvas.DrawLine(x + size * 0.69, p, x + size * 0.78, p, color, thick);
                    var q = x + size * (0.24 + i * 0.17);
                    canvas.DrawLine(q, y + size * 0.22, q, y + size * 0.31, color, thick);
                    canvas.DrawLine(q, y + size * 0.69, q, y + size * 0.78, color, thick);
                }
                break;
            case VisualCanvasInfoTileIconKind.Memory:
                canvas.StrokeRoundedRect(left, y + size * 0.35, size * 0.52, size * 0.30, 3, color, thick);
                for (var i = 0; i < 4; i++) canvas.DrawLine(x + size * (0.31 + i * 0.10), y + size * 0.43, x + size * (0.31 + i * 0.10), y + size * 0.57, color.WithOpacity(0.75), 1.2);
                for (var i = 0; i < 5; i++) canvas.DrawLine(x + size * (0.28 + i * 0.10), y + size * 0.65, x + size * (0.28 + i * 0.10), y + size * 0.72, color, thick);
                break;
            case VisualCanvasInfoTileIconKind.User:
                canvas.DrawCircleOutline(cx, y + size * 0.38, size * 0.11, color, thick);
                canvas.DrawLine(cx - size * 0.22, bottom, cx - size * 0.12, y + size * 0.58, color, thick);
                canvas.DrawLine(cx + size * 0.22, bottom, cx + size * 0.12, y + size * 0.58, color, thick);
                canvas.DrawLine(cx - size * 0.12, y + size * 0.58, cx + size * 0.12, y + size * 0.58, color, thick);
                break;
            case VisualCanvasInfoTileIconKind.Domain:
                canvas.StrokeRoundedRect(x + size * 0.32, top, size * 0.28, size * 0.52, 2, color, thick);
                canvas.DrawLine(x + size * 0.22, bottom, x + size * 0.78, bottom, color, thick);
                canvas.DrawLine(x + size * 0.60, y + size * 0.44, x + size * 0.74, y + size * 0.44, color, thick);
                canvas.DrawLine(x + size * 0.74, y + size * 0.44, x + size * 0.74, bottom, color, thick);
                for (var i = 0; i < 3; i++) canvas.DrawLine(x + size * 0.39, y + size * (0.34 + i * 0.13), x + size * 0.51, y + size * (0.34 + i * 0.13), color.WithOpacity(0.75), 1.2);
                break;
            case VisualCanvasInfoTileIconKind.Terminal:
                canvas.DrawLine(x + size * 0.30, y + size * 0.36, x + size * 0.44, cy, color, thick);
                canvas.DrawLine(x + size * 0.44, cy, x + size * 0.30, y + size * 0.64, color, thick);
                canvas.DrawLine(x + size * 0.52, y + size * 0.64, x + size * 0.72, y + size * 0.64, color, thick);
                break;
            case VisualCanvasInfoTileIconKind.Storage:
                canvas.DrawCircleOutline(cx, y + size * 0.34, size * 0.22, color, thick);
                canvas.DrawLine(cx - size * 0.22, y + size * 0.34, cx - size * 0.22, y + size * 0.66, color, thick);
                canvas.DrawLine(cx + size * 0.22, y + size * 0.34, cx + size * 0.22, y + size * 0.66, color, thick);
                canvas.DrawCircleOutline(cx, y + size * 0.66, size * 0.22, color, thick);
                break;
            case VisualCanvasInfoTileIconKind.Shield:
                canvas.FillPolygon(new[] {
                    new ChartPoint(cx, top),
                    new ChartPoint(right, y + size * 0.36),
                    new ChartPoint(x + size * 0.68, bottom),
                    new ChartPoint(cx, y + size * 0.82),
                    new ChartPoint(x + size * 0.32, bottom),
                    new ChartPoint(left, y + size * 0.36)
                }, color.WithOpacity(0.24));
                canvas.DrawLine(cx, top, right, y + size * 0.36, color, thick);
                canvas.DrawLine(right, y + size * 0.36, x + size * 0.68, bottom, color, thick);
                canvas.DrawLine(x + size * 0.68, bottom, cx, y + size * 0.82, color, thick);
                canvas.DrawLine(cx, y + size * 0.82, x + size * 0.32, bottom, color, thick);
                canvas.DrawLine(x + size * 0.32, bottom, left, y + size * 0.36, color, thick);
                canvas.DrawLine(left, y + size * 0.36, cx, top, color, thick);
                break;
            default:
                DrawTileIcon(canvas, VisualCanvasInfoTileIconKind.Text, text, x, y, size, color, fontFamily, mode);
                break;
        }
    }

    private static void DrawHeroBadge(RgbaCanvas canvas, VisualCanvasHeroBadgeLayer badge, ResolvedVisualCanvasStyle theme) {
        VisualCanvas.ValidateEnum(badge.ImageFit, nameof(badge.ImageFit));
        var radius = Math.Min(22, badge.Height * 0.20);
        canvas.FillRoundedRect(badge.X - 6, badge.Y - 6, badge.Width + 12, badge.Height + 12, radius + 4, theme.HeroBadgeGlowColor);
        canvas.FillRoundedRectVerticalGradient(badge.X, badge.Y, badge.Width, badge.Height, radius, theme.HeroBadgeTop, theme.HeroBadgeBottom);
        var accent = badge.Accent ?? theme.SecondaryAccent;
        canvas.StrokeRoundedRect(badge.X, badge.Y, badge.Width, badge.Height, radius, accent, 2.4);
        if (badge.ImageRgba != null && badge.ImageSourceWidth > 0 && badge.ImageSourceHeight > 0) {
            var padding = Math.Max(0, Math.Min(Math.Min(badge.ImagePadding, badge.Width / 2 - 1), badge.Height / 2 - 1));
            var image = new VisualCanvasImageLayer(badge.X + padding, badge.Y + padding, Math.Max(1, badge.Width - padding * 2), Math.Max(1, badge.Height - padding * 2)) {
                Rgba = badge.ImageRgba,
                SourceWidth = badge.ImageSourceWidth,
                SourceHeight = badge.ImageSourceHeight,
                Fit = badge.ImageFit,
                Opacity = badge.ImageOpacity
            };
            var rgba = image.Opacity >= 0.999 ? image.Rgba : ApplyOpacity(image.Rgba, image.Opacity);
            DrawFittedImage(canvas, image, rgba);
            return;
        }

        var fontSize = Math.Max(24, badge.Height * 0.42);
        DrawText(canvas, badge.X, badge.Y + badge.Height / 2 + badge.Height * 0.17 - fontSize, badge.Width, badge.Symbol, fontSize, theme.HeroBadgeTextColor, TextAlignment.Center, VisualCanvasTextFace.Resolve(theme.MonospaceFontFamily, VisualCanvasFontWeights.HeroBadge, theme.TextMeasurementMode));
    }

    private static void DrawImage(RgbaCanvas canvas, VisualCanvasImageLayer image, ResolvedVisualCanvasStyle theme) {
        VisualCanvas.ValidateEnum(image.Fit, nameof(image.Fit));
        if (image.Rgba != null && (image.SourceWidth <= 0 || image.SourceHeight <= 0)) {
            throw new ArgumentOutOfRangeException(nameof(image.SourceWidth), "RGBA image layers require positive source dimensions.");
        }
        if (image.Rgba != null && image.SourceWidth > 0 && image.SourceHeight > 0) {
            var rgba = image.Opacity >= 0.999 ? image.Rgba : ApplyOpacity(image.Rgba, image.Opacity);
            DrawFittedImage(canvas, image, rgba);
        } else {
            canvas.FillRoundedRect(image.X, image.Y, image.Width, image.Height, 12, theme.ImagePlaceholderFill);
            canvas.StrokeRoundedRect(image.X, image.Y, image.Width, image.Height, 12, theme.ImagePlaceholderStroke, 1);
        }
    }

    private static void DrawFittedImage(RgbaCanvas canvas, VisualCanvasImageLayer image, byte[] rgba) {
        RasterImageFitting.Draw(canvas, image.SourceWidth, image.SourceHeight, rgba,
            (int)Math.Round(image.X), (int)Math.Round(image.Y),
            Math.Max(1, (int)Math.Round(image.Width)), Math.Max(1, (int)Math.Round(image.Height)),
            VisualCanvasImageFitMapping.Resolve(image.Fit));
    }

    private static void DrawFeatureStrip(RgbaCanvas canvas, VisualCanvasFeatureStripLayer strip, ResolvedVisualCanvasStyle theme) {
        var slot = strip.Width / strip.Items.Count;
        var iconFace = VisualCanvasTextFace.Resolve(theme.FontFamily, VisualCanvasFontWeights.Emphasized, theme.TextMeasurementMode);
        var labelFace = VisualCanvasTextFace.Resolve(theme.FontFamily, VisualCanvasFontWeights.FeatureLabel, theme.TextMeasurementMode);
        for (var i = 0; i < strip.Items.Count; i++) {
            var item = strip.Items[i];
            var slotX = strip.X + slot * i;
            if (i > 0) canvas.DrawLine(slotX, strip.Y + 4, slotX, strip.Y + strip.Height - 4, theme.FeatureDividerColor, 1);
            DrawText(canvas, slotX, strip.Y + 26 - 22, slot, item.Icon, 22, strip.Accent, TextAlignment.Center, iconFace, theme);
            DrawText(canvas, slotX + 6, strip.Y + 58 - 15, slot - 12, item.Label, 15, theme.FeatureLabelColor, TextAlignment.Center, labelFace, theme);
        }
    }

    private static void DrawCurve(RgbaCanvas canvas, double x0, double y0, double x1, double y1, double x2, double y2, double x3, double y3, ChartColor color, double thickness) {
        var previousX = x0;
        var previousY = y0;
        const int steps = 40;
        for (var i = 1; i <= steps; i++) {
            var t = i / (double)steps;
            var inv = 1 - t;
            var x = inv * inv * inv * x0 + 3 * inv * inv * t * x1 + 3 * inv * t * t * x2 + t * t * t * x3;
            var y = inv * inv * inv * y0 + 3 * inv * inv * t * y1 + 3 * inv * t * t * y2 + t * t * t * y3;
            canvas.DrawLine(previousX, previousY, x, y, color, thickness);
            previousX = x;
            previousY = y;
        }
    }

    private static double AlignedX(double x, double width, double textWidth, TextAlignment alignment) {
        VisualCanvas.ValidateEnum(alignment, nameof(alignment));
        switch (alignment) {
            case TextAlignment.Center: return x + (width - textWidth) / 2;
            case TextAlignment.Right: return x + width - textWidth;
            default: return x;
        }
    }

    private static byte[] ApplyOpacity(byte[] rgba, double opacity) {
        var copy = new byte[rgba.Length];
        Buffer.BlockCopy(rgba, 0, copy, 0, rgba.Length);
        for (var i = 3; i < copy.Length; i += 4) copy[i] = (byte)Math.Round(copy[i] * opacity);
        return copy;
    }
}
