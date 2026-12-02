using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;
using ChartForgeX.Diagnostics;
using ChartForgeX.Primitives;
using ChartForgeX.Raster;
using ChartForgeX.Rendering;
using ChartForgeX.SvgRaster;
using ChartForgeX.VisualArtifacts;

namespace ChartForgeX.Drawio;

internal static class DrawioCustomLibraryImage
{
    private const int MaximumPreviewDimension = 4096;
    private const string SvgMime = "image/svg+xml";

    internal static DrawioCustomLibraryPreview Render(DrawioCustomLibraryEntry entry, DrawioImportOptions limits, bool strict)
    {
        var diagnostics = new List<DrawioDiagnostic>();
        string source = entry.Source;
        int comma = source.IndexOf(',');
        if (!source.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase) || comma < 0)
            return Failure("UnsupportedLibraryImage", "The palette preview requires an embedded image. External image sources stay unopened.");
        if (entry.Width == 0 || entry.Height == 0)
            return Failure("InvalidLibraryImage", "The palette image needs positive width and height for a preview.");

        double scale = Math.Min(1, MaximumPreviewDimension / Math.Max(entry.Width, entry.Height));
        int width = Math.Max(1, (int)Math.Round(entry.Width * scale));
        int height = Math.Max(1, (int)Math.Round(entry.Height * scale));
        if (scale < 1)
            diagnostics.Add(new DrawioDiagnostic("LibraryPreviewFitted", "The palette image was fitted to the preview size limit.",
                VisualDiagnosticSeverity.Information, null, null));

        string media = source.Substring(5, comma - 5);
        bool base64 = media.EndsWith(";base64", StringComparison.OrdinalIgnoreCase);
        if (base64) media = media.Substring(0, media.Length - ";base64".Length);
        bool svg = string.Equals(media, SvgMime, StringComparison.OrdinalIgnoreCase);
        int payloadStart = comma + 1;
        int payloadLength = source.Length - payloadStart;
        bool uriSvg = svg && !base64 && payloadLength != 0 && (source[payloadStart] == '%' || source[payloadStart] == '<');
        long encodedLimit = uriSvg ? 3L * limits.MaximumCarrierBytes : 4L * ((limits.MaximumCarrierBytes + 2L) / 3);
        if (payloadLength > encodedLimit)
            return Failure("LibraryImageLimitExceeded", "The palette image exceeds the encoded byte limit.");

        // The palette aspect controls editor resizing. Only imageAspect changes the image's initial fit.
        var style = new DrawioStyle(entry.Style, (_, message) => diagnostics.Add(Warning("LibraryImageStyleNotApplied", message)));
        string aspect = style.Flag("imageAspect") ? "xMidYMid meet" : "none";
        style.ReportUnused();

        RgbaImage image;
        try
        {
            string payload = source.Substring(payloadStart);
            if (svg)
            {
                string svgText = uriSvg ? ReadUriSvg(payload) : DrawioEmbeddedSource.Utf8.GetString(Convert.FromBase64String(payload));
                if (svgText.Length > limits.MaximumInputCharacters || DrawioEmbeddedSource.Utf8.GetByteCount(svgText) > limits.MaximumCarrierBytes)
                    return Failure("LibraryImageLimitExceeded", "The embedded SVG exceeds the palette image size limit.");
                var parsed = SvgRasterParser.ParseDocument(svgText);
                var svgDiagnostics = new SvgRasterDiagnostics();
                var resources = new SvgRasterResourceContext();
                parsed.Diagnostics = svgDiagnostics;
                parsed.Resources = resources;
                if (!SvgRasterRenderer.TryRenderDocument(parsed, aspect, width, height, out byte[] rgba))
                    return Failure("InvalidLibraryImage", "The embedded SVG could not be rendered.");
                resources.ReservePixelArray(rgba.LongLength);
                image = new RgbaImage(width, height, rgba);
                foreach (var diagnostic in svgDiagnostics.Snapshot())
                    diagnostics.Add(Warning("LibrarySvg" + diagnostic.Code, diagnostic.Message));
            }
            else
            {
                byte[] pixels = Convert.FromBase64String(payload);
                if (pixels.Length > limits.MaximumCarrierBytes)
                    return Failure("LibraryImageLimitExceeded", "The palette image exceeds the encoded byte limit.");
                if (!string.Equals(media, RasterImageDecoder.MimeTypeFor(pixels), StringComparison.OrdinalIgnoreCase))
                    return Failure("UnsupportedLibraryImage", "The embedded image format could not be recognized for a static preview.");
                if (!RasterImageDecoder.TryDecode(pixels, new RasterDecodeOptions
                    { MaximumEncodedBytes = limits.MaximumCarrierBytes, MaximumPixels = MaximumPreviewDimension * MaximumPreviewDimension }, out image))
                    return Failure("InvalidLibraryImage", "The embedded image could not be decoded within the supported formats and limits.");
            }
        }
        catch (VisualResourceLimitException)
        {
            return Failure("LibraryImageLimitExceeded", "The palette image exceeds the SVG preview resource budget.");
        }
        catch (Exception e) when (e is FormatException || e is ArgumentException || e is NotSupportedException ||
            e is XmlException || e is InvalidDataException || e is ArithmeticException)
        {
            return Failure("InvalidLibraryImage", "The embedded image could not be rendered within the supported formats and limits.");
        }

        var placement = SvgRasterImagePlacement.Resolve(width, height, image.Width, image.Height, aspect);
        var size = new VisualSize(width, height);
        var bounds = new ChartRect(placement.X, placement.Y, placement.Width, placement.Height);
        string ordinal = (entry.Index + 1).ToString(CultureInfo.InvariantCulture);
        string title = string.IsNullOrWhiteSpace(entry.Title) ? "Library image " + ordinal : entry.Title!;
        var scene = new VisualScene(size, new VisualSceneNode[] { new VisualSceneImage(image, bounds, "drawio-library-image", null) },
            Array.Empty<VisualDiagnostic>(), Array.Empty<VisualSemanticRegion>());
        var artifact = VisualArtifact.Create("drawio-library-image-" + ordinal, VisualArtifactKind.VisualCanvas, new PreparedVisual(scene));
        artifact.SourceLanguage = VisualArtifactSourceLanguage.Drawio;
        artifact.Title = title;
        artifact.Accessibility.Name = title;
        artifact.NaturalSize = size;
        artifact.ExportFormats = VisualArtifactExportFormat.Svg | VisualArtifactExportFormat.Png | VisualArtifactExportFormat.Html | VisualArtifactExportFormat.Office;
        return Complete(artifact);

        DrawioCustomLibraryPreview Failure(string code, string message)
        {
            diagnostics.Add(Warning(code, message));
            return Complete(null);
        }

        DrawioCustomLibraryPreview Complete(VisualArtifact? visual)
        {
            var report = diagnostics.AsReadOnly();
            if (strict)
            {
                foreach (var diagnostic in report)
                {
                    if (diagnostic.Severity != VisualDiagnosticSeverity.Information)
                        throw new DrawioFidelityException(diagnostic, report);
                }
            }
            return new DrawioCustomLibraryPreview(visual, report);
        }
    }

    private static string ReadUriSvg(string payload)
    {
        if (payload[0] != '%') return payload;
        byte[] bytes = DrawioEmbeddedSource.Utf8.GetBytes(payload);
        return DrawioXmlReader.DecodeUriComponent(bytes, bytes.Length);
    }

    private static DrawioDiagnostic Warning(string code, string message) =>
        new DrawioDiagnostic(code, message, VisualDiagnosticSeverity.Warning, null, null);
}
