using System.ComponentModel;
using Udu.Core;

namespace Udu.Cli.Tests;

public sealed class CommandLineTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("udu-tests").FullName;
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    private static readonly HardwareScan Sample = new(
        new ComputerInfo { Maker = "To be filled by O.E.M.", BoardMaker = "ASUSTeK", BoardModel = "PRIME B550", Processor = "AMD Ryzen 7" },
        [
            Entry(@"ACPI\AuthenticAMD\0", "AMD Ryzen 7", "Processor", "Microsoft"),
            Entry(@"ACPI\AuthenticAMD\1", "AMD Ryzen 7", "Processor", "Microsoft"),
            Entry(@"PCI\VEN_10DE\1", "NVIDIA GeForce", "Display", "NVIDIA"),
            Entry(@"HID\VID_046D&PID_C08B\1", "HID-compliant mouse", "Mouse", "Microsoft") with
            {
                ProductId = Guid.NewGuid(), ProductName = "G502 Gaming Mouse",
            },
            new(@"PCI\VEN_8086\1", "Network Controller", [@"PCI\VEN_8086&DEV_2723&CC_0280"], null) { ProblemCode = 28 },
            Entry(@"SWD\MMDEVAPI\1", "Speakers", "AudioEndpoint", "Microsoft"),
        ]);

    public void Dispose()
    {
        _output.Dispose();
        _error.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Scan_groups_parts_and_flags_a_missing_driver()
    {
        Assert.Equal(0, Run("scan"));

        var text = _output.ToString().ReplaceLineEndings("\n");
        Assert.Contains("PC:          Unknown\n", text, StringComparison.Ordinal);
        Assert.Contains("Motherboard: ASUSTeK PRIME B550\n", text, StringComparison.Ordinal);
        Assert.Contains("Processor and chipset\n  AMD Ryzen 7: 1.0, Microsoft, 2024-01-02 (x2)\n", text, StringComparison.Ordinal);
        Assert.Contains("Graphics\n  NVIDIA GeForce: 1.0, NVIDIA, 2024-01-02\n", text, StringComparison.Ordinal);
        Assert.Contains(@"Wi-Fi" + "\n" + @"  Network Controller: NO DRIVER (PCI\VEN_8086&DEV_2723&CC_0280)", text, StringComparison.Ordinal);
        Assert.Contains("Plug-in devices\n  G502 Gaming Mouse (Mouse) [046D:C08B]\n", text, StringComparison.Ordinal);
        Assert.Contains("6 entries found.\n1 software and standard Windows entries are not shown.", text, StringComparison.Ordinal);
        Assert.Contains("1 without a driver.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Speakers", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Scan_all_leaves_nothing_out()
    {
        Assert.Equal(0, Run("scan", "--all"));

        Assert.All(Sample.Devices, device => Assert.Contains(device.Name, _output.ToString(), StringComparison.Ordinal));
        Assert.DoesNotContain("not shown", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Check_shows_what_needs_attention_first_with_official_links()
    {
        Assert.Equal(0, Run("check"));

        var text = _output.ToString().ReplaceLineEndings("\n");
        Assert.Contains("No driver installed\n\n  Intel Corporation Wi-Fi 6 AX200 (Wi-Fi)\n", text, StringComparison.Ordinal);
        Assert.Contains("Look for \"PRIME B550\" on ASUS's driver page. No driver is installed now.\n", text, StringComparison.Ordinal);
        Assert.Contains("Also from Intel: https://www.intel.com/", text, StringComparison.Ordinal);
        Assert.Contains("NVIDIA GeForce (Graphics)\n", text, StringComparison.Ordinal);
        Assert.Contains("G502 Gaming Mouse (Mouse)\n    Look for \"G502 Gaming Mouse\" on Logitech's", text, StringComparison.Ordinal);
        Assert.True(
            text.IndexOf("No driver installed", StringComparison.Ordinal) < text.IndexOf("Look on the manufacturer's page", StringComparison.Ordinal));
        Assert.Contains("4 parts checked.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Check_all_also_shows_parts_that_need_nothing()
    {
        var scan = new HardwareScan(new ComputerInfo(), [Entry(@"SCSI\DISK\1", "Drive", "DiskDrive", "Microsoft")]);

        Assert.Equal(0, new CommandLine(_output, _error, () => scan, new SupportPageSource()).Run(["check"]));
        Assert.DoesNotContain("Drive (", _output.ToString(), StringComparison.Ordinal);
        Assert.Equal(0, new CommandLine(_output, _error, () => scan, new SupportPageSource()).Run(["check", "--all"]));
        Assert.Contains("Drive (Storage)", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Check_shows_a_device_that_does_not_work_even_with_windows_own_driver()
    {
        var scan = new HardwareScan(new ComputerInfo(),
            [Entry(@"USB\D\1", "Unknown USB Device", "USB", "Microsoft") with { ProblemCode = 43, ProductId = Guid.NewGuid() }]);

        Assert.Equal(0, new CommandLine(_output, _error, () => scan, new SupportPageSource()).Run(["check"]));

        var text = _output.ToString().ReplaceLineEndings("\n");
        Assert.Contains("Not working\n\n  Unknown USB Device (USB)\n", text, StringComparison.Ordinal);
        Assert.Contains("(code 43)", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_part_type_has_a_place_in_the_report()
    {
        foreach (var type in Enum.GetValues<PartType>())
        {
            Assert.False(string.IsNullOrWhiteSpace(type.Label()));
        }

        string[] classes =
        [
            "Processor", "Display", "Net", "Bluetooth", "MEDIA", "USB", "DiskDrive", "MTD", "Camera", "Biometric",
            "Mouse", "Keyboard", "HIDClass", "Monitor", "Printer", "Unheard-of",
        ];
        var scan = new HardwareScan(
            new ComputerInfo(), [.. classes.Select(name => Entry($@"PCI\{name}\1", $"<{name}>", name, "Maker"))]);
        ScanReport.Write(_output, scan, all: false);

        Assert.All(classes, name => Assert.Contains($"<{name}>", _output.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public void A_saved_scan_can_be_shown_again()
    {
        var file = Path.Combine(_folder, "scan.json");

        Assert.Equal(0, Run("scan", "--save", file));
        Assert.Equal(0, new CommandLine(_output, _error, () => throw new InvalidOperationException(), new SupportPageSource()).Run(["scan", "--from", file]));
        Assert.Empty(_error.ToString());
    }

    [Fact]
    public void Unreadable_files_give_a_clear_error()
    {
        var damaged = Path.Combine(_folder, "damaged.json");
        File.WriteAllText(damaged, "{");

        Assert.Equal(1, Run("scan", "--from", damaged));
        Assert.Equal(1, Run("scan", "--from", Path.Combine(_folder, "missing.json")));
        Assert.Equal(1, Run("scan", "--from", _folder));
        Assert.Equal(1, Run("scan", "--from", ""));
        Assert.Equal(1, Run("scan", "--save", Path.Combine(_folder, "no", "such", "folder.json")));
        Assert.Contains("not a readable scan file", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void A_failed_scan_is_reported()
    {
        var command = new CommandLine(_output, _error, () => throw new Win32Exception("No device list."), new SupportPageSource());

        Assert.Equal(1, command.Run(["scan"]));
        Assert.Contains("The scan did not finish: No device list.", _error.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("nonsense")]
    [InlineData("scan", "--nonsense")]
    [InlineData("scan", "--save")]
    [InlineData("scan", "--from")]
    [InlineData("check", "--save", "x")]
    [InlineData("check", "--from")]
    public void Wrong_usage_is_explained(params string[] args)
    {
        Assert.Equal(2, Run(args));
        Assert.Contains("udu --help", _error.ToString(), StringComparison.Ordinal);
        Assert.Empty(_output.ToString());
    }

    [Theory]
    [InlineData]
    [InlineData("--help")]
    [InlineData("-h")]
    [InlineData("--version")]
    public void Help_and_version_work(params string[] args)
    {
        Assert.Equal(0, Run(args));
        Assert.NotEmpty(_output.ToString());
    }

    [Fact]
    public void Problems_odd_dates_and_vague_names_are_shown_clearly()
    {
        var product = Guid.NewGuid();
        var scan = new HardwareScan(new ComputerInfo(),
        [
            Entry(@"PCI\A\1", "Adapter", "Net", "Maker") with { ProblemCode = 22 },
            Entry(@"PCI\B\1", "Chipset", "System", "INTEL") with
            {
                Driver = new(null, "INTEL", new DateOnly(1968, 7, 18)),
            },
            Entry(@"USB\C\1", "USB Input Device", "HIDClass", "Microsoft") with { ProductName = "ITE Device" },
            Entry(@"USB\D\1", "Unknown USB Device", "USB", "Microsoft") with { ProblemCode = 43, ProductId = product },
        ]);
        ScanReport.Write(_output, scan, all: false);

        var text = _output.ToString();
        Assert.Contains("Adapter: 1.0, Maker, 2024-01-02 (disabled)", text, StringComparison.Ordinal);
        Assert.Contains("ITE Device (USB Input Device): 1.0", text, StringComparison.Ordinal);
        Assert.Contains("Unknown USB Device: 1.0, Microsoft, 2024-01-02 (Device Manager problem 43)", text, StringComparison.Ordinal);
        Assert.DoesNotContain("1968", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Hidden_characters_in_device_names_are_not_printed()
    {
        var scan = new HardwareScan(new ComputerInfo(), [Entry(@"PCI\X\1", "Bad\u001b[2J\nname", "Display", "A\nB")]);
        ScanReport.Write(_output, scan, all: true);

        Assert.Contains("Bad[2Jname: 1.0, AB", _output.ToString(), StringComparison.Ordinal);
    }

    private int Run(params string[] args) => new CommandLine(_output, _error, () => Sample, new SupportPageSource()).Run(args);

    private static Device Entry(string instanceId, string name, string className, string provider)
    {
        Assert.True(DriverVersion.TryParse("1.0", out var version));
        return new(instanceId, name, [instanceId], new(version, provider, new DateOnly(2024, 1, 2))) { ClassName = className };
    }
}
