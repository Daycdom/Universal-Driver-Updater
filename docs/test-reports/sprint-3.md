# Sprint 3 test report: Manufacturer matching

Date: 2026-12-26. Result: **passed**, with two limits that later sprints must close.

Tested on GitHub-hosted machines ([passing run](https://github.com/Daycdom/Universal-Driver-Updater/actions/runs/51911867160)).
The new matching has not been run on a real PC yet.

## Stories

| Story | Evidence |
| --- | --- |
| Each device shows who made it | PCI, USB, audio, motherboard and monitor codes resolve to names. Unknown ones say so |
| Only official sites are used | Look-alike addresses, other ports, plain HTTP and redirects to other sites are all refused |
| The right manufacturer comes first | Laptops use the PC maker, custom-built PCs the motherboard maker, plug-in products their brand |
| Each of the seven results has its own message | Every message is tested word for word |
| A second source is asked | "None available" appears only when every maker answered. One failed check prevents it |

## Test gate

| Check | Result |
| --- | --- |
| All automated tests pass | Passed: 344 on Windows, and 55 live link tests |
| At least 90% of core lines covered | Passed, over 91% |
| Bad input | Passed: unknown makers, unknown codes, unusual names |
| Failures | Passed: no connection, timeout, unreadable answers. Each gives "could not check" |
| Link safety | Passed, including after redirects |
| Run on a real PC | **Not done.** The real PC's hardware IDs, such as its mouse and monitors, are used as test cases |
| No open serious bugs | None known |

## Manufacturer pages

The list has 52 manufacturers. The live test runs on every push and once a day.

- It found four dead pages (Behringer, Cooler Master, Keychron, Logitech), which were replaced.
- Gigabyte, Supermicro and Apple pages opened but did not lead to downloads, so they were replaced too.
- Thirteen sites, including Dell, Lenovo, Intel and MSI, turn away automated visitors. The test marks them
  "not proven" and does not fail. Eleven of those pages were read another way for this report, some from a stored
  copy. The Gigabyte and Supermicro pages were only seen in search results, so check them by hand.

## Other problems found, now fixed

- A virtual machine was sent to Microsoft's Surface drivers.
- A graphics card's chipset entry could be taken for the motherboard's chipset maker.
- Intel's own code on a built-in chip made it look like a separate card.

## Known limits

- This version gives the manufacturer's driver page and what to look for. It does not know yet whether a newer
  version exists. That starts with graphics cards in sprint 4.
- Products from makers outside the list are named, with a note that their official site is not listed yet.
