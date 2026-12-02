using System;

namespace ChartForgeX.Drawio;

internal static class DrawioSourceEncoding
{
    internal static string NormalizeUtf8Declaration(string xml)
    {
        // The native XML reader has already validated declaration syntax and placement.
        // Leave the source body verbatim, including compressed diagram text and unknown metadata.
        if (!xml.StartsWith("<?xml", StringComparison.Ordinal) || !char.IsWhiteSpace(xml[5]))
        {
            return xml;
        }

        int declarationEnd = xml.IndexOf("?>", 5, StringComparison.Ordinal);
        int encodingName = xml.IndexOf("encoding", 5, declarationEnd - 5, StringComparison.Ordinal);
        if (encodingName < 0)
        {
            return xml;
        }

        int quoteIndex = xml.IndexOf('=', encodingName) + 1;
        while (char.IsWhiteSpace(xml[quoteIndex])) quoteIndex++;
        int encodingStart = quoteIndex + 1;
        int encodingEnd = xml.IndexOf(xml[quoteIndex], encodingStart);
        if (encodingEnd - encodingStart == 5 &&
            string.Compare(xml, encodingStart, "utf-8", 0, 5, StringComparison.OrdinalIgnoreCase) == 0)
        {
            return xml;
        }
        return xml.Substring(0, encodingStart) + "utf-8" + xml.Substring(encodingEnd);
    }
}
