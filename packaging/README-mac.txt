Aysa Session Tracker 1.3.4 (macOS 13 or newer, Apple Silicon and Intel) - free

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

BACKUP NEWS SOURCE (optional, MetaTrader 5)
  MT5 on Mac runs inside Wine (MetaQuotes' MetaTrader 5 app or CrossOver).
  1. In MT5: File -> Open Data Folder, open MQL5\Services and copy mt5/AysaCalendarExport.ex5 there.
  2. In MT5 Navigator -> Services: right-click -> Refresh, then right-click AysaCalendarExport -> Add service -> Start.
  The app looks for AysaCalendar.json in the Common\Files folder of that Wine installation
  (~/Library/Application Support/net.metaquotes.wine.metatrader5/drive_c/users/<name>/AppData/Roaming/MetaQuotes/Terminal/Common/Files,
  or a CrossOver bottle). If it is somewhere else, set the path in Settings -> News.

Settings: ~/Library/Application Support/AysaSessionTracker/settings.json
Log:      ~/Library/Application Support/AysaSessionTracker/logs/aysa.log
Help:     the ? button in the main window.
Website:  https://aysatrade.ir/session-tracker (downloads, new versions)
Bugs:     info@aysatrade.ir (attach aysa.log)
