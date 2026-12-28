#!/bin/bash
# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (c) 2026 tomctl and contributors
# Checks .github/version.sh in a throwaway project. Also runs on GitHub on every push
S=$(cd "$(dirname "$0")/.." && pwd)/.github/version.sh; O=$(mktemp -d); trap 'rm -rf "$O"' EXIT; cd "$O"; failed=0
git init -q; git -c user.name=t -c user.email=t@example.com commit -q --allow-empty -m x
# expect "<tags>" "<kind> [wanted]" "<V V4 OLD>" or "error"
expect() {
  git tag -l | xargs -r git tag -d >/dev/null; for t in $1; do git tag "v$t"; done
  actual=$(bash "$S" $2 2>/dev/null | sed 's/^[^=]*=//' | paste -sd' '); [ -n "$actual" ] || actual=error
  if [ "$actual" = "$3" ]; then echo "ok    [$1] $2 → $actual"; else echo "FAIL  [$1] $2 → $actual instead of $3"; failed=1; fi
}
B="1.0.0 1.1.0-beta.1"
expect ""                          "Normal"             "1.0.0 1.0.0.0 "
expect ""                          "Beta"               "1.0.0-beta.1 1.0.0.1 "
expect "1.0.0"                     "Normal"             "1.1.0 1.1.0.0 v1.0.0"
expect "1.0.0"                     "Beta"               "1.1.0-beta.1 1.1.0.1 v1.0.0"
expect "1.9.0 1.10.0"              "Normal"             "1.11.0 1.11.0.0 v1.10.0"
expect "$B"                        "Beta"               "1.1.0-beta.2 1.1.0.2 v1.1.0-beta.1"
expect "$B 1.1.0-beta.9 1.1.0-beta.10" "Beta"           "1.1.0-beta.11 1.1.0.11 v1.1.0-beta.10"
expect "$B"                        "Normal"             "1.1.0 1.1.0.0 v1.0.0"
expect "$B 1.1.0"                  "Beta"               "1.2.0-beta.1 1.2.0.1 v1.1.0"
expect "1.0.0 2.0.0-beta.3"        "Normal"             "2.0.0 2.0.0.0 v1.0.0"
expect "$B"                        "Beta 1.0.1"         "1.0.1-beta.1 1.0.1.1 v1.1.0-beta.1"
expect "$B"                        "Beta v1.1.0-beta.5" "1.1.0-beta.5 1.1.0.5 v1.1.0-beta.1"
expect "$B"                        "Beta 1.1.0-beta.1"  "error"
expect "1.0.0 1.1.0"               "Beta 1.1.0"         "1.1.0-beta.1 1.1.0.1 v1.1.0"
expect "1.0.0"                     "Normal 1.0.0"       "error"
expect "1.0.0"                     "Normal 1.1.0-beta.1" "error"
expect "1.0.0"                     "Beta 1.1"           "error"
expect "1.0.0"                     "Nonsense"            "error"
[ $failed = 0 ] && echo "ALL OK"; exit $failed
