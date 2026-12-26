namespace Udu.Core.Tests;

public class PlugInProductTests
{
    private static readonly Guid Id = Guid.NewGuid();

    [Fact]
    public void Gaming_mouse_with_many_entries_is_one_product()
    {
        Device[] devices =
        [
            Entry(@"HID\VID_046D&PID_C08B&MI_01\1", "HID Keyboard Device", "Keyboard"),
            Entry(@"HID\VID_046D&PID_C08B&MI_00\1", "HID-compliant mouse", "Mouse"),
            Entry(@"USB\VID_046D&PID_C08B&MI_00\1", "USB Input Device", "HIDClass") with { ProductName = "Interface 0" },
            Entry(@"USB\VID_046D&PID_C08B\1234", "USB Composite Device", "USB") with { ProductName = "G502 Gaming Mouse" },
        ];

        var product = Assert.Single(PlugInProduct.Find(devices));

        Assert.Equal("G502 Gaming Mouse", product.Name);
        Assert.Equal(PartType.Mouse, product.Kinds[0]);
        Assert.Contains(PartType.Keyboard, product.Kinds);
        Assert.Equal("046D", product.VendorCode);
        Assert.Equal("C08B", product.ProductCode);
        Assert.Equal(4, product.Devices.Count);
    }

    [Fact]
    public void Usb_headset_is_audio()
    {
        Device[] devices =
        [
            Entry(@"USB\VID_0951&PID_16A4\1", "USB Composite Device", "USB"),
            Entry(@"USB\VID_0951&PID_16A4&MI_00\1", "HyperX 7.1 Audio", "MEDIA"),
            Entry(@"SWD\MMDEVAPI\1", "Speakers (HyperX 7.1 Audio)", "AudioEndpoint"),
        ];

        var product = Assert.Single(PlugInProduct.Find(devices));

        Assert.Equal("HyperX 7.1 Audio", product.Name);
        Assert.Equal(PartType.Audio, product.Kinds[0]);
        Assert.DoesNotContain(PartType.WindowsComponent, product.Kinds);
    }

    [Fact]
    public void Paired_bluetooth_product_uses_the_name_shown_when_pairing()
    {
        Device[] devices =
        [
            Entry(@"BTHENUM\{0000111f}\1", "Hands-Free Gateway", "MEDIA") with { ProductName = "Headset Gateway" },
            Entry(@"BTHENUM\DEV_A1B2C3D4E5F6\1", "My phone", "Bluetooth"),
        ];

        Assert.Equal("My phone", Assert.Single(PlugInProduct.Find(devices)).Name);
    }

    [Fact]
    public void Receiver_uses_the_product_name_from_the_makers_driver()
    {
        Device[] devices =
        [
            Entry(@"USB\VID_046D&PID_C547\1", "USB Composite Device", "USB") with { ProductName = "USB Receiver" },
            Entry(@"HID\VID_046D&PID_C547&MI_00\1", "G502 X PLUS", "Mouse") with { Driver = new(null, "Logitech", null) },
        ];

        Assert.Equal("G502 X PLUS", Assert.Single(PlugInProduct.Find(devices)).Name);

        // With two products on one receiver, naming it after either would be wrong.
        var second = devices[1] with { InstanceId = @"HID\VID_046D&PID_C547&MI_01\1", Name = "G915" };
        Assert.Equal("USB Receiver", Assert.Single(PlugInProduct.Find([.. devices, second])).Name);
    }

    [Theory]
    [InlineData("80HE", "MI_02&COL01", "MI_02&COL03", PartType.Keyboard)]
    [InlineData("80HE", "MI_01", "MI_00", PartType.Mouse)]
    [InlineData("80HE", "MI_00", "MI_00", PartType.Mouse)]
    [InlineData("Some Keyboard", "MI_01", "MI_00", PartType.Keyboard)]
    [InlineData("Some Mouse", "MI_00", "MI_01", PartType.Mouse)]
    public void Main_function_comes_first(string name, string keyboard, string mouse, PartType expected)
    {
        Device[] devices =
        [
            Entry($@"HID\VID_1&{keyboard}\1", "HID Keyboard Device", "Keyboard"),
            Entry($@"HID\VID_1&{mouse}\1", "HID-compliant mouse", "Mouse"),
            Entry(@"USB\VID_1\1", "USB Composite Device", "USB") with { ProductName = name },
        ];

        Assert.Equal(expected, Assert.Single(PlugInProduct.Find(devices)).Kinds[0]);
    }

    [Fact]
    public void Bluetooth_product_codes_are_read()
    {
        var device = Entry(@"BTHLEDEVICE\X\1", "Bluetooth keyboard", "Keyboard") with
        {
            HardwareIds = [@"BTHLEDevice\{00001812-0000-1000-8000-00805f9b34fb}_Dev_VID&0002046d_PID&b35f_REV&0011"],
        };

        var product = Assert.Single(PlugInProduct.Find([device]));

        Assert.Equal("046D", product.VendorCode);
        Assert.Equal("B35F", product.ProductCode);
    }

    [Fact]
    public void Separate_products_stay_separate_and_are_sorted()
    {
        Device[] devices =
        [
            Entry(@"HID\B\1", "Zebra", "Mouse") with { ProductId = Guid.NewGuid() },
            Entry(@"HID\A\1", "Apple", "Mouse") with { ProductId = Guid.NewGuid() },
        ];

        Assert.Equal(["Apple", "Zebra"], PlugInProduct.Find(devices).Select(p => p.Name));
    }

    [Fact]
    public void Parts_of_the_pc_and_software_only_entries_are_not_products()
    {
        Device[] devices =
        [
            Entry(@"PCI\VEN_10DE\1", "Graphics", "Display") with { ProductId = null },
            Entry(@"SWD\MMDEVAPI\1", "Speakers", "AudioEndpoint"),
        ];

        Assert.Empty(PlugInProduct.Find(devices));
        Assert.Empty(PlugInProduct.Find([]));
    }

    [Fact]
    public void Product_without_codes_or_a_good_name_still_appears()
    {
        var product = Assert.Single(PlugInProduct.Find([Entry("", "USB thing", null) with { HardwareIds = [] }]));

        Assert.Equal("USB thing", product.Name);
        Assert.Null(product.VendorCode);
        Assert.Null(product.ProductCode);
        Assert.Equal([PartType.Other], product.Kinds);
    }

    private static Device Entry(string instanceId, string name, string? className) =>
        new(instanceId, name, [instanceId], null) { ClassName = className, ProductId = Id };
}
