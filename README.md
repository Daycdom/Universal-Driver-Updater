# Universal Driver Updater

A Windows tool that finds the hardware in your PC and points you to the manufacturer's own driver
download or support page. When the manufacturer offers no driver, which is common for older hardware,
it tells you so.

**Status:** early development. The foundation is in place; the hardware scan comes next.

## Build it

You need Windows 10 or 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```
git clone https://github.com/Daycdom/Universal-Driver-Updater.git
cd Universal-Driver-Updater
dotnet build
dotnet test
dotnet run --project src/Udu.Cli -- --help
```

## Layout

| Folder | Contents |
| --- | --- |
| `src/Udu.Core` | Devices, driver versions and results |
| `src/Udu.Windows` | Reads hardware and drivers from Windows |
| `src/Udu.Providers` | One module per manufacturer |
| `src/Udu.Cli` | The `udu` command |
| `src/Udu.App` | The desktop app |
| `tests` | Automated tests |
| `docs/test-reports` | The test report for each sprint |

## Licence

[MIT](LICENSE)
