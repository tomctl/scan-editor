#!/bin/bash
# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (c) 2026 tomctl and contributors
# Makes two sample PDFs to try out and checks them in the editor: samples.sh <target folder>. All made up.
#   BIG=1 samples.sh <target folder>   three big stacks with 40, 60 and 120 pages instead (about 2 min)
cd "$(dirname "$0")"; source windows.sh
trap 'rm -rf "$O"' EXIT; prepare ed-samples samples.ps1; [ -n "$BIG" ] && touch "$O/big.txt"
start 170
[ -n "$1" ] && mkdir -p "$1" && cp "$O"/Sample*.pdf "$1"/; [ -n "$2" ] && cp "$O"/x?.png "$2"/; true
