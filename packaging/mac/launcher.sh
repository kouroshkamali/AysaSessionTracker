#!/bin/bash
# Aysa Session Tracker - macOS launcher.
# Finds an installed .NET Runtime (10 or newer) and starts the app with it (Apple Silicon natively, or Intel/Rosetta
# when only the x64 runtime is installed). Without a runtime, shows a message with the download link instead of
# failing silently.
DIR="$(cd "$(dirname "$0")" && pwd)"
APP="$DIR/AysaSessionTracker"
URL="https://dotnet.microsoft.com/download/dotnet/10.0"

has_runtime() { # $1 = dotnet root; true when it has Microsoft.NETCore.App 10 or newer
  local d="$1/shared/Microsoft.NETCore.App" v
  [ -d "$d" ] || return 1
  for v in "$d"/*; do
    v="${v##*/}"; v="${v%%.*}"
    [[ "$v" =~ ^[0-9]+$ ]] && [ "$v" -ge 10 ] && return 0
  done
  return 1
}

native_roots=("${DOTNET_ROOT:-}" "/usr/local/share/dotnet" "$HOME/.dotnet" "/opt/homebrew/opt/dotnet/libexec" "/usr/local/opt/dotnet/libexec")
for r in "${native_roots[@]}"; do
  if [ -n "$r" ] && has_runtime "$r"; then
    # On Apple Silicon /usr/local/share/dotnet holds the arm64 runtime; on Intel Macs the x64 one.
    export DOTNET_ROOT="$r"
    exec "$APP" "$@"
  fi
done

# Apple Silicon with only the Intel (x64) runtime installed: run the x64 part under Rosetta.
if [ "$(uname -m)" = "arm64" ] && has_runtime "/usr/local/share/dotnet/x64"; then
  export DOTNET_ROOT_X64="/usr/local/share/dotnet/x64"
  exec arch -x86_64 "$APP" "$@"
fi

answer=$(/usr/bin/osascript -e 'display dialog "Aysa Session Tracker needs the free .NET 10 Runtime from Microsoft (one-time install).\n\nOn the download page choose: .NET Runtime 10 → macOS → Arm64 (Apple Silicon: M1/M2/M3/M4) or x64 (Intel).\n\nInstall it, then open Aysa Session Tracker again." with title "Aysa Session Tracker" buttons {"Cancel", "Open download page"} default button 2 with icon caution' -e 'button returned of result' 2>/dev/null)
[ "$answer" = "Open download page" ] && /usr/bin/open "$URL"
exit 1
