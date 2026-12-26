using System.Net;
using Udu.Core;

namespace Udu.Providers.Tests;

public sealed class BoardTests
{
    // Search engines list each of these addresses, or one that differs only in capitals.
    [Theory]
    [InlineData("ASUSTeK COMPUTER INC.", "PRIME Z690-P", "PRIME Z690-P", "https://www.asus.com/supportonly/PRIME%20Z690-P/helpdesk_download/")]
    [InlineData("ASUSTeK COMPUTER INC.", "ROG STRIX B550-F GAMING (WI-FI)", "ROG STRIX B550-F GAMING (WI-FI)", "https://www.asus.com/supportonly/ROG%20STRIX%20B550-F%20GAMING%20%28WI-FI%29/helpdesk_download/")]
    [InlineData("ASUSTeK COMPUTER INC.", "P8Z77-V", "P8Z77-V", "https://www.asus.com/supportonly/P8Z77-V/helpdesk_download/")]
    [InlineData("Micro-Star International Co., Ltd.", "PRO Z690-A WIFI DDR4 (MS-7D25)", "PRO Z690-A WIFI DDR4", "https://www.msi.com/Motherboard/PRO-Z690-A-WIFI-DDR4/support")]
    [InlineData("Micro-Star International Co., Ltd.", "B450 TOMAHAWK MAX (MS-7C02)", "B450 TOMAHAWK MAX", "https://www.msi.com/Motherboard/B450-TOMAHAWK-MAX/support")]
    [InlineData("MSI", "Z97 GAMING 5 (MS-7917)", "Z97 GAMING 5", "https://www.msi.com/Motherboard/Z97-GAMING-5/support")]
    [InlineData("ASRock", "Z690 Extreme", "Z690 Extreme", "https://www.asrock.com/support/index.asp?Model=Z690%20Extreme")]
    [InlineData("ASRock", "B550M Steel Legend", "B550M Steel Legend", "https://www.asrock.com/support/index.asp?Model=B550M%20Steel%20Legend")]
    [InlineData("ASRock", "Z97 Extreme4", "Z97 Extreme4", "https://www.asrock.com/support/index.asp?Model=Z97%20Extreme4")]
    [InlineData("Gigabyte Technology Co., Ltd.", "Z690 AORUS ELITE AX", "Z690 AORUS ELITE AX", "https://www.gigabyte.com/Motherboard/Z690-AORUS-ELITE-AX-rev-1x/support")]
    [InlineData("Gigabyte Technology Co., Ltd.", "B550M DS3H", "B550M DS3H", "https://www.gigabyte.com/Support/Consumer/Download")]
    [InlineData("Gigabyte Technology Co., Ltd.", "GA-Z97X-Gaming 3", "GA-Z97X-Gaming 3", "https://www.gigabyte.com/Support/Consumer/Download")]
    public async Task Boards_lead_to_their_own_driver_page(string maker, string board, string name, string page)
    {
        var part = Assert.Single(await CheckAsync(Board(maker, board), Part(@"PCI\VEN_10EC&DEV_8125", "Net")));

        Assert.Equal(page, part.Result.Page!.Uri.AbsoluteUri);
        Assert.Equal(name, part.Result.LookFor);

        // The search comes first only when the page is not the board's own.
        Assert.Equal(ManufacturerList.Default.ByName(maker)!.Domains[0], part.Search!.Site);
        Assert.Equal(page.EndsWith("/Consumer/Download", StringComparison.Ordinal), part.IsGeneralPage);
    }

    [Theory]
    [InlineData("Micro-Star International Co., Ltd.", "MS-1562")]
    [InlineData("Micro-Star International Co., Ltd.", "../../account")]
    [InlineData("ASUSTeK COMPUTER INC.", "../admin")]
    [InlineData("ASUSTeK COMPUTER INC.", "X?y=1#z")]
    [InlineData("ASRock", "a&cat=1")]
    [InlineData("ASRock", null)]
    public async Task Names_that_make_no_address_get_the_general_page(string maker, string? board)
    {
        var known = ManufacturerList.Default.ByName(maker)!;

        var part = Assert.Single(await CheckAsync(Board(maker, board), Part(@"PCI\VEN_10EC&DEV_8125", "Net")));

        Assert.Equal(known.Page, part.Result.Page!.ToString());
    }

    [Theory]
    [InlineData("Net", "Intel(R) Wi-Fi 6E AX211 160MHz", NetworkMedium.WiFi, @"PCI\VEN_8086&DEV_7AF0", "10.0.26100.0", "19351")]
    [InlineData("Net", "Intel(R) Wi-Fi 7 BE200 320MHz", NetworkMedium.WiFi, @"PCI\VEN_8086&DEV_272B", "10.0.26100.0", "19351")]
    [InlineData("Net", "Intel(R) Wireless-AC 9560 160MHz", NetworkMedium.WiFi, @"PCI\VEN_8086&DEV_A370", "10.0.19045.0", "19351")]
    [InlineData("Net", "Intel(R) Wi-Fi 6 AX200 160MHz", NetworkMedium.WiFi, @"PCI\VEN_8086&DEV_2723", "10.0.26100.0", null)]
    [InlineData("Net", "Intel(R) Dual Band Wireless-AC 8265", NetworkMedium.WiFi, @"PCI\VEN_8086&DEV_24FD", "10.0.26100.0", null)]
    [InlineData("Bluetooth", "Intel(R) Wireless Bluetooth(R)", NetworkMedium.Unknown, @"USB\VID_8087&PID_0033", "10.0.26100.0", "18649")]
    [InlineData("Bluetooth", "Intel(R) Wireless Bluetooth(R)", NetworkMedium.Unknown, @"USB\VID_8087&PID_0A2B", "10.0.26100.0", null)]
    [InlineData("Net", "Intel(R) Ethernet Controller I226-V", NetworkMedium.Wired, @"PCI\VEN_8086&DEV_125C", "10.0.26100.0", "727998")]
    [InlineData("Net", "Intel(R) Ethernet Controller I226-V", NetworkMedium.Wired, @"PCI\VEN_8086&DEV_125C", "10.0.19045.0", "18293")]
    [InlineData("Net", "Intel(R) Ethernet Connection (17) I219-V", NetworkMedium.Wired, @"PCI\VEN_8086&DEV_1A1D", "10.0.26100.0", "727998")]
    [InlineData("Net", "Intel(R) Ethernet Connection (17) I219-V", NetworkMedium.Wired, @"PCI\VEN_8086&DEV_1A1D", "10.0.19045.0", null)]
    [InlineData("Net", "Intel(R) Ethernet Connection I217-V", NetworkMedium.Wired, @"PCI\VEN_8086&DEV_153B", "10.0.26100.0", null)]
    public async Task Intel_parts_lead_to_their_own_driver_only_when_it_covers_them(
        string className, string name, NetworkMedium medium, string id, string windows, string? download)
    {
        var device = Part(id, className, "Intel", medium) with { Name = name };
        var desktop = Board("ASUSTeK COMPUTER INC.", "PRIME Z690-P") with { WindowsVersion = windows };

        var part = Assert.Single(await CheckAsync(desktop, device));

        Assert.Equal(download is null ? "ASUS" : "Intel", part.Result.Manufacturer);
        if (download is not null)
        {
            Assert.Contains($"/download/{download}/", part.Result.Page!.ToString(), StringComparison.Ordinal);
            Assert.StartsWith("Download \"", ResultText.For(part.Result), StringComparison.Ordinal);
        }

        // A laptop maker's own version comes first on a laptop.
        var laptop = Assert.Single(await CheckAsync(desktop with { IsPortable = true }, device));
        Assert.Equal("ASUS", laptop.Result.Manufacturer);
    }

    [Fact]
    public async Task Each_part_of_an_intel_board_gets_its_own_result()
    {
        var results = await CheckAsync(
            Board("ASUSTeK COMPUTER INC.", "PRIME Z690-P") with { Processor = "12th Gen Intel(R) Core(TM) i5-12600K" },
            Part(@"PCI\VEN_8086&DEV_7AA3", "System", "INTEL"),
            Part(@"PCI\VEN_10EC&DEV_8125&SUBSYS_87D71043", "Net", "Realtek", NetworkMedium.Wired),
            Part(@"PCI\VEN_8086&DEV_7AF0&SUBSYS_00948086", "Net", "Intel", NetworkMedium.WiFi),
            Part(@"USB\VID_8087&PID_0033", "Bluetooth", "Intel"),
            Part(@"HDAUDIO\FUNC_01&VEN_10EC&DEV_0897&SUBSYS_10438797", "MEDIA", "Realtek"),
            Part(@"PCI\VEN_1B21&DEV_3242", "USB", "ASMedia"),
            Part(@"PCI\VEN_8086&DEV_7AE2", "HDC", "Intel"));

        Check(results,
            (PartType.ProcessorAndChipset, "Intel"), (PartType.WiredInternet, "Realtek"), (PartType.WiFi, "Intel"),
            (PartType.Bluetooth, "Intel"), (PartType.Audio, "Realtek"), (PartType.Usb, null), (PartType.Storage, "Intel"));
    }

    [Fact]
    public async Task Each_part_of_an_amd_board_gets_its_own_result()
    {
        var results = await CheckAsync(
            Board("Micro-Star International Co., Ltd.", "MAG B550 TOMAHAWK (MS-7C91)") with { Processor = "AMD Ryzen 7 5800X 8-Core Processor" },
            Part(@"PCI\VEN_1022&DEV_1485", "System", "Advanced Micro Devices, Inc"),
            Part(@"PCI\VEN_10EC&DEV_8125&SUBSYS_7C911462", "Net", "Realtek", NetworkMedium.Wired),
            Part(@"PCI\VEN_14C3&DEV_0608&SUBSYS_060814C3", "Net", "MediaTek, Inc.", NetworkMedium.WiFi),
            Part(@"USB\VID_0489&PID_E0CD", "Bluetooth", "MediaTek, Inc."),
            Part(@"HDAUDIO\FUNC_01&VEN_10EC&DEV_1200&SUBSYS_14629C91", "MEDIA", "Realtek"),
            Part(@"PCI\VEN_1022&DEV_43EE", "USB", "Advanced Micro Devices"),
            Part(@"PCI\VEN_1022&DEV_43EB", "HDC", "Advanced Micro Devices, Inc"));

        Check(results,
            (PartType.ProcessorAndChipset, "AMD"), (PartType.WiredInternet, "Realtek"), (PartType.WiFi, null),
            (PartType.Bluetooth, null), (PartType.Audio, "Realtek"), (PartType.Usb, "AMD"), (PartType.Storage, "AMD"));
    }

    [Theory]
    [InlineData(@"PCI\VEN_14C3&DEV_7922", "MediaTek")]
    [InlineData(@"PCI\VEN_17CB&DEV_1103", "Qualcomm")]
    [InlineData(@"PCI\VEN_168C&DEV_003E", "Qualcomm")]
    [InlineData(@"PCI\VEN_1B21&DEV_2142", "ASMedia")]
    public async Task Chip_makers_without_downloads_are_said_to_offer_none(string id, string chipMaker)
    {
        // No PC maker is known, so only the chip maker is left. With one unknown maker the answer must stay open.
        var missing = Part(id, null) with { Driver = null, ProblemCode = Device.DriverNotInstalled };
        var open = Assert.Single(await CheckAsync(new ComputerInfo { Architecture = "X64" }, missing));
        Assert.Equal(ResultKind.CouldNotCheck, open.Result.Kind);

        var question = new DriverQuestion(
            ManufacturerList.Default.ByName(chipMaker)!, SourceRole.ChipMaker, PartToCheck.From(new(new ComputerInfo(), [missing]))[0],
            new ComputerInfo { Architecture = "X64" });
        var source = new ChipsOnlySource();
        Assert.Equal(chipMaker, Assert.IsType<SourceAnswer.NothingOffered>(await source.AskAsync(question, default)).Manufacturer);

        // Not proven for a brand's plug-in product, or for a PC with a Qualcomm processor.
        Assert.IsType<SourceAnswer.CheckFailed>(await source.AskAsync(question with { Role = SourceRole.ProductMaker }, default));
        Assert.IsType<SourceAnswer.ProductPage>(
            await source.AskAsync(question with { Computer = new ComputerInfo { Architecture = "Arm64" } }, default));
    }

    [Theory]
    [InlineData("Printer", "04A9", "MX490 series", "Canon")]
    [InlineData("Printer", "03F0", "OfficeJet Pro 8020", "HP")]
    [InlineData("Printer", "04F9", "HL-L2350DW", "Brother")]
    [InlineData("Printer", "04B8", "ET-2850 Series", "Epson")]
    [InlineData("Mouse", "046D", "G502 X PLUS", "Logitech")]
    [InlineData("Mouse", "1532", "Razer DeathAdder V3", "Razer")]
    [InlineData("Mouse", "1038", "Rival 3", "SteelSeries")]
    [InlineData("Keyboard", "1B1C", "K70 RGB PRO", "Corsair")]
    [InlineData("Keyboard", "3434", "Q1 Pro", "Keychron")]
    [InlineData("Keyboard", "31E3", "80HE", "Wooting")]
    [InlineData("MEDIA", "0951", "HyperX Cloud II", "HyperX")]
    [InlineData("MEDIA", "0B0E", "Evolve2 65", "Jabra")]
    [InlineData("MEDIA", "041E", "Sound BlasterX G6", "Creative")]
    [InlineData("Net", "2357", "Archer T3U Plus", "TP-Link")]
    [InlineData("Net", "0846", "A6210", "NETGEAR")]
    [InlineData("Net", "2001", "DWA-X1850", "D-Link")]
    public async Task Accessories_lead_to_their_brand(string className, string vendor, string name, string brand)
    {
        var device = Part($@"USB\VID_{vendor}&PID_0001", className) with { ProductId = Guid.NewGuid(), ProductName = name };

        var part = Assert.Single(await CheckAsync(Board("ASRock", "Z690 Extreme"), device));

        Assert.Equal(brand, part.Result.Manufacturer);
        Assert.Equal(name, part.Result.LookFor);
        Assert.Empty(part.OtherPages);
        Assert.True(part.IsGeneralPage);
        Assert.Contains(Uri.EscapeDataString(name), part.Search!.Link.ToString(), StringComparison.Ordinal);
    }

    private static void Check(IReadOnlyList<CheckedPart> results, params (PartType Type, string? ChipMaker)[] expected)
    {
        Assert.Equal(expected.Select(e => e.Type), results.Select(part => part.Part.Type));
        foreach (var (part, chipMaker) in results.Zip(expected, (part, e) => (part, e.ChipMaker)))
        {
            // The page of the one driver comes first, then the board's own page, then a chip maker's general page.
            // A chip maker without downloads is left out.
            Assert.Equal(ResultKind.ManufacturerPage, part.Result.Kind);
            var others = part.OtherPages.Select(page => page.Manufacturer).ToList();
            if (part.Result.DriverName is not null)
            {
                Assert.Equal(chipMaker, part.Result.Manufacturer);
                Assert.True(Assert.Single(others) is "ASUS" or "MSI");
                Assert.Null(part.Search);
            }
            else
            {
                Assert.True(part.Result.Manufacturer is "ASUS" or "MSI");
                Assert.Equal(chipMaker is null ? [] : [chipMaker], others);
            }
        }
    }

    private static async Task<IReadOnlyList<CheckedPart>> CheckAsync(ComputerInfo computer, params Device[] devices)
    {
        using var network = new NoNetwork();
        using var client = new OfficialSiteClient(network);
        return await new DriverChecker(ManufacturerList.Default, new OfficialSources(client, new CatalogStore(client, null)))
            .CheckAsync(new HardwareScan(computer, devices));
    }

    private static ComputerInfo Board(string maker, string? model) => new()
    {
        Maker = "To Be Filled By O.E.M.",
        BoardMaker = maker,
        BoardModel = model,
        WindowsVersion = "10.0.26100.0",
        Architecture = "X64",
        IsPortable = false,
    };

    private static Device Part(string id, string? className, string provider = "Maker", NetworkMedium medium = NetworkMedium.Wired)
    {
        Assert.True(DriverVersion.TryParse("1.0", out var version));
        return new($@"{id}\1", className ?? "Unknown device", [id], new(version, provider, null)) { ClassName = className, Medium = medium };
    }

    /// <summary>Answers only for AMD's catalogue, whose terms and tests are separate. Anything else is a mistake.</summary>
    private sealed class NoNetwork : HttpMessageHandler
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
