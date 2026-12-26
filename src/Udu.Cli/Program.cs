using System.Reflection;

const string Usage = """
    Universal Driver Updater

    Usage:
      udu --version    Show the version
      udu --help       Show this help
    """;

switch (args)
{
    case [] or ["--help"] or ["-h"]:
        Console.WriteLine(Usage);
        return 0;

    case ["--version"]:
        Console.WriteLine(Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
        return 0;

    default:
        Console.Error.WriteLine($"Unknown command: {string.Join(' ', args)}");
        Console.Error.WriteLine("Run \"udu --help\" to see what is available.");
        return 2;
}
