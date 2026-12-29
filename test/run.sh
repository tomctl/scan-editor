#!/bin/bash
# SPDX-License-Identifier: GPL-3.0-or-later
# Copyright (c) 2026 tomctl and contributors
# Builds the editor with its tests and runs the parts side by side (WSL, Docker, NAPS2; all of them take about 6 minutes).
#   run.sh                    everything
#   run.sh files state        only these parts; "BIG=1 run.sh speed" measures the speed, best on its own
#   BIG=1 run.sh ...          with the really big stacks (500 to 2000 documents), otherwise smaller ones
#   SHOTS=<folder> run.sh     puts pictures of the windows there
#   PAPERLESS=2.20.0 run.sh post   against another version of Paperless
# Several runs at once are allowed, only "post" waits until the other one is done (memory).
# No real scanner, no real Paperless: a fake scanner and a throwaway Paperless on localhost, port 18086 (second run 19086 and so on).
cd "$(dirname "$0")"; source windows.sh
# What runs side by side, | separates: all at once overloads the PC, then the time is not enough. "post" on its own, or the throwaway Paperless gets too slow
ALL="files scan1 scan2 feeder barcodes separator separatorfeeder separatorown devices name state connection bulk language translated saved beta list single suggestion | append drag patterns counter folder properties searchable straight rotation outbox outboxwindow update settings reset report selection | post"
claim_run; PORT=$((18 + RUN))086; C=dtest-$RUN
[ $# = 0 ] && { a=0; while read -r parts; do ./run.sh $parts < /dev/null || a=1; done < <(tr "|" "\n" <<< "$ALL"); exit $a; }
PARTS=$*
with() { [[ " $PARTS " == *" $1 "* ]]; }
remove() { docker rm -fv $C-paperless $C-broker; docker network rm $C; }
clean_up() { with post && remove >/dev/null 2>&1; rm -rf "$O"; }
with post && { exec 8>/tmp/scan-editor-post; flock 8; }
clean_up; trap clean_up EXIT
prepare "ed-test-$RUN" pages.ps1; enter_run; mkdir -p "$O/target" "$O/target1"; echo "$PARTS" | tr ' ' '\n' > "$O/parts.txt"; [ -n "$BIG" ] && touch "$O/big.txt"
paperless() { 
  docker network create $C >/dev/null; docker run -d --name $C-broker --network $C valkey/valkey:9-alpine >/dev/null
  docker run -d --name $C-paperless --network $C -p 127.0.0.1:$PORT:8000 -e PAPERLESS_REDIS=redis://$C-broker:6379 -e PAPERLESS_SECRET_KEY="$(openssl rand -hex 24)" -e PAPERLESS_ADMIN_USER=t -e PAPERLESS_ADMIN_PASSWORD=testtest -e PAPERLESS_ALLOWED_HOSTS='*' -e PAPERLESS_OCR_LANGUAGE=deu+eng -e PAPERLESS_TIME_ZONE=Europe/Berlin -e PAPERLESS_CONSUMER_DELETE_DUPLICATES=true ghcr.io/paperless-ngx/paperless-ngx:${PAPERLESS:-3.6} >/dev/null ||
    { echo "Port $PORT is in use, not touching the Paperless there. Other port: RUN=1 run.sh post"; return 1; }
  for i in $(seq 90); do T=$(curl -s -d 'username=t&password=testtest' http://localhost:$PORT/api/token/ | sed -n 's/.*"token":"\([^"]*\)".*/\1/p'); [ -n "$T" ] && break; sleep 1; done
  [ -z "$T" ] && { echo "Paperless does not start"; return 1; }
  echo "$T" > "$O/tk.new"
  add() { curl -s -H "Authorization: Token $T" -H 'Content-Type: application/json' -d "{\"name\":\"$2\"}" "http://localhost:$PORT/api/$1/" >/dev/null; }
  for n in Wohnung Steuern Rechnung Auto; do add tags $n; done; add document_types Abrechnung
  mv "$O/tk.new" "$O/tk.txt"
}
with post && { paperless || exit 1; } # first: under the load of the other parts it does not start in time
start 160
[ -e "$O/test.exe" ] || { echo "Build FAILED"; exit 1; }
good=0; total=0
for i in $PARTS; do
  total=$((total+1)); echo "### $i"; A=$(cat "$O/$i.txt" "$O/$i.err" 2>/dev/null | tr -d '\r' | iconv -f cp850 -t utf8 -c); echo "$A"
  grep -q 'ALL OK' <<< "$A" && good=$((good+1))
done
[ -n "$SHOTS" ] && cp "$O"/[efghijklmnopqstwyz]?.png "$O"/z-*.png "$SHOTS"/
if with post; then
  A=$(curl -s -H "Authorization: Token $(cat "$O/tk.txt")" "http://localhost:$PORT/api/documents/?page_size=50" | python3 -c 'import json,sys; print("\n".join(d["title"] for d in json.load(sys.stdin)["results"]))'); echo "Titles in Paperless:"; echo "$A"
  grep -qx '2020 Nebenkostenabrechnung ä€' <<< "$A" && grep -qx 'Eigener Titel' <<< "$A" || { echo "FAIL  titles in Paperless"; good=0; }
fi
echo "$good of $total parts passed"; [ $good = $total ]
