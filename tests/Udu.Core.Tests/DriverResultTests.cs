using System.Reflection;

namespace Udu.Core.Tests;

public class DriverResultTests
{
    private static readonly HttpsLink Page = Link("https://www.example.com/driver");
    private static readonly HttpsLink Download = Link("https://www.example.com/driver.exe");

    [Theory]
    [InlineData("2.0", "1.0", ResultKind.UpdateAvailable)]
    [InlineData("1.0", "1.0", ResultKind.UpToDate)]
    [InlineData("1.0", "2.0", ResultKind.UpToDate)]
    [InlineData(null, "1.0", ResultKind.ManufacturerPage)]
    [InlineData("1.0", null, ResultKind.ManufacturerPage)]
    [InlineData(null, null, ResultKind.ManufacturerPage)]
    public void Exact_driver_is_judged_by_comparing_versions(string? offered, string? installed, ResultKind expected)
    {
        var device = DeviceWith(new InstalledDriver(Version(installed), "Example", null));

        var result = DriverResult.From(
            device, new SourceAnswer.ExactDriver("Example", Version(offered), Page, Download));

        Assert.Equal(expected, result.Kind);
        Assert.Same(device, result.Device);
        Assert.Equal("Example", result.Manufacturer);
        Assert.Equal(Version(offered), result.OfferedVersion);
        Assert.Equal(Page, result.Page);
        Assert.Equal(Download, result.Download);
        Assert.Null(result.Failure);
    }

    [Theory]
    [InlineData("1.0")]
    [InlineData(null)]
    public void Any_exact_driver_is_an_update_when_none_is_installed(string? offered)
    {
        var result = DriverResult.From(
            DeviceWith(null), new SourceAnswer.ExactDriver("Example", Version(offered), Page, Download));

        Assert.Equal(ResultKind.UpdateAvailable, result.Kind);
    }

    [Theory]
    [InlineData("2.0")]
    [InlineData("1.0")]
    [InlineData(null)]
    public void Final_driver_is_always_reported_as_final(string? offered)
    {
        var device = DeviceWith(new InstalledDriver(Version("1.0"), "Example", null));

        var result = DriverResult.From(
            device, new SourceAnswer.ExactDriver("Example", Version(offered), Page, Download, IsFinal: true));

        Assert.Equal(ResultKind.FinalVersion, result.Kind);
        Assert.Equal(Download, result.Download);
    }

    [Theory]
    [InlineData(false, ResultKind.ManufacturerPage)]
    [InlineData(true, ResultKind.FinalVersion)]
    public void Product_page_gives_a_page_and_no_download(bool isFinal, ResultKind expected)
    {
        var result = DriverResult.From(DeviceWith(null), new SourceAnswer.ProductPage("Example", Page, isFinal));

        Assert.Equal(expected, result.Kind);
        Assert.Equal(Page, result.Page);
        Assert.Null(result.Download);
    }

    [Fact]
    public void Nothing_offered_is_none_available_and_names_the_manufacturer()
    {
        var result = DriverResult.From(DeviceWith(null), new SourceAnswer.NothingOffered("Example"));

        Assert.Equal(ResultKind.NoneAvailable, result.Kind);
        Assert.Equal("Example", result.Manufacturer);
        Assert.Null(result.Page);
        Assert.Null(result.Download);
    }

    [Fact]
    public void Built_in_driver_is_provided_by_windows()
    {
        var result = DriverResult.From(DeviceWith(null), new SourceAnswer.BuiltIntoWindows());

        Assert.Equal(ResultKind.ProvidedByWindows, result.Kind);
    }

    public static TheoryData<CheckFailure> AllFailures => new(Enum.GetValues<CheckFailure>());

    [Theory]
    [MemberData(nameof(AllFailures))]
    public void Failed_check_is_never_none_available(CheckFailure reason)
    {
        InstalledDriver?[] drivers = [null, new(null, null, null), new(Version("1.0"), "Example", null)];
        foreach (var driver in drivers)
        {
            var result = DriverResult.From(
                DeviceWith(driver), new SourceAnswer.CheckFailed(reason, "Example", Page));

            Assert.Equal(ResultKind.CouldNotCheck, result.Kind);
            Assert.Equal(reason, result.Failure);
            Assert.Equal(Page, result.Page);
        }
    }

    [Fact]
    public void Results_can_only_be_made_from_an_answer()
    {
        // Otherwise other code could report "none available" without a finished check.
        Assert.Empty(typeof(DriverResult).GetConstructors());
        Assert.False(typeof(DriverResult).GetProperty(nameof(DriverResult.Kind))!.CanWrite);
        Assert.All(
            typeof(SourceAnswer).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic),
            constructor => Assert.False(constructor.IsPublic || constructor.IsAssembly));
    }

    [Fact]
    public void An_unset_result_reads_as_could_not_check() => Assert.Equal(ResultKind.CouldNotCheck, default);

    [Fact]
    public void Missing_arguments_are_refused()
    {
        Assert.Throws<ArgumentNullException>(() => DriverResult.From(null!, new SourceAnswer.BuiltIntoWindows()));
        Assert.Throws<ArgumentNullException>(() => DriverResult.From(DeviceWith(null), null!));
    }

    [Fact]
    public void Odd_device_names_pass_through_unchanged()
    {
        var name = new string('x', 100_000) + "\0\n\u202E";
        var device = new Device("", name, [], null);

        var result = DriverResult.From(device, new SourceAnswer.NothingOffered(""));

        Assert.Equal(name, result.Device.Name);
    }

    private static Device DeviceWith(InstalledDriver? driver) =>
        new(@"PCI\VEN_1234&DEV_5678\1", "Test device", [@"PCI\VEN_1234&DEV_5678"], driver);

    private static DriverVersion? Version(string? text) =>
        DriverVersion.TryParse(text, out var version) ? version : null;

    private static HttpsLink Link(string text) =>
        HttpsLink.TryCreate(text, out var link) ? link : throw new ArgumentException(text);
}
