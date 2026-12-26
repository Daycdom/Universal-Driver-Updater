namespace Udu.Core;

/// <summary>Uses how devices are connected to tell real hardware from software, and to join split products.</summary>
public static class DeviceTree
{
    // Something on one of these buses is a separate physical part, whatever it is connected to.
    private static readonly HashSet<string> HardwareBuses =
        ["PCI", "ACPI", "ACPI_HAL", "USB", "BTHENUM", "BTHLE", "BTHLEDEVICE", "DISPLAY", "UEFI"];

    /// <param name="found">Each device with the instance ID of the device it is connected to.</param>
    public static IReadOnlyList<Device> Complete(IReadOnlyList<(Device Device, string? ParentId)> found)
    {
        ArgumentNullException.ThrowIfNull(found);

        var byId = new Dictionary<string, (Device Device, string? ParentId)>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in found)
        {
            byId.TryAdd(item.Device.InstanceId, item);
        }

        return JoinAudioDrivers([.. found.Select(item => item.Device with
        {
            IsVirtual = IsVirtual(item, byId),
            ProductId = ProductId(item, byId),
        })]);
    }

    // Some makers' audio drivers are not connected to the product in Windows' records at all. They look like
    // virtual audio programs, except that a real product with a driver from the same maker is plugged in.
    private static List<Device> JoinAudioDrivers(List<Device> devices)
    {
        foreach (var audio in devices.Where(IsDetachedAudio).ToList())
        {
            var products = devices
                .Where(d => !d.IsVirtual && d.ProductId is not null && HardwareBuses.Contains(d.Bus)
                    && string.Equals(d.Driver?.Provider, audio.Driver?.Provider, StringComparison.OrdinalIgnoreCase))
                .Select(d => d.ProductId)
                .Distinct()
                .ToList();
            if (products.Count == 0)
            {
                continue;
            }

            // With several products from one maker there is no telling which it is, so it stays on its own.
            var target = products.Count == 1 ? products[0] : audio.ProductId;
            devices = devices.ConvertAll(d => d.ProductId == audio.ProductId
                ? d with { ProductId = target, IsVirtual = d.IsVirtual && !IsDetachedAudio(d) }
                : d);
        }

        return devices;
    }

    private static bool IsDetachedAudio(Device device) =>
        device.IsVirtual && device.ProductId is not null && device.HasMakerDriver
        && device.Bus is not ("ROOT" or "SWD")
        && string.Equals(device.ClassName, "MEDIA", StringComparison.OrdinalIgnoreCase);

    /// <summary>True when a program created the device, so following its connections never reaches hardware.</summary>
    private static bool IsVirtual(
        (Device Device, string? ParentId) item, Dictionary<string, (Device Device, string? ParentId)> byId)
    {
        foreach (var device in WithParents(item, byId))
        {
            if (HardwareBuses.Contains(device.Bus))
            {
                return false;
            }

            if (device.Bus is "ROOT" or "SWD" || device.Bus.StartsWith('{'))
            {
                return true;
            }
        }

        return false;
    }

    // Some audio drivers add an entry of their own below the product, which Windows counts as a second product.
    private static Guid? ProductId(
        (Device Device, string? ParentId) item, Dictionary<string, (Device Device, string? ParentId)> byId)
    {
        var id = item.Device.ProductId;
        if (id is null)
        {
            return null;
        }

        foreach (var device in WithParents(item, byId))
        {
            if (device.ProductId is null)
            {
                break;
            }

            id = device.ProductId;
            if (HardwareBuses.Contains(device.Bus))
            {
                break;
            }
        }

        return id;
    }

    private static IEnumerable<Device> WithParents(
        (Device Device, string? ParentId) item, Dictionary<string, (Device Device, string? ParentId)> byId)
    {
        yield return item.Device;

        // The limit stops a damaged list, where a device is its own ancestor, from looping for ever.
        for (var depth = 0; depth < 50 && item.ParentId is not null && byId.TryGetValue(item.ParentId, out item); depth++)
        {
            yield return item.Device;
        }
    }
}
