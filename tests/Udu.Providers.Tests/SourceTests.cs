using System.Net;
using Udu.Core;

namespace Udu.Providers.Tests;

public class SourceTests
{
    private const string Windows11 = "10.0.26100.0";
    private const string Windows10 = "10.0.19045.0";
    private const string Amd = "https://www.amd.com/en/support/downloads/drivers.html/";

    [Theory]
    [InlineData("32.0.15.6636", "566.36")]
    [InlineData("32.0.16.2147", "621.47")]
    [InlineData("32.0.15.8278", "582.78")]
    [InlineData("30.0.14.7212", "472.12")]
    [InlineData("30.0.14.7514", "475.14")]
    [InlineData("21.21.13.4201", "342.01")]
    [InlineData("9.18.13.0697", "306.97")]
    [InlineData("9.18.13.697", "306.97")]
    [InlineData("32.0.15", null)]
    [InlineData("32.0.15.66366", null)]
    [InlineData("10.0.26100.1", null)]
    public void Windows_numbers_become_nvidias_own(string windows, string? expected) =>
        Assert.Equal(expected is null ? null : Version(expected), NvidiaSource.OwnVersion(Version(windows)));

    [Fact]
    public async Task Nvidia_cards_get_the_official_page_without_any_connection()
    {
        using var network = new AmdSite();

        var result = await CheckAsync(network, "NVIDIA GeForce RTX 4090", "10DE", driver: "32.0.15.6636");

        Assert.Equal("Look for \"NVIDIA GeForce RTX 4090\" on NVIDIA's driver page. You have version 566.36.", ResultText.For(result));
        Assert.Equal("www.nvidia.com", result.Page!.Uri.Host);
        Assert.Empty(network.Visited);
    }

    [Theory]
    [InlineData("Intel(R) Arc(TM) A770 Graphics", null, "785597", false)]
    [InlineData("Intel(R) Arc(TM) 140V GPU (16GB)", null, "785597", false)]
    [InlineData("Intel(R) Graphics", "Intel(R) Core(TM) Ultra 7 265K", "785597", false)]
    [InlineData("Intel(R) Iris(R) Xe Graphics", null, "864990", false)]
    [InlineData("Intel(R) UHD Graphics 770", null, "864990", false)]
    [InlineData("Intel(R) UHD Graphics 750", null, "864990", false)]
    [InlineData("Intel(R) UHD Graphics", "13th Gen Intel(R) Core(TM) i5-1335U", "864990", false)]
    [InlineData("Intel(R) UHD Graphics", "11th Gen Intel(R) Core(TM) i3-1115G4 @ 3.00GHz", "864990", false)]
    [InlineData("Intel(R) UHD Graphics", "Intel(R) Core(TM) i5-10210U CPU @ 1.60GHz", "776137", false)]
    [InlineData("Intel(R) UHD Graphics", "Intel(R) Core(TM) i7-1065G7 CPU @ 1.30GHz", "776137", false)]
    [InlineData("Intel(R) UHD Graphics 630", null, "776137", false)]
    [InlineData("Intel(R) HD Graphics 620", null, "776137", false)]
    [InlineData("Intel(R) Iris(R) Plus Graphics 655", null, "776137", false)]
    [InlineData("Intel(R) HD Graphics 530", null, "18799", true)]
    [InlineData("Intel(R) Iris(R) Pro Graphics P580", null, "18799", true)]
    [InlineData("Intel(R) HD Graphics 5500", null, "18369", true)]
    [InlineData("Intel(R) HD Graphics 4600", null, "18369", true)]
    [InlineData("Intel(R) HD Graphics Family", "Intel(R) Core(TM) i5-4300U CPU @ 1.90GHz", "18369", true)]
    [InlineData("Intel(R) HD Graphics 4000", "Intel(R) Core(TM) i5-3570K", null, false)]
    [InlineData("Intel(R) HD Graphics", "Intel(R) Core(TM) i5-2500K", null, false)]
    [InlineData("Intel(R) UHD Graphics", "Intel(R) N100", null, false)]
    [InlineData("Intel(R) UHD Graphics", null, null, false)]
    public async Task Intel_graphics_go_to_the_driver_for_their_generation(
        string name, string? processor, string? download, bool isFinal)
    {
        using var network = new AmdSite();

        var result = await CheckAsync(network, name, "8086", processor: processor);

        Assert.Equal(isFinal ? ResultKind.FinalVersion : ResultKind.ManufacturerPage, result.Kind);
        Assert.Contains(download is null ? "/download-center/" : $"/{download}/", result.Page!.ToString(), StringComparison.Ordinal);
        Assert.Equal(download is null ? name : null, result.LookFor);
        Assert.Empty(network.Visited);
    }

    [Theory]
    [InlineData("AMD Radeon RX 7900 XTX", "26.6.4", ResultKind.UpdateAvailable, "26.12.1")]
    [InlineData("AMD Radeon RX 7900 XTX", "26.12.1", ResultKind.UpToDate, "26.12.1")]
    [InlineData("AMD Radeon RX 7900 XTX", null, ResultKind.ManufacturerPage, null)]
    [InlineData("AMD Radeon(TM) RX 7900 XTX", "26.6.4", ResultKind.UpdateAvailable, "26.12.1")]
    [InlineData("Radeon RX 580 Series", "26.6.4", ResultKind.UpdateAvailable, "26.12.1")]
    [InlineData("AMD Radeon R9 270", "22.6.1", ResultKind.FinalVersion, "22.6.1")]
    [InlineData("ATI Radeon HD 5870", null, ResultKind.FinalVersion, null)]
    [InlineData("ATI Radeon HD 2600 PRO", null, ResultKind.NoneAvailable, null)]
    public async Task Amd_cards_get_the_right_result(string name, string? package, ResultKind kind, string? offered)
    {
        foreach (var windows in new[] { Windows10, Windows11 })
        {
            using var network = new AmdSite();

            var result = await CheckAsync(network, name, "1002", package: package, windows: windows);

            Assert.Equal(kind, result.Kind);
            Assert.Equal(offered, result.OfferedVersion?.ToString());
            Assert.Null(result.LookFor);
            Assert.Null(result.Download);
        }
    }

    [Theory]
    [InlineData("AMD Radeon R9 200 Series", null, "graphics/radeon-r9-r7-r5/radeon-r9-200-series.html")]
    [InlineData("ATI Radeon HD 5800 Series", null, "graphics/radeon-hd/radeon-hd-5000-series.html")]
    [InlineData("AMD Radeon HD 6400M Series", null, "graphics/radeon-hd/radeon-hd-6000m-series.html")]
    [InlineData("AMD Radeon(TM) Graphics", "AMD Ryzen 7 5800H with Radeon Graphics", "processors/ryzen/ryzen-5000-series/amd-ryzen-7-5800h.html")]
    [InlineData("AMD Radeon RX 99999", "AMD Ryzen 7 5800H with Radeon Graphics", null)]
    [InlineData("AMD Radeon(TM) Graphics", "AMD Ryzen 99", null)]
    [InlineData("AMD Radeon(TM) Graphics", null, null)]
    public async Task Amd_pages_match_the_product_or_its_series(string name, string? processor, string? page)
    {
        using var network = new AmdSite();

        var result = await CheckAsync(network, name, "1002", processor: processor, package: "26.6.4");

        Assert.Equal(page is null ? "https://www.amd.com/en/support/download/drivers.html" : Amd + page, result.Page!.ToString());
        Assert.True(result.Kind == ResultKind.UpdateAvailable || result.LookFor == name);
    }

    [Theory]
    [InlineData("PRIME B550M-A (WI-FI)", null, false, "am4/b550")]
    [InlineData("X570I AORUS PRO WIFI", null, false, "am4/x570")]
    [InlineData("B650E AORUS MASTER", null, false, "am5/b650e")]
    [InlineData("B650 GAMING X AX", null, false, "am5/b650")]
    [InlineData("21CK", "AMD Ryzen 7 PRO 6850U", true, "mobile")]
    [InlineData("MB5500X", "AMD Ryzen 7 5800X", false, null)]
    [InlineData("Z690 AORUS ELITE AX", "13th Gen Intel(R) Core(TM) i5", false, null)]
    public void Chipsets_are_found_in_the_motherboards_name(string board, string? processor, bool portable, string? expected)
    {
        var catalogue = AmdCatalogue.Parse(AmdSite.File("catalogue"));

        var chipset = catalogue.FindChipset(new ComputerInfo { BoardModel = board, Processor = processor, IsPortable = portable });

        if (expected is null)
        {
            Assert.Null(chipset);
        }
        else
        {
            Assert.Contains(expected, chipset!.Page.ToString(), StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Missing_amd_chipset_driver_leads_to_the_chipset_page()
    {
        using var network = new AmdSite();
        using var client = new OfficialSiteClient(network);
        var device = new Device(@"PCI\VEN_1022&DEV_1485\1", "PCI Device", [@"PCI\VEN_1022&DEV_1485"], null) { ProblemCode = 28 };
        var computer = new ComputerInfo
        {
            BoardMaker = "Unknown Boards",
            BoardModel = "B550 PRO",
            WindowsVersion = Windows11,
            Architecture = "X64",
        };

        var result = Assert.Single(await new DriverChecker(ManufacturerList.Default, new OfficialSources(client, new CatalogStore(client, null)))
            .CheckAsync(new HardwareScan(computer, [device]))).Result;

        Assert.Equal(ResultKind.UpdateAvailable, result.Kind);
        Assert.Equal("8.11.26.148", result.OfferedVersion!.ToString());
    }

    [Fact]
    public async Task A_page_without_drivers_means_none_only_while_other_pages_can_be_read()
    {
        const string Empty = "<h1>ATI Rage XL Drivers and Downloads - Latest Version</h1>";
        using var working = new AmdSite { Changed = { ["ati-radeon-hd-2600-pro"] = Empty } };
        Assert.Equal(ResultKind.NoneAvailable, (await CheckAsync(working, "ATI Radeon HD 2600 PRO", "1002")).Kind);

        using var changed = new AmdSite { Changed = { ["ati-radeon-hd-2600-pro"] = Empty, ["amd-radeon-rx-9070-xt"] = Empty } };
        Assert.Equal(CheckFailure.UnreadableResponse, (await CheckAsync(changed, "ATI Radeon HD 2600 PRO", "1002")).Failure);
    }

    [Theory]
    [InlineData("drivers", "")]
    [InlineData("drivers", "<html>We have moved</html>")]
    [InlineData("drivers", "<div data-component=\"coveo-browse-documentation\" data-json=\"{broken\"></div>")]
    [InlineData("drivers", "<div data-component=\"coveo-browse-documentation\" data-json=\"[]\"></div>")]
    [InlineData("drivers", "<div data-component=\"coveo-browse-documentation\" data-json=\"{&quot;productTypes&quot;:[null,1,{&quot;items&quot;:3}]}\"></div>")]
    [InlineData("amd-radeon-rx-7900-xtx", "<h1>Welcome to AMD</h1>")]
    [InlineData("amd-radeon-rx-7900-xtx", "<h1>RX 7900 XTX Drivers and Downloads</h1><b>Revision Number</b> 26.12.1")]
    public async Task Changed_amd_pages_give_could_not_check(string file, string content)
    {
        using var network = new AmdSite { Changed = { [file] = content } };

        var result = await CheckAsync(network, "AMD Radeon RX 7900 XTX", "1002", package: "26.6.4");

        Assert.Equal(CheckFailure.UnreadableResponse, result.Failure);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(null)]
    public async Task Unreachable_amd_gives_could_not_check(HttpStatusCode? status)
    {
        using var network = new AmdSite { Fails = true, Status = status };

        var result = await CheckAsync(network, "AMD Radeon RX 7900 XTX", "1002");

        Assert.Equal(CheckFailure.SourceUnreachable, result.Failure);
        Assert.Single(network.Visited);
    }

    [Fact]
    public async Task Links_away_from_amd_inside_its_page_are_blocked()
    {
        var list = AmdSite.File("catalogue").Replace("https://www.amd.com/", "https://amd.example.net/", StringComparison.Ordinal);
        using var network = new AmdSite { Changed = { ["drivers"] = list } };

        var result = await CheckAsync(network, "AMD Radeon RX 7900 XTX", "1002");

        Assert.Equal(CheckFailure.UnofficialLink, result.Failure);
        Assert.All(network.Visited, address => Assert.StartsWith("https://www.amd.com/", address, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Each_amd_page_is_read_once()
    {
        using var network = new AmdSite();
        using var client = new OfficialSiteClient(network);
        var scan = new HardwareScan(
            Computer(Windows11, null), [Card("AMD Radeon RX 7900 XTX", "1002"), Card("AMD Radeon RX 7900 XTX", "1002", "2.0")]);

        await new DriverChecker(ManufacturerList.Default, new OfficialSources(client, new CatalogStore(client, null))).CheckAsync(scan);

        Assert.Equal(2, network.Visited.Count);
    }

    [Fact]
    public async Task Windows_on_32_bits_gets_its_own_answer()
    {
        using var network = new AmdSite();
        using var client = new OfficialSiteClient(network);
        var computer = Computer(Windows10, null) with { Architecture = "X86" };

        var results = await new DriverChecker(ManufacturerList.Default, new OfficialSources(client, new CatalogStore(client, null)))
            .CheckAsync(new HardwareScan(computer, [Card("AMD Radeon RX 7900 XTX", "1002"), Card("AMD Radeon R9 270", "1002")]));

        Assert.Equal([ResultKind.NoneAvailable, ResultKind.ManufacturerPage], results.Select(part => part.Result.Kind));
    }

    [Fact]
    public async Task Other_manufacturers_still_get_their_support_page()
    {
        using var network = new AmdSite();
        using var client = new OfficialSiteClient(network);
        var question = new DriverQuestion(
            ManufacturerList.Default.ByName("Realtek")!, SourceRole.ChipMaker,
            PartToCheck.From(new(new ComputerInfo(), [Card("Realtek", "10EC")]))[0], new ComputerInfo());

        Assert.IsType<SourceAnswer.ProductPage>(await new OfficialSources(client, new CatalogStore(client, null)).AskAsync(question, default));
    }

    private static async Task<DriverResult> CheckAsync(
        AmdSite network, string name, string vendor, string driver = "1.0", string? package = null,
        string? processor = null, string windows = Windows11)
    {
        using var client = new OfficialSiteClient(network);
        var scan = new HardwareScan(Computer(windows, processor), [Card(name, vendor, driver, package)]);
        return Assert.Single(await new DriverChecker(ManufacturerList.Default, new OfficialSources(client, new CatalogStore(client, null))).CheckAsync(scan)).Result;
    }

    private static ComputerInfo Computer(string windows, string? processor) =>
        new() { WindowsVersion = windows, Architecture = "X64", Processor = processor };

    private static Device Card(string name, string vendor, string driver = "1.0", string? package = null) =>
        new($@"PCI\VEN_{vendor}&DEV_0001\1", name, [$@"PCI\VEN_{vendor}&DEV_0001"],
            new(Version(driver), "Maker", null) { PackageVersion = package is null ? null : Version(package) })
        {
            ClassName = "Display",
        };

    private static DriverVersion Version(string text) =>
        DriverVersion.TryParse(text, out var version) ? version : throw new ArgumentException(text);

    /// <summary>AMD's site, from saved and shortened copies of its real pages.</summary>
    private sealed class AmdSite : HttpMessageHandler
    {
        public List<string> Visited { get; } = [];

        public Dictionary<string, string> Changed { get; } = [];

        public bool Fails { get; init; }

        public HttpStatusCode? Status { get; init; }

        public static string File(string name) =>
            System.IO.File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Amd", name + ".html"));

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Visited.Add(request.RequestUri!.AbsoluteUri);
            if (Fails)
            {
                return Status is { } status
                    ? Task.FromResult(new HttpResponseMessage(status))
                    : throw new HttpRequestException("No connection.");
            }

            var name = Path.GetFileNameWithoutExtension(request.RequestUri.AbsolutePath);
            var content = Changed.GetValueOrDefault(name) ?? File(name == "drivers" ? "catalogue" : name);
            return Task.FromResult(new HttpResponseMessage { Content = new StringContent(content) });
        }
    }
}
