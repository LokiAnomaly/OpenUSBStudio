# Architecture

| Project | Target | Contents | Depends on |
|---|---|---|---|
| `Core` | net10.0 | Models, identity, evidence, parsers, export, diagnostics, platform interfaces | nothing |
| `UsbIds` | net10.0 | `usb.ids` parser and bundled list | nothing |
| `Persistence` | net10.0 | SQLite schema and repositories | Core |
| `Services` | net10.0 | Inventory, topology, monitor, history, diagnostics, management, speed test | Core, UsbIds |
| `Presentation` | net10.0 | View models, no UI framework | Core, Services, UsbIds |
| `Win32` | net10.0-windows | All P/Invoke | Core |
| `App` | net10.0-windows | Avalonia views and composition | all |

Rules that shape the code:

- Views never call Windows APIs. `Win32` is reached only through interfaces in `Core.Platform`.
- Binary and XML data from devices and logs is parsed in `Core`, with length checks, so it can be tested anywhere.
- Every value keeps its source. A failed read is recorded as failed, not as empty.
- Connection state comes only from a live read. Records from the database alone show "Unknown".
- An observation is stored when something changed; otherwise only the last-observed time moves.
- A storage event is linked to a device by parent ID, then by serial number, with the basis shown.
- The elevated helper is the same program started with `--device-action <action> <instance ID>`.
