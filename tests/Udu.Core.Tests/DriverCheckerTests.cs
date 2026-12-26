using System.Text.Json;

namespace Udu.Core.Tests;

public class DriverCheckerTests
{
    private static readonly ComputerInfo CustomPc = new()
    {
        Maker = "To be filled by O.E.M.",
        BoardMaker = "Gigabyte Technology Co., Ltd.",
        BoardModel = "Z690 AORUS ELITE AX",
        Processor = "13th Gen Intel(R) Core(TM) i5",
        IsPortable = false,
    };

    private static readonly ComputerInfo Laptop = new()
    {
        Maker = "Dell Inc.",
        Model = "XPS 15 9520",
        BoardMaker = "Dell Inc.",
        IsPortable = true,
        Processor = "12th Gen Intel(R) Core(TM) i7",
    };

    [Theory]
    [InlineData("Net", @"PCI\VEN_10EC&DEV_8125&REV_05", "gigabyte,realtek", "dell,realtek")]
    [InlineData("Net", @"PCI\VEN_8086&DEV_7AF0&SUBSYS_00748086", "gigabyte,intel", "dell,intel")]
    [InlineData("MEDIA", @"HDAUDIO\FUNC_01&VEN_10EC&DEV_0897&SUBSYS_1458A194", "gigabyte,realtek", "dell,realtek")]
    [InlineData("Bluetooth", @"USB\VID_8087&PID_0026&REV_0002", "gigabyte,intel", "dell,intel")]
    [InlineData("Display", @"PCI\VEN_10DE&DEV_2684&SUBSYS_16F110DE", "nvidia", "nvidia,dell")]
    [InlineData("MEDIA", @"HDAUDIO\FUNC_01&VEN_10DE&DEV_00A6", "nvidia", "nvidia,dell")]
    [InlineData("MEDIA", @"PCI\VEN_1102&DEV_0012&SUBSYS_00231102", "creative", "creative")]
    [InlineData("Net", @"PCI\VEN_10EC&DEV_8125&SUBSYS_01231186", "dlink,realtek", "dlink,realtek")]
    [InlineData(null, @"ACPI\VEN_INTC&DEV_1056", "gigabyte,intel", "dell,intel")]
    [InlineData(null, @"ACPI\INTC1056", "gigabyte,intel", "dell,intel")]
    public void Asks_the_right_makers_in_the_right_order(string? className, string id, string customPc, string laptop)
    {
        var part = Part(Device(id, className, "Someone"));

        Assert.Equal(customPc, Ids(part, CustomPc));
        Assert.Equal(laptop, Ids(part, Laptop));
    }

    [Theory]
    [InlineData("G502 X PLUS", @"USB\VID_046D&PID_C547", "logitech")]
    [InlineData("HyperX Cloud II", @"USB\VID_03F0&PID_0001", "hyperx")]
    [InlineData("OfficeJet", @"USB\VID_03F0&PID_0002", "hp")]
    [InlineData("Generic Monitor (LG TV SSCR2)", @"MONITOR\GSM82D7", "lg")]
    [InlineData("Generic Monitor", @"MONITOR\BNQ8036", "benq")]
    public void Plug_in_products_go_to_their_brand(string name, string id, string expected)
    {
        var device = Device(id, "Mouse", "Microsoft") with { ProductId = Guid.NewGuid(), ProductName = name };

        Assert.Equal(expected, Ids(Part(device), CustomPc));
        Assert.Equal(expected, Ids(Part(device), Laptop));
    }

    [Fact]
    public async Task Working_parts_get_the_board_maker_first_and_the_chip_maker_too()
    {
        var checkedPart = await CheckAsync(
            new SupportPageSource(), CustomPc, Device(@"PCI\VEN_10EC&DEV_8125&SUBSYS_E0001458", "Net", "Realtek"));

        Assert.Equal(ResultKind.ManufacturerPage, checkedPart.Result.Kind);
        Assert.Equal("Gigabyte", checkedPart.Result.Manufacturer);
        Assert.Equal("Z690 AORUS ELITE AX", checkedPart.Result.LookFor);
        Assert.Equal("Realtek", Assert.Single(checkedPart.OtherPages).Manufacturer);
    }

    [Fact]
    public async Task None_available_needs_an_answer_from_every_maker()
    {
        var device = Device(@"PCI\VEN_10EC&DEV_8125&SUBSYS_E0001458", "Net", "Realtek");
        var nothing = (Manufacturer m) => (SourceAnswer)new SourceAnswer.NothingOffered(m.Name);

        var both = new FakeSource(nothing);
        Assert.Equal(ResultKind.NoneAvailable, (await CheckAsync(both, CustomPc, device)).Result.Kind);
        Assert.Equal(["gigabyte", "realtek"], both.Asked);

        foreach (var failing in both.Asked)
        {
            var source = new FakeSource(m => m.Id == failing ? throw new HttpRequestException() : nothing(m));
            var result = (await CheckAsync(source, CustomPc, device)).Result;

            Assert.Equal(ResultKind.CouldNotCheck, result.Kind);
            Assert.Equal(CheckFailure.SourceUnreachable, result.Failure);
        }
    }

    [Fact]
    public async Task Chip_makers_driver_is_used_when_the_board_maker_has_nothing()
    {
        var source = new FakeSource(m => m.Id == "gigabyte"
            ? new SourceAnswer.NothingOffered(m.Name)
            : new SourceAnswer.ProductPage(m.Name, m.PageFor(PartType.Audio)));

        var result = (await CheckAsync(source, CustomPc, Device(@"PCI\VEN_10EC&DEV_8125", "Net", "Realtek"))).Result;

        Assert.Equal(ResultKind.ManufacturerPage, result.Kind);
        Assert.Equal("Realtek", result.Manufacturer);
    }

    [Fact]
    public async Task A_failed_check_is_never_none_available_whatever_goes_wrong()
    {
        Exception[] problems =
        [
            new HttpRequestException(), new IOException(), new TaskCanceledException(), new JsonException(),
            new InvalidDataException(), new FormatException(), new System.Xml.XmlException(), new UnofficialLinkException(),
        ];
        foreach (var problem in problems)
        {
            var result = (await CheckAsync(
                new FakeSource(_ => throw problem), CustomPc, Device(@"PCI\VEN_10EC&DEV_8125", "Net", "Realtek"))).Result;

            Assert.Equal(ResultKind.CouldNotCheck, result.Kind);
            Assert.NotEqual(CheckFailure.Unknown, result.Failure);
            Assert.NotNull(result.Page);
        }
    }

    [Theory]
    [InlineData("https://example.net/driver.exe", "https://www.nvidia.com/x")]
    [InlineData("https://www.nvidia.com/x", "https://example.net/driver.exe")]
    [InlineData("https://www.amd.com/x", "https://www.nvidia.com/x")]
    public async Task Links_to_other_sites_are_never_shown(string page, string download)
    {
        var source = new FakeSource(m => new SourceAnswer.ExactDriver(m.Name, null, Link(page), Link(download)));

        var result = (await CheckAsync(source, CustomPc, Device(@"PCI\VEN_10DE&DEV_2684", "Display", "NVIDIA"))).Result;

        Assert.Equal(CheckFailure.UnofficialLink, result.Failure);
        Assert.Null(result.Download);
        Assert.Equal("www.nvidia.com", result.Page!.Uri.Host);
    }

    [Fact]
    public async Task Unknown_and_unlisted_makers_say_so()
    {
        var product = Device(@"USB\VID_05E3&PID_0610", "Mouse", "Microsoft") with { ProductId = Guid.NewGuid() };
        var unlisted = await CheckAsync(new SupportPageSource(), CustomPc, product);
        Assert.Equal(CheckFailure.UnsupportedManufacturer, unlisted.Result.Failure);
        Assert.Equal("Genesys Logic, Inc.", unlisted.Result.Manufacturer);

        var unknown = await CheckAsync(
            new SupportPageSource(), new ComputerInfo(), new Device("X\\1", "?", [], null) { ProblemCode = 28 });
        Assert.Equal(CheckFailure.UnknownManufacturer, unknown.Result.Failure);
    }

    [Theory]
    [InlineData("DiskDrive", "Microsoft", 0, true)]
    [InlineData("HIDClass", "Microsoft", 0, true)]
    [InlineData("DiskDrive", "Samsung", 0, false)]
    [InlineData("DiskDrive", "Microsoft", 28, false)]
    [InlineData("Display", "Microsoft", 0, false)]
    [InlineData("Net", "Microsoft", 0, false)]
    [InlineData("MEDIA", "Microsoft", 0, false)]
    public async Task Knows_when_windows_own_driver_is_enough(string className, string provider, int problem, bool expected)
    {
        var device = Device(@"PCI\VEN_8086&DEV_1", className, provider) with { ProblemCode = problem };

        var result = (await CheckAsync(new SupportPageSource(), CustomPc, device)).Result;

        Assert.Equal(expected, result.Kind == ResultKind.ProvidedByWindows);
    }

    [Fact]
    public async Task Virtual_machines_are_not_sent_to_a_pc_maker()
    {
        var computer = CustomPc with { Maker = "Microsoft Corporation", Model = "Virtual Machine", BoardMaker = "Microsoft Corporation" };

        var screen = await CheckAsync(new SupportPageSource(), computer, Device(@"VMBUS\{1}", "Display", "Microsoft"));
        var unused = await CheckAsync(
            new SupportPageSource(), computer, Device(@"VMBUS\{2}", null, null) with { ProblemCode = 28 });
        var chipset = await CheckAsync(new SupportPageSource(), computer, Device(@"PCI\VEN_8086&DEV_1", "System", "Intel"));

        Assert.Equal(ResultKind.ProvidedByWindows, screen.Result.Kind);
        Assert.Equal(ResultKind.ProvidedByWindows, unused.Result.Kind);
        Assert.Equal("Intel", chipset.Result.Manufacturer);
        Assert.Empty(chipset.OtherPages);
    }

    [Fact]
    public void Chipset_entries_become_one_part_and_missing_ones_stay_separate()
    {
        var scan = new HardwareScan(CustomPc,
        [
            Device(@"PCI\VEN_1002&DEV_AB30", "System", "AMD"),
            Device(@"PCI\VEN_8086&DEV_7AA3", "System", "INTEL"),
            Device(@"PCI\VEN_8086&DEV_7AA4", "System", "INTEL"),
            Device(@"PCI\VEN_8086&DEV_2723", null, null) with { Name = "Network Controller", ProblemCode = 28 },
            Device(@"ACPI\VEN_INTC&DEV_1056", null, null) with { Name = "Unknown device", ProblemCode = 28 },
            Device(@"SWD\X", "SoftwareDevice", "Microsoft"),
        ]);

        var parts = PartToCheck.From(scan);

        Assert.Equal(3, parts.Count);
        Assert.Equal("INTEL", parts[0].Device.Driver!.Provider);
        Assert.Equal(3, parts[0].Devices.Count);
        Assert.Equal("gigabyte,intel", Ids(parts[0], CustomPc));
        Assert.StartsWith("Intel Corporation Wi-Fi 6 AX200", parts[1].Name, StringComparison.Ordinal);
        Assert.Equal("Intel Serial IO GPIO controller (INTC1056)", parts[2].Name);
    }

    [Theory]
    [InlineData("26.12.1", "26.12.1", ResultKind.UpToDate)]
    [InlineData("26.12.1", "26.6.4", ResultKind.UpdateAvailable)]
    [InlineData("26.12.1", null, ResultKind.UpdateAvailable)]
    public void Manufacturers_own_numbering_is_compared_when_known(string offered, string? installed, ResultKind expected)
    {
        var device = new Device("X", "Part", [], new(Version("1.0"), "Maker", null));
        var answer = new SourceAnswer.ExactDriver(
            "AMD", Version(offered), Link("https://www.amd.com/x"), null, Installed: Version(installed ?? ""));

        var result = DriverResult.From(device, answer);

        Assert.Equal(expected, result.Kind);
        Assert.Equal(installed ?? "1.0", result.InstalledVersion!.ToString());
        Assert.Null(result.Download);
    }

    [Fact]
    public async Task Sound_output_of_a_graphics_card_gets_the_cards_result()
    {
        var asked = new List<string>();
        var source = new FakeSource(m => new SourceAnswer.ProductPage(m.Name, m.PageFor(PartType.Graphics)))
        {
            OnAsk = question => asked.Add(question.Part.Name),
        };
        var scan = new HardwareScan(CustomPc,
        [
            Device(@"HDAUDIO\FUNC_01&VEN_1002&DEV_AA01", "MEDIA", "AMD") with { Name = "AMD High Definition Audio Device" },
            Device(@"PCI\VEN_10DE&DEV_2684", "Display", "NVIDIA") with { Name = "NVIDIA GeForce RTX 4090" },
            Device(@"PCI\VEN_1002&DEV_744C", "Display", "AMD") with { Name = "AMD Radeon RX 7900 XTX" },
        ]);

        var results = await new DriverChecker(ManufacturerList.Default, source).CheckAsync(scan);

        Assert.Equal(["AMD Radeon RX 7900 XTX", "NVIDIA GeForce RTX 4090", "AMD Radeon RX 7900 XTX"], asked);
        Assert.Equal("AMD High Definition Audio Device", results[0].Part.Name);
        Assert.Same(results[0].Part.Device, results[0].Result.Device);
    }

    [Fact]
    public async Task Stopping_the_check_stops_it()
    {
        using var stop = new CancellationTokenSource();
        var source = new FakeSource(_ =>
        {
            stop.Cancel();
            throw new OperationCanceledException(stop.Token);
        });
        var checker = new DriverChecker(ManufacturerList.Default, source);
        var scan = new HardwareScan(CustomPc, [Device(@"PCI\VEN_10DE&DEV_2684", "Display", "NVIDIA")]);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => checker.CheckAsync(scan, cancellation: stop.Token));
    }

    [Fact]
    public void Each_of_the_seven_results_has_its_own_message()
    {
        var installed = new Device("X", "Part", [], new(Version("1.0"), "Maker", null));
        var missing = new Device("X", "Part", [], null) { ProblemCode = 28 };
        var page = Link("https://www.example.com/");
        var messages = new Dictionary<string, string>
        {
            [Text(installed, new SourceAnswer.ExactDriver("Dell", Version("2.0"), page, page))] =
                "Version 2.0 is available from Dell. You have version 1.0.",
            [Text(missing, new SourceAnswer.ExactDriver("Dell", null, page, page))] =
                "A driver is available from Dell. No driver is installed now.",
            [Text(installed, new SourceAnswer.ExactDriver("Dell", Version("1.0"), page, page))] =
                "You have the latest version that Dell lists.",
            [Text(installed, new SourceAnswer.ProductPage("Dell", page))] =
                "Dell lists the drivers for this product on its page. You have version 1.0.",
            [Text(missing, new SourceAnswer.ProductPage("Dell", page, LookFor: "XPS"))] =
                "Look for \"XPS\" on Dell's driver page. No driver is installed now.",
            [Text(installed, new SourceAnswer.ProductPage("AMD", page, IsFinal: true))] =
                "AMD no longer updates this product. This is its last driver. You have version 1.0.",
            [Text(installed, new SourceAnswer.NothingOffered("Dell"))] =
                "Dell does not offer a driver for this device on your version of Windows. Your current driver stays as it is.",
            [Text(missing, new SourceAnswer.NothingOffered("Dell"))] =
                "Dell does not offer a driver for this device on your version of Windows. No driver is installed now.",
            [Text(installed, new SourceAnswer.BuiltIntoWindows())] =
                "Uses a driver built into Windows. Nothing to download.",
        };

        Assert.All(messages, pair => Assert.Equal(pair.Value, pair.Key));
        foreach (var reason in Enum.GetValues<CheckFailure>())
        {
            var text = Text(installed, new SourceAnswer.CheckFailed(reason, "Dell", page));
            Assert.StartsWith("Could not check", text, StringComparison.Ordinal);
            Assert.DoesNotContain("does not offer", text, StringComparison.Ordinal);
        }

        static string Text(Device device, SourceAnswer answer) => ResultText.For(DriverResult.From(device, answer));
    }

    /// <summary>Cases that a check on a real PC showed.</summary>
    [Fact]
    public async Task Network_scanner_belongs_to_its_brand_and_not_to_the_motherboard()
    {
        var scanner = new Device(@"SWD\DAFWSDPROVIDER\1", "HP ENVY 4520 series (NET)", [], new(Version("40.11"), "HP", null)) { ClassName = "Image" };

        var part = await CheckAsync(new SupportPageSource(), CustomPc, scanner);

        Assert.Equal("Look for \"HP ENVY 4520 series\" on HP's driver page. You have version 40.11.", ResultText.For(part.Result));
        Assert.Empty(part.OtherPages);
        Assert.NotNull(part.Part.Product);
    }

    [Fact]
    public async Task One_waiting_chipset_entry_does_not_make_the_processor_look_broken()
    {
        var scan = new HardwareScan(CustomPc,
        [
            Device(@"PCI\VEN_8086&DEV_7AA3", "System", "INTEL"),
            Device(@"ACPI\INTC1099", "System", "Microsoft") with { Name = "Resource Hub proxy device", ProblemCode = 51 },
        ]);

        var results = await new DriverChecker(ManufacturerList.Default, new SupportPageSource()).CheckAsync(scan);

        Assert.Equal(["13th Gen Intel(R) Core(TM) i5 and chipset", "Resource Hub proxy device"], results.Select(part => part.Part.Name));
        Assert.Equal([false, true], results.Select(part => part.Part.HasProblem));
        Assert.Contains("waiting for another device (code 51)", ResultText.For(results[1].Result), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Alienware_usb_devices_go_to_dell()
    {
        var device = Device(@"USB\VID_187C&PID_100E", "HIDClass", "Microsoft") with { Name = "HID Device", ProductId = Guid.NewGuid() };

        var part = await CheckAsync(new SupportPageSource(), CustomPc, device);
        var result = part.Result;

        Assert.StartsWith("HID Device from Alienware", part.Part.Name, StringComparison.Ordinal);
        Assert.Equal("Dell", result.Manufacturer);
        Assert.Equal(
            "Find the model name on its label, then look for it on Dell's driver page. It uses a driver built into Windows now.",
            ResultText.For(result));
    }

    [Fact]
    public async Task Installed_version_is_that_of_the_products_main_driver()
    {
        var screen = Product(
            Device(@"SWC\AWCC", "SoftwareComponent", "Alienware") with { Driver = new(Version("2.9.2.0"), "Alienware", null) },
            Device(@"MONITOR\DELA1E4", "Monitor", "Dell") with { Name = "Generic Monitor (AW3423DWF)", Driver = new(Version("1.0.0.0"), "Dell", null) });
        var printer = Product(
            Device(@"USBPRINT\CANONMX490_FAX", "Printer", "Canon") with { Name = "Canon MX490 series FAX", Driver = new(Version("10.40.2.10"), "Canon", null) },
            Device(@"USBPRINT\CANONMX490", "Printer", "Canon") with { Name = "Canon MX490 series Printer", Driver = new(Version("2.85.2.30"), "Canon", null) });

        foreach (var (devices, version) in new[] { (screen, "1.0.0.0"), (printer, "2.85.2.30") })
        {
            var results = await new DriverChecker(ManufacturerList.Default, new SupportPageSource()).CheckAsync(new(CustomPc, devices));
            Assert.Equal(version, Assert.Single(results).Result.InstalledVersion!.ToString());
        }

        static Device[] Product(params Device[] devices)
        {
            var id = Guid.NewGuid();
            return [.. devices.Select(device => device with { ProductId = id })];
        }
    }

    [Theory]
    [InlineData("Generic Monitor (AW3423DWF)", @"MONITOR\DELA1E4", "AW3423DWF", "AW3423DWF")]
    [InlineData("Generic PnP Monitor (U2720Q)", @"MONITOR\DEL4170", "U2720Q", "U2720Q")]
    [InlineData("Generic Monitor (BenQ LCD)", @"MONITOR\BNQ8036", "BenQ LCD", null)]
    [InlineData("Generic Monitor (LG TV SSCR2)", @"MONITOR\GSM82D7", "LG TV SSCR2", null)]
    [InlineData("Generic PnP Monitor", @"MONITOR\BNQ8036", "Generic PnP Monitor", null)]
    public async Task Screens_are_named_by_their_model_only_when_windows_knows_it(string name, string id, string shown, string? lookFor)
    {
        var part = await CheckAsync(
            new SupportPageSource(), CustomPc, Device(id, "Monitor", "Microsoft") with { Name = name, ProductId = Guid.NewGuid() });

        Assert.Equal(shown, part.Part.Name);
        Assert.Equal(lookFor ?? SourceAnswer.ModelOnLabel, part.Result.LookFor);
    }

    [Fact]
    public async Task A_device_that_does_not_work_is_never_reported_as_fine()
    {
        var broken = Device(@"USB\VID_0000&PID_0003", "USB", "Microsoft") with { ProductId = Guid.NewGuid(), ProblemCode = 43, UsbPort = new(8, 1) };

        var part = await CheckAsync(new SupportPageSource(), CustomPc, broken);

        Assert.True(part.Part.HasProblem);
        Assert.False(part.Part.IsMissingDriver);
        Assert.Contains("not working (code 43)", ResultText.For(part.Result), StringComparison.Ordinal);
        Assert.DoesNotContain("Nothing to download", ResultText.For(part.Result), StringComparison.Ordinal);

        Assert.Contains("port 8 of USB hub 1", ResultText.For(part.Result), StringComparison.Ordinal);

        var disabled = await CheckAsync(new SupportPageSource(), CustomPc, broken with { ProblemCode = Udu.Core.Device.Disabled });
        Assert.False(disabled.Part.HasProblem);
    }

    [Theory]
    [InlineData(@"ACPI\VEN_INTC&DEV_1078", "Intel HID Event Filter (INTC1078)")]
    [InlineData(@"ACPI\INTC1056", "Intel Serial IO GPIO controller (INTC1056)")]
    [InlineData(@"ACPI\INTC10FF", "Intel device (INTC10FF)")]
    [InlineData(@"ACPI\ZZZZ0001", @"Unknown device (ACPI\ZZZZ0001)")]
    public void Parts_without_a_driver_get_a_name_that_helps(string id, string expected) =>
        Assert.Equal(expected, Part(Device(id, null, null) with { Name = "Unknown device", ProblemCode = 28 }).Name);

    private static string Ids(PartToCheck part, ComputerInfo computer) =>
        string.Join(',', new DriverChecker(ManufacturerList.Default, new SupportPageSource())
            .MakersFor(part, computer).Select(entry => entry.Maker.Known?.Id ?? "-"));

    private static async Task<CheckedPart> CheckAsync(IDriverSource source, ComputerInfo computer, Device device) =>
        Assert.Single(await new DriverChecker(ManufacturerList.Default, source).CheckAsync(new(computer, [device])));

    private static PartToCheck Part(Device device) => Assert.Single(PartToCheck.From(new(new ComputerInfo(), [device])));

    private static Device Device(string id, string? className, string? provider) =>
        new($@"{id}\1", "Part", [id], provider is null ? null : new(Version("1.0"), provider, null)) { ClassName = className };

    private static DriverVersion? Version(string text) => DriverVersion.TryParse(text, out var version) ? version : null;

    private static HttpsLink Link(string text) =>
        HttpsLink.TryCreate(text, out var link) ? link : throw new ArgumentException(text);

    private sealed class FakeSource(Func<Manufacturer, SourceAnswer> answer) : IDriverSource
    {
        public List<string> Asked { get; } = [];

        public Action<DriverQuestion>? OnAsk { get; init; }

        public Task<SourceAnswer> AskAsync(DriverQuestion question, CancellationToken cancellation)
        {
            Asked.Add(question.Manufacturer.Id);
            OnAsk?.Invoke(question);
            return Task.FromResult(answer(question.Manufacturer));
        }
    }
}
