# Data files

| File | Source | Licence |
| --- | --- | --- |
| `pci.ids.gz` | [PCI ID repository](https://pci-ids.ucw.cz/), version 2024.03.31 | GPL 2 or later, or BSD 3-clause. Used here under BSD 3-clause |
| `usb.ids.gz` | [USB ID repository](http://www.linux-usb.org/usb-ids.html), version 2024.03.18 | GPL 2 or later, or BSD 3-clause. Used here under BSD 3-clause |
| `manufacturers.json` | Written for this project | The same as the project |

`manufacturers.json` decides which sites the program may link to. Add a domain only after checking that the
manufacturer owns it. `codes` are the IDs that hardware reports: `pci`, `usb`, `acpi` and `monitor`.
