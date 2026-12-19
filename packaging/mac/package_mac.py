#!/usr/bin/env python3
"""Builds the macOS release zip (one universal .app for Apple Silicon and Intel).

Usage: python3 packaging/mac/package_mac.py <version> <publish-osx-arm64> <publish-osx-x64> <out.zip>
Both publish folders come from a framework-dependent `dotnet publish -r osx-arm64|osx-x64 -p:PublishSingleFile=false`.
Managed DLLs and the native dylibs are the same for both (the dylibs are already universal); only the apphost differs,
so the two apphosts are merged with llvm-lipo into one universal binary.
"""
import os, sys, shutil, subprocess, zipfile, tempfile
from PIL import Image

version, arm, x64, out = sys.argv[1:5]
here = os.path.dirname(os.path.abspath(__file__))
repo = os.path.abspath(os.path.join(here, "..", ".."))
app_name = "Aysa Session Tracker.app"
work = tempfile.mkdtemp()
app = os.path.join(work, app_name)
macos = os.path.join(app, "Contents", "MacOS")
res = os.path.join(app, "Contents", "Resources")
os.makedirs(macos); os.makedirs(res)

for f in os.listdir(arm):
    if f == "AysaSessionTracker" or f.endswith(".pdb"):
        continue
    shutil.copy2(os.path.join(arm, f), os.path.join(macos, f))
lipo = shutil.which("llvm-lipo") or shutil.which("llvm-lipo-18") or shutil.which("lipo")
subprocess.check_call([lipo, "-create", os.path.join(arm, "AysaSessionTracker"), os.path.join(x64, "AysaSessionTracker"),
                       "-output", os.path.join(macos, "AysaSessionTracker")])
shutil.copy2(os.path.join(here, "launcher.sh"), os.path.join(macos, "AysaSessionTracker-launcher"))
with open(os.path.join(here, "Info.plist")) as f:
    plist = f.read().replace("@VERSION@", version)
with open(os.path.join(app, "Contents", "Info.plist"), "w") as f:
    f.write(plist)
with open(os.path.join(app, "Contents", "PkgInfo"), "w") as f:
    f.write("APPL????")
icon = Image.open(os.path.join(repo, "packaging", "mac", "icon-1024.png")).convert("RGBA")
icon.save(os.path.join(res, "aysa.icns"), format="ICNS")

def mode(path):
    executable = os.path.basename(path) in ("AysaSessionTracker", "AysaSessionTracker-launcher") or path.endswith(".dylib")
    return 0o755 if executable else 0o644

with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
    def add(src, arc, perm):
        info = zipfile.ZipInfo.from_file(src, arc)
        info.external_attr = (0o100000 | perm) << 16  # regular file + unix permissions (kept by Archive Utility)
        info.compress_type = zipfile.ZIP_DEFLATED
        with open(src, "rb") as fh:
            z.writestr(info, fh.read(), compresslevel=9)
    for root, dirs, files in os.walk(app):
        dirs.sort()
        for f in sorted(files):
            src = os.path.join(root, f)
            add(src, os.path.relpath(src, work), mode(src))
    add(os.path.join(repo, "packaging", "README-mac.txt"), "README.txt", 0o644)
    for f in ("LICENSE", "THIRD-PARTY-NOTICES.txt"):
        add(os.path.join(repo, f), f, 0o644)
    for f in ("AysaCalendarExport.ex5", "AysaCalendarExport.mq5"):
        add(os.path.join(repo, "mt5", f), "mt5/" + f, 0o644)
shutil.rmtree(work)
print(out, os.path.getsize(out))
