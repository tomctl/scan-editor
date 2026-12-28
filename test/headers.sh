#!/bin/bash
# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (c) 2026 tomctl and contributors
# Checks that every source file starts with the license and a sentence on what it is for. Also runs on GitHub on every push
cd "$(dirname "$0")/.."; failed=0; n=0
while read -r f; do
  n=$((n+1)); c='#'; [[ $f == *.cs ]] && c='//'; [[ $f == *.cmd ]] && c=rem
  A=$(head -5 "$f" | tr -d '\r' | sed '1s/^\xEF\xBB\xBF//' | grep -vE '^(#!|@echo off)' | head -3)
  { read -r a; read -r b; read -r d; } <<< "$A"
  [ "$a" = "$c SPDX-License-Identifier: GPL-3.0-or-later" ] && [ "$b" = "$c Copyright (c) 2026 tomctl and contributors" ] && [[ $d == "$c "?* ]] || { echo "FAIL  $f"; failed=1; }
done < <(git ls-files -co --exclude-standard '*.cs' '*.ps1' '*.py' '*.sh' '*.cmd' '.github/workflows/*.yml')
echo "$n files"; [ $n -gt 0 ] && [ $failed = 0 ] && echo "ALL OK"; exit $failed
