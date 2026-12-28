#!/bin/bash
# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (c) 2026 tomctl and contributors
# Takes the pictures for the README and docs/ again, in English and German (WSL, NAPS2; about 1 min). All letters are made up.
cd "$(dirname "$0")"; source windows.sh
trap 'rm -rf "$O"' EXIT
for language in en de; do
  prepare ed-screenshots screenshots.ps1; echo -n $language > "$O/language.txt"; mkdir -p ../assets/$language
  start 90
  cp "$O"/{start,flip,backs,editor,select,preview,settings,bulk-edit,list}.png ../assets/$language/ || exit 1
done
