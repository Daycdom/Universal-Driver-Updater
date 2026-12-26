using System.ComponentModel;
using System.Reflection;
using Udu.Core;

namespace Udu.Cli;

/// <summary>The udu command. Exit codes: 0 worked, 1 failed, 2 wrong usage.</summary>
internal sealed class CommandLine(TextWriter output, TextWriter error, Func<HardwareScan> scanThisPc, IDriverSource drivers)
{
    private const string Usage = """
        Universal Driver Updater

        Usage:
          udu scan                 List the hardware in this PC and its drivers
          udu scan --all           Also list software and standard Windows entries
          udu scan --save <file>   Also save the scan, without serial numbers or personal names
          udu scan --from <file>   Show a saved scan instead of this PC
          udu check                Find the manufacturer's driver for each part
          udu check --all          Also list parts that use a driver built into Windows
          udu check --from <file>  Check a saved scan instead of this PC
          udu --version            Show the version
          udu --help               Show this help
        """;

    public int Run(string[] args)
    {
        switch (args)
        {
            case [] or ["--help"] or ["-h"]:
                output.WriteLine(Usage);
                return 0;

            case ["--version"]:
                output.WriteLine(Assembly.GetExecutingAssembly()
                    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
                return 0;

            case ["scan" or "check", .. var options]:
                return Scan(options, check: args[0] == "check");

            default:
                return WrongUsage($"Unknown command: {string.Join(' ', args)}");
        }
    }

    private int Scan(string[] options, bool check)
    {
        var all = false;
        string? from = null;
        string? save = null;
        for (var i = 0; i < options.Length; i++)
        {
            switch (options[i])
            {
                case "--all":
                    all = true;
                    break;
                case "--from" when i + 1 < options.Length:
                    from = options[++i];
                    break;
                case "--save" when !check && i + 1 < options.Length:
                    save = options[++i];
                    break;
                case "--from":
                case "--save" when !check:
                    return WrongUsage($"{options[i]} needs a file name.");
                default:
                    return WrongUsage($"Unknown option: {options[i]}");
            }
        }

        try
        {
            var scan = from is null ? scanThisPc() : ScanFile.Read(File.ReadAllText(from));
            if (check)
            {
                var checker = new DriverChecker(ManufacturerList.Default, drivers);
                CheckReport.Write(output, checker.CheckAsync(scan).GetAwaiter().GetResult(), all);
                return 0;
            }

            ScanReport.Write(output, scan, all);
            if (save is not null)
            {
                File.WriteAllText(save, ScanFile.Write(scan));
                output.WriteLine();
                output.WriteLine($"Saved to {Path.GetFullPath(save)}");
            }

            return 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException
            or Win32Exception or ArgumentException or NotSupportedException)
        {
            error.WriteLine($"The scan did not finish: {e.Message}");
            return 1;
        }
    }

    private int WrongUsage(string message)
    {
        error.WriteLine(DisplayText.Clean(message));
        error.WriteLine("Run \"udu --help\" to see what is available.");
        return 2;
    }
}
