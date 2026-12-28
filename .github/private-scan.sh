#!/bin/bash
# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (c) 2026 tomctl and contributors
# Looks for personal details in all commits: content, file names, message, author.
# The pattern is in the secret PRIVAT_MUSTER; the output only names commit and file, never what was found.
set -euo pipefail
[ -n "${PRIVATE_PATTERN:-}" ] || { echo "::error::The secret PRIVAT_MUSTER is missing"; exit 1; }
PRIVATE_PATTERN=$(tr -d '\r\n' <<< "$PRIVATE_PATTERN")   # a line break would match everything
found=$(git log --all -m -i -G"$PRIVATE_PATTERN" --format='Commit %h' --name-only)
while read -r c; do
  if git show -s --format='%an %ae %cn %ce %B' "$c" | grep -qiE -- "$PRIVATE_PATTERN"; then found+=$'\n'"Commit ${c:0:7}: author or message"; fi
  if git show --format= --name-only "$c" | grep -qiE -- "$PRIVATE_PATTERN"; then found+=$'\n'"Commit ${c:0:7}: file name"; fi
done < <(git rev-list --all)
if [ -n "$found" ]; then echo "::error::Personal details found"; echo "$found"; exit 1; fi
echo "No personal details found ($(git rev-list --all --count) Commits)"
