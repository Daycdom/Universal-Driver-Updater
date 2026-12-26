using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Udu.Core;

/// <summary>Saves a scan to a file that is safe to share, and reads it back.</summary>
/// <remarks>
/// Serial numbers, Bluetooth addresses and names that the user may have typed are left out.
/// </remarks>
public static partial class ScanFile
{
    private const int CurrentFormat = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        IgnoreReadOnlyProperties = true,
        Converters = { new DriverVersionConverter(), new JsonStringEnumConverter<NetworkMedium>() },
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public static string Write(HardwareScan scan)
    {
        ArgumentNullException.ThrowIfNull(scan);

        var products = new Dictionary<Guid, Guid>();
        var devices = scan.Devices.Select((device, index) => Shareable(device, index, products)).ToList();
        return JsonSerializer.Serialize(new Contents(CurrentFormat, scan.Computer, devices), Options);
    }

    /// <exception cref="InvalidDataException">The text is not a scan file that this version can read.</exception>
    public static HardwareScan Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        Contents? contents;
        try
        {
            contents = JsonSerializer.Deserialize<Contents>(text, Options);
        }
        catch (JsonException e)
        {
            throw new InvalidDataException("This is not a readable scan file.", e);
        }

        if (contents is null || contents.Devices.Any(d => d is null || HasNull(d.HardwareIds) || HasNull(d.CompatibleIds)))
        {
            throw new InvalidDataException("This scan file is incomplete.");
        }

        if (contents.Format != CurrentFormat)
        {
            throw new InvalidDataException("This scan file was made by a different version of the program.");
        }

        return new HardwareScan(contents.Computer, contents.Devices);
    }

    private static bool HasNull(IReadOnlyList<string> values) => values.Any(value => value is null);

    private static Device Shareable(Device device, int index, Dictionary<Guid, Guid> products)
    {
        // Paired devices, phones and software entries can carry a name the user chose.
        var mayHavePersonalName = device.Bus.StartsWith("BTH", StringComparison.Ordinal)
            || device.Bus is "SWD" or "UMB" or "STORAGE"
            || string.Equals(device.ClassName, "WPD", StringComparison.OrdinalIgnoreCase);
        var name = mayHavePersonalName
            ? $"({device.ClassName ?? "Unknown"} device, name removed)"
            : device.Description ?? device.ProductName ?? "(name removed)";

        return device with
        {
            InstanceId = WithoutSerial(device.InstanceId, index),
            Name = name,
            Description = mayHavePersonalName ? null : device.Description,
            ProductName = mayHavePersonalName ? null : device.ProductName,
            HardwareIds = [.. device.HardwareIds.Select(WithoutAddress)],
            CompatibleIds = [.. device.CompatibleIds.Select(WithoutAddress)],
            ProductId = device.ProductId is { } id ? Renumbered(id, products) : null,
        };
    }

    // An instance ID is bus\device\instance. The last part can be a serial number, and on some buses
    // the middle part holds an address or a name, so only plain hardware codes are kept.
    private static string WithoutSerial(string instanceId, int index)
    {
        var parts = instanceId.Split('\\');
        var number = index.ToString(CultureInfo.InvariantCulture);
        var keepsDevice = parts.Length > 2
            && !parts[0].StartsWith("BTH", StringComparison.OrdinalIgnoreCase)
            && !parts[0].Equals("SWD", StringComparison.OrdinalIgnoreCase)
            && !parts[0].Equals("STORAGE", StringComparison.OrdinalIgnoreCase);
        return keepsDevice ? $@"{parts[0]}\{WithoutAddress(parts[1])}\{number}" : $@"{parts[0]}\{number}";
    }

    private static string WithoutAddress(string id) => Address().Replace(id, "REMOVED");

    private static Guid Renumbered(Guid id, Dictionary<Guid, Guid> products)
    {
        if (!products.TryGetValue(id, out var replacement))
        {
            replacement = new Guid(products.Count + 1, 0, 0, new byte[8]);
            products.Add(id, replacement);
        }

        return replacement;
    }

    // A Bluetooth or network address: 12 hex digits, plain or in pairs. The last block of a GUID also
    // has 12 digits, but always follows a hyphen.
    [GeneratedRegex(
        @"(?<![0-9A-F-])(?:[0-9A-F]{12}|[0-9A-F]{2}(?:[:-][0-9A-F]{2}){5})(?![0-9A-F])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Address();

    private sealed record Contents(int Format, ComputerInfo Computer, IReadOnlyList<Device> Devices);

    private sealed class DriverVersionConverter : JsonConverter<DriverVersion>
    {
        public override DriverVersion Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            reader.TokenType == JsonTokenType.String && DriverVersion.TryParse(reader.GetString(), out var version)
                ? version
                : throw new JsonException("Not a driver version.");

        public override void Write(Utf8JsonWriter writer, DriverVersion value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString());
    }
}
