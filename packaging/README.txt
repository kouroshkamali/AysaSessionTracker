Aysa Session Tracker 1.3.3 (Windows 10/11, x64) - free

REQUIREMENT
  .NET 10 Runtime (x64), or the .NET 10 Desktop Runtime (it includes it).
  Download: https://dotnet.microsoft.com/download/dotnet/10.0
  If it is missing, Windows shows a message when you start the app; click Yes to open the download page.

INSTALL
  1. Before unzipping: right-click the zip -> Properties -> tick Unblock -> OK.
     (If you already unzipped without it: do the same on AysaSessionTracker.exe.)
  2. Unzip anywhere (e.g. C:\Apps\AysaSessionTracker).
  3. Run AysaSessionTracker.exe.
     The file is not code-signed. If Windows SmartScreen warns: More info -> Run anyway.

BACKUP NEWS SOURCE (optional, MetaTrader 5)
  1. In MT5: File -> Open Data Folder, open MQL5\Services and copy AysaCalendarExport.ex5 there.
  2. In MT5 Navigator -> Services: right-click -> Refresh, then right-click AysaCalendarExport -> Add service -> Start.
  If your MT5 refuses the .ex5 (older MT5 build), copy AysaCalendarExport.mq5 instead,
  open it in MetaEditor and press F7 (Compile), then do step 2.
  The service writes %AppData%\MetaQuotes\Terminal\Common\Files\AysaCalendar.json every 10 minutes.
  The app uses it automatically when Forex Factory cannot be reached.

Settings: %AppData%\AysaSessionTracker\settings.json
Log:      %AppData%\AysaSessionTracker\logs\aysa.log
Help:     press F1 or the ? button in the main window.
Website:  https://aysatrade.ir/session-tracker (downloads, new versions;
          the app shows a bar when a newer version is out, Settings -> General to switch off)
Bugs:     info@aysatrade.ir (attach aysa.log)
