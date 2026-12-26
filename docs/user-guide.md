# User guide

## Start it

1. Download `UniversalDriverUpdater.exe` from the
   [latest release](https://github.com/Daycdom/Universal-Driver-Updater/releases/latest). It is one file. There is
   nothing to install, and it needs no other software.
2. Open it. It runs on 64-bit Windows 10 and 11 and needs no administrator rights.
3. Press **Check my PC**.

The app has no digital signature yet, so Windows may say **Windows protected your PC** when you first open it. If you
downloaded it from the page above, choose **More info**, then **Run anyway**. Do not do that for a copy from anywhere
else. To be sure that the file is complete and unchanged, run `Get-FileHash UniversalDriverUpdater.exe` in PowerShell and
compare the result with `SHA256.txt` on the release page. On PCs with Smart App Control, Windows 11 can block unsigned
apps completely.

To remove it, delete the file, and the folder `%LOCALAPPDATA%\UniversalDriverUpdater` if you like.

## Read the results

The parts that need your attention come first. Parts with nothing to do are hidden until you tick the box.

| Group | What to do |
| --- | --- |
| No driver installed | The part probably does not work. Get its driver from the page shown |
| Not working | Windows reports a problem. The driver may help, but the cause can also be the part or its cable. For USB, the port is shown |
| Update available | The manufacturer lists a newer version than yours. If everything works well, there is no hurry |
| Look on the manufacturer's page | The app cannot compare versions here. Look for the part or model named in the result |
| Could not check | A site did not answer. Check your internet connection and try again |
| No newer driver offered | The manufacturer has stopped updating the part or offers no driver for it, which is common for older products |
| Nothing to do | The driver is up to date or built into Windows |

## Get a driver

Each result names one manufacturer, and each button shows which site it opens.

- **Open** goes to the manufacturer's page for your product or driver.
- **Find its page** is there when the app cannot work out the address of that page. It searches the manufacturer's own
  site in your browser and opens the first result. Check that the page is for your product.
- **☰ More links** has other places to look when the first one does not have the driver, for example the maker of the
  chip.
- **Download now** saves the driver in your download folder.
- **Download and install** does the same, then opens the manufacturer's own installer. Windows asks you first, and you
  can still stop in the installer.

The two download buttons are there only for Dell and Lenovo PCs. Other manufacturers do not let programs fetch their
files, so there the download starts on their page.

## Before you install a driver

- Install one driver at a time, and restart the PC if the installer asks for it.
- A laptop's graphics and touchpad drivers are often made for that model. If the laptop maker offers one, prefer it.
- Did it make things worse? In Device Manager, open the part, then **Driver**, then **Roll Back Driver**.

## Good to know

- Windows on Arm can start the app, but the app has not been tried there.
- The app does not check for new versions of itself.
- The app is free for noncommercial use. Its [licence](../LICENSE) does not allow selling it.
- What it sends, and to whom, is in the [privacy note](privacy.md).
