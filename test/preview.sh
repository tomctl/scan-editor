#!/bin/bash
# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (c) 2026 tomctl and contributors
# Something to try out quickly, without tests (about 5 s): preview.sh <target folder>. If the old preview is still running, the new one gets a number
cd "$(dirname "$0")"; source windows.sh
Z=${1:?target folder missing}; WO="$W\\AppData\\Local\\Temp\\ed-probe"; O=$(wslpath "$W")/AppData/Local/Temp/ed-probe
trap 'rm -rf "$O"' EXIT; rm -rf "$O"; mkdir -p "$O"; cp -r ../src ../build.cmd "$O/"
(cd /mnt/c; cmd.exe /c "$WO\\build.cmd" | iconv -f cp850 -t utf8 -c); [ -e "$O/Scan-Editor.exe" ] || { echo "Build FAILED"; exit 1; }
for n in "" " 2" " 3" " 4" " 5"; do rm -f "$Z/Scan-Editor Probe$n.exe" 2>/dev/null; done # remove old previews, open ones stay
for n in "" " 2" " 3" " 4" " 5"; do [ ! -e "$Z/Scan-Editor Probe$n.exe" ] && cp "$O/Scan-Editor.exe" "$Z/Scan-Editor Probe$n.exe" 2>/dev/null && [ -s "$Z/Scan-Editor Probe$n.exe" ] && { echo "ready: $Z/Scan-Editor Probe$n.exe"; exit; }; done
echo "All previews are still open"; exit 1
