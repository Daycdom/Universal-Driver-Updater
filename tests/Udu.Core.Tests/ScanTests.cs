namespace Udu.Core.Tests;

public class ScanTests
{
    [Theory]
    [InlineData("To be filled by O.E.M.")]
    [InlineData("to be filled by o.e.m.")]
    [InlineData("  System manufacturer  ")]
    [InlineData("Default string")]
    [InlineData("All Series")]
    [InlineData("...")]
    [InlineData("\0")]
    [InlineData("")]
    [InlineData(null)]
    public void Placeholder_text_is_unknown(string? text)
    {
        var computer = new ComputerInfo
        {
            Maker = text,
            Model = text,
            ModelCode = text,
            BoardMaker = text,
            BoardModel = text,
            Processor = text,
        };

        Assert.Equal(new ComputerInfo(), computer);
    }

    [Fact]
    public void Real_values_are_kept_and_trimmed()
    {
        var computer = new ComputerInfo { Maker = " Dell Inc. ", Model = "XPS 15 9520", BoardModel = "0RH1JY" };

        Assert.Equal("Dell Inc.", computer.Maker);
        Assert.Equal("XPS 15 9520", computer.Model);
        Assert.Equal("0RH1JY", computer.BoardModel);
    }

    [Theory]
    [InlineData(28, false, true)]
    [InlineData(28, true, true)]
    [InlineData(1, false, true)]
    [InlineData(22, false, false)]
    [InlineData(0, false, false)]
    [InlineData(0, true, false)]
    [InlineData(43, true, false)]
    public void Knows_when_a_driver_is_missing(int problem, bool hasDriver, bool expected)
    {
        var device = new Device("PCI\\X\\1", "Test", [], hasDriver ? new(null, null, null) : null) { ProblemCode = problem };

        Assert.Equal(expected, device.IsMissingDriver);
    }

    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("  a\0b\r\nc\u001b[31m ", "abc[31m")]
    [InlineData("gnp\u202Eexe", "gnpexe")]
    [InlineData("\u200B", "")]
    [InlineData(null, "")]
    [InlineData("Realtek® Audio é 音", "Realtek® Audio é 音")]
    public void Text_from_devices_is_made_safe_to_show(string? text, string expected) =>
        Assert.Equal(expected, DisplayText.Clean(text));

    [Fact]
    public void Long_text_is_shortened_without_splitting_a_character()
    {
        Assert.Equal(100, DisplayText.Clean(new string('x', 1_000_000)).Length);

        var text = DisplayText.Clean(new string('x', 98) + "😀" + new string('x', 50));
        Assert.Equal(new string('x', 98) + "…", text);
    }
}
