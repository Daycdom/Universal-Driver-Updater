# Privacy note

The app has no account, no advertising and no usage statistics. Nothing is sent to the people who make it.

## What stays on your PC

The list of your hardware and drivers is read from Windows and kept in memory. It is saved only when you use
`udu scan --save` on the command line, which leaves out serial numbers, Bluetooth addresses and names you may have
chosen.

## What is sent when you press "Check my PC"

The app reads public lists and pages, the way a browser does. Every site you visit sees your internet address, and the
app also gives its name. In addition:

| Your PC has | The app reads | So the site can tell |
| --- | --- | --- |
| A Dell PC | Dell's list of models, then the driver list for yours, from `downloads.dell.com` | Which Dell model is being checked |
| A Lenovo PC | The driver lists for your model and version of Windows, from `download.lenovo.com` | Which Lenovo model and Windows version |
| AMD graphics or an AMD chipset | AMD's list of products, then the page of yours, from `www.amd.com` | Which AMD product |
| Anything else | Nothing. The app works out the link by itself | Nothing |

Serial numbers, your name and the names of your files are never sent.

## What is sent when you press a button

- **Open** shows a manufacturer's page in your browser. The address can contain the name of your product. From there, the
  manufacturer's own privacy rules apply.
- **Find its page** opens a search through DuckDuckGo in your browser. It sends the product's name and the
  manufacturer's site, and nothing else about your PC.
- **Download now** and **Download and install** fetch the file from the manufacturer. To check its signature, Windows
  may ask the company that issued the manufacturer's certificate whether it is still valid.

## If the app crashes

The app sends nothing itself. Windows may send a crash report to Microsoft, as it does for any program. You control that
in Windows' own privacy settings.

## What is stored

- Dell's and Lenovo's driver lists, in `%LOCALAPPDATA%\UniversalDriverUpdater\Catalogs`
- Drivers that you download, in the folder `Universal Driver Updater` in your download folder

You can delete both at any time.
