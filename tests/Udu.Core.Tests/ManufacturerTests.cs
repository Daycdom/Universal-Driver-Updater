namespace Udu.Core.Tests;

public class ManufacturerTests
{
    private static readonly ManufacturerList List = ManufacturerList.Default;

    [Fact]
    public void Every_page_is_https_and_on_the_manufacturers_own_site()
    {
        foreach (var maker in List.All)
        {
            foreach (var type in Enum.GetValues<PartType>())
            {
                Assert.NotNull(maker.PageFor(type));
            }
        }
    }

    [Fact]
    public void No_name_code_or_id_belongs_to_two_manufacturers()
    {
        AssertUnique(List.All.Select(maker => maker.Id));
        AssertUnique(List.All.SelectMany(maker => maker.Names));
        AssertUnique(List.All.SelectMany(maker => maker.Codes.Pci));
        AssertUnique(List.All.SelectMany(maker => maker.Codes.Usb));
        AssertUnique(List.All.SelectMany(maker => maker.Codes.Acpi));
        AssertUnique(List.All.SelectMany(maker => maker.Codes.Monitor));

        static void AssertUnique(IEnumerable<string> values) =>
            Assert.Empty(values.GroupBy(value => value, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key));
    }

    [Fact]
    public void Codes_and_domains_are_well_formed()
    {
        Assert.All(List.All.SelectMany(m => m.Codes.Pci.Concat(m.Codes.Usb)), code => Assert.Matches("^[0-9A-F]{4}$", code));
        Assert.All(List.All.SelectMany(m => m.Codes.Acpi), code => Assert.Matches("^[A-Z][A-Z0-9]{3}$", code));
        Assert.All(List.All.SelectMany(m => m.Codes.Monitor), code => Assert.Matches("^[A-Z]{3}$", code));
        Assert.All(List.All.SelectMany(m => m.Domains), domain => Assert.Matches(@"^[a-z0-9-]+(\.[a-z0-9-]+)+$", domain));
        Assert.DoesNotContain(List.All.SelectMany(m => m.Domains), domain => domain is "com.tw" or "co.uk" or "github.com");
    }

    [Theory]
    [InlineData("https://dell.com/", true)]
    [InlineData("https://www.dell.com/support", true)]
    [InlineData("https://DOWNLOADS.DELL.COM/x.cab", true)]
    [InlineData("https://www.dell.com./", true)]
    [InlineData("https://dell.com.example.net/", false)]
    [InlineData("https://notdell.com/", false)]
    [InlineData("https://dell.com-drivers.net/", false)]
    [InlineData("https://example.net/dell.com", false)]
    [InlineData("https://example.net/?u=https://dell.com", false)]
    [InlineData("https://www.dell.com:8443/", false)]
    [InlineData("https://www.d\u0435ll.com/", false)]
    [InlineData("https://www.hp.com/", false)]
    public void Only_the_manufacturers_own_sites_are_official(string address, bool expected)
    {
        Assert.True(HttpsLink.TryCreate(address, out var link));
        Assert.Equal(expected, List.ByName("Dell Inc.")!.Owns(link));
    }

    [Theory]
    [InlineData("Dell Inc.", "dell")]
    [InlineData("Alienware", "dell")]
    [InlineData("HP", "hp")]
    [InlineData("Hewlett-Packard", "hp")]
    [InlineData("LENOVO", "lenovo")]
    [InlineData("ASUSTeK COMPUTER INC.", "asus")]
    [InlineData("Micro-Star International Co., Ltd.", "msi")]
    [InlineData("Gigabyte Technology Co., Ltd.", "gigabyte")]
    [InlineData("ASRock", "asrock")]
    [InlineData("Advanced Micro Devices, Inc.", "amd")]
    [InlineData("13th Gen Intel(R) Core(TM) i5-13600KF", "intel")]
    [InlineData("HyperX Cloud Flight", "hyperx")]
    [InlineData("Logitech, Inc.", "logitech")]
    [InlineData("HPE ProLiant", null)]
    [InlineData("Sharp", null)]
    [InlineData("AMDocs", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Finds_makers_by_whole_words_in_a_name(string? text, string? expected) =>
        Assert.Equal(expected, List.ByName(text)?.Id);

    [Fact]
    public void A_page_on_another_site_is_refused()
    {
        var bad = List.ByName("Dell")! with { Page = "https://example.net/dell" };

        Assert.Throws<InvalidOperationException>(() => bad.PageFor(PartType.Audio));
    }

    [Fact]
    public void Some_parts_have_their_own_page()
    {
        var realtek = List.ByPci("10ec")!;

        Assert.NotEqual(realtek.PageFor(PartType.Audio), realtek.PageFor(PartType.WiredInternet));
    }

    [Theory]
    [InlineData("8086", "Intel Corporation")]
    [InlineData("10ec", "Realtek Semiconductor Co., Ltd.")]
    [InlineData("FFFC", null)]
    [InlineData("zzzz", null)]
    [InlineData("80860", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Pci_codes_become_names(string? code, string? expected) =>
        Assert.Equal(expected, IdNames.Pci.Vendor(code));

    [Fact]
    public void Device_codes_become_names_and_unknown_ones_do_not()
    {
        Assert.Contains("AX200", IdNames.Pci.Device("8086", "2723"), StringComparison.Ordinal);
        Assert.Null(IdNames.Pci.Device("8086", "FFFE"));
        Assert.Null(IdNames.Pci.Device("FFFE", "2723"));
        Assert.Equal("Logitech, Inc.", IdNames.Usb.Vendor("046D"));
        Assert.Contains("C920", IdNames.Usb.Device("046D", "082D"), StringComparison.Ordinal);
    }
}
