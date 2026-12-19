//+------------------------------------------------------------------+
//|  AysaCalendarExport.mq5                                          |
//|  Backup news source for Aysa Session Tracker.                     |
//|                                                                  |
//|  A MetaTrader 5 *service* (runs without a chart). Every few       |
//|  minutes it writes the broker's economic calendar (last 7 days to |
//|  next 8 days) to                                                  |
//|    %AppData%\MetaQuotes\Terminal\Common\Files\AysaCalendar.json   |
//|  in the same JSON shape as the Forex Factory weekly feed, with    |
//|  times converted from trade-server time to UTC.                   |
//|                                                                  |
//|  Install: copy this file to MQL5\Services, compile it in          |
//|  MetaEditor (F7), then Navigator > Services > right-click         |
//|  AysaCalendarExport > Add service > Start. MT5 restarts running   |
//|  services by itself on its next start.                            |
//+------------------------------------------------------------------+
#property service
#property copyright   "Aysa Session Tracker"
#property version     "1.00"
#property description "Exports the MT5 economic calendar for Aysa Session Tracker."

input int RefreshMinutes = 10;   // Export every N minutes
input int DaysBack       = 7;    // Days before now
input int DaysAhead      = 8;    // Days after now

#define OUT_FILE "AysaCalendar.json"
#define TMP_FILE "AysaCalendar.json.tmp"

//+------------------------------------------------------------------+
void OnStart()
  {
   Print("AysaCalendarExport started, writing Common\\Files\\", OUT_FILE, " every ", RefreshMinutes, " min");
   while(!IsStopped())
     {
      Export();
      // Sleep in 1-second steps so "Stop" reacts at once.
      for(int i = 0; i < MathMax(1, RefreshMinutes) * 60 && !IsStopped(); i++)
         Sleep(1000);
     }
  }

//+------------------------------------------------------------------+
string JsonEscape(string s)
  {
   StringReplace(s, "\\", "\\\\");
   StringReplace(s, "\"", "\\\"");
   StringReplace(s, "\r", "");
   StringReplace(s, "\n", " ");
   StringReplace(s, "\t", " ");
   return s;
  }

//+------------------------------------------------------------------+
string IsoUtc(datetime t)
  {
   MqlDateTime d;
   TimeToStruct(t, d);
   return StringFormat("%04d-%02d-%02dT%02d:%02d:%02d+00:00", d.year, d.mon, d.day, d.hour, d.min, d.sec);
  }

//+------------------------------------------------------------------+
//| Forex Factory impact words. Empty = skip (importance "none").    |
//+------------------------------------------------------------------+
string ImpactName(const MqlCalendarEvent &ev)
  {
   if(ev.type == CALENDAR_TYPE_HOLIDAY)
      return "Holiday";
   switch(ev.importance)
     {
      case CALENDAR_IMPORTANCE_HIGH:     return "High";
      case CALENDAR_IMPORTANCE_MODERATE: return "Medium";
      case CALENDAR_IMPORTANCE_LOW:      return "Low";
      default:                           return "";
     }
  }

//+------------------------------------------------------------------+
string FormatValue(double v, const MqlCalendarEvent &ev)
  {
   string suffix = "";
   switch(ev.multiplier)
     {
      case CALENDAR_MULTIPLIER_THOUSANDS: suffix = "K"; break;
      case CALENDAR_MULTIPLIER_MILLIONS:  suffix = "M"; break;
      case CALENDAR_MULTIPLIER_BILLIONS:  suffix = "B"; break;
      case CALENDAR_MULTIPLIER_TRILLIONS: suffix = "T"; break;
      default: break;
     }
   if(ev.unit == CALENDAR_UNIT_PERCENT)
      suffix += "%";
   return DoubleToString(v, (int)ev.digits) + suffix;
  }

//+------------------------------------------------------------------+
void Export()
  {
   // Calendar times are trade-server time. Server offset from UTC, rounded to 15 minutes.
   // (Uses today's offset for the whole range: in the week a broker changes DST, events
   //  after the change can be one hour off until the next export after the change.)
   long offset = (long)(TimeTradeServer() - TimeGMT());
   offset = (long)MathRound(offset / 900.0) * 900;

   datetime now  = TimeTradeServer();
   datetime from = now - DaysBack * 86400;
   datetime to   = now + DaysAhead * 86400;

   MqlCalendarValue values[];
   ResetLastError();
   int n = CalendarValueHistory(values, from, to, NULL, NULL);
   if(n < 0)
     {
      Print("AysaCalendarExport: CalendarValueHistory failed, error ", GetLastError());
      return;
     }

   string json = "[";
   int written = 0;
   for(int i = 0; i < n; i++)
     {
      MqlCalendarEvent ev;
      if(!CalendarEventById(values[i].event_id, ev))
         continue;
      MqlCalendarCountry country;
      if(!CalendarCountryById(ev.country_id, country))
         continue;
      string impact = ImpactName(ev);
      if(impact == "")
         continue;

      string forecast = values[i].HasForecastValue() ? FormatValue(values[i].GetForecastValue(), ev) : "";
      string previous = values[i].HasPreviousValue() ? FormatValue(values[i].GetPreviousValue(), ev) : "";
      datetime utc = (datetime)((long)values[i].time - offset);

      if(written > 0)
         json += ",";
      json += StringFormat("\n{\"title\":\"%s\",\"country\":\"%s\",\"date\":\"%s\",\"impact\":\"%s\",\"forecast\":\"%s\",\"previous\":\"%s\"}",
                           JsonEscape(ev.name), JsonEscape(country.currency), IsoUtc(utc), impact,
                           JsonEscape(forecast), JsonEscape(previous));
      written++;
     }
   json += "\n]\n";

   // UTF-8 without BOM, written to a temp file and then moved, so the app never reads half a file.
   uchar bytes[];
   int len = StringToCharArray(json, bytes, 0, WHOLE_ARRAY, CP_UTF8);
   if(len > 0 && bytes[len - 1] == 0)
      len--;
   int h = FileOpen(TMP_FILE, FILE_WRITE | FILE_BIN | FILE_COMMON);
   if(h == INVALID_HANDLE)
     {
      Print("AysaCalendarExport: cannot open file, error ", GetLastError());
      return;
     }
   FileWriteArray(h, bytes, 0, len);
   FileClose(h);
   if(!FileMove(TMP_FILE, FILE_COMMON, OUT_FILE, FILE_REWRITE | FILE_COMMON))
     {
      Print("AysaCalendarExport: cannot replace ", OUT_FILE, ", error ", GetLastError());
      return;
     }
   PrintFormat("AysaCalendarExport: %d events written (server UTC%+.2f h)", written, offset / 3600.0);
  }
//+------------------------------------------------------------------+
