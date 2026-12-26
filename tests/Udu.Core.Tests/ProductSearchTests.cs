namespace Udu.Core.Tests;

public class ProductSearchTests
{
    private static readonly Manufacturer Hp = ManufacturerList.Default.ByName("HP")!;

    [Fact]
    public void Goes_to_the_first_result_on_the_manufacturers_own_site()
    {
        var search = ProductSearch.For(Hp, "HP ENVY 4520 series")!;

        Assert.Equal("hp.com", search.Site);
        Assert.Equal("duckduckgo.com", search.Link.Uri.IdnHost);
        Assert.Equal(@"?q=\HP ENVY 4520 series driver download support site:hp.com", Uri.UnescapeDataString(search.Link.Uri.Query));
    }

    [Theory]
    [InlineData("X site:evil.example", "X site evil.example")]
    [InlineData("!g X", "g X")]
    [InlineData(@"\X9 -hp -.com", "X9 hp .com")]
    [InlineData("X9&kd=1#a", "X9 kd 1 a")]
    [InlineData("\"X9\" (WI-FI)", "X9 WI-FI")]
    [InlineData("Intel(R) Wi-Fi 6 AX200", "Intel Wi-Fi 6 AX200")]
    public void A_name_cannot_change_the_search(string name, string words)
    {
        var link = ProductSearch.For(Hp, name)!.Link;

        Assert.Equal($@"?q=\{words} driver download support site:hp.com", Uri.UnescapeDataString(link.Uri.Query));
        Assert.Empty(link.Uri.Fragment);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("?!")]
    [InlineData(SourceAnswer.ModelOnLabel)]
    public void Nothing_to_search_for_means_no_search(string? name) => Assert.Null(ProductSearch.For(Hp, name));

    [Theory]
    [InlineData("Port_#0008.Hub_#0001", 8, 1)]
    [InlineData("port_#0012.hub_#0003", 12, 3)]
    public void Reads_the_usb_port(string location, int port, int hub) => Assert.Equal(new UsbPort(port, hub), UsbPort.Parse(location));

    [Theory]
    [InlineData(null)]
    [InlineData("PCI bus 0, device 20, function 0")]
    [InlineData("0000.0014.0000.008.000.000.000.000.000")]
    [InlineData("http://192.168.1.20:80/")]
    public void Other_locations_are_not_usb_ports(string? location) => Assert.Null(UsbPort.Parse(location));
}
