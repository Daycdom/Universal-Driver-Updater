# Universal Driver Updater

A Windows tool that finds the hardware in your PC and points you to the manufacturer's own driver
download or support page. When the manufacturer offers no driver, which is common for older hardware,
it tells you so.

**Status:** early development. It finds the right manufacturer's official page for each part,
and exact versions for AMD graphics. Exact drivers for Dell, HP and Lenovo PCs come next.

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

## Find drivers

`udu check` shows, for each part and plug-in device, where the manufacturer offers its drivers. Parts built into
the PC go to the PC or motherboard maker first, then to the maker of the chip. Every link leads to a manufacturer's
own site. The full list is in [`manufacturers.json`](src/Udu.Core/Data/manufacturers.json).

What it can tell you about graphics drivers:

| Maker | Result |
| --- | --- |
| AMD | The page for your exact product, whether a newer version exists, and whether AMD has stopped updating it |
| Intel | The page for your generation of graphics, and whether Intel has stopped updating it |
| NVIDIA | The driver page and your version in NVIDIA's numbering. NVIDIA's terms do not allow programs to look up more |

`udu check --all` also lists parts that need nothing, and `udu check --from scan.json` checks a saved scan.

## Layout

| Folder | Contents |
| --- | --- |
| `src/Udu.Core` | Devices, driver versions and results |
| `src/Udu.Windows` | Reads hardware and drivers from Windows |
| `src/Udu.Providers` | One module per manufacturer |
| `src/Udu.Cli` | The `udu` command |
| `src/Udu.App` | The desktop app |
| `tests` | Automated tests. `Udu.Online.Tests` needs the internet: it opens every manufacturer page |
| `docs/test-reports` | The test report for each sprint |

## Licence

[MIT](LICENSE)
