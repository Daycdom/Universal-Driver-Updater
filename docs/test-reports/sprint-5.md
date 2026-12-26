# Sprint 5 test report: PC makers

Date: 2026-12-26. Result: **passed**. The fixes made after the real PC check have not been run on that PC again.

Tested on GitHub-hosted machines ([passing run](https://github.com/Daycdom/Universal-Driver-Updater/actions/runs/51915930875))
and against Dell's and Lenovo's live catalogs.

## Stories

| Story | Evidence |
| --- | --- |
| Download the catalogs and review their terms | Shortened Dell catalogs and original Lenovo files are test data. Dell's and Lenovo's terms do not rule out this use (Lenovo's rule out high volumes). HP's do not allow programs to gather data from its sites |
| Dell and Lenovo owners get drivers for their exact model and Windows version | Live checks of four models each. Three from each maker have a driver to offer. OptiPlex 755 and ThinkPad T61 (7661) are too old for Windows 11, and the result says that none is offered |
| HP owners | **Changed.** Dominic chose to link to HP's driver page. HP owners get the page and the model to look for, and the program makes no connection to HP |
| No full download on every run | Tested: a second run downloads nothing, and after two days only the index is downloaded again. Damaged copies are replaced |

## Test gate

| Check | Result |
| --- | --- |
| All automated tests pass | Passed: 478 on Windows, and 70 live tests |
| At least 90% of lines covered | Passed: core 91%, manufacturer modules 98% |
| Bad input | Passed: 3,000 damaged cabinet files, unknown models, odd model names, other versions of Windows |
| Failures | Passed: no connection, missing and changed catalogs, a file that does not match its checksum. Each gives "could not check" |
| Link safety | Passed: links to another site inside a catalog are blocked |
| Run on a real PC | Done on a custom-built desktop with the code from sprint 4, before the fixes below. No Dell, HP or Lenovo PC was available |
| No open serious bugs | None known |

The first run failed because a sample file was missing from the repository. It was added, and the next run passed.

## Found on the real PC, and fixed

| Problem | Now |
| --- | --- |
| A network scanner from HP was sent to the motherboard's maker | Goes to HP |
| An Alienware USB device had no known maker | Goes to Dell |
| A monitor showed the version of a control program | Shows the version of its own driver |
| A printer showed the version of its fax driver | Shows the version of its printer driver |
| A USB device that had failed was shown as needing nothing | Listed first, under "Not working" |
| "Generic Monitor (BenQ LCD)" was given as the name to look for | Asks the user to read the model on the label |
| Two parts were called only "Unknown device" | Named: Intel Serial IO GPIO controller and Intel HID Event Filter |

Each has an automated test.

## Known limits

- The program needs .NET 10, which most PCs do not have. The release must include it.
- When a catalog does not list a part, the program says that the PC maker offers nothing for it. A driver that is
  on the maker's site but not in its catalog would be missed.
- Some audio chips, on the SoundWire connection, are not matched yet. They get the driver page instead.
- Lenovo has no page for each driver of its consumer models, so those show the general page beside the download.
- HP and HyperX are left out of the automatic link test, so their links must be checked by hand.
