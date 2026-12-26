# Universal Driver Updater

A Windows tool that finds the hardware in your PC and points you to the manufacturer's own driver
download or support page. When the manufacturer offers no driver, which is common for older hardware,
it tells you so.

- [User guide](docs/user-guide.md)
- [Privacy note](docs/privacy.md): what is sent to manufacturers, and what is not

**[Download the beta](https://github.com/Daycdom/Universal-Driver-Updater/releases)** for Windows 10 and 11. It has run on only one real PC so far, so please
[report wrong results](https://github.com/Daycdom/Universal-Driver-Updater/issues/new).

## Build it

You need Windows 10 or 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```
git clone https://github.com/Daycdom/Universal-Driver-Updater.git
cd Universal-Driver-Updater
dotnet build
dotnet test
dotnet run --project src/Udu.Cli -- scan
```

To package the desktop app as one file that needs no .NET, as the releases are:

```
dotnet publish src/Udu.App -p:PublishProfile=Package
```

## The desktop app

```
dotnet run --project src/Udu.App
```

Press **Check my PC**. The results are grouped by what needs your attention, and every button shows which site it
opens. The check only reads, and needs no administrator rights.

Where a manufacturer lists a direct file that programs may download, there are two more buttons:

- **Download now** saves the driver in your download folder, in a folder of its own.
- **Download and install** does the same and then opens the manufacturer's own installer. Windows asks you first, and
  nothing installs silently.

A file is kept only if it comes from the manufacturer's own site, matches the size and SHA-256 that the manufacturer
lists, and carries the manufacturer's valid digital signature. Today this covers Dell and Lenovo PCs. For other
products the download starts on the manufacturer's page, which the app opens.

It follows the light, dark and high-contrast themes and the text size set in Windows, and works with a keyboard and a
screen reader.

## Scan your PC on the command line

`udu scan` lists each part of your PC, each plug-in device and the driver it uses. It only reads, and
needs no administrator rights.

`udu scan --save scan.json` also saves the result. Serial numbers, Bluetooth addresses and names you
may have chosen, such as a phone's name, are left out.

## Find drivers

`udu check` shows, for each part and plug-in device, where the manufacturer offers its drivers. Parts built into
the PC go to the PC or motherboard maker, or to the maker of the chip when that has the better page. Every link leads to a manufacturer's
own site, except the search described below. The full list is in [`manufacturers.json`](src/Udu.Core/Data/manufacturers.json).

What it can tell you about graphics drivers:

| Maker | Result |
| --- | --- |
| AMD | The page for your exact product, whether a newer version exists, and whether AMD has stopped updating it |
| Intel | The download page for your generation of graphics, and whether Intel has stopped updating it |
| NVIDIA | The driver page and your version in NVIDIA's numbering. NVIDIA's terms do not allow programs to look up more |

When the address of a product's own page cannot be worked out, there is also a link that searches for the product on
the manufacturer's site only and opens the first result. The search runs in your browser through DuckDuckGo, and only
when you open the link. It sends the product's name, never anything else about your PC.

And for complete PCs:

| Maker | Result |
| --- | --- |
| Dell, Lenovo | The exact driver for your model, part and version of Windows, with a download link, and whether it is newer than yours |
| HP | The driver page and the model to look for. HP's terms do not allow programs to look up more |
| Others | The driver page and the model to look for |

For custom-built PCs:

| Motherboard | Result |
| --- | --- |
| ASUS, MSI, ASRock | Your motherboard's own driver page. Their terms do not allow programs to look up more |
| Gigabyte | Your motherboard's own driver page for most boards with a Z690, B760, X870 or B850 chipset. For others, a search, because their addresses need a revision number that boards do not report |

Each part gets one manufacturer. Parts of the board go to the board's maker. In a desktop, current Intel Wi-Fi,
Bluetooth, wired internet and chipsets go to Intel instead, and AMD chipsets to AMD, because those companies have a
page for just that driver. Laptop makers customise drivers, so there only the graphics go to the chip maker. When the
result is not certain, **More links** has the other places to look. ASMedia, MediaTek and Qualcomm leave drivers to
the maker of the board, so they are not among them.

Dell's and Lenovo's lists of drivers are kept in `%LOCALAPPDATA%\UniversalDriverUpdater\Catalogs`, so that a second
check downloads only what has changed. You can delete that folder at any time.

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

The code is public, and you may use, change and share it for any noncommercial purpose, under the
[PolyForm Noncommercial License 1.0.0](LICENSE). Selling it, or any other commercial use, needs permission from
Dominic Caulfield-Duverger.

The download also contains .NET and lists of hardware names, which keep [their own licences](docs/licences/README.txt).
