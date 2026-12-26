using Udu.Core;
using Udu.Providers;
using Xunit.Abstractions;

namespace Udu.Online.Tests;

/// <summary>Reads Dell's and Lenovo's real catalogs, to notice when they change.</summary>
public sealed class PcMakerLiveTests(ITestOutputHelper output) : IDisposable
{
    private readonly OfficialSiteClient _client = new();

    public void Dispose() => _client.Dispose();

    [Theory]
    [InlineData("Dell Inc.", "XPS 15 9520", "0B19", @"PCI\VEN_8086&DEV_46A6&SUBSYS_0B191028", ResultKind.UpdateAvailable)]
    [InlineData("Dell Inc.", "Latitude 9520", "0A3F", @"PCI\VEN_8086&DEV_9A49&SUBSYS_0A3F1028", ResultKind.UpdateAvailable)]
    [InlineData("Dell Inc.", "OptiPlex Tower 7020", "0C6D", @"PCI\VEN_8086&DEV_4680&SUBSYS_0C6D1028", ResultKind.UpdateAvailable)]
    [InlineData("Dell Inc.", "OptiPlex 755", "0211", @"PCI\VEN_8086&DEV_29B2&SUBSYS_02111028", ResultKind.NoneAvailable)] // Too old for Windows 11.
    [InlineData("LENOVO", "21CBCTO1WW", null, @"PCI\VEN_8086&DEV_46A6&SUBSYS_22E717AA", ResultKind.UpdateAvailable)]
    [InlineData("LENOVO", "20XWCTO1WW", null, @"PCI\VEN_8086&DEV_9A49&SUBSYS_22D517AA", ResultKind.UpdateAvailable)]
    [InlineData("LENOVO", "82JW", null, @"HDAUDIO\FUNC_01&VEN_10EC&DEV_0257&SUBSYS_17AA3813", ResultKind.UpdateAvailable)]
    [InlineData("LENOVO", "7661CTO", null, @"PCI\VEN_8086&DEV_2A02&SUBSYS_20B517AA", ResultKind.NoneAvailable)] // Too old for Windows 11.
    public async Task Known_models_get_the_right_result(string maker, string model, string? code, string id, ResultKind expected)
    {
        Assert.True(DriverVersion.TryParse("1.0", out var installed));
        var isAudio = id.StartsWith("HDAUDIO", StringComparison.Ordinal);
        var device = new Device($@"{id}\1", "Part", [id], new(installed, "Maker", null)) { ClassName = isAudio ? "MEDIA" : "Display" };
        var computer = new ComputerInfo
        {
            Maker = maker,
            Model = model,
            ModelCode = code,
            WindowsVersion = "10.0.26100.0",
            Architecture = "X64",
            IsPortable = true,
        };
        var question = new DriverQuestion(
            ManufacturerList.Default.ByName(maker)!, SourceRole.ComputerMaker,
            PartToCheck.From(new HardwareScan(computer, [device]))[0], computer);

        var answer = await new OfficialSources(_client, new CatalogStore(_client, null)).AskAsync(question, default);

        var result = DriverResult.From(device, answer);
        output.WriteLine($"{result.Kind} {result.OfferedVersion} {result.DriverName} {result.Page} {result.Download}");
        Assert.Equal(expected, result.Kind);
    }
}
