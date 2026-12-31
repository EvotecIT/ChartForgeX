using System;
using ChartForgeX.Core;
using ChartForgeX.VisualBlocks;

namespace ChartForgeX;

public static partial class ChartExtensions {

    internal static bool TrySaveSvgOrHtmlOutput(string path, Action saveSvg, Action saveHtml) {
        var extension = GetExportExtension(path);
        switch (extension) {
            case ".svg":
                saveSvg();
                return true;
            case ".html":
            case ".htm":
                saveHtml();
                return true;
            default:
                return false;
        }
    }

    internal static string GetExportExtension(string path) {
        if (path == null) throw new ArgumentNullException(nameof(path));
        var extension = System.IO.Path.GetExtension(path.Trim());
        if (string.IsNullOrWhiteSpace(extension)) throw new ArgumentException("Export file extension cannot be empty.", nameof(path));
        return extension.ToLowerInvariant();
    }
}
