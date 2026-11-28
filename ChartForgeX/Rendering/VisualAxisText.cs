using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Themes;
using ChartForgeX.Typography;

namespace ChartForgeX.Rendering;

/// <summary>Shares measured axis text fitting and painting across Cartesian and numeric radial layouts.</summary>
internal static class VisualAxisText {
    /// <summary>Resolves equivalent finite angles before trigonometry and scene painting.</summary>
    internal static double Angle(double degrees) => degrees % 360;

    /// <summary>Resolves a fixed screen angle or an upright baseline relative to a physical axis track.</summary>
    internal static double Rotation(ChartAxis axis, double trackAngleDegrees) {
        if (axis.LabelOrientation == ChartAxisLabelOrientation.Fixed) return Angle(axis.LabelAngle);
        var angle = (Angle(trackAngleDegrees) + Angle(axis.LabelAngle)
            + (axis.LabelOrientation == ChartAxisLabelOrientation.Perpendicular ? 90 : 0)) % 180;
        if (angle >= 90) angle -= 180;
        if (angle < -90) angle += 180;
        return angle == 0 ? 0 : angle;
    }

    /// <summary>Uses the local tangent for angular categories and the spoke for numeric radius axes.</summary>
    internal static double RadialRotation(ChartAxis axis, double spokeRadians, bool angular) =>
        Rotation(axis, spokeRadians * 180 / Math.PI + (angular ? 90 : 0));

    /// <summary>Shares physical track orientation and authored density with dedicated and numeric radial labels.</summary>
    internal static void ConfigureRadialLabel(LabelPlacementRequest request, ChartAxis axis, double spokeRadians, bool angular, double spacing) {
        request.RotationDegrees = RadialRotation(axis, spokeRadians, angular);
        request.MinimumLabelGap = axis.LabelDensity switch {
            ChartLabelDensity.Dense or ChartLabelDensity.All => 0,
            ChartLabelDensity.Relaxed => spacing * 2,
            _ => Math.Max(1, spacing / 3)
        };
        request.AllowLabelOverlap = axis.LabelDensity == ChartLabelDensity.All;
    }

    /// <summary>Returns the axis-aligned footprint of the text rotated about its center.</summary>
    internal static TextMetrics RotatedMetrics(TextMetrics metrics, double degrees) {
        var angle = Angle(degrees);
        if (angle == 0) return metrics;
        var radians = angle * Math.PI / 180;
        var cosine = Math.Abs(Math.Cos(radians)); var sine = Math.Abs(Math.Sin(radians));
        return new TextMetrics(metrics.Width * cosine + metrics.Height * sine,
            metrics.Width * sine + metrics.Height * cosine, metrics.LineHeight);
    }

    /// <summary>Reduces oversized axis text using backend measurements without changing the authored style.</summary>
    internal static TextStyle FitOversized(VisualSceneBuilder builder, TextStyle style, ChartRect bounds, string[] texts, double angle = 0) {
        // Ordinary unrotated text keeps its shortening policy when a line fits vertically.
        // Oversized and rotated labels fit their complete allocated footprint.
        if (bounds.Width <= 0 || bounds.Height <= 0 ||
            Angle(angle) == 0 && style.EffectiveFontSize <= VisualTextFitting.MaximumOrdinaryFontSize &&
            builder.MeasureText("Mg", style).Height <= bounds.Height) return style;
        return VisualTextFitting.FitOversized(builder, style, bounds.Height, fitted => {
            foreach (var text in texts) {
                var metrics = RotatedMetrics(builder.MeasureText(text, fitted), angle);
                if (metrics.Width > bounds.Width || metrics.Height > bounds.Height) return false;
            }
            return true;
        });
    }

    /// <summary>Keeps a bounded named-category gutter useful when even a balanced line is too wide.</summary>
    internal static string FitWrappedCategory(VisualSceneBuilder builder, string text, TextStyle style, double width, out bool shortened) {
        var measured = builder.MeasureText(text, style);
        if (Fits(measured, width)) {
            shortened = false;
            return text;
        }
        var lines = ChartLabelWrapping.BalancedTwoLine(text, style.EffectiveFontSize, width,
            (value, _) => builder.MeasureText(value, style).Width);
        // A wrapped line that reserved this column must fit it again under the same containment rule; the
        // column is the line's width plus padding minus padding, which can come back a few ulps short.
        var displayed = lines.Select(line => LabelPlacementService.Contains(new ChartRect(0, 0, width, measured.Height),
                new ChartRect(0, 0, builder.MeasureText(line, style).Width, measured.Height)) ? line
            : ChartTextFitting.FitEnd(line, width, value => builder.MeasureText(value, style).Width, "…", ChartTextFitting.MinimumEllipsizedTextElements)).ToArray();
        shortened = lines.Where((line, index) => line != displayed[index]).Any();
        // A line too narrow for the shortened-text minimum hides the whole caption rather than half of it.
        return displayed.Any(line => line.Length == 0) ? string.Empty : string.Join("\n", displayed);
    }

    /// <summary>Wraps an authored value-axis caption only when it does not fit its gutter whole.</summary>
    internal static string WrapAuthoredValue(VisualSceneBuilder builder, string text, TextStyle style, double width) =>
        Fits(builder.MeasureText(text, style), width) ? text
            : string.Join("\n", ChartLabelWrapping.BalancedTwoLine(text, style.EffectiveFontSize, width, (value, _) => builder.MeasureText(value, style).Width));

    // A gutter sized from its widest caption, minus padding, can come back a few ulps short.
    // Use the placement owner's containment rule before changing a fitting caption.
    private static bool Fits(TextMetrics measured, double width) =>
        LabelPlacementService.Contains(new ChartRect(0, 0, width, measured.Height), new ChartRect(0, 0, measured.Width, measured.Height));

    /// <summary>Paints the displayed text within the same footprint used for full and shortened placement.</summary>
    /// <remarks><paramref name="hitArea"/> paints a <see cref="VisualMarkLabel.HitArea"/> below a data caption.</remarks>
    internal static void Draw(VisualSceneBuilder builder, PlacedLabel label, string role, string? id = null, SvgPaint? paint = null, bool hitArea = false) {
        if (label.IsDropped) return;
        var style = label.Request.Style.Clone(); style.FontSize = style.EffectiveFontSize;
        style.Baseline = TextBaseline.Normal; style.TextCase = TextCaseTransform.None; style.Alignment = TextAlignment.Left;
        var angle = Angle(label.Request.RotationDegrees);
        paint ??= VisualChartPaint.Text(style);
        if (angle == 0) {
            if (hitArea) VisualMarkLabel.HitArea(builder, label.Bounds, role);
            builder.Text(label.Text, label.Bounds.Left, label.Bounds.Top + builder.TextAscent(style), style, role, id, paint: paint);
            return;
        }
        var metrics = builder.MeasureText(label.Text, style);
        var cx = label.Bounds.Left + label.Bounds.Width / 2;
        var cy = label.Bounds.Top + label.Bounds.Height / 2;
        using (builder.PushRotation(angle, cx, cy)) {
            if (hitArea) VisualMarkLabel.HitArea(builder, new ChartRect(cx - metrics.Width / 2, cy - metrics.Height / 2, metrics.Width, metrics.Height), role);
            builder.Text(label.Text, cx - metrics.Width / 2, cy - metrics.Height / 2 + builder.TextAscent(style), style, role, id, paint: paint);
        }
    }

    /// <summary>Fits a title inside its reserved strip while retaining its complete descriptive text.</summary>
    internal static void Title(VisualSceneBuilder builder, string text, ChartRect bounds, TextStyle style, string role,
        string? id, string diagnosticCode, string diagnosticMessage, List<LabelObstacle>? obstacles = null) {
        builder.AddRegion(new VisualSemanticRegion(id ?? role, role, bounds,
            TextCaseTransformer.Apply(text, style.TextCase, CultureInfo.InvariantCulture)));
        var fraction = style.Alignment == TextAlignment.Right ? 1 : style.Alignment == TextAlignment.Center ? .5 : 0;
        var request = new LabelPlacementRequest(text, new ChartPoint(bounds.Left + bounds.Width * fraction, bounds.Top), style,
            new[] { new LabelCandidate(0, 0, fraction, 0) }) { MeasuredSize = builder.MeasureText(text, style) };
        var label = new LabelPlacementService().Place(new[] { request }, bounds, obstacles, 2, builder.MeasureText)[0];
        if (label.IsDropped || label.IsEllipsized) builder.AddDiagnostic(new VisualDiagnostic(diagnosticCode, diagnosticMessage));
        Draw(builder, label, role, id);
        if (!label.IsDropped) obstacles?.Add(new LabelObstacle(id ?? role, label.Bounds));
    }
}
