using Udu.Core;
using Udu.Providers;
using Xunit.Abstractions;

namespace Udu.Online.Tests;

/// <summary>Reads AMD's real pages, to notice when AMD changes them.</summary>
public sealed class AmdLiveTests(ITestOutputHelper output) : IDisposable
{
    private readonly OfficialSiteClient _client = new();

    public void Dispose() => _client.Dispose();

    [Theory]
    [InlineData("AMD Radeon RX 7900 XTX", ResultKind.UpdateAvailable)]
    [InlineData("AMD Radeon R9 200 Series", ResultKind.ManufacturerPage)]
    [InlineData("AMD Radeon R9 270", ResultKind.FinalVersion)]
    [InlineData("ATI Radeon HD 5870", ResultKind.FinalVersion)]
    [InlineData("ATI Radeon HD 2600 PRO", ResultKind.NoneAvailable)]
    public async Task Known_cards_get_the_right_result(string name, ResultKind expected)
    {
        Assert.True(DriverVersion.TryParse("20.1.1", out var installed));
        var card = new Device(@"PCI\VEN_1002&DEV_1\1", name, [@"PCI\VEN_1002&DEV_1"], new(installed, "AMD", null) { PackageVersion = installed })
        {
            ClassName = "Display",
        };
        var scan = new HardwareScan(new ComputerInfo { WindowsVersion = "10.0.26100.0", Architecture = "X64" }, [card]);

        var results = await new DriverChecker(ManufacturerList.Default, new OfficialSources(_client, new CatalogStore(_client, null))).CheckAsync(scan);

        var result = Assert.Single(results).Result;
        output.WriteLine($"{result.Kind} {result.OfferedVersion} {result.Page} {result.Failure}");
        Assert.Equal(expected, result.Kind);
    }
}
