#!/bin/bash
# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (c) 2026 tomctl and contributors
# Sets the version number of a release: version.sh <Normal|Beta> [wanted]. Prints V, V4 and OLD (see release.yml).
# Without a wanted one: middle number of the last normal version + 1; if there are betas for a later one, their number.
#   1.0.0 → 1.1.0-beta.1 → 1.1.0-beta.2 → 1.1.0
set -euo pipefail
kind=$1; v=${2:-}; v=${v#v}
error() { echo "::error::$1" >&2; exit 1; }
tags() { git tag -l 'v*' | sed 's/^v//' | grep -E "$1" | sort -V || true; }
normal=$(tags '^[0-9]+\.[0-9]+\.[0-9]+$' | tail -1)
beta=$(tags '^[0-9]+\.[0-9]+\.[0-9]+-beta\.[0-9]+$' | tail -1)
newer() { [ "$1" != "$2" ] && [ "$(printf '%s\n' "$1" "$2" | sort -V | tail -1)" = "$1" ]; }

if [ -z "$v" ]; then
  if [ -z "$normal" ]; then v=1.0.0; else IFS=. read -r a b c <<< "$normal"; v="$a.$((b + 1)).0"; fi
  if [ -n "$beta" ] && newer "${beta%-beta.*}" "${normal:-0}"; then v=${beta%-beta.*}; fi
fi
case $kind in
  Normal) [[ $v =~ ^[0-9]{1,4}\.[0-9]{1,4}\.[0-9]{1,4}$ ]] || error "Please give the version like 1.2.0"; v4=$v.0; old=$normal ;;
  Beta)
    if [[ $v =~ ^[0-9]{1,4}\.[0-9]{1,4}\.[0-9]{1,4}$ ]]; then
      n=$(tags "^${v//./\\.}-beta\.[0-9]+$" | tail -1); v="$v-beta.$((${n##*.} + 1))"
    fi
    [[ $v =~ ^[0-9]{1,4}\.[0-9]{1,4}\.[0-9]{1,4}-beta\.[1-9][0-9]{0,3}$ ]] || error "Please give the version like 1.2.0 or 1.2.0-beta.1"
    # otherwise nobody would be offered it: the normal version is newer
    # If asked for explicitly it still works, for example betas of the first public 1.0.0
    [ -z "$normal" ] || newer "${v%-beta.*}" "$normal" || echo "::warning::$v is not newer than $normal, users of $normal will not be offered it" >&2
    v4=${v/-beta/}; old=$(printf '%s\n' "$normal" "$beta" | sed '/^$/d' | sed 's/^\([^-]*\)$/\1-z/' | sort -V | tail -1 | sed 's/-z$//') ;;
  *) error "Kind must be Normal or Beta" ;;
esac
if git rev-parse -q --verify "refs/tags/v$v" >/dev/null; then error "v$v already exists"; fi
echo "V=$v"; echo "V4=$v4"; echo "OLD=${old:+v$old}"
