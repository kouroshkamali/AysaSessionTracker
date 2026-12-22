# Aysa Session Tracker

Forex session clock, key ranges and ICT killzones, alarms and the economic calendar in one always-open desktop
window. Free and open source (GPL-3.0), for **Windows 10/11 (x64)** and **macOS 13+** (Apple Silicon and Intel).

![Main window during an active key range](docs/main-window.png)

## Download

- **Releases:** the [Releases page](../../releases/latest) of this repository has `AysaSessionTracker-X.Y.Z-win-x64.zip`
  and `AysaSessionTracker-X.Y.Z-macos-universal.zip`, with SHA-256 checksums in the release notes.
- **Website:** https://aysatrade.ir/session-tracker (same files, with install help in Persian and English).

Both builds need the free **.NET 10 Runtime** (one-time install):
https://dotnet.microsoft.com/download/dotnet/10.0. The app tells you on start if it is missing.

### Install on Windows

1. Before unzipping: right-click the zip → **Properties** → tick **Unblock** → **OK**. The exe is not code-signed,
   so without this SmartScreen warns (then choose **More info → Run anyway**).
2. Unzip anywhere and run `AysaSessionTracker.exe`.

### Install on macOS

1. Unzip and drag **Aysa Session Tracker.app** into **Applications**.
2. The app is not notarized. On macOS 15+: **System Settings → Privacy & Security → Open Anyway**. On macOS 13/14:
   Control-click the app → **Open** → **Open**.
3. If macOS says the app "is damaged": `xattr -dr com.apple.quarantine "/Applications/Aysa Session Tracker.app"`

## Features

- World clocks with Gregorian and Shamsi (Persian) dates; editable cities.
- Live session bars (Sydney, Tokyo, London, New York) plus an optional "My sessions" bar in New York time.
- Key ranges and killzones with countdowns; the window frame takes the colour of the active key range.
- Alarms: fixed time, relative to a range/session start or end, or minutes before news; per weekday, own MP3/WAV.
- Economic news from the Forex Factory weekly feed, filtered by currency and impact, cached on disk.
- Backup news source when Forex Factory fails: the free biquote.io calendar, with impact ratings taken from the last
  Forex Factory copy where the same release is listed.
- DST warning one week ahead; closed market (Fri 17:00 → Sun 17:00 New York) shown in grey.
- Mini mode (slim always-on-top strip), tray / menu-bar icon, start with Windows / at login, settings export/import.

## Build from source

Requires the .NET 10 SDK.

```powershell
dotnet test tests/Aysa.SessionTracker.Core.Tests   # unit tests
dotnet run --project src/Aysa.SessionTracker.App    # run from source
```

Windows release build (framework-dependent single file). Delete `obj/Release` and `bin/Release` first: a stale obj
from an older self-contained build silently produces a self-contained exe again.

```powershell
Remove-Item -Recurse -Force src/Aysa.SessionTracker.App/obj/Release, src/Aysa.SessionTracker.App/bin/Release -ErrorAction Ignore
dotnet publish src/Aysa.SessionTracker.App -c Release -r win-x64 --no-self-contained -p:SelfContained=false `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o publish
```

macOS universal app (can be built on any OS; needs `llvm-lipo` and Python with Pillow):

```bash
for r in osx-arm64 osx-x64; do
  rm -rf src/Aysa.SessionTracker.App/obj/Release src/Aysa.SessionTracker.App/bin/Release
  dotnet publish src/Aysa.SessionTracker.App -c Release -r $r --no-self-contained -p:SelfContained=false \
    -p:PublishSingleFile=false -p:DebugType=none -o publish/$r
done
python3 packaging/mac/package_mac.py X.Y.Z publish/osx-arm64 publish/osx-x64 AysaSessionTracker-X.Y.Z-macos-universal.zip
```

`tools/Snapshot` renders every window to PNG headless: `dotnet run --project tools/Snapshot -- snapshots`.

## Layout

- `src/Aysa.SessionTracker.Core`: platform-free logic (time zones, sessions and ranges, market week, timeline,
  countdowns, alarm scheduling, DST warnings, news feed and cache, settings JSON, update check).
- `src/Aysa.SessionTracker.App`: Avalonia 12 UI and the platform services (audio, tray, auto start).
- `tests/Aysa.SessionTracker.Core.Tests`: xUnit tests (DST edges, midnight-crossing windows, weekend, alarms).
- `packaging/`: user readmes and the macOS packaging script.

## Notes

- News comes from `nfs.faireconomy.media/ff_calendar_thisweek.json`, Forex Factory's public weekly feed. It is not an
  official API and may stop without notice. When it fails, the app uses `biquote.io/api/calendar` (free, no key; its
  terms allow use in desktop apps, without any service guarantee). This project is not affiliated with Forex Factory,
  biquote or MetaQuotes.
- The app checks `https://aysatrade.ir/downloads/session-tracker/version.json` for updates (every 6 hours and with
  Help → Check for updates). Apart from that and the two news feeds, the app sends nothing anywhere.
- Not trading advice. Check times and news against the original source before you trade.

## Bugs and contributions

Report bugs in [Issues](../../issues) or by email to info@aysatrade.ir (attach `aysa.log`: Settings → General →
Open log folder). Pull requests are welcome; by sending one you agree that your contribution is licensed under GPL-3.0.

## License

Copyright (C) 2026 Kourosh Kamali (Aysa Trade)

This program is free software: you can redistribute it and/or modify it under the terms of the GNU General Public
License as published by the Free Software Foundation, version 3 of the License. It is distributed in the hope that
it will be useful, but WITHOUT ANY WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A
PARTICULAR PURPOSE. See [LICENSE](LICENSE).

The name "Aysa" and the logo are not covered by the GPL: see [TRADEMARKS.md](TRADEMARKS.md).
Third-party components and their licenses: [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
