namespace Udu.Core.Tests;

public class DriverVersionTests
{
    private static DriverVersion Parse(string text)
    {
        Assert.True(DriverVersion.TryParse(text, out var version), $"Could not parse \"{text}\"");
        return version;
    }

    [Theory]
    [InlineData("32.0.15.6094")]
    [InlineData("7")]
    [InlineData("1.2.3.4.5.6")]
    [InlineData("4294967295.0")]
    public void Reads_and_prints_a_dotted_version(string text) => Assert.Equal(text, Parse(text).ToString());

    [Fact]
    public void Ignores_surrounding_spaces() => Assert.Equal("1.2", Parse("  1.2\r\n").ToString());

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(".")]
    [InlineData("1.")]
    [InlineData(".1")]
    [InlineData("1..2")]
    [InlineData("1.-2")]
    [InlineData("+1.2")]
    [InlineData("1. 2")]
    [InlineData("1,2")]
    [InlineData("v1.2")]
    [InlineData("1.2-beta")]
    [InlineData("4294967296")]
    [InlineData("1.2.3.4.5.6.7")]
    [InlineData("\u0661.\u0662")]
    public void Rejects_anything_else(string? text)
    {
        Assert.False(DriverVersion.TryParse(text, out var version));
        Assert.Null(version);
    }

    [Fact]
    public void Rejects_very_long_text() =>
        Assert.False(DriverVersion.TryParse(string.Join('.', Enumerable.Repeat("1", 1_000_000)), out _));

    [Theory]
    [InlineData("1.10", "1.9")]
    [InlineData("2", "1.99.99.99")]
    [InlineData("1.2.0.1", "1.2")]
    [InlineData("32.0.15.6094", "31.0.101.5590")]
    [InlineData("1.0.0.0.0.1", "1")]
    public void Compares_part_by_part_as_numbers(string newer, string older)
    {
        var (a, b) = (Parse(newer), Parse(older));

        Assert.True(a > b);
        Assert.True(a >= b);
        Assert.True(b < a);
        Assert.True(b <= a);
        Assert.True(a != b);
        Assert.False(a == b);
        Assert.True(a.CompareTo(b) > 0);
    }

    [Theory]
    [InlineData("1.2", "1.2.0.0")]
    [InlineData("1.02", "1.2")]
    public void Treats_missing_parts_and_leading_zeros_as_equal(string left, string right)
    {
        var (a, b) = (Parse(left), Parse(right));

        Assert.True(a == b);
        Assert.True(a.Equals((object)b));
        Assert.True(a <= b);
        Assert.True(a >= b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Sorts_null_before_every_version()
    {
        DriverVersion? none = null;
        var zero = Parse("0");

        Assert.True(none < zero);
        Assert.True(none <= zero);
        Assert.True(zero > none);
        Assert.True(none != zero);
        Assert.True(none == null);
        Assert.False(zero.Equals(none));
        Assert.True(zero.CompareTo(null) > 0);
    }
}
