using System.IO;
using System.Text;

namespace ChartForgeX;

/// <summary>The one place that writes text files: UTF-8 without a byte order mark, in a folder that exists.</summary>
internal static class OutputFiles {
    internal static void WriteText(string path, string text) {
        if (path == null) throw new System.ArgumentNullException(nameof(path));
        CreateFolder(path);
        File.WriteAllText(path, text, new UTF8Encoding(false));
    }

    internal static void CreateFolder(string path) {
        var folder = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
    }
}
