Aysa Session Tracker 1.3.5 (macOS 13 or newer, Apple Silicon and Intel) - free

REQUIREMENT
  .NET 10 Runtime for macOS (free, from Microsoft). One-time install.
  Download: https://dotnet.microsoft.com/download/dotnet/10.0
    -> .NET Runtime 10 -> macOS -> Arm64 (Apple Silicon: M1/M2/M3/M4) or x64 (Intel Mac).
  If it is missing, the app shows a message with this link when you open it.

INSTALL
  1. Unzip and drag "Aysa Session Tracker.app" into Applications.
  2. Open it. The app is not signed by Apple (not notarized), so macOS blocks the first start:
     - macOS 15 (Sequoia) or newer: the warning says "Not Opened": click Done (not Move to Trash).
       Open System Settings -> Privacy & Security, scroll down to Security, click "Open Anyway" next to
       Aysa Session Tracker. Open the app again and click "Open Anyway" (password or Touch ID). Only once.
     - macOS 13/14: right-click (Control-click) the app -> Open -> Open.
     If macOS says the app "is damaged", run this once in Terminal, then open it again:
       xattr -dr com.apple.quarantine "/Applications/Aysa Session Tracker.app"

MENU BAR
  The tray icon of the Windows version is in the menu bar on Mac (Show, Mini mode, Stop alarm sound, Settings,
  Help, Check for updates, Website, Exit). Closing the main window keeps the app running there; click the Dock icon
  to show it again. Quit with Exit in that menu, Cmd+Q or Dock -> Quit.

NEWS
  News comes from Forex Factory. When Forex Factory cannot be reached, the app uses the free biquote.io
  calendar by itself (nothing to install; switch it off in Settings -> News) and returns to Forex Factory
  when it works again. The MetaTrader 5 service of earlier versions is not needed any more.

Settings: ~/Library/Application Support/AysaSessionTracker/settings.json
Log:      ~/Library/Application Support/AysaSessionTracker/logs/aysa.log
Help:     the ? button in the main window.
Website:  https://aysatrade.ir/session-tracker (downloads, new versions)
Bugs:     info@aysatrade.ir (attach aysa.log)
