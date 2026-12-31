# Testing

## Automated

```bat
dotnet test OpenUSBStudio.sln -c Release
```

CI also publishes both builds and runs `--smoke-test` on each, which loads every page and its data.

## Hardware checklist

Nothing here has been done yet. Use spare devices. **Never test disable or uninstall on your only keyboard or
mouse, or on the system drive.**

| # | Check | Pass when |
|---|---|---|
| 1 | Devices page, standard user | Connected USB devices match Device Manager |
| 2 | Unplug a device, refresh | It shows "Not connected", never "Connected" |
| 3 | Compare Last arrival and Last removal with when you actually plugged and unplugged | Times agree (UTC) |
| 4 | Topology with a hub, a USB 2 and a USB 3 device | Ports and speeds match; compare with USBView |
| 5 | USB 3 device in a USB 2 port, then Diagnostics | `REDUCED_SPEED` appears |
| 6 | Live monitor: plug and unplug ten times quickly | Every change once, window stays responsive |
| 7 | Storage history, standard user and then administrator | Records show, or the channel is reported unavailable |
| 8 | Run `tools\capture-fixtures.ps1` as administrator | XML saved; add it as test fixtures after review |
| 9 | Eject a USB stick with a file open, then closed | Refusal names a reason; then success |
| 10 | Disable and enable a spare device | UAC prompt, correct result, nothing changes on Cancel |
| 11 | Uninstall a spare device, replug it | Confirmation first; Windows installs it again |
| 12 | Speed test, finished and cancelled | Plausible figures; no `.tmp` file left |
| 13 | Light and dark theme, 150 % scaling, minimise to tray | Readable and usable |
| 14 | Devices: double-click a row, and press Enter on one | Inspector opens for that device |
| 15 | Every table: sort by a header, resize, hide columns, scroll sideways | Headers stay aligned with cells |
| 16 | Export, choosing each file type | File has the chosen extension and format |
