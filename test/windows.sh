# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (c) 2026 tomctl and contributors
# Shared by the test scripts (include with source): builds the editor and its tests in a Windows temp folder, the folder $O
W=$(cd /mnt/c; cmd.exe /c 'echo %USERPROFILE%' 2>/dev/null | tr -d '\r')

# prepare <folder name> <script.ps1>: the script builds with b.cmd and starts test.exe
prepare() {
  WO="$W\\AppData\\Local\\Temp\\$1"; O=$(wslpath "$W")/AppData/Local/Temp/$1
  rm -rf "$O"; mkdir -p "$O/test" "$O/empty"; : > "$O/empty/einstellungen.txt" # as if already used, otherwise the patterns for new installations would apply
  cp -r ../src "$O/"; cp -r *.cs data "$O/test/"; cp "$2" "$O/t.ps1"; cp hidden.ps1 "$O/"
  # a made-up language: every text in brackets, see TestTranslated.cs
  sed -E '/^#|^$/d; s/^(.*) => .*$/\1 => ⟦\1⟧/; s/^English => .*/English => Zz/; s/^yyyy-MM-dd => .*/yyyy-MM-dd => yyyy\/MM\/dd/' ../src/languages/de.txt > "$O/src/languages/zz.txt"
  sed 's/winexe/exe \/define:TEST/; s/out:Scan-Editor.exe/out:test.exe/; s/src\\\*.cs/& test\\*.cs/' ../build.cmd > "$O/b.cmd"
}
# Each run gets its own folder and ports, so several can run at once. claim_run sets RUN (0 to 8) and holds it until the end
claim_run() {
  [ -n "$RUN" ] && return
  for RUN in 0 1 2 3 4 5 6 7 8; do exec {LOCK}>"/tmp/scan-editor-run-$RUN"; flock -n "$LOCK" && { export RUN; return; }; exec {LOCK}>&-; done
  echo "9 tests are already running"; exit 1
}
# Turns 18xxx into 19xxx, 20xxx …, and ed-test into the folder of this run
enter_run() { sed -i "s/\b18\([0-9]\{3\}\)\b/$((18 + RUN))\1/g" "$O"/test/*.cs; sed -i "s/ed-test/ed-test-$RUN/" "$O/src/EditorSettings.cs"; }

# start <seconds>: on an invisible desktop
start() {
  exec 7>/tmp/scan-editor-start; flock 7 # only one run computes, others wait: several at once have already brought the PC down
  (cd /mnt/c; timeout "$1" powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$WO\\hidden.ps1" "$WO\\t.ps1" 2>&1 | tr -d '\r')
  exec 7>&-
}
