# Known limitations

**Verification**
- Runs on Windows, but not every reading has been checked against the hardware checklist. CI's smoke test loads
  the pages on a runner without USB hardware.
- Event parsing is tested with synthetic XML, not captured events.

**Devices and topology**
- Past devices are those Windows still has a device node for, plus those this application saw earlier.
  `MountedDevices`, past drive letters, remote computers and offline hives are not read.
- Interfaces of a composite device appear as separate rows.
- Only the first configuration's descriptors are read, and no string descriptors.
- "Max power" is the raw descriptor field.
- Hubs are not refreshed on the Topology page unless a change is recorded or you press Refresh.

**Interface**
- Column choice and sort order are not saved between runs. Export follows the column choice, not the sort order.
- Correlations between instances are stored but not shown.
- Only the findings of the current diagnostics run are listed.
- The builds are for x64 Windows only.

**Storage and speed**
- At most 10,000 records per channel are read, newest first.
- The speed test is sequential only, in 1 MiB blocks, on one file. A drive's own cache can still raise results.
- If the drive is removed during a test, the temporary file may remain. Its name starts with
  `openusbstudio-speedtest-`.

**Release**
- No installer and no code signing. The elevated helper is only as trustworthy as the folder the program is in.
