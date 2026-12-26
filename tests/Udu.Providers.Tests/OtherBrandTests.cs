using System.Net;
using Udu.Core;

namespace Udu.Providers.Tests;

/// <summary>
/// Simulated PCs from makers whose hardware nobody on this project owns, with the IDs that such hardware reports.
/// They show that the right manufacturer is chosen. They cannot show that a manufacturer's page is any good.
/// </summary>
public sealed class OtherBrandTests
{
    private static readonly (string Id, string Class, string Name, string Provider, NetworkMedium Medium)[] IntelLaptop =
    [
        (@"PCI\VEN_8086&DEV_A7A0", "Display", "Intel(R) Iris(R) Xe Graphics", "Intel Corporation", NetworkMedium.Unknown),
        (@"PCI\VEN_8086&DEV_51F0", "Net", "Intel(R) Wi-Fi 6E AX211 160MHz", "Intel", NetworkMedium.WiFi),
        (@"USB\VID_8087&PID_0033", "Bluetooth", "Intel(R) Wireless Bluetooth(R)", "Intel Corporation", NetworkMedium.Unknown),
        (@"HDAUDIO\FUNC_01&VEN_10EC&DEV_0256", "MEDIA", "Realtek(R) Audio", "Realtek Semiconductor Corp.", NetworkMedium.Unknown),
        (@"PCI\VEN_10EC&DEV_8168", "Net", "Realtek PCIe GbE Family Controller", "Realtek", NetworkMedium.Wired),
        (@"PCI\VEN_8086&DEV_51A3", "System", "Intel(R) SMBus", "INTEL", NetworkMedium.Unknown),
    ];

    private static readonly (string Id, string Class, string Name, string Provider, NetworkMedium Medium)[] AmdLaptop =
    [
        (@"PCI\VEN_1002&DEV_15BF", "Display", "AMD Radeon(TM) 780M", "Advanced Micro Devices, Inc.", NetworkMedium.Unknown),
        (@"PCI\VEN_10DE&DEV_28E0", "Display", "NVIDIA GeForce RTX 4060 Laptop GPU", "NVIDIA", NetworkMedium.Unknown),
        (@"PCI\VEN_14C3&DEV_0616", "Net", "MediaTek Wi-Fi 6E MT7922", "MediaTek, Inc.", NetworkMedium.WiFi),
        (@"HDAUDIO\FUNC_01&VEN_10EC&DEV_0294", "MEDIA", "Realtek(R) Audio", "Realtek Semiconductor Corp.", NetworkMedium.Unknown),
        (@"PCI\VEN_1022&DEV_14E8", "System", "AMD SMBus", "Advanced Micro Devices, Inc", NetworkMedium.Unknown),
    ];

    [Theory]
    [InlineData("Acer", "Aspire A515-58M", "Acer", true)]
    [InlineData("ASUSTeK COMPUTER INC.", "ROG Zephyrus G14 GA402XV_GA402XV", "ASUS", true)]
    [InlineData("Micro-Star International Co., Ltd.", "Katana 15 B13VFK", "MSI", true)]
    [InlineData("HP", "HP Pavilion Laptop 15-eg3xxx", "HP", true)]
    [InlineData("Hewlett-Packard", "HP EliteBook 840 G1", "HP", true)]
    [InlineData("SAMSUNG ELECTRONICS CO., LTD.", "960XGK", "Samsung", true)]
    [InlineData("Microsoft Corporation", "Surface Laptop 5", "Microsoft", true)]
    [InlineData("Razer", "Blade 15 (2023) - RZ09-0485", "Razer", true)]
    [InlineData("GIGABYTE", "AORUS 15 BKF", "Gigabyte", true)]
    [InlineData("LG Electronics", "17Z90R-K.AAC7U1", "LG", true)]
    [InlineData("HUAWEI", "MACH-WX9", "Huawei", true)]
    [InlineData("Dynabook Inc.", "PORTEGE X40-K", "Dynabook (Toshiba)", true)]
    [InlineData("TOSHIBA", "Satellite C55-A", "Dynabook (Toshiba)", true)]
    [InlineData("Framework", "Laptop 13 (13th Gen Intel Core)", "Framework", true)]
    [InlineData("Gateway", "NV55C", "Acer", true)]
    [InlineData("HP", "OMEN by HP 45L Gaming Desktop GT22-1xxx", "HP", false)]
    [InlineData("Acer", "Predator PO3-650", "Acer", false)]
    [InlineData("Supermicro", "SYS-530T-I", "Supermicro", false)]
    public async Task Each_part_goes_to_the_right_manufacturer(string maker, string model, string expected, bool isLaptop)
    {
        foreach (var (parts, processor) in new[] { (IntelLaptop, "13th Gen Intel(R) Core(TM) i7-1360P"), (AmdLaptop, "AMD Ryzen 7 7840HS w/ Radeon 780M Graphics") })
        {
            var results = await CheckAsync(
                new ComputerInfo
                {
                    Maker = maker,
                    Model = model,
                    Processor = processor,
                    IsPortable = isLaptop,
                    WindowsVersion = "10.0.26100.0",
                    Architecture = "X64",
                },
                parts);

            Assert.Equal(parts.Length, results.Count);
            Assert.All(results, part =>
            {
                var chip = ChipMaker(part.Part.Device.HardwareIds[0]);

                // Graphics go to the chip maker. On a laptop, all else goes to its maker, who customises drivers. On a
                // desktop, a chip maker with a page for just this driver comes first.
                var goesToChipMaker = part.Part.Type == PartType.Graphics
                    || (!isLaptop && (chip == "AMD" || (chip == "Intel" && part.Part.Type != PartType.Storage)));
                // AMD's page for these exact chipsets is not among the samples, so there the PC maker's page is the best.
                goesToChipMaker &= chip != "AMD" || part.Part.Type == PartType.Graphics;
                Assert.Equal(goesToChipMaker ? chip : expected, part.Result.Manufacturer);

                // The other one is still a place to look, unless it offers no drivers at all or makes only the PC.
                var other = goesToChipMaker ? expected : chip;
                var hasOther = part.Result.Kind is ResultKind.ManufacturerPage && other != "MediaTek" && (isLaptop || part.Part.Type != PartType.Graphics);
                Assert.Equal(hasOther ? [other] : [], part.OtherPages.Select(page => page.Manufacturer));

                // Nothing here was asked for a version, so the result must never claim to know one.
                Assert.True(part.Result.Kind is ResultKind.ManufacturerPage or ResultKind.UpdateAvailable or ResultKind.UpToDate, $"{part.Result.Kind}");
                Assert.True(part.Result.Kind == ResultKind.ManufacturerPage || chip == "AMD", $"{part.Part.Name}: {part.Result.Kind}");
                Assert.Null(part.Result.Installer);
                Assert.NotNull(part.Result.Page);
                Assert.NotEmpty(ResultText.For(part.Result));
            });
        }
    }

    [Theory]
    [InlineData("PCSpecialist LTD", "PCSpecialist LTD")]
    [InlineData("Medion", "MEDION")]
    [InlineData("Panasonic Corporation", "Panasonic Corporation")]
    public async Task An_unknown_maker_still_leads_to_the_chip_makers(string maker, string boardMaker)
    {
        var results = await CheckAsync(
            new ComputerInfo { Maker = maker, BoardMaker = boardMaker, Model = "X1", IsPortable = true, WindowsVersion = "10.0.26100.0", Architecture = "X64" },
            IntelLaptop);

        Assert.All(results, part =>
        {
            Assert.Equal(ResultKind.ManufacturerPage, part.Result.Kind);
            Assert.Equal(ChipMaker(part.Part.Device.HardwareIds[0]), part.Result.Manufacturer);
        });
    }

    public static TheoryData<string, string> UsbBrands
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var maker in ManufacturerList.Default.All)
            {
                foreach (var code in maker.Codes.Usb)
                {
                    data.Add(maker.Name, code);
                }
            }

            return data;
        }
    }

    /// <summary>Every brand of plug-in product in the list, as a mouse, a headset and a printer with a driver of its own.</summary>
    [Theory]
    [MemberData(nameof(UsbBrands))]
    public async Task Every_plug_in_brand_leads_to_its_own_site(string brand, string code)
    {
        foreach (var className in new[] { "Mouse", "MEDIA", "Printer" })
        {
            var device = Device($@"USB\VID_{code}&PID_1234", className, "Model X900", brand) with { ProductId = Guid.NewGuid(), ProductName = "Model X900" };

            var part = Assert.Single(await CheckAsync(new ComputerInfo { Maker = "HP", Model = "HP Pavilion" }, [device]));

            var maker = ManufacturerList.Default.All.Single(other => other.Name == brand);
            if (part.Result.Kind == ResultKind.CouldNotCheck)
            {
                // Chip makers whose code is in a product of another, unknown brand.
                Assert.True(maker.MakesChips, brand);
                continue;
            }

            Assert.Equal(brand, part.Result.Manufacturer);
            Assert.True(maker.Owns(part.Result.Page!));
            Assert.Contains(maker.Domains[0], part.Search!.Site, StringComparison.Ordinal);
        }
    }

    private static string ChipMaker(string id) => id switch
    {
        _ when id.Contains("8086", StringComparison.Ordinal) || id.Contains("8087", StringComparison.Ordinal) => "Intel",
        _ when id.Contains("10EC", StringComparison.Ordinal) => "Realtek",
        _ when id.Contains("10DE", StringComparison.Ordinal) => "NVIDIA",
        _ when id.Contains("14C3", StringComparison.Ordinal) => "MediaTek",
        _ => "AMD",
    };

    private static Task<IReadOnlyList<CheckedPart>> CheckAsync(
        ComputerInfo computer, (string Id, string Class, string Name, string Provider, NetworkMedium Medium)[] parts) =>
        CheckAsync(computer, [.. parts.Select(part => Device(part.Id, part.Class, part.Name, part.Provider) with { Medium = part.Medium })]);

    private static async Task<IReadOnlyList<CheckedPart>> CheckAsync(ComputerInfo computer, Device[] devices)
    {
        using var client = new OfficialSiteClient(new OnlyAmd());
        return await new DriverChecker(ManufacturerList.Default, new OfficialSources(client, new CatalogStore(client, null)))
            .CheckAsync(new HardwareScan(computer, devices));
    }

    private static Device Device(string id, string className, string name, string provider)
    {
        Assert.True(DriverVersion.TryParse("1.0", out var version));
        return new($@"{id}\1", name, [id], new(version, provider, null)) { ClassName = className };
    }

    /// <summary>Fails the test when any site but AMD's is contacted.</summary>
    private sealed class OnlyAmd : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("www.amd.com", request.RequestUri!.Host);
            var name = Path.GetFileNameWithoutExtension(request.RequestUri.AbsolutePath);
            var file = Path.Combine(AppContext.BaseDirectory, "Amd", (name == "drivers" ? "catalogue" : name) + ".html");
            return Task.FromResult(File.Exists(file)
                ? new HttpResponseMessage { Content = new StringContent(File.ReadAllText(file)) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }
}
