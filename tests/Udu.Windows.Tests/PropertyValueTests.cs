using System.Text;
using Udu.Core;

namespace Udu.Windows.Tests;

public class PropertyValueTests
{
    [Theory]
    [InlineData("Intel\0", "Intel")]
    [InlineData("Intel", "Intel")]
    [InlineData(" Intel \0junk", "Intel")]
    [InlineData("\0", null)]
    [InlineData("", null)]
    public void Reads_text(string raw, string? expected) =>
        Assert.Equal(expected, new PropertyValue(PropertyValue.StringType, Encoding.Unicode.GetBytes(raw)).AsString());

    [Theory]
    [InlineData("a\0b\0\0", new[] { "a", "b" })]
    [InlineData("a", new[] { "a" })]
    [InlineData("\0\0", new string[0])]
    public void Reads_lists(string raw, string[] expected) =>
        Assert.Equal(expected, new PropertyValue(PropertyValue.StringListType, Encoding.Unicode.GetBytes(raw)).AsStringList());

    [Fact]
    public void Reads_numbers_ids_and_dates()
    {
        var id = Guid.NewGuid();
        var date = new DateTime(2024, 2, 29, 0, 0, 0, DateTimeKind.Utc);

        Assert.Equal(28, new PropertyValue(PropertyValue.UInt32Type, [28, 0, 0, 0]).AsInt32());
        Assert.Equal(id, new PropertyValue(PropertyValue.GuidType, id.ToByteArray()).AsGuid());
        Assert.Equal(
            new DateOnly(2024, 2, 29),
            new PropertyValue(PropertyValue.FileTimeType, BitConverter.GetBytes(date.ToFileTimeUtc())).AsDate());
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(long.MaxValue)]
    public void Impossible_dates_are_unknown(long ticks) =>
        Assert.Null(new PropertyValue(PropertyValue.FileTimeType, BitConverter.GetBytes(ticks)).AsDate());

    [Theory]
    [InlineData(0u)]
    [InlineData(PropertyValue.UInt32Type)]
    [InlineData(PropertyValue.GuidType)]
    [InlineData(PropertyValue.FileTimeType)]
    [InlineData(PropertyValue.StringType)]
    [InlineData(PropertyValue.StringListType)]
    public void Damaged_values_never_throw(uint type)
    {
        for (var length = 0; length < 20; length++)
        {
            var data = Enumerable.Repeat((byte)0xFF, length).ToArray();
            var value = new PropertyValue(type, data);

            _ = value.AsString();
            _ = value.AsStringList();
            _ = value.AsInt32();
            _ = value.AsGuid();
            _ = value.AsDate();
        }
    }

    [Fact]
    public void The_wrong_type_is_unknown()
    {
        var value = new PropertyValue(0, [1, 0, 0, 0]);

        Assert.Null(value.AsString());
        Assert.Empty(value.AsStringList());
        Assert.Null(value.AsInt32());
        Assert.Null(value.AsGuid());
        Assert.Null(value.AsDate());
    }

    [Theory]
    [InlineData("71", "9", NetworkMedium.WiFi)]
    [InlineData("71", null, NetworkMedium.WiFi)]
    [InlineData("6", "14", NetworkMedium.Wired)]
    [InlineData("6", "0", NetworkMedium.Wired)]
    [InlineData("6", "10", NetworkMedium.Bluetooth)]
    [InlineData(null, null, NetworkMedium.Unknown)]
    [InlineData("", "", NetworkMedium.Unknown)]
    [InlineData("53", "0", NetworkMedium.Unknown)]
    public void Reads_the_network_type(string? interfaceType, string? physicalType, NetworkMedium expected) =>
        Assert.Equal(expected, WindowsHardwareScanner.MediumFrom(interfaceType, physicalType));
}
