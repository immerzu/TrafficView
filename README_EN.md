# TrafficView 1.4.55

TrafficView is a small portable Windows app that shows the current download and upload speed
in a floating window. The window can be placed anywhere on screen or docked to the taskbar.

Features:

- current download and upload speed with ring and segment display
- five display modes: Standard, MiniGraph, MiniSoft, Simple, SimpleBlue
- taskbar integration and free placement on screen
- skin system for the appearance
- data usage: overview, daily and weekly history, CSV export
- separate intranet and internet measurement with automatic classification
- interface in German, English, Russian and Chinese (Simplified)
- portable operation without installation, single active instance
- requires .NET Framework 4.8.1; all data stays next to the EXE

TrafficView allows only one active instance during normal operation. A second launch shows an informational message and keeps the already running instance active.

## Portable -> Portable: keep data-usage history

When unpacking a new portable version and keeping the existing data-usage history, copy these files from the old portable folder into the new portable folder next to `TrafficView.exe`:

- `Verbrauch.txt`
- `Verbrauch.archiv.txt` if present
- all `Verbrauch.archiv.*.txt.gz` files if present
- all `Verbrauch.notgespeichert*.txt` files if present (rescued records that were not imported yet)
- the matching `Verbrauch.notgespeichert*.txt.meta` files if present (transaction data)
- `Verbrauch_Klassifiziert.txt`, `Verbrauch_Klassifiziert.archiv.txt` and all `Verbrauch_Klassifiziert.archiv.*.txt` files if present
- `TrafficView.settings.ini`
- `TrafficView.settings.ini_` if present

This preserves current usage data, archived usage data, compressed monthly archives, open rescue transactions including their metadata, and the saved adapter, calibration, and display settings. The `TrafficView.settings.ini_` file acts as a backup copy of the saved settings.

## Internet usage

Usage recording starts automatically with the existing Windows administrator approval for `TrafficView.Capture.exe`. No activation menu or extra configuration is required. The main app remains unelevated. Recording runs independently of the usage window and the adapter selected for live speed.

Overview, daily/weekly charts and CSV use one monthly Internet snapshot. Total means Internet upload plus Internet download. Weeks run Monday to Sunday, clipped to the current local calendar month; future days stay empty. Charts stack upload/download and show exact byte tooltips. Missing measurements show `–`; measured zero shows `0 B`. Stored data remain visible during capture interruptions.

Only physical LAN/Wi-Fi interfaces are counted. Local subnets, on-link routes, gateways, broadcast, multicast and loopback are excluded. External encrypted VPN envelopes count once; virtual VPN payload interfaces are excluded. Existing classified history and archives remain intact; adapter totals and old intranet values are never reinterpreted as Internet usage. Copy every classified archive when upgrading. A normal shutdown drains and saves the last counters.

Limits: observed frame bytes include protocol/VPN overhead, background traffic and repeated transmissions; universal percentage accuracy is not established. Routed local networks behind a shared gateway cannot always be distinguished from external networks without additional topology information. Bridging/Hyper-V/ICS may leave packets unassignable. Crashes or power loss can lose the final unsent/unsaved interval; completely unwritable storage also prevents rescue files. Packet payloads and endpoint addresses are not persisted by normal recording.

## Taskbar Integration: Toggle Visible Area

When TrafficView is placed on the taskbar, it starts there with only the right side of the display visible by default. If the overlay is dragged left on the taskbar and enough room is available, the full `both sections` view can appear again. Another light drag to the left on the taskbar can switch the taskbar view back and forth between `both sections` and `right only`.

## Taskbar Integration: Local Window Order

In taskbar mode, TrafficView keeps the display locally in front of the current taskbar without using global TopMost or forcing focus. Normal windows, including Windows Explorer and StartAllBack, are not pulled into foreground conflicts.

## Simple Display: Build Display Images

The source images for the Simple display live in the repository under `DisplayModeAssetSources\Simple`.

The runtime images for the app are generated with:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Build-DisplayModeAssets.ps1
```

The generated files are written to `DisplayModeAssets\Simple` and copied to `dist\DisplayModeAssets\Simple` during the build.

The `Simple blue` display uses the same logic as `Simple` but with its own blue image set under `DisplayModeAssets\SimpleBlue`.

## Create a Clean Portable Output

A distributable portable version without local settings, usage data, and logs is created with:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Create-PortableRelease.ps1
```

By default the output is written to the `01_Ausgabe` folder next to the repository (standing rule). The script rebuilds the display images and `TrafficView.exe` from scratch, copies only the released program files, and aborts if private runtime data such as `TrafficView.settings.ini`, `Verbrauch.txt`, or logs is found in the portable output. The ZIP also contains `release-manifest.json` with version, commit, file sizes, and SHA-256 checksums.

## Run All Checks

Before a commit or release, the complete local verification path can be started with one command:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\Run-AllTests.ps1
```

This builds the app, runs the smoke tests, and verifies both portable release scripts including ZIP contents.

## Back Up User Data

Local settings and usage data can be backed up before a test or update:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Backup-UserData.ps1
```

Restore a backup with `-Mode Restore -BackupPath <BackupFolder>` when needed.

## Verify ZIP Integrity After Download

Each portable ZIP is accompanied by a `.sha256` file. After downloading, verify the ZIP integrity with:

```powershell
Get-FileHash .\TrafficView_Portable_1.4.55.zip -Algorithm SHA256
```

The output hash must match the content of `TrafficView_Portable_1.4.55.zip.sha256`.

## Prepare a Release

Version numbers are updated consistently in README files and AssemblyInfo with:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Bump-Version.ps1 -Version 1.4.55
```

Before publishing a release, also walk through `docs\ui-release-checklist.md` and note the result in `docs\manual-test-log.md`.
