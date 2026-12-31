using System;
using System.IO;
using System.Text;

namespace ChartForgeX;

/// <summary>
/// The one place that writes output files. The content goes to a temporary file in the same folder first, so an encoder that
/// refuses it or a full disk leaves an existing file as it was. The folder is created when needed.
/// </summary>
internal static class OutputFiles {
    /// <summary>Writes UTF-8 without a byte order mark.</summary>
    internal static void WriteText(string path, string text) => WriteBytes(path, new UTF8Encoding(false).GetBytes(text));

    internal static void WriteBytes(string path, byte[] bytes) => Write(path, stream => stream.Write(bytes, 0, bytes.Length));

    internal static void Write(string path, Action<Stream> write) {
        if (path == null) throw new ArgumentNullException(nameof(path));
        var target = Path.GetFullPath(path);
        if (Path.GetFileName(target).Length == 0) throw new ArgumentException("Expected a file path.", nameof(path));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        // A rename ignores the read-only mark that writing into the file respects.
        if (File.Exists(target) && (File.GetAttributes(target) & FileAttributes.ReadOnly) != 0) throw new UnauthorizedAccessException("The file '" + target + "' is read-only.");
        FileStream? stream = null;
        // Replacing a link or a device would remove it instead of writing through it.
        if (!IsLinkOrDevice(target)) {
            // A file can be writable in a folder that takes no new files.
            try { stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None); }
            catch (UnauthorizedAccessException) when (File.Exists(target)) { }
        }
        if (stream == null) { WriteInPlace(target, write); return; }
        try {
            using (stream) write(stream);
            Replace(temporary, target);
        } finally {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    // Everything is encoded before the file opens, because opening it removes the old content.
    private static void WriteInPlace(string target, Action<Stream> write) {
        using var content = new MemoryStream();
        write(content);
        using var stream = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.Read);
        content.WriteTo(stream);
    }

    private static void Replace(string temporary, string target) {
        if (!File.Exists(target)) { File.Move(temporary, target); return; }
#if NET8_0_OR_GREATER
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(temporary, File.GetUnixFileMode(target));
#endif
        File.Replace(temporary, target, null);
    }

    private static bool IsLinkOrDevice(string target) =>
        Path.DirectorySeparatorChar == '/' && (target.StartsWith("/dev/", StringComparison.Ordinal) || target.StartsWith("/proc/", StringComparison.Ordinal))
        || File.Exists(target) && (File.GetAttributes(target) & (FileAttributes.ReparsePoint | FileAttributes.Device)) != 0;
}
