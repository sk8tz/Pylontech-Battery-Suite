# Pylontech Battery Suite — .NET 10 / Avalonia

A modern, cross-platform app that **consolidates two tools** for Pylontech US2000C / US3000C
battery packs into one Fluent-themed application:

1. **Firmware Updater** — a rewrite of the original **Update Tool V1.0.9** (`BatteryView`,
   .NET Framework 4.5.2 WinForms) that flashes firmware over the serial console via XMODEM.
2. **Battery Monitor** — a port of the ESP8266 **Pylontech-Battery-Monitoring** project: it
   polls the console `pwr` command, shows a live dashboard (SOC, power, current, voltage,
   temperature, per-pack health), exposes the same JSON, runs arbitrary console commands, and
   optionally republishes to **MQTT**.

Both tools share **one** serial/console connection (`ConnectionService`) exposed by a single
connection bar — connectivity lives in exactly one place. The app targets **.NET 10** and
**Avalonia UI 12** styled with **[Huskui.Avalonia](https://github.com/d3ara1n/Huskui.Avalonia)**
(Radix **Sky** accent, native Skia rendering), so one codebase runs on **Windows, Linux, macOS,
Android and iOS**, using only trusted open-source libraries — **no COM interop, no Excel**; data
exports to **CSV + JSON**.

## Screenshots

| Monitor dashboard | Trend overlay chart |
|---|---|
| ![Monitor dashboard](docs/monitor.png) | ![Overlay chart](docs/chart-overlay.png) |

| Navigation (expanded / collapsed) | Dark mode | Localization (中文) |
|---|---|---|
| ![Navigation](docs/navigation.png) | ![Dark mode](docs/dark-mode.png) | ![Localization](docs/localization-zh.png) |

> Screenshots are captured against the built-in **Demo: UP5000** emulator — no hardware required.

### Shell & navigation
A Huskui `AppWindow` with a **top menu** (File / View / Help), a **simple left navbar**, and the
shared connection bar. Four pages:

| Page | What it does |
|------|--------------|
| **Firmware update** | select `.bin`/`.zip`, flash via XMODEM, EEPROM clear, progress, device info, log |
| **Monitor** | live `pwr` dashboard (SOC/power/current/voltage/temp/health), per-pack table, a **Trend** view with a **Chart/Table toggle** — a native time-series chart (single metric, or **overlay** "Power + Current"/"All" with a legend and **time-axis labels**) or a grid, plus JSON, **CSV time-series logging**, MQTT |
| **Cells** | per-pack detail: per-cell voltages/temperatures via `bat N` with **balance (max−min) delta**, plus **State-of-Health % and cycle count** via `soh` |
| **Console** | live terminal + arbitrary command passthrough, with command IntelliSense + one-tap buttons for `pwr` / `bat` / `soh` / `stat` / `info` / `log` / `time` / `pwrsys` / `help` |
| **BMS (RS485)** | the V2.8 **binary protocol** — cell analogs, **cycle count**, **capacity**, charge/discharge **limits** and management flags (charge/discharge enable, charge-immediately, full-charge request) |

The connection bar has a **link-mode** selector: *Console* (firmware update + pwr/bat/soh text) or
*Protocol* (the binary RS485/RS232 BMS protocol). One shared connection, two protocols.

### Built-in battery emulator (no hardware needed)
The serial port list includes **Demo: UP5000 / US3000C / US2000C / US5000** entries. Selecting one
connects to an in-app simulator that answers **both** the text console (`info`/`pwr`/`bat`/`soh`) and
the binary RS485 frames (`0x42`/`0x47`/`0x92`/`0x51`/`0x93`) with realistic, time-varying data
(charge/discharge sine), so the whole app — including Monitor time-series + CSV logging and the BMS
page — can be exercised end-to-end with no battery attached.

Notifications use Huskui **growls/toasts** ("snacks") for connect/flash/alarm events.

### UX
- **Color-coded, mobile-style dashboard** — each metric (SOC, power, current, voltage, temperature,
  packs, health, cycles, capacity, cell-Δ) has its own vibrant colour on the value, icon and a tinted
  card, defined in `Assets/Palette.axaml`. Coloured nav icons too.
- **Icons throughout** (FluentIcons) — nav, menu, tiles, headers, buttons, the connection bar.
- **Subtle animations** — cross-fade page transitions and a gentle hover-lift on dashboard tiles.
- **Command IntelliSense** — the Console input is an `AutoCompleteBox` suggesting the known console
  verbs (`pwr`, `bat N`, `soh`, `stat`, `info`, `unit`, `sysinfo`, `time`, `log`, `pwrsys`, `help`).
- **Bottom toolbar** (connection status + refresh / open-logs / theme / about) and **per-item copy**
  buttons on the log, terminal and JSON — layout cues taken from a reference assistant UI.

| Original | This port |
|----------|-----------|
| .NET Framework 4.5.2, WinForms (Windows only) | .NET 10, Avalonia 12 + Huskui (5 platforms) |
| `Microsoft.Office.Interop.Excel` export | CSV + JSON (`System.Text.Json`) |
| `System.IO.Ports` + `AutoResetEvent` blocking | `ISerialTransport` + async/await |
| XML configs (`ConnConfig.xml`, `UpdateConfig.xml`) | clean JSON config (`config/pylon-config.json`) |
| Blocking `BackgroundWorker` message pump | `FirmwareUpdater` async state machine |

## Solution layout

```
Upgrade .NET 10/
├─ PylonUpdater.sln
├─ publish.ps1                      # build/publish per-platform or all
├─ config/pylon-config.json         # ported US2000C/US3000C defaults
├─ src/
│  ├─ PylonUpdater.Core/            # platform-neutral protocol (no UI, no serial impl)
│  │  ├─ Protocol/   Crc16, XmodemFrame, XmodemImage   (faithful, bit-exact port)
│  │  ├─ Transport/  ISerialTransport, MonitorOnlyTransportFactory
│  │  ├─ Config/     UpdateConfig, ConnectionConfig, BoardBinRule, PylonConfig
│  │  ├─ Devices/    DeviceInfo, FirmwareImageSelector
│  │  ├─ Monitoring/ PylonBattery, BatteryStack, PwrParser, Cell, BatParser, MqttPublisher, JSON
│  │  ├─ Services/   ConnectionService (the one connection), PylonConsole, FirmwareUpdater, BatteryMonitor
│  │  ├─ Logging/    SessionLogger, MonitorCsvLogger (CSV time-series)
│  │  └─ Localization/ Localizer (en, zh)
│  ├─ PylonUpdater.Serial/          # System.IO.Ports transport (desktop: Win/Linux/macOS)
│  ├─ PylonUpdater.App/             # Avalonia 12 + Huskui UI (MVVM): Shell/Update/Monitor/Cells/Console views
│  ├─ PylonUpdater.Desktop/         # Windows/Linux/macOS head (self-contained single-file)
│  ├─ PylonUpdater.Android/         # Android head (monitor-only)
│  └─ PylonUpdater.iOS/             # iOS head (monitor-only)
└─ tests/
   └─ PylonUpdater.Core.Tests/      # xUnit parity tests (CRC, XMODEM, config, selection)
```

## Platform support for flashing

Flashing needs raw serial access, which only desktop OSes provide:

| Platform | UI | Firmware flashing |
|----------|----|-------------------|
| Windows / Linux / macOS | ✅ Fluent | ✅ via `System.IO.Ports` |
| Android | ✅ Fluent | ⛔ monitor only (no raw serial) |
| iOS | ✅ Fluent | ⛔ monitor only (no raw serial) |

On mobile the app runs in **monitor mode**: the UI loads, ports list is empty, and
Connect/Program are disabled (`MonitorOnlyTransportFactory`). The transport is abstracted
behind `ISerialTransport`, so an Android USB-OTG or network-bridge transport can be added
later without touching the core or UI.

## Build & run

Prerequisites: **.NET 10 SDK**. For mobile: `dotnet workload install android` (and `ios`,
on macOS).

```powershell
# run the desktop app
dotnet run --project src/PylonUpdater.Desktop

# run the parity tests
dotnet test tests/PylonUpdater.Core.Tests
```

## Publish

`publish.ps1` builds self-contained, single-file desktop executables (the .NET runtime is
bundled — no install required on the target machine):

```powershell
./publish.ps1 win        # Windows x64  -> one self-contained PylonUpdater.exe
./publish.ps1 linux      # Linux x64    -> one self-contained binary
./publish.ps1 osx        # macOS arm64  -> one self-contained binary
./publish.ps1 desktop    # win + linux + osx
./publish.ps1 android    # APK (needs the android workload)
./publish.ps1 ios        # .ipa (needs macOS + the ios workload)
./publish.ps1 all        # everything available on this machine
```

Artifacts land in `./artifacts/<rid>/`.

## Configuration

`config/pylon-config.json` carries the ported Pylontech values (device→board→bin rules, bin
offsets, baud, console handshake commands, regex flags). It is loaded at startup from the
app folder; if absent, built-in defaults (`PylonConfig.Default()`) are used, so the app drives
real hardware out of the box. Edit the JSON to add devices/boards or tune timeouts.

## Protocol fidelity

The transfer layer is a faithful, test-verified port of the original:

- **CRC-16/MODBUS** (init 0xFFFF) — verified bit-exact against an independent bitwise
  reference in `Crc16Tests`.
- **1K-XMODEM** (1024-byte data + CRC-16) and **128-XMODEM** (128-byte data + additive
  checksum), `0x1A` (SUB) padding, packet-number complement, lead byte `0x01` — as the original.
- Bootloader handshake (`C` + `NAK`×3), per-packet ACK/NAK retry up to `ResendCount`, `EOT`,
  post-update console re-entry, optional EEPROM clear and barcode write.

## Model compatibility

The default protocol is tuned for the **UP5000** (`DefaultModel` in the config; its firmware rules
are matched first), and the same console family also covers **US2000 / US2000B / US2000C / US3000 /
US3000C / US5000 / UP2500** and similar. The console handshake and commands are
**config-driven** (`config/pylon-config.json`: `ConnectCommands`, baud, info regexes), and the
monitoring parsers use **positional tokenisation** rather than fixed character offsets, so they
tolerate the differing column widths between firmwares. Force-series (high-voltage) consoles use a
slightly different command set (`sysinfo` / `unit`) — those commands are available from the Console
page, and the connect commands can be adjusted in the config. Firmware-update device/board → bin
rules for every model live in the same config and are matched at flash time.

## Battery monitoring (ported from Pylontech-Battery-Monitoring + the wider ecosystem)

Metrics and commands were cross-referenced against the community tools (python-pylontech,
ioBroker.pylontech, the Home Assistant / ESPHome integrations, the node-red console reader, etc.).
Beyond the original `pwr` dashboard, the suite adds **per-cell data** (`bat`, incl. capacity in Ah),
**State-of-Health status** (`soh`), and centralises every diagnostic command on the Console page —
all over the single shared connection, with no duplicated connectivity.

The `pwr`, `bat` and `soh` parsers are **validated in unit tests against a real UP5000-family console
capture** (firmware 2025-03): the output is single-space-delimited (not fixed-width) and carries an
extra `LC.St` column, and `soh` reports `Battery Voltage SOHCount SOHStatus` (a status + counter, not a
percentage). The parsers handle all of this.

The **Device info** page polls `pwr` on a configurable interval and parses it into a
`BatteryStack`, faithfully reproducing the ESP8266 firmware:

- Per-pack fields read from the fixed-width `pwr` columns (voltage, current, temperatures,
  cell volt lo/hi, base/volt/curr/temp states, SOC) — verified in `MonitoringTests` by
  building rows at the exact column offsets.
- Stack aggregation rules: SOC = lowest (or average while all charging), temperature =
  warmest cell if > 15 °C else coldest, base state Charge/Dischg/Idle/Balance/Alarm!.
- `getPowerDC` (W) and the Sofar ME3000SP AC-loss model `getEstPowerAc`.
- JSON identical in shape to the original `/jsonOut` endpoint (`BatteryStack.ToJson()`).
- A console passthrough (the old `/req` page) to send any command and read the response.
- Optional **MQTT** publishing (`MQTTnet`) of `soc`, `temp`, `estPowerAC`, `battery_count`,
  `base_state`, `is_normal` plus an availability last-will — same fields, thresholds and
  every-20th-force cadence as `pushBatteryDataToMqtt`.

Monitoring needs serial access, so like flashing it is **desktop-only**; on mobile the page
loads but cannot connect.

## Logs

Each run is appended to `Documents/PylonUpdater/logs/update-log.csv` and written as an
individual JSON record under `logs/sessions/`. A live serial terminal and an event log are
shown in the app.
```
