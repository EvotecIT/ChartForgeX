using System.IO;

namespace ChartForgeX.Drawio;

/// <summary>Rejects a truncated raw-deflate payload before it can yield an apparently valid prefix.</summary>
internal sealed class DrawioDeflatePayloadStream : MemoryStream
{
    internal DrawioDeflatePayloadStream(byte[] bytes, int offset, int length) : base(bytes, offset, length, writable: false) { }

    public override int Read(byte[] buffer, int offset, int count)
    {
        int read = base.Read(buffer, offset, count);
        // DeflateStream asks for more compressed bytes only while decoding is unfinished.
        if (read == 0 && count != 0)
        {
            throw new InvalidDataException("A draw.io payload ended before its final DEFLATE block.");
        }
        return read;
    }
}
