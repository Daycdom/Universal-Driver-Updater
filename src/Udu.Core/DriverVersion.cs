using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Udu.Core;

/// <summary>
/// A dotted driver version such as 32.0.15.6094. Missing parts count as zero, so 1.2 equals 1.2.0.0.
/// </summary>
/// <remarks>
/// Only compare versions that use the same numbering. A manufacturer that numbers its drivers
/// differently from Windows must convert its version first.
/// </remarks>
public sealed class DriverVersion : IComparable<DriverVersion>, IEquatable<DriverVersion>
{
    private const int MaxParts = 6;
    private readonly uint[] _parts;

    private DriverVersion(uint[] parts) => _parts = parts;

    public static bool TryParse(string? text, [NotNullWhen(true)] out DriverVersion? version)
    {
        version = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        // One more than the limit, so that a version with too many parts is rejected, not cut short.
        var pieces = text.Trim().Split('.', MaxParts + 1);
        if (pieces.Length > MaxParts)
        {
            return false;
        }

        var parts = new uint[pieces.Length];
        for (var i = 0; i < pieces.Length; i++)
        {
            if (!uint.TryParse(pieces[i], NumberStyles.None, CultureInfo.InvariantCulture, out parts[i]))
            {
                return false;
            }
        }

        version = new DriverVersion(parts);
        return true;
    }

    public int CompareTo(DriverVersion? other)
    {
        if (other is null)
        {
            return 1;
        }

        for (var i = 0; i < MaxParts; i++)
        {
            var order = Part(i).CompareTo(other.Part(i));
            if (order != 0)
            {
                return order;
            }
        }

        return 0;
    }

    public bool Equals(DriverVersion? other) => other is not null && CompareTo(other) == 0;

    public override bool Equals(object? obj) => Equals(obj as DriverVersion);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        for (var i = 0; i < MaxParts; i++)
        {
            hash.Add(Part(i));
        }

        return hash.ToHashCode();
    }

    public override string ToString() => string.Join('.', _parts);

    public static bool operator ==(DriverVersion? left, DriverVersion? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(DriverVersion? left, DriverVersion? right) => !(left == right);

    public static bool operator <(DriverVersion? left, DriverVersion? right) =>
        left is null ? right is not null : left.CompareTo(right) < 0;

    public static bool operator >(DriverVersion? left, DriverVersion? right) => right < left;

    public static bool operator <=(DriverVersion? left, DriverVersion? right) => !(right < left);

    public static bool operator >=(DriverVersion? left, DriverVersion? right) => !(left < right);

    private uint Part(int index) => index < _parts.Length ? _parts[index] : 0;
}
