using System.Buffers.Binary;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Udu.Core;

namespace Udu.Providers.Tests;

/// <summary>Uses real catalogs from Dell and Lenovo, shortened to a few drivers.</summary>
public sealed class PcMakerTests : IDisposable
{
    private const string Windows11 = "10.0.26100.0";
    private const string Windows10 = "10.0.19045.0";
    private const string Graphics = @"PCI\VEN_8086&DEV_9A49&SUBSYS_0A3F1028&REV_01";
    private const string DellIndex = "/catalog/CatalogIndexPC.cab";
    private const string DellModel = "/FOLDER15376027M/1/Latitude_0A3F.cab";
    private const string LenovoList = "/catalog/21CB_Win11.xml";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "udu-" + Guid.NewGuid().ToString("N"));
    private readonly Site _site = new();

    public void Dispose()
    {
        _site.Dispose();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Theory]
    [InlineData(Graphics, "Display", Windows11, "32.0.101.7000", ResultKind.UpdateAvailable, "32.0.101.7092")]
    [InlineData(Graphics, "Display", Windows10, "32.0.101.7000", ResultKind.UpdateAvailable, "32.0.101.7080")]
    [InlineData(Graphics, "Display", Windows11, "32.0.101.7092", ResultKind.UpToDate, "32.0.101.7092")]
    [InlineData(Graphics, "Display", Windows11, "33.0", ResultKind.UpToDate, "32.0.101.7092")]
    [InlineData(@"USB\VID_8087&PID_0026&REV_0002", "Bluetooth", Windows11, "22.0", ResultKind.UpdateAvailable, null)]
    [InlineData(@"ACPI\INT3400", "System", Windows10, "8.0", ResultKind.UpdateAvailable, "8.7.10401.16510")]
    public async Task Dell_drivers_match_the_part_and_windows_version(
        string id, string className, string windows, string installed, ResultKind kind, string? offered)
    {
        var part = await CheckAsync(Dell(windows), Working(id, className, installed));

        var result = part.Result;
        Assert.Equal(kind, result.Kind);
        Assert.Equal("Dell", result.Manufacturer);
        Assert.Equal(installed, result.InstalledVersion!.ToString());
        Assert.Equal("downloads.dell.com", result.Download!.Uri.Host);
        Assert.Equal(result.Download, result.Installer!.Link);
        Assert.True(result.Installer.Size > 1_000_000);
        Assert.StartsWith("https://www.dell.com/support/home/en-us/drivers/driversdetails?driverid=", result.Page!.ToString(), StringComparison.Ordinal);
        Assert.NotEmpty(result.DriverName!);
        if (offered is not null)
        {
            Assert.Equal(offered, result.OfferedVersion!.ToString());
        }

        Assert.Contains(part.OtherPages, page => page.Manufacturer == "Intel");
    }

    [Theory]
    [InlineData(@"ACPI\INTC1055", "System", "30.100.2148.0", ResultKind.UpdateAvailable, "30.100.2148.1", "Intel Serial IO Driver")]
    [InlineData(@"ACPI\INTC1055", "System", "30.100.2148.1", ResultKind.UpToDate, "30.100.2148.1", "Intel Serial IO Driver")]
    [InlineData(@"HDAUDIO\FUNC_01&VEN_10EC&DEV_0287&SUBSYS_17AA22E7&REV_1000", "MEDIA", "6.0.1.1", ResultKind.UpdateAvailable, "6.0.9764.1", "Realtek Audio Driver")]
    [InlineData(@"PCI\VEN_8086&DEV_51F0&SUBSYS_00908086&REV_01", "Net", "22.0", ResultKind.UpdateAvailable, "24.80.0.2", "Intel AX211 Wireless LAN Driver")]
    public async Task Lenovo_drivers_match_the_part(
        string id, string className, string installed, ResultKind kind, string offered, string name)
    {
        var result = (await CheckAsync(Lenovo(), Working(id, className, installed))).Result;

        Assert.Equal(kind, result.Kind);
        Assert.Equal(offered, result.OfferedVersion!.ToString());
        Assert.Equal(name, result.DriverName);
        Assert.Equal("Lenovo", result.Manufacturer);
        Assert.Equal("download.lenovo.com", result.Download!.Uri.Host);
        Assert.EndsWith(".exe", result.Download.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Missing_drivers_are_found_and_named()
    {
        Assert.Equal(
            "Version 8.7.10401.16510 of \"Intel Dynamic Tuning Driver\" is available from Dell. No driver is installed now.",
            ResultText.For((await CheckAsync(Dell(Windows10), Missing(@"ACPI\INT3400"))).Result));

        var lenovo = await CheckAsync(Lenovo(), Missing(@"ACPI\INTC1055"));
        Assert.Equal(ResultKind.UpdateAvailable, lenovo.Result.Kind);
    }

    [Fact]
    public async Task Windows_own_driver_is_not_compared_with_the_makers()
    {
        var device = Working(@"HDAUDIO\FUNC_01&VEN_10EC&DEV_0287&SUBSYS_17AA22E7", "MEDIA", "10.0.26100.1") with
        {
            Driver = new(Version("10.0.26100.1"), "Microsoft", null),
        };

        var result = (await CheckAsync(Lenovo(), device)).Result;

        Assert.Equal(ResultKind.ManufacturerPage, result.Kind);
        Assert.Null(result.OfferedVersion);
        Assert.NotNull(result.Download);
        Assert.Contains("built into Windows", ResultText.For(result), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_part_of_a_chipset_that_is_out_of_date_decides()
    {
        var current = Working(@"PCI\VEN_8086&DEV_51E8", "System", "30.100.2148.1");
        var old = Working(@"ACPI\INTC1055", "System", "30.1");
        using var client = new OfficialSiteClient(_site);
        var scan = new HardwareScan(Lenovo(), [current, Working(@"PCI\VEN_8086&DEV_0001", "System", "1.0"), old]);

        var part = Assert.Single(await Checker(client).CheckAsync(scan));

        Assert.Equal(ResultKind.UpdateAvailable, part.Result.Kind);
        Assert.Equal("30.1", part.Result.InstalledVersion!.ToString());
    }

    [Fact]
    public async Task A_part_that_is_not_in_the_catalog_is_offered_nothing_by_the_pc_maker()
    {
        Assert.IsType<SourceAnswer.NothingOffered>(await AskAsync("dell", Dell(), Working(@"PCI\VEN_14E4&DEV_1111", "Net", "1.0")));
        Assert.IsType<SourceAnswer.NothingOffered>(await AskAsync("lenovo", Lenovo(), Working(@"PCI\VEN_14E4&DEV_1111", "Net", "1.0")));

        // The catalogs write these IDs in another way, so not finding one proves nothing.
        const string SoundWire = @"SOUNDWIRE\MAN_025D&PART_9999";
        Assert.IsType<SourceAnswer.ProductPage>(await AskAsync("dell", Dell(), Working(SoundWire, "MEDIA", "1.0")));
        Assert.IsType<SourceAnswer.ProductPage>(await AskAsync("lenovo", Lenovo(), Working(SoundWire, "MEDIA", "1.0")));
    }

    [Fact]
    public async Task Models_that_are_not_listed_get_the_official_page()
    {
        foreach (var computer in new[]
        {
            Dell() with { ModelCode = "FFFF" },
            Dell() with { ModelCode = null },
            Dell() with { ModelCode = "../x" },
            Dell("6.1.7601.0"),
            Dell() with { Architecture = "Mips" },
        })
        {
            var answer = Assert.IsType<SourceAnswer.ProductPage>(await AskAsync("dell", computer, Working(Graphics, "Display", "1.0")));
            Assert.Equal("Latitude 9520", answer.LookFor);
        }

        _site.Changed["/catalog/20HR_Win11.xml"] = null;
        _site.Changed["/catalog/20HR_Win10.xml"] = null;
        foreach (var model in new[] { "20HRCTO1WW", "ThinkCentre", "", "../../etc" })
        {
            Assert.IsType<SourceAnswer.ProductPage>(
                await AskAsync("lenovo", Lenovo() with { Model = model }, Working(Graphics, "Display", "1.0")));
        }
    }

    [Fact]
    public async Task Older_lenovo_model_without_windows_11_drivers_is_offered_nothing_for_windows_11()
    {
        _site.Changed["/catalog/2447_Win11.xml"] = null;
        _site.Changed["/catalog/2447_Win10.xml"] = Site.File("Lenovo/21CB_Win11.xml");

        // This is how Lenovo answers for an even older model.
        _site.Changed["/catalog/7661_Win11.xml"] = "<?xml version=\"1.0\" encoding=\"utf-8\"?><packages count=\"0\" />"u8.ToArray();

        foreach (var model in new[] { "2447CTO", "7661CTO" })
        {
            Assert.IsType<SourceAnswer.NothingOffered>(
                await AskAsync("lenovo", Lenovo() with { Model = model }, Working(@"ACPI\INTC1055", "System", "1.0")));
        }
    }

    [Fact]
    public async Task Bios_updates_are_never_read_or_offered()
    {
        await CheckAsync(Lenovo(), Working(@"ACPI\INTC1055", "System", "1.0"));

        Assert.DoesNotContain(_site.Visited, path => path.Contains("n3auj37w", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(DellIndex, null, CheckFailure.SourceUnreachable)]
    [InlineData(DellIndex, "not a cabinet", CheckFailure.UnreadableResponse)]
    [InlineData(DellIndex, "", CheckFailure.UnreadableResponse)]
    [InlineData(DellModel, null, CheckFailure.SourceUnreachable)]
    [InlineData(DellModel, "changed on the way", CheckFailure.UnreadableResponse)]
    public async Task Dell_problems_give_could_not_check(string path, string? content, CheckFailure expected)
    {
        _site.Changed[path] = content is null ? null : Encoding.UTF8.GetBytes(content);
        var checkedPart = await FailedAnswerAsync("dell", Dell());

        Assert.Equal(expected, checkedPart.Failure);
        Assert.NotNull(checkedPart.Page);
    }

    [Theory]
    [InlineData(LenovoList, "", CheckFailure.UnreadableResponse)]
    [InlineData(LenovoList, "<html><p>We moved</html>", CheckFailure.UnreadableResponse)]
    [InlineData(LenovoList, "<!DOCTYPE x [<!ENTITY a \"b\">]><packages>&a;</packages>", CheckFailure.UnreadableResponse)]
    [InlineData("/pccbbs/mobiles/n3ali04w_2_.xml", null, CheckFailure.SourceUnreachable)]
    [InlineData("/pccbbs/mobiles/n3ali04w_2_.xml", "<Package/>", CheckFailure.UnreadableResponse)]
    public async Task Lenovo_problems_give_could_not_check(string path, string? content, CheckFailure expected)
    {
        _site.Changed[path] = content is null ? null : Encoding.UTF8.GetBytes(content);

        Assert.Equal(expected, (await FailedAnswerAsync("lenovo", Lenovo())).Failure);
    }

    [Fact]
    public async Task Links_away_from_the_maker_inside_a_catalog_are_blocked()
    {
        _site.Changed[LenovoList] = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(Site.File("Lenovo/21CB_Win11.xml"))
            .Replace("https://download.lenovo.com/pccbbs", "https://lenovo.example.net/pccbbs", StringComparison.Ordinal));

        Assert.Equal(CheckFailure.UnofficialLink, (await FailedAnswerAsync("lenovo", Lenovo())).Failure);
        Assert.Equal([LenovoList], _site.Visited);
    }

    [Fact]
    public async Task Hp_and_other_pc_makers_get_a_page_without_any_connection()
    {
        var computer = new ComputerInfo { Maker = "HP", Model = "HP EliteBook 840 G8", WindowsVersion = Windows11, Architecture = "X64" };

        var part = await CheckAsync(computer, Missing(@"PCI\VEN_10EC&DEV_8168"));

        Assert.Equal("Look for \"HP EliteBook 840 G8\" on HP's driver page. No driver is installed now.", ResultText.For(part.Result));
        Assert.Equal("support.hp.com", part.Result.Page!.Uri.Host);
        Assert.Empty(_site.Visited);
    }

    [Fact]
    public async Task Catalogs_are_kept_and_refreshed_only_when_out_of_date()
    {
        await CheckAsync(Dell(), Working(Graphics, "Display", "1.0"), _folder);
        Assert.Equal([DellIndex, DellModel], _site.Visited);

        // A new run uses the copies.
        await CheckAsync(Dell(), Working(Graphics, "Display", "1.0"), _folder);
        Assert.Equal(2, _site.Visited.Count);

        // Two days later only the index is out of date.
        Age(TimeSpan.FromDays(2));
        await CheckAsync(Dell(), Working(Graphics, "Display", "1.0"), _folder);
        Assert.Equal([DellIndex, DellModel, DellIndex], _site.Visited);

        // A date in the future, from a wrong clock, does not keep a copy for ever.
        Age(TimeSpan.FromDays(-400));
        await CheckAsync(Dell(), Working(Graphics, "Display", "1.0"), _folder);
        Assert.Equal(5, _site.Visited.Count);
    }

    [Fact]
    public async Task Damaged_or_changed_copies_are_downloaded_again()
    {
        await CheckAsync(Dell(), Working(Graphics, "Display", "1.0"), _folder);
        foreach (var file in Directory.GetFiles(_folder))
        {
            await File.WriteAllTextAsync(file, "damaged");
        }

        var result = (await CheckAsync(Dell(), Working(Graphics, "Display", "1.0"), _folder)).Result;

        Assert.Equal(ResultKind.UpdateAvailable, result.Kind);
        Assert.Equal(4, _site.Visited.Count);
    }

    [Fact]
    public async Task Old_copies_are_removed_and_a_folder_that_cannot_be_used_is_no_problem()
    {
        Directory.CreateDirectory(_folder);
        var old = Path.Combine(_folder, "OLD.catalog");
        await File.WriteAllTextAsync(old, "x");
        File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddDays(-90));

        await CheckAsync(Dell(), Working(Graphics, "Display", "1.0"), _folder);
        Assert.False(File.Exists(old));
        Assert.Equal(2, Directory.GetFiles(_folder).Length);

        // A file is in the way of the folder.
        var result = await CheckAsync(
            Dell(), Working(Graphics, "Display", "1.0"), Path.Combine(Directory.GetFiles(_folder)[0], "inside"));
        Assert.Equal(ResultKind.UpdateAvailable, result.Result.Kind);
    }

    [Fact]
    public async Task Each_catalog_is_read_once_per_run()
    {
        using var client = new OfficialSiteClient(_site);
        var devices = new[] { @"ACPI\INTC1055", @"PCI\VEN_8086&DEV_51F0&SUBSYS_00908086", @"PCI\VEN_14E4&DEV_1111" };

        await Checker(client).CheckAsync(new HardwareScan(Lenovo(), [.. devices.Select(id => Missing(id))]));

        Assert.Equal(5, _site.Visited.Count);
        Assert.Equal(5, _site.Visited.Distinct().Count());
    }

    [Fact]
    public void Compressed_cabinets_are_read_in_full()
    {
        // Over 32 KB, so that later blocks refer back to earlier ones.
        var text = Site.File("Dell/index.xml");
        Assert.True(text.Length > 40000);
        Assert.Equal(text, Cabinet.ReadXml(Site.File("Dell/index.cab")));
    }

    [Fact]
    public void Damaged_cabinets_are_reported_and_never_crash()
    {
        var good = Site.File("Dell/index.cab");
        var random = new Random(5);
        for (var i = 0; i < 3000; i++)
        {
            var damaged = i % 3 == 0 ? good[..random.Next(good.Length)] : (byte[])good.Clone();
            for (var change = 0; change < 3 && damaged.Length > 0 && i % 3 != 0; change++)
            {
                damaged[random.Next(i % 3 == 1 ? 100 : damaged.Length)] = (byte)random.Next(256);
            }

            try
            {
                Cabinet.ReadXml(damaged);
            }
            catch (InvalidDataException)
            {
                // The expected answer to a damaged file.
            }
        }

        Assert.Throws<InvalidDataException>(() => Cabinet.ReadXml([]));
    }

    private Task<CheckedPart> CheckAsync(ComputerInfo computer, Device device) => CheckAsync(computer, device, null);

    private async Task<CheckedPart> CheckAsync(ComputerInfo computer, Device device, string? folder)
    {
        using var client = new OfficialSiteClient(_site);
        return Assert.Single(await Checker(client, folder).CheckAsync(new HardwareScan(computer, [device])));
    }

    private async Task<SourceAnswer> AskAsync(string maker, ComputerInfo computer, Device device)
    {
        using var client = new OfficialSiteClient(_site);
        return await new OfficialSources(client, new CatalogStore(client, null)).AskAsync(
            new DriverQuestion(
                ManufacturerList.Default.All.Single(m => m.Id == maker), SourceRole.ComputerMaker,
                PartToCheck.From(new HardwareScan(computer, [device]))[0], computer),
            default);
    }

    // The chip has an unknown maker, so only the PC maker's answer counts.
    private async Task<DriverResult> FailedAnswerAsync(string maker, ComputerInfo computer)
    {
        var result = (await CheckAsync(computer, Missing(@"ACPI\ZZZZ0001"))).Result;
        Assert.Equal(ResultKind.CouldNotCheck, result.Kind);
        Assert.Equal(maker, result.Manufacturer, ignoreCase: true);
        return result;
    }

    private void Age(TimeSpan age)
    {
        foreach (var file in Directory.GetFiles(_folder))
        {
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow - age);
        }
    }

    private static DriverChecker Checker(OfficialSiteClient client, string? folder = null) =>
        new(ManufacturerList.Default, new OfficialSources(client, new CatalogStore(client, folder)));

    private static ComputerInfo Dell(string windows = Windows11) => new()
    {
        Maker = "Dell Inc.",
        Model = "Latitude 9520",
        ModelCode = "0A3F",
        WindowsVersion = windows,
        Architecture = "X64",
    };

    private static ComputerInfo Lenovo() => new()
    {
        Maker = "LENOVO",
        Model = "21CBCTO1WW",
        WindowsVersion = Windows11,
        Architecture = "X64",
    };

    private static Device Working(string id, string className, string version) =>
        new($@"{id}\1", "Part", [id], new(Version(version), "Maker", null)) { ClassName = className, Medium = NetworkMedium.WiFi };

    private static Device Missing(string id) => new($@"{id}\1", "Unknown device", [id], null) { ProblemCode = Device.DriverNotInstalled };

    private static DriverVersion Version(string text) =>
        DriverVersion.TryParse(text, out var version) ? version : throw new ArgumentException(text);

    /// <summary>Makes an uncompressed cabinet, with the reserved space that Dell's have.</summary>
    private static byte[] Cab(byte[] content)
    {
        const int DataStart = 36 + 4 + 20 + 8 + 16 + 6;
        var blocks = content.Chunk(32768).ToList();
        var cabinet = new List<byte>();
        cabinet.AddRange("MSCF"u8);
        Add32(0, DataStart + content.Length + (8 * blocks.Count), 0, DataStart - 22, 0);
        Add16(0x0103, 1, 1, 4, 0, 0, 20, 0);
        cabinet.AddRange(new byte[20]);
        Add32(DataStart);
        Add16(blocks.Count, 0);
        Add32(content.Length, 0);
        Add16(0, 0, 0, 0);
        cabinet.AddRange("a.xml\0"u8);
        foreach (var block in blocks)
        {
            Add32(0);
            Add16(block.Length, block.Length);
            cabinet.AddRange(block);
        }

        return [.. cabinet];

        void Add16(params int[] values) => Add(2, values);

        void Add32(params int[] values) => Add(4, values);

        void Add(int size, int[] values)
        {
            foreach (var value in values)
            {
                var bytes = new byte[4];
                BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
                cabinet.AddRange(bytes[..size]);
            }
        }
    }

    /// <summary>The sites of Dell and Lenovo. A null in <see cref="Changed"/> means that the file does not exist.</summary>
    private sealed class Site : HttpMessageHandler
    {
        public List<string> Visited { get; } = [];

        public Dictionary<string, byte[]?> Changed { get; } = [];

        public static byte[] File(string name) => System.IO.File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, name));

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            lock (Visited)
            {
                Visited.Add(path);
            }

            var content = Changed.TryGetValue(path, out var changed) ? changed : Original(path);
            return Task.FromResult(content is null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage { Content = new ByteArrayContent(content) });
        }

        private static byte[] Original(string path)
        {
            var model = Cab(File("Dell/model.xml"));
            return path switch
            {
                DellModel => model,

                // The sample is shorter than the real file, so its checksum differs from the one in Dell's index.
                DellIndex => Cab(Encoding.UTF8.GetBytes(System.Text.RegularExpressions.Regex.Replace(
                    Encoding.UTF8.GetString(File("Dell/index.xml")),
                    "(Latitude_0A3F\\.cab.*?SHA256\">)[^<]*",
                    "${1}" + Convert.ToHexString(SHA256.HashData(model)),
                    System.Text.RegularExpressions.RegexOptions.Singleline))),
                _ => File("Lenovo/" + Path.GetFileName(path)),
            };
        }
    }
}
