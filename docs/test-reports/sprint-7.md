# Sprint 7 test report: Desktop app

Date: 2026-12-26. Result: **passed**, except the checks by hand that are listed as not done.

Tested on GitHub-hosted machines ([passing run](https://github.com/Daycdom/Universal-Driver-Updater/actions/runs/51920809239)) and once on a real PC: a custom-built Windows 11 desktop with
a Gigabyte Z690 motherboard, an Intel processor and an AMD graphics card. The first trial led to the fixes below. The
fixed version then ran there too, from the command line. No drivers were installed and no settings were changed.

## Stories

| Story | Evidence |
| --- | --- |
| Check a PC with one button | The app checked the real PC, and the same check from the command line took 1.1 seconds for 42 parts |
| Results grouped by what needs attention | Missing drivers and faults come first, and parts that need nothing are hidden until asked for |
| Every link shows where it leads | Each button names the site. Links open in the browser |
| Usable by keyboard and with a screen reader | Tested automatically. **Nobody has tried it with Narrator yet** |
| Links lead to the exact product or driver (added during the sprint) | Current Intel Wi-Fi, Bluetooth, wired internet and chipset parts in a desktop lead to that driver's download page. Gigabyte boards with a Z690, B760, X870 or B850 chipset lead to their own page. Other products get a search of the manufacturer's site that opens the first result |
| The port of a USB device that fails (added during the sprint) | Its number was read on the real PC and matched in three places. Windows does not know which physical socket it is |

## The seven problems from the last real PC check

All seven fixes passed on the real PC.

## Found in this trial and fixed

| Problem | Now |
| --- | --- |
| The main button had black text on dark blue, a contrast of 2.8 to 1, and a stray underscore | A test in light and dark requires at least 4.5 to 1 and the right words |
| The processor was shown as "Not working" because one small chipset entry was waiting for another device | That entry has its own line, with the reason |
| A device that did not work also said "Nothing to download" | It says only what is wrong and what to try |
| A device was named only "HID Device" | Its maker is added to the name |
| The command line grouped results differently from the app | Both use the same groups |

## Test gate

| Check | Result |
| --- | --- |
| All automated tests pass | Passed: 566 on Windows, and 75 live tests |
| At least 90% of lines covered | Passed: core 90%, manufacturer modules 98% |
| Bad input | Passed: names that try to change the search or its site |
| Link safety | Passed: every other link must be on the manufacturer's own site. The search is limited to that site, and a test proves that a device's name cannot change that |
| Run on a real PC | Passed: 550 tests and a full check with the fixed version. The processor, the USB port and the direct links are right. **The fixed window has not been looked at there** |
| No open serious bugs | None known |

## Known limits

- Going to the first search result relies on a documented feature of DuckDuckGo. It was tried once, for a Canon MX490
  printer, and opened that printer's own page. If it stops working, the user sees the results from the manufacturer's
  site instead.
- The search opens a page but cannot read it. Canon's page says that the MX490 gets no more updates, and the app does
  not know that.
- Intel's pages and Gigabyte's board pages were read another way on 2026-12-26, because both sites turn programs away.
  The app cannot tell whether those drivers are newer than the installed ones.
- "Download now" appears only where a manufacturer publishes a direct file: Dell and Lenovo PCs.
- Not tried by hand: the light theme, a narrow window, large text, Narrator and the Stop button.
