using System.Management;
using Udu.Core;

namespace Udu.Windows.Tests;

/// <summary>Compares a real scan of this PC with what Windows reports through a different route.</summary>
public class LiveScanTests
{
    private static readonly HardwareScan Scan = WindowsHardwareScanner.Scan();

    [Fact]
    public void Finds_the_same_devices_as_device_manager()
    {
        var expected = Rows("SELECT PNPDeviceID FROM Win32_PnPEntity WHERE Present = TRUE")
            .Select(row => Text(row, "PNPDeviceID")!.ToUpperInvariant())
            .ToHashSet();
        var actual = Scan.Devices.Select(device => device.InstanceId.ToUpperInvariant()).ToHashSet();

        Assert.NotEmpty(actual);
        Assert.Empty(expected.Except(actual));

        // Windows leaves its root entry out of the list that Device Manager shows.
        Assert.DoesNotContain(actual.Except(expected), id => !id.StartsWith(@"HTREE\", StringComparison.Ordinal));
    }

    [Fact]
    public void Reads_the_same_versions_and_providers()
    {
        var actual = Scan.Devices.ToDictionary(device => device.InstanceId.ToUpperInvariant());
        var compared = 0;
        foreach (var row in Rows("SELECT DeviceID, DriverVersion, DriverProviderName, HardWareID FROM Win32_PnPSignedDriver"))
        {
            if (Text(row, "DriverVersion") is not { } version
                || !actual.TryGetValue(Text(row, "DeviceID")!.ToUpperInvariant(), out var device))
            {
                continue;
            }

            Assert.Equal(version, device.Driver?.Version?.ToString());
            Assert.Equal(Text(row, "DriverProviderName"), device.Driver?.Provider);
            if (Text(row, "HardWareID") is { } hardwareId)
            {
                Assert.Equal(hardwareId, device.HardwareIds[0], ignoreCase: true);
            }

            compared++;
        }

        Assert.True(compared > 10, $"Only {compared} drivers were compared.");
    }

    [Fact]
    public void Only_usb_devices_have_a_usb_port() =>
        Assert.All(Scan.Devices.Where(device => device.UsbPort is not null), device => Assert.StartsWith("USB", device.Bus, StringComparison.Ordinal));

    [Fact]
    public void Reports_the_same_problems_as_device_manager()
    {
        var expected = Rows("SELECT PNPDeviceID, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE Present = TRUE")
            .ToDictionary(row => Text(row, "PNPDeviceID")!.ToUpperInvariant(), row => Text(row, "ConfigManagerErrorCode"));

        foreach (var device in Scan.Devices)
        {
            if (expected.TryGetValue(device.InstanceId.ToUpperInvariant(), out var code))
            {
                Assert.Equal(code, device.ProblemCode.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
        }
    }

    [Fact]
    public void Knows_the_pc_processor_and_windows_version()
    {
        Assert.NotNull(Scan.Computer.Processor);
        Assert.Equal(Environment.OSVersion.Version.ToString(), Scan.Computer.WindowsVersion);
        Assert.Contains(Scan.Devices, device => PartClassifier.Classify(device) == PartType.ProcessorAndChipset);
    }

    [Fact]
    public void A_device_that_is_gone_is_skipped() =>
        Assert.Null(WindowsHardwareScanner.ReadDevice(@"USB\VID_FFFF&PID_FFFF\NOT_HERE"));

    [Fact]
    public void A_failed_system_query_gives_no_values() =>
        Assert.Empty(ComputerReader.Query("Win32_DoesNotExist", "Name"));

    [Fact]
    public void A_real_scan_can_be_saved_and_read_back()
    {
        var copy = ScanFile.Read(ScanFile.Write(Scan));

        Assert.Equal(Scan.Devices.Count, copy.Devices.Count);
        Assert.Equal(Scan.Devices.Select(PartClassifier.Classify), copy.Devices.Select(PartClassifier.Classify));
    }

    private static List<ManagementBaseObject> Rows(string query)
    {
        using var search = new ManagementObjectSearcher(query);
        return [.. search.Get().Cast<ManagementBaseObject>()];
    }

    private static string? Text(ManagementBaseObject row, string field) =>
        row[field]?.ToString() is { Length: > 0 } text ? text : null;
}
