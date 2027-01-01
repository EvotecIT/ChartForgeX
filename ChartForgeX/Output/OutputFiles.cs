using System;
using System.IO;
using System.Text;

namespace ChartForgeX;

/// <summary>
/// The one place that writes output files. The content is encoded completely before the file opens, so an encoder that refuses it
/// leaves an existing file as it was. The bytes then go into the file itself, which keeps its links and permissions; a disk that
/// fills up during that last step can still leave the file incomplete. The folder is created when needed.
/// </summary>
internal static class OutputFiles {
    /// <summary>Writes UTF-8 without a byte order mark.</summary>
    internal static void WriteText(string path, string text) => WriteBytes(path, new UTF8Encoding(false).GetBytes(text));

    internal static void WriteBytes(string path, byte[] bytes) {
        using var stream = Open(path);
        stream.Write(bytes, 0, bytes.Length);
    }

    internal static void Write(string path, Action<Stream> write) {
        if (path == null) throw new ArgumentNullException(nameof(path));
        using var content = new MemoryStream();
        write(content);
        using var stream = Open(path);
        content.WriteTo(stream);
    }

    private static FileStream Open(string path) {
        if (path == null) throw new ArgumentNullException(nameof(path));
        var folder = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        return new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
    }
}
