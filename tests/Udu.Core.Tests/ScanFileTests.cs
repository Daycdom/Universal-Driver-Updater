namespace Udu.Core.Tests;

public class ScanFileTests
{
    private const string Serial = "SECRETSERIAL123";
    private const string Address = "A1B2C3D4E5F6";

    private static readonly HardwareScan Sample = new(
        new ComputerInfo { Maker = "Dell Inc.", Model = "XPS 15 9520", WindowsVersion = "10.0.26100.0" },
        [
            new($@"USB\VID_046D&PID_C08B\{Serial}", "Dominic's mouse", [@"USB\VID_046D&PID_C08B"],
                new(Parse("1.2.3.4"), "Logitech", new DateOnly(2024, 2, 29)))
            {
                Description = "USB Composite Device",
                ProductName = "G502",
                ClassName = "USB",
                CompatibleIds = [@"USB\COMPOSITE"],
                ProductId = Guid.NewGuid(),
            },
            new($@"BTHENUM\DEV_{Address}\7&1&0&BLUETOOTHDEVICE_{Address}", "Dominic's headphones",
                [$@"BTHENUM\Dev_{Address}", @"BTHENUM\{0000110b-0000-1000-8000-00805f9b34fb}_VID&0002054C_PID&0CD3"], null)
            {
                Description = "Dominic's headphones",
                ProductName = "Dominic's headphones",
                ClassName = "Bluetooth",
                ProductId = Guid.NewGuid(),
            },
            new($@"SWD\PRINTENUM\DOMINIC-OFFICE", "Dominic's printer", [], null) { ClassName = "PrintQueue" },
            new($@"USB\VID_05AC&PID_12A8\{Serial}", "Dominic's iPhone", [], null)
            {
                Description = "Dominic's iPhone",
                ClassName = "WPD",
            },
            new(@"PCI\VEN_8086&DEV_2723\3&1&0&A0", "Wi-Fi", [@"PCI\VEN_8086&DEV_2723"], new(null, null, null))
            {
                Description = "Intel Wi-Fi 6 AX200",
                ClassName = "Net",
                Medium = NetworkMedium.WiFi,
                ProblemCode = 10,
            },
            new(@"BTH\MS_BTHBRB\8&1", "Microsoft Bluetooth Enumerator", [@"BTH\MS_BTHBRB"], new(null, "Microsoft", null))
            {
                ClassName = "Bluetooth",
            },
            new(@"HID\FAKE\1", "Virtual mouse", [], null) { ClassName = "Mouse", IsVirtual = true },
            new("", "No class", [], null),
        ]);

    [Fact]
    public void Serials_addresses_and_personal_names_are_left_out()
    {
        var text = ScanFile.Write(Sample);

        Assert.DoesNotContain(Serial, text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Address, text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Dominic", text, StringComparison.OrdinalIgnoreCase);
        foreach (var id in Sample.Devices.Select(d => d.ProductId).OfType<Guid>())
        {
            Assert.DoesNotContain(id.ToString(), text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Everything_needed_for_a_driver_search_survives()
    {
        var scan = ScanFile.Read(ScanFile.Write(Sample));

        Assert.Equal(Sample.Computer, scan.Computer);
        Assert.Equal(Sample.Devices.Count, scan.Devices.Count);
        Assert.Equal(Sample.Devices.Select(d => d.Driver), scan.Devices.Select(d => d.Driver));
        Assert.Equal(Sample.Devices.Select(PartClassifier.Classify), scan.Devices.Select(PartClassifier.Classify));
        Assert.Equal(Sample.Devices.Select(d => d.ProblemCode), scan.Devices.Select(d => d.ProblemCode));
        Assert.Equal([@"USB\VID_046D&PID_C08B"], scan.Devices[0].HardwareIds);
        Assert.Contains(scan.Devices[1].HardwareIds, id => id.EndsWith("00805f9b34fb}_VID&0002054C_PID&0CD3", StringComparison.Ordinal));
        Assert.Equal(2, PlugInProduct.Find(scan.Devices).Count);
        Assert.Equal("054C", PlugInProduct.Find(scan.Devices).Single(p => p.ProductCode == "0CD3").VendorCode);
    }

    [Fact]
    public void Instance_ids_stay_unique()
    {
        var ids = ScanFile.Read(ScanFile.Write(Sample)).Devices.Select(d => d.InstanceId).ToList();

        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void Saving_twice_changes_nothing_more()
    {
        var once = ScanFile.Write(Sample);

        Assert.Equal(once, ScanFile.Write(ScanFile.Read(once)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("not json")]
    [InlineData("""{"Format":1}""")]
    [InlineData("""{"Format":1,"Computer":null,"Devices":[]}""")]
    [InlineData("""{"Format":1,"Computer":{},"Devices":null}""")]
    [InlineData("""{"Format":1,"Computer":{},"Devices":[null]}""")]
    [InlineData("""{"Format":1,"Computer":{},"Devices":[{"InstanceId":"a"}]}""")]
    [InlineData("""{"Format":1,"Computer":{},"Devices":[{"InstanceId":"a","Name":"b","HardwareIds":[null],"Driver":null}]}""")]
    [InlineData("""{"Format":1,"Computer":{},"Devices":[{"InstanceId":"a","Name":"b","HardwareIds":[],"Driver":{"Version":"x","Provider":null,"Date":null}}]}""")]
    [InlineData("""{"Format":2,"Computer":{},"Devices":[]}""")]
    public void Damaged_files_are_refused(string text) =>
        Assert.Throws<InvalidDataException>(() => ScanFile.Read(text));

    [Fact]
    public void Every_shortened_copy_is_refused()
    {
        var text = ScanFile.Write(Sample).TrimEnd();
        for (var length = 0; length < text.Length; length += 7)
        {
            Assert.Throws<InvalidDataException>(() => ScanFile.Read(text[..length]));
        }
    }

    private static DriverVersion? Parse(string text) => DriverVersion.TryParse(text, out var version) ? version : null;
}
