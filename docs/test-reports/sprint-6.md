# Sprint 6 test report: Motherboards and plug-in devices

Date: 2026-12-26. Result: **passed**, except the real PC check, which has not been run for this sprint.

Tested on GitHub-hosted machines ([passing run](https://github.com/Daycdom/Universal-Driver-Updater/actions/runs/51916950094)).

## Stories

| Story | Evidence |
| --- | --- |
| Research the ASUS, MSI, Gigabyte and ASRock sites | The terms of ASUS, MSI and ASRock rule out robots and data gathering, so the program only makes links and never reads their sites. Gigabyte's terms have no such rule, but its site turns programs away |
| Custom-PC owners reach their motherboard's driver page | Tested by address for three boards from each maker, one of them old. ASUS, MSI and ASRock: the board's own page. **Gigabyte: partly.** Its addresses contain the board's revision, which boards do not report, so owners get the download page and the board's name to look for |
| A separate result for each part of a motherboard | Tested for chipset, wired internet, Wi-Fi, Bluetooth, audio, USB and storage on an Intel board and an AMD board |
| The chip maker's page as a second source | Intel, AMD and Realtek have one. Qualcomm and MediaTek tell users to go to the PC or device maker, and ASMedia's site has no driver downloads, so the program says that they offer none |
| Common accessories reach the right brand | 16 printers, mice, keyboards, headsets and network adapters from 15 brands |

## Test gate

| Check | Result |
| --- | --- |
| All automated tests pass | Passed: 518 on Windows, and 70 live tests |
| At least 90% of lines covered | Passed: core 91%, manufacturer modules 98% |
| Bad input | Passed: missing board names, internal numbers instead of names, names with characters that could change an address |
| Failures | Nothing new: these links need no connection |
| Link safety | Passed: a board's name cannot lead to another part of a site |
| Run on a real PC | **Not done** for this sprint |
| No open serious bugs | None known |

## Known limits

- The program does not check that a motherboard's page exists, because that would mean reading the site. Its
  addresses follow the form that search engines list for these makers. The board's name is always shown too.
- 13 makers' sites turned the automatic link test away on this run, so those links were not proven by it.
- ASUS, MSI and ASRock are left out of the automatic link test. Check their links by hand.
- Plug-in products get their brand's support page and the name to look for, not a page of their own.
