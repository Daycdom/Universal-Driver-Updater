using System.Management;
using System.Runtime.InteropServices;
using Udu.Core;

namespace Udu.Windows;

/// <summary>Reads the PC's make, model, motherboard and processor. Never asks for a serial number.</summary>
internal static class ComputerReader
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    public static ComputerInfo Read()
    {
        var system = Query("Win32_ComputerSystem", "Manufacturer", "Model", "SystemSKUNumber", "PCSystemType");
        var board = Query("Win32_BaseBoard", "Manufacturer", "Product");
        var processor = Query("Win32_Processor", "Name");

        return new ComputerInfo
        {
            Maker = system.GetValueOrDefault("Manufacturer"),
            Model = system.GetValueOrDefault("Model"),
            ModelCode = system.GetValueOrDefault("SystemSKUNumber"),
            BoardMaker = board.GetValueOrDefault("Manufacturer"),
            BoardModel = board.GetValueOrDefault("Product"),
            Processor = processor.GetValueOrDefault("Name"),
            IsPortable = system.GetValueOrDefault("PCSystemType") switch
            {
                "2" => true, // Windows calls this "Mobile".
                null or "" or "0" => null,
                _ => false,
            },
            WindowsVersion = Environment.OSVersion.Version.ToString(),
            Architecture = RuntimeInformation.OSArchitecture.ToString(),
        };
    }

    /// <summary>Returns what could be read. A PC with a damaged WMI service still gets its device list.</summary>
    internal static Dictionary<string, string?> Query(string source, params string[] fields)
    {
        var values = new Dictionary<string, string?>();
        try
        {
            using var search = new ManagementObjectSearcher(
                new ManagementScope(@"\\.\root\CIMV2"),
                new ObjectQuery($"SELECT {string.Join(", ", fields)} FROM {source}"),
                new System.Management.EnumerationOptions { Timeout = Limit, ReturnImmediately = true });
            using var results = search.Get();
            foreach (var item in results)
            {
                using (item)
                {
                    foreach (var field in fields)
                    {
                        values.TryAdd(field, item[field]?.ToString());
                    }
                }

                break;
            }
        }
        catch (Exception e) when (e is ManagementException or COMException or UnauthorizedAccessException)
        {
            // Leave the values out. The caller shows them as unknown.
        }

        return values;
    }
}
