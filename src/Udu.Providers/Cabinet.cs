using System.Buffers.Binary;
using System.IO.Compression;

namespace Udu.Providers;

/// <summary>Reads the XML file inside a Windows cabinet (.cab), the format that Dell uses for its catalogs.</summary>
internal static class Cabinet
{
    private const int MaxSize = 128 * 1024 * 1024;
    private const int Window = 32768;
    private const int NoCompression = 0;
    private const int MsZip = 1;

    /// <exception cref="InvalidDataException">The cabinet is damaged or has a form that this cannot read.</exception>
    public static byte[] ReadXml(byte[] cabinet)
    {
        try
        {
            return Read(cabinet);
        }
        catch (Exception e) when (e is ArgumentOutOfRangeException or IndexOutOfRangeException or OverflowException)
        {
            throw new InvalidDataException("The cabinet file is damaged.", e);
        }
    }

    private static byte[] Read(byte[] data)
    {
        if (!data.AsSpan(0, 4).SequenceEqual("MSCF"u8))
        {
            throw new InvalidDataException("This is not a cabinet file.");
        }

        var firstFile = Number32(data, 16);
        var files = Number16(data, 28);
        var flags = Number16(data, 30);
        var position = 36;
        var folderExtra = 0;
        var blockExtra = 0;
        if ((flags & 3) != 0)
        {
            throw new InvalidDataException("This cabinet file continues in another one.");
        }

        if ((flags & 4) != 0)
        {
            folderExtra = data[38];
            blockExtra = data[39];
            position = 40 + Number16(data, 36);
        }

        var entry = firstFile;
        for (var i = 0; i < files; i++)
        {
            var size = Number32(data, entry);
            var start = Number32(data, entry + 4);
            var folder = Number16(data, entry + 8);
            var nameEnd = Array.IndexOf(data, (byte)0, entry + 16);
            if (nameEnd < 0)
            {
                break;
            }

            if (data.AsSpan(entry + 16, nameEnd - entry - 16).EndsWith(".xml"u8))
            {
                return ReadFolder(data, position + (folder * (8 + folderExtra)), blockExtra, checked(start + size))
                    .AsSpan(start, size).ToArray();
            }

            entry = nameEnd + 1;
        }

        throw new InvalidDataException("The cabinet file has no XML file.");
    }

    /// <summary>Unpacks a folder, which is one stream with all its files after each other.</summary>
    private static byte[] ReadFolder(byte[] data, int folder, int blockExtra, int needed)
    {
        var position = Number32(data, folder);
        var blocks = Number16(data, folder + 4);
        var compression = Number16(data, folder + 6) & 0x0F;
        if (needed > MaxSize || compression is not (NoCompression or MsZip))
        {
            throw new InvalidDataException("This kind of cabinet file is not supported.");
        }

        var output = new byte[needed];
        var written = 0;
        for (var i = 0; i < blocks && written < needed; i++)
        {
            var packed = Number16(data, position + 4);
            var unpacked = Number16(data, position + 6);
            var block = data.AsSpan(position + 8 + blockExtra, packed);
            var count = Math.Min(unpacked, needed - written);
            if (compression == NoCompression)
            {
                block[..count].CopyTo(output.AsSpan(written));
            }
            else
            {
                Unzip(block, output, written, count);
            }

            written += count;
            position += 8 + blockExtra + packed;
        }

        return written == needed ? output : throw new InvalidDataException("The cabinet file is cut short.");
    }

    // Each block can refer back to the one before it, which .NET has no option for. So the data before the
    // block is put in front of it as an uncompressed section, and dropped again after unpacking.
    private static void Unzip(ReadOnlySpan<byte> block, byte[] output, int written, int count)
    {
        if (!block.StartsWith("CK"u8))
        {
            throw new InvalidDataException("The cabinet file is damaged.");
        }

        var history = Math.Min(written, Window);
        using var input = new MemoryStream();
        if (history > 0)
        {
            Span<byte> header = stackalloc byte[5];
            BinaryPrimitives.WriteUInt16LittleEndian(header[1..], (ushort)history);
            BinaryPrimitives.WriteUInt16LittleEndian(header[3..], (ushort)~history);
            input.Write(header);
            input.Write(output, written - history, history);
        }

        input.Write(block[2..]);
        input.Position = 0;
        using var unzip = new DeflateStream(input, CompressionMode.Decompress);
        try
        {
            unzip.ReadExactly(new byte[history]);
            unzip.ReadExactly(output, written, count);
        }
        catch (EndOfStreamException e)
        {
            throw new InvalidDataException("The cabinet file is damaged.", e);
        }
    }

    private static int Number16(byte[] data, int position) => BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(position, 2));

    private static int Number32(byte[] data, int position) =>
        checked((int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(position, 4)));
}
