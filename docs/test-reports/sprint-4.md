# Sprint 4 test report: Graphics

Date: 2026-12-26. Result: **passed**, except the real PC check, which has not been run yet.

Tested on GitHub-hosted machines ([passing run](https://github.com/Daycdom/Universal-Driver-Updater/actions/runs/51913929616))
and against AMD's live site.

## Stories

| Story | Evidence |
| --- | --- |
| Test NVIDIA's lookup service and review its terms | The service works, but NVIDIA's terms (section 3.2 f) do not allow programs to read its site. Dominic chose to link to the driver page instead |
| NVIDIA users get the newest driver | **Changed by that choice.** They get the official page, their card's name and their version in NVIDIA's numbering. The program cannot say whether a newer one exists |
| AMD users reach their product's page | Live checks: RX 7900 XTX has a newer version, R9 270 and HD 5870 are final, HD 2600 PRO has none for Windows 10 or 11 |
| Intel users reach their product's page | Tested by name for graphics from 4th generation Core to Arc. 4th to 6th generation show as final, as Intel states |
| Version numbers can be compared | Known NVIDIA pairs match. AMD's own version is read from Windows, where its driver records it |

## Test gate

| Check | Result |
| --- | --- |
| All automated tests pass | Passed: 429 on Windows, and 64 live tests |
| At least 90% of lines covered | Passed: core 92%, manufacturer modules 99% |
| Bad input | Passed: unknown cards, vague names, 32-bit Windows, missing versions |
| Failures | Passed: no connection, refused, missing and changed pages. Each gives "could not check" |
| Link safety | Passed: a link to another site inside AMD's list is blocked |
| Run on a real PC | **Not done** |
| No open serious bugs | None known |

When AMD's page for a product lists no drivers, the program first proves that it can still read the page of a
current card. So a change to AMD's site cannot turn into a wrong "none available".

## Known limits

- AMD's version is recorded only by AMD's own driver package. Without it, the program links to the right page and
  does not guess whether there is an update.
- AMD chipset drivers get a link to the right page, without a version check.
- Intel's site turns programs away, so there is no version check. The five Intel pages were read another way on
  the day of this report.
- Intel says that its final drivers for 4th to 6th generation graphics have known security problems and advises
  people to stop using them. The program does not repeat that warning yet.
- Graphics from 1st to 3rd generation Intel processors lead to Intel's general download page.
- NVIDIA is left out of the automatic link test, so its link must be checked by hand.
