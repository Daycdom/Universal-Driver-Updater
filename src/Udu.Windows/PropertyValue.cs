using System.Buffers.Binary;
using System.Text;

namespace Udu.Windows;

/// <summary>One property as Windows returns it: a type code and raw bytes.</summary>
/// <remarks>Every reader returns null when the value has another type or is damaged.</remarks>
internal readonly record struct PropertyValue(uint Type, byte[] Data)
{
    public const uint UInt32Type = 0x07;
    public const uint GuidType = 0x0D;
    public const uint FileTimeType = 0x10;
    public const uint StringType = 0x12;
    public const uint StringListType = 0x2012;

    public string? AsString()
    {
        if (Type != StringType)
        {
            return null;
        }

        var text = Encoding.Unicode.GetString(Data);
        var end = text.IndexOf('\0', StringComparison.Ordinal);
        text = (end < 0 ? text : text[..end]).Trim();
        return text.Length == 0 ? null : text;
    }

    public IReadOnlyList<string> AsStringList() => Type == StringListType
        ? Encoding.Unicode.GetString(Data).Split('\0', StringSplitOptions.RemoveEmptyEntries)
        : [];

    public int? AsInt32() => Type == UInt32Type && Data.Length == sizeof(uint)
        ? unchecked((int)BinaryPrimitives.ReadUInt32LittleEndian(Data))
        : null;

    public Guid? AsGuid() => Type == GuidType && Data.Length == 16 ? new Guid(Data) : null;

    public DateOnly? AsDate()
    {
        if (Type != FileTimeType || Data.Length != sizeof(long))
        {
            return null;
        }

        var ticks = BinaryPrimitives.ReadInt64LittleEndian(Data);
        return ticks > 0 && ticks <= DateTime.MaxValue.ToFileTimeUtc()
            ? DateOnly.FromDateTime(DateTime.FromFileTimeUtc(ticks))
            : null;
    }
}
