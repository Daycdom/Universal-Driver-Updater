# Sprint 9 test report: Release

Date: 2026-12-26. Result: **version 0.9.0 is published as a beta**. Version 1.0 waits for trials on more PCs.

## Stories

| Story | Result |
| --- | --- |
| One download | One file of about 66 MB. It started, checked the PC and closed on Windows Server 2022 and 2025 with .NET hidden, and on a Windows 11 desktop that does not have the version of .NET the app uses. There the window appeared in under a second |
| Code signing | Decided: unsigned for now, at no cost. Windows can warn people who download it, and the user guide explains what to do |
| User guide and privacy note | Written. The note lists each site that is contacted during a check and what it can learn |
| Licences | The app is free for noncommercial use (PolyForm Noncommercial 1.0.0), and everything else in the download may be passed on with it. A few files from Microsoft stay under Microsoft's own terms. The notices are part of the release, and the build stops if a part with an unchecked licence is added |
| Trials on real PCs | One of three: the custom-built desktop. A laptop and an older PC are still to do |
| Publish version 1.0 | Waits for those trials. The beta was approved first |

## Not tested

- Windows 10 itself. Windows Server 2022 is closely related to it, but not the same
- A copy downloaded with a browser, where Windows shows its warning
- Any laptop, and any real PC from the makers named in the release notes
- A real driver installer opened from the app
- A screen reader
