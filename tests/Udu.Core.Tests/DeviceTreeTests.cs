namespace Udu.Core.Tests;

public class DeviceTreeTests
{
    private static readonly Guid Product = Guid.NewGuid();
    private static readonly Guid Extra = Guid.NewGuid();

    [Fact]
    public void Devices_made_by_a_program_are_virtual_and_real_ones_are_not()
    {
        var result = DeviceTree.Complete(
        [
            (Entry(@"HTREE\ROOT\0"), null),
            (Entry(@"ROOT\ACPI_HAL\0"), @"HTREE\ROOT\0"),
            (Entry(@"ACPI_HAL\PNP0C08\0"), @"ROOT\ACPI_HAL\0"),
            (Entry(@"PCI\USBHOST\1"), @"ACPI_HAL\PNP0C08\0"),
            (Entry(@"USB\MOUSE\1"), @"PCI\USBHOST\1"),
            (Entry(@"HID\REAL\1"), @"usb\mouse\1"),
            (Entry(@"ROOT\MAKER\0"), @"HTREE\ROOT\0"),
            (Entry(@"MAKERBUS\X\1"), @"ROOT\MAKER\0"),
            (Entry(@"HID\FAKE\1"), @"MAKERBUS\X\1"),
        ]);

        Assert.Equal(
            [@"ROOT\ACPI_HAL\0", @"ROOT\MAKER\0", @"MAKERBUS\X\1", @"HID\FAKE\1"],
            result.Where(device => device.IsVirtual).Select(device => device.InstanceId));
        Assert.Equal(PartType.WindowsComponent, PartClassifier.Classify(result[8] with { ClassName = "Mouse" }));
        Assert.Equal(PartType.Mouse, PartClassifier.Classify(result[5] with { ClassName = "Mouse" }));
    }

    [Fact]
    public void An_entry_added_by_the_products_driver_joins_the_product()
    {
        var result = DeviceTree.Complete(
        [
            (Entry(@"USB\HUB\1") with { ProductId = Extra }, null),
            (Entry(@"USB\SCARLETT\1") with { ProductId = Product }, @"USB\HUB\1"),
            (Entry(@"MAKERUSB\AUDIO\1") with { ProductId = Guid.NewGuid() }, @"USB\SCARLETT\1"),
        ]);

        Assert.Equal(Extra, result[0].ProductId);
        Assert.Equal(Product, result[1].ProductId); // Plugged into a hub, but still its own product.
        Assert.Equal(Product, result[2].ProductId);
    }

    [Fact]
    public void Detached_audio_driver_joins_the_makers_only_product()
    {
        var result = DeviceTree.Complete(
        [
            (Made(@"USB\SCARLETT\1", "Focusrite", "Other", Product), null),
            (Made(@"FOCUSRITEUSB\AUDIO\1", "Focusrite", "MEDIA", Extra), @"ROOT\FOCUSRITE_AUDIO\0"),
            (Entry(@"ROOT\FOCUSRITE_AUDIO\0"), null),
            (Made(@"SWD\MMDEVAPI\1", "Microsoft", "AudioEndpoint", Extra), null),
            (Made(@"PROGRAMBUS\AUDIO\1", "Some program", "MEDIA", Guid.NewGuid()), @"ROOT\FOCUSRITE_AUDIO\0"),
        ]);

        Assert.Equal([Product, Product], result.Take(2).Select(device => device.ProductId));
        Assert.Equal(Product, result[3].ProductId);
        Assert.Equal(PartType.Audio, PartClassifier.Classify(result[1]));
        Assert.Equal(PartType.WindowsComponent, PartClassifier.Classify(result[4]));
        Assert.Equal(PartType.Audio, PlugInProduct.Find(result).First(p => p.Devices.Contains(result[0])).Kinds[0]);
    }

    [Fact]
    public void Detached_audio_driver_stays_visible_when_the_product_is_unclear()
    {
        var result = DeviceTree.Complete(
        [
            (Made(@"USB\ONE\1", "Maker", "Other", Product), null),
            (Made(@"USB\TWO\1", "Maker", "Other", Guid.NewGuid()), null),
            (Made(@"MAKERBUS\AUDIO\1", "Maker", "MEDIA", Extra), @"ROOT\MAKER\0"),
            (Entry(@"ROOT\MAKER\0"), null),
        ]);

        Assert.Equal(Extra, result[2].ProductId);
        Assert.Equal(PartType.Audio, PartClassifier.Classify(result[2]));
    }

    [Fact]
    public void Built_in_parts_do_not_join_a_product_and_products_do_not_join_the_pc()
    {
        var result = DeviceTree.Complete(
        [
            (Entry(@"PCI\GPU\1"), null),
            (Entry(@"MAKER\X\1") with { ProductId = Product }, @"PCI\GPU\1"),
            (Entry(@"MAKER\Y\1"), @"MAKER\X\1"),
        ]);

        Assert.Equal([null, Product, null], result.Select(device => device.ProductId));
    }

    [Fact]
    public void Damaged_lists_do_not_loop_or_fail()
    {
        var result = DeviceTree.Complete(
        [
            (Entry(@"X\A\1") with { ProductId = Product }, @"X\B\1"),
            (Entry(@"X\B\1") with { ProductId = Product }, @"X\A\1"),
            (Entry(@"X\B\1"), @"X\B\1"),
            (Entry(""), "missing"),
        ]);

        Assert.Equal(4, result.Count);
        Assert.Empty(DeviceTree.Complete([]));
    }

    private static Device Made(string instanceId, string provider, string className, Guid product) =>
        Entry(instanceId) with { Driver = new(null, provider, null), ClassName = className, ProductId = product };

    private static Device Entry(string instanceId) => new(instanceId, "Test", [], null);
}
