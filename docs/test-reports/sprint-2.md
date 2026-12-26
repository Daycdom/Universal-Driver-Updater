# Sprint 2 test report: Hardware scan

Date: 2026-12-26. Result: **passed**.

Tested on a GitHub-hosted Windows machine ([passing run](https://github.com/Daycdom/Universal-Driver-Updater/actions/runs/51907212418))
and on one real PC: a custom-built Windows 11 desktop with a Gigabyte Z690 motherboard, an Intel processor and
an AMD graphics card.

## Stories

| Story | Evidence |
| --- | --- |
| Every device is listed with its driver version | Devices, versions, providers and problem codes match Windows' own records on both machines |
| No administrator rights are needed | A standard user got the same result on the test machine. The real PC scan was not elevated |
| The PC and motherboard are shown | Correct on the real PC. Placeholder text is treated as unknown |
| Missing drivers are flagged | Two Intel motherboard parts without drivers were found on the real PC |
| A scan can be saved without serial numbers | A saved scan reads back the same groups. No personal data was found in the real PC's file |
| Each part is on its own line, by type | Tested with sample devices for every type |
| Each plug-in product is one item | Correct on the real PC for a mouse, keyboard, headset, printer, audio interface, controller and two monitors |

## Test gate

| Check | Result |
| --- | --- |
| All automated tests pass on Windows | Passed, 252 tests. The real PC ran the 33 Windows tests on the final code |
| At least 90% of core lines covered | Passed, 94% |
| Bad input | Passed: damaged values, damaged and shortened files, unknown devices, hidden characters, very long names |
| Failures | Passed: a device unplugged during the scan, a failed system query, unreadable files. Nothing uses the network yet |
| Link safety | Does not apply yet: the scan has no links |
| Scan compared with Device Manager on a real PC | Passed after the fixes below |
| No open serious bugs | None known |

## Problems the real PC showed, now fixed

- Disabled devices were reported as working.
- Some products had vague names. A mouse was called "USB Receiver" and a phone "Headset Gateway".
- One audio interface appeared as two products.
- Virtual devices made by programs looked like real hardware.
- A network scanner was hidden.
- A saved scan grouped some Bluetooth entries differently from the live scan.

## Known limits

- Tested on one real PC. No laptop, no branded PC and no Windows 10 PC has been tried.
- That PC has no real BIOS or motherboard serial number, so leaving those out was not proven there. The scan
  never asks Windows for them.
- Saved scans use the driver's own description instead of the name on screen, so some products have a less
  helpful name in the file. The hardware IDs needed to find a driver are kept.
- A lighting controller on the motherboard lists its two functions as separate lines.
