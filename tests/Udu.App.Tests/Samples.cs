using System.Net.Http;
using Udu.Core;

namespace Udu.App.Tests;

/// <summary>A made-up PC with one part for each kind of result.</summary>
internal static class Samples
{
    public static readonly HardwareScan Scan = new(
        new ComputerInfo
        {
            Maker = "Dell Inc.",
            Model = "XPS 15 9520",
            WindowsVersion = "10.0.26100.0",
            Architecture = "X64",
            IsPortable = true,
        },
        [
            Part(@"ACPI\INTC1056", "Unknown device", null, null, 28),
            Part(@"USB\VID_0000&PID_0002", "Unknown USB Device (Port Reset Failed)", "USB", "Microsoft", 43),
            Part(@"PCI\VEN_8086&DEV_46A6", "Intel(R) Iris(R) Xe Graphics", "Display", "Intel"),
            Part(@"PCI\VEN_10EC&DEV_8168", "Realtek PCIe GbE Family Controller", "Net", "Realtek"),
            Part(@"HDAUDIO\FUNC_01&VEN_10EC&DEV_0289", "Realtek(R) Audio", "MEDIA", "Realtek"),
            Part(@"PCI\VEN_8086&DEV_7AA3", "Chipset", "System", "INTEL"),
            Part(@"SCSI\DISK", "Solid State Drive", "DiskDrive", "Microsoft"),
            Part(@"USB\VID_046D&PID_C547", "G502 X PLUS", "Mouse", "Logitech") with { ProductId = Guid.NewGuid(), ProductName = "G502 X PLUS" },
        ]);

    public static MainViewModel Model(Func<HardwareScan>? scan = null, Func<DriverQuestion, SourceAnswer>? answer = null,
        IInstallers? installers = null) =>
        new(
            scan ?? (() => Scan), new DriverChecker(ManufacturerList.Default, new Source(answer ?? Answer)),
            installers is null ? null : new Downloads(installers));

    public static SourceAnswer Answer(DriverQuestion question)
    {
        var maker = question.Manufacturer;
        var page = maker.PageFor(question.Part.Type);
        Assert.True(DriverVersion.TryParse("32.0.101.7092", out var newer));
        if (maker.Id != "dell")
        {
            return new SourceAnswer.ProductPage(maker.Name, page, LookFor: question.Part.Name);
        }

        Assert.True(HttpsLink.TryCreate("https://downloads.dell.com/driver.exe", out var download));
        Assert.True(InstallerFile.TryCreate(maker, download, new string('A', 64), 102_400_000, out var installer));
        return question.Part.Type switch
        {
            PartType.Graphics or PartType.Other => new SourceAnswer.ExactDriver("Dell", newer, page, download, Name: "Intel Graphics Driver", Installer: installer),
            PartType.WiredInternet => throw new HttpRequestException(),
            PartType.Audio => new SourceAnswer.ProductPage("Dell", page, IsFinal: true),
            _ => new SourceAnswer.ProductPage("Dell", page, LookFor: "XPS 15 9520"),
        };
    }

    private static Device Part(string id, string name, string? className, string? provider, int problem = 0)
    {
        Assert.True(DriverVersion.TryParse("31.0.1.2", out var version));
        return new($@"{id}\1", name, [id], provider is null ? null : new(version, provider, null))
        {
            ClassName = className,
            Description = name,
            ProblemCode = problem,
        };
    }

    private sealed class Source(Func<DriverQuestion, SourceAnswer> answer) : IDriverSource
    {
        public Task<SourceAnswer> AskAsync(DriverQuestion question, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            return Task.FromResult(answer(question));
        }
    }
}
