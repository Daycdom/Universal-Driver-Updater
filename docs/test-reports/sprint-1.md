# Sprint 1 test report: Foundation

Date: 2026-12-26. Result: **passed**.

Tested on a GitHub-hosted Windows machine ([passing run](https://github.com/Daycdom/Universal-Driver-Updater/actions/runs/51902021626)).

## Stories

| Story | Evidence |
| --- | --- |
| The solution builds with no warnings | Warnings are treated as errors, and the build passed |
| Every push is built and tested on Windows | A deliberately failing test on a temporary branch [turned the build red](https://github.com/Daycdom/Universal-Driver-Updater/actions/runs/51902022475) |
| A failed check can never become "none available" | Tested for every failure reason, with and without an installed driver |
| The README steps work on a clean machine | The Windows machine started from a fresh copy. The build and test commands ran in Release mode, and the built `udu` program was run directly instead of with `dotnet run` |

## Test gate

| Check | Result |
| --- | --- |
| All automated tests pass on Windows | Passed, 68 tests |
| At least 90% of core lines covered | Passed, enforced by the build |
| Bad input | Passed: missing values, malformed and oversized versions, very long names |
| Failures (no internet, timeouts, changed pages) | Does not apply yet: nothing uses the network. How each failure is reported is tested |
| Link safety | Partly applies: non-HTTPS and disguised links are refused. The official-site list and redirects come in sprint 3 |
| Scan compared with Device Manager on a real PC | Does not apply yet: the scan is sprint 2 |
| No open serious bugs | None known |

The desktop app project was built but its placeholder window was not opened.
