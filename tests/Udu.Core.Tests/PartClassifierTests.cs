namespace Udu.Core.Tests;

public class PartClassifierTests
{
    [Theory]
    [InlineData("Processor", @"ACPI\AuthenticAMD_-_AMD64\1", PartType.ProcessorAndChipset)]
    [InlineData("ComputeAccelerator", @"PCI\VEN_8086&DEV_7D1D\1", PartType.ProcessorAndChipset)]
    [InlineData("System", @"PCI\VEN_1022&DEV_1480\1", PartType.ProcessorAndChipset)]
    [InlineData("System", @"ACPI\INTC1055\1", PartType.ProcessorAndChipset)]
    [InlineData("System", @"ACPI\PNP0C0A\1", PartType.WindowsComponent)]
    [InlineData("System", @"ACPI\ACPI0004\1", PartType.WindowsComponent)]
    [InlineData("System", @"ACPI_HAL\PNP0C08\0", PartType.WindowsComponent)]
    [InlineData("System", @"ACPI\FixedButton\1", PartType.WindowsComponent)]
    [InlineData("System", @"ROOT\SYSTEM\0000", PartType.WindowsComponent)]
    [InlineData("Display", @"PCI\VEN_10DE&DEV_2684\1", PartType.Graphics)]
    [InlineData("display", @"pci\ven_10de&dev_2684\1", PartType.Graphics)]
    [InlineData("Display", @"ROOT\DISPLAY\0000", PartType.WindowsComponent)]
    [InlineData("Bluetooth", @"USB\VID_8087&PID_0032\1", PartType.Bluetooth)]
    [InlineData("MEDIA", @"HDAUDIO\FUNC_01&VEN_10EC\1", PartType.Audio)]
    [InlineData("AudioEndpoint", @"SWD\MMDEVAPI\1", PartType.WindowsComponent)]
    [InlineData("USB", @"PCI\VEN_1022&DEV_149C\1", PartType.Usb)]
    [InlineData("HDC", @"PCI\VEN_1022&DEV_7901\1", PartType.Storage)]
    [InlineData("SCSIAdapter", @"PCI\VEN_144D&DEV_A80A\1", PartType.Storage)]
    [InlineData("DiskDrive", @"SCSI\DISK&VEN_NVME\1", PartType.Storage)]
    [InlineData("CDROM", @"SCSI\CDROM\1", PartType.Storage)]
    [InlineData("MTD", @"PCI\VEN_10EC&DEV_5227\1", PartType.CardReader)]
    [InlineData("Camera", @"USB\VID_046D&PID_082D\1", PartType.Camera)]
    [InlineData("Biometric", @"USB\VID_27C6&PID_639C\1", PartType.Fingerprint)]
    [InlineData("Mouse", @"HID\VID_046D&PID_C08B\1", PartType.Mouse)]
    [InlineData("Keyboard", @"HID\VID_046D&PID_C08B\1", PartType.Keyboard)]
    [InlineData("HIDClass", @"HID\VID_046D&PID_C08B\1", PartType.OtherInput)]
    [InlineData("Monitor", @"DISPLAY\GSM5B7F\1", PartType.Monitor)]
    [InlineData("Printer", @"USBPRINT\HP\1", PartType.Printer)]
    [InlineData("Firmware", @"UEFI\RES_1\0", PartType.Other)]
    [InlineData("SomethingNew", @"PCI\VEN_1234&DEV_5678\1", PartType.Other)]
    [InlineData("System", @"{DD8E82AE-334B-49A2-AEAE-AEB0FD5C40DD}\TSUSBHUB\1", PartType.WindowsComponent)]
    [InlineData("Net", @"{5D624F94-8850-40C3-A3FA-A4FD2080BAF3}\VWIFIMP_WFD\1", PartType.WindowsComponent)]
    [InlineData("Volume", @"STORAGE\VOLUME\1", PartType.WindowsComponent)]
    public void Uses_the_windows_class(string className, string instanceId, PartType expected) =>
        Assert.Equal(expected, PartClassifier.Classify(Device(instanceId) with { ClassName = className }));

    [Theory]
    [InlineData(NetworkMedium.WiFi, "0200", PartType.WiFi)]
    [InlineData(NetworkMedium.Wired, "0280", PartType.WiredInternet)]
    [InlineData(NetworkMedium.Bluetooth, null, PartType.Bluetooth)]
    [InlineData(NetworkMedium.Unknown, "0280", PartType.WiFi)]
    [InlineData(NetworkMedium.Unknown, "0200", PartType.WiredInternet)]
    [InlineData(NetworkMedium.Unknown, null, PartType.WiredInternet)]
    public void Tells_wifi_from_wired(NetworkMedium medium, string? pciClass, PartType expected)
    {
        var device = Device(@"PCI\VEN_8086&DEV_2723\1") with
        {
            ClassName = "Net",
            Medium = medium,
            CompatibleIds = pciClass is null ? [] : [$@"PCI\VEN_8086&CC_{pciClass}00"],
        };

        Assert.Equal(expected, PartClassifier.Classify(device));
    }

    [Theory]
    [InlineData(@"PCI\VEN_8086&DEV_1&CC_0280", PartType.WiFi)]
    [InlineData(@"PCI\VEN_8086&DEV_1&CC_020000", PartType.WiredInternet)]
    [InlineData(@"PCI\VEN_10DE&DEV_1&CC_030000", PartType.Graphics)]
    [InlineData(@"PCI\VEN_10DE&DEV_1&CC_0403", PartType.Audio)]
    [InlineData(@"PCI\VEN_1022&DEV_1&CC_0480", PartType.Audio)]
    [InlineData(@"PCI\VEN_1022&DEV_1&CC_0C0330", PartType.Usb)]
    [InlineData(@"PCI\VEN_8086&DEV_1&CC_0C05", PartType.ProcessorAndChipset)]
    [InlineData(@"PCI\VEN_8086&DEV_1&CC_0780", PartType.ProcessorAndChipset)]
    [InlineData(@"PCI\VEN_8086&DEV_1&CC_1180", PartType.ProcessorAndChipset)]
    [InlineData(@"PCI\VEN_144D&DEV_1&CC_010802", PartType.Storage)]
    [InlineData(@"PCI\VEN_10EC&DEV_1&CC_0805", PartType.CardReader)]
    [InlineData(@"PCI\VEN_8086&DEV_1&CC_0D11", PartType.Bluetooth)]
    [InlineData(@"pci\ven_8086&dev_1&cc_0d11", PartType.Bluetooth)]
    [InlineData(@"USB\Class_E0&SubClass_01&Prot_01", PartType.Bluetooth)]
    [InlineData(@"USB\Class_01&SubClass_01", PartType.Audio)]
    [InlineData(@"USB\Class_0e", PartType.Camera)]
    [InlineData(@"USB\Class_07", PartType.Printer)]
    [InlineData(@"USB\Class_08", PartType.Storage)]
    [InlineData(@"USB\Class_09", PartType.Usb)]
    [InlineData(@"USB\Class_0B", PartType.CardReader)]
    [InlineData(@"USB\Class_03", PartType.OtherInput)]
    [InlineData(@"USB\Class_FF", PartType.Other)]
    [InlineData(@"PCI\VEN_8086&DEV_1&CC_0400", PartType.Other)]
    [InlineData(@"PCI\VEN_8086&DEV_1&CC_FF00", PartType.Other)]
    [InlineData(@"PCI\VEN_8086&DEV_1&CC_0", PartType.Other)]
    [InlineData("", PartType.Other)]
    public void Without_a_driver_uses_the_standard_codes(string id, PartType expected) =>
        Assert.Equal(expected, PartClassifier.Classify(Device(@"PCI\X\1") with { CompatibleIds = [id] }));

    [Fact]
    public void Windows_own_bluetooth_entries_are_not_hardware()
    {
        var device = Device(@"BTH\7") with { ClassName = "Bluetooth", HardwareIds = [@"BTH\MS_BTHBRB"] };

        Assert.Equal(PartType.WindowsComponent, PartClassifier.Classify(device));
    }

    [Fact]
    public void Keeps_network_scanners_that_their_maker_installed()
    {
        var scanner = Device(@"ROOT\SCANNER\0000") with
        {
            ClassName = "Image",
            IsVirtual = true,
            Driver = new(null, "HP", null),
        };

        Assert.Equal(PartType.Camera, PartClassifier.Classify(scanner));
    }

    [Fact]
    public void Keeps_network_printers_but_not_windows_print_to_pdf()
    {
        var queue = Device(@"SWD\PRINTENUM\1") with { ClassName = "PrintQueue" };

        Assert.Equal(
            PartType.Camera,
            PartClassifier.Classify(queue with { ClassName = "Image", Driver = new(null, "HP", null) }));
        Assert.Equal(PartType.Printer, PartClassifier.Classify(queue with { Driver = new(null, "HP", null) }));
        Assert.Equal(
            PartType.WindowsComponent, PartClassifier.Classify(queue with { Driver = new(null, "Microsoft", null) }));
    }

    [Theory]
    [InlineData(@"ROOT\SYSTEM\1")]
    [InlineData(@"ACPI\PNP0C0A\1")]
    [InlineData(@"SWD\X\1")]
    public void A_missing_driver_is_never_hidden(string instanceId)
    {
        var device = Device(instanceId) with { ClassName = "System", ProblemCode = Udu.Core.Device.DriverNotInstalled };

        Assert.Equal(PartType.Other, PartClassifier.Classify(device));
    }

    [Theory]
    [InlineData("")]
    [InlineData("\\")]
    [InlineData("no separator")]
    public void Odd_instance_ids_become_other(string instanceId) =>
        Assert.Equal(PartType.Other, PartClassifier.Classify(Device(instanceId)));

    private static Device Device(string instanceId) => new(instanceId, "Test", [], null);
}
