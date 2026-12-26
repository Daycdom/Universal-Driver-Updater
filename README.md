# Universal Driver Updater

A Windows tool that finds the hardware in your PC and points you to the manufacturer's own driver
download or support page. When the manufacturer offers no driver, which is common for older hardware,
it tells you so.

**Status:** early development. The hardware scan works; finding the manufacturers' drivers comes next.

## Build it

You need Windows 10 or 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```
git clone https://github.com/Daycdom/Universal-Driver-Updater.git
cd Universal-Driver-Updater
dotnet build
dotnet test
dotnet run --project src/Udu.Cli -- scan
```

## Scan your PC

`udu scan` lists each part of your PC, each plug-in device and the driver it uses. It only reads, and
needs no administrator rights.

`udu scan --save scan.json` also saves the result. Serial numbers, Bluetooth addresses and names you
may have chosen, such as a phone's name, are left out.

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
