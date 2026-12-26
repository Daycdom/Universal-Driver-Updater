# Sprint 8 test report: Download and install

Date: 2026-12-26. Result: **passed**, except that no driver was installed on a real PC.

Tested on GitHub-hosted machines ([passing run](https://github.com/Daycdom/Universal-Driver-Updater/actions/runs/51921914686)) and on a custom-built Windows 11 desktop.

## Stories

| Story | Evidence |
| --- | --- |
| Download a driver with one button | Two real drivers, one from Dell and one from Lenovo, were downloaded on Windows and passed every check. The button appears only where the manufacturer lists a direct file with its size and SHA-256 |
| Protection from a wrong or altered file | A file is kept only if it comes from the manufacturer's own site, has the listed size and SHA-256, and carries the manufacturer's own valid signature. Every other case is tested and leaves nothing behind |
| Install after the download | The manufacturer's own installer opens after Windows has asked. Nothing installs silently. Tested with a stand-in, not with a real installer |
| Other manufacturers' products | The app opens the product's or driver's own page and says that the download starts there |

## How many drivers this covers

- Dell: all 2,117 drivers listed for 30 models, chosen at random from Dell's 1,779, have what is needed to check them.
- Lenovo: all 158 drivers that were read from the lists of 12 models have it too.
- Other manufacturers do not publish direct files with this information in a form that programs may use. Results for a
  PC that was saved in a file never have the buttons, because its drivers must not go on another PC.

## Brands that nobody here owns

Eighteen simulated PCs, from Acer, ASUS, MSI, HP, Samsung, Microsoft, Razer, Gigabyte, LG, Huawei, Dynabook, Toshiba,
Framework, Gateway and Supermicro, were checked with an Intel and an AMD set of parts, and three more from makers
that are not in the list. So was every plug-in brand in the list. Each part went to the right manufacturer. This does
not show that a manufacturer's page is any good, and **no real PC from any of these makers, or from Dell or Lenovo,
has been tried**.

## One manufacturer per part

Each part now names one manufacturer, and a menu with more links holds the other places to look. On the real PC, the
board's parts went to Gigabyte, and Wi-Fi, Bluetooth and the chipset to Intel's page for just that driver. Wired
internet went to Gigabyte, because its chip is from Realtek. The menu worked with the mouse and with the keyboard.

## Test gate

| Check | Result |
| --- | --- |
| Automated tests on Windows | 670 passed, none failed. The core has 90.99% of its lines covered, the manufacturer modules 98.1% |
| Live tests of links and downloads | 75 passed. Some manufacturers refuse automated visits, so their pages are reported as not proven |
| Bad input and failures | Tested: a wrong size, wrong checksum, wrong or missing signature, an unofficial redirect, a stopped and an interrupted download, and a full disk |
| Safety | A file is opened only after every check, and cannot be changed between the check and the opening |
| Real PC | All 745 tests passed there. 43 parts checked. As expected, no part of that PC offers a direct download |
| Open bugs that give a wrong driver, a wrong "none available" or a crash | None known |

## Not tested

- A real installer, and a download with the app's own buttons
- A real Dell or Lenovo PC
- A screen reader and the light theme in the real app
