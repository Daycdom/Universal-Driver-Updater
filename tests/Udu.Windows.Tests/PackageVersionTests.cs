namespace Udu.Windows.Tests;

public class PackageVersionTests
{
    [Theory]
    [InlineData("26.12.1", "26.12.1")]
    [InlineData("23.10.18.06-231213a-398467C-Lenovo", "23.10.18.6")]
    [InlineData(" 22.6.1 ", "22.6.1")]
    [InlineData("Adrenalin", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Amd_versions_are_read(string? text, string? expected) =>
        Assert.Equal(expected, WindowsHardwareScanner.PackageVersionFrom(text)?.ToString());
}
