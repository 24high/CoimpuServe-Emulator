#!/bin/bash
# Kompletter Nachweis in einem Zug.
# Neu gegenueber den vorigen Versuchen:
#  * echte Klicks (mousedown/mouseup mit Pause) statt schneller XTEST-Klicks
#  * richtige Reihenfolge: Seitenleiste -> Spitzname-Dialog -> Raum -> Participate
#  * Zwei-Zeichenketten-Frame (record+0x22 = From, record+0x26 = Text)
W=/tmp/claude-1000/-home-dh-CoimpuServe-Emulator/59f599b7-e09a-41e3-a81b-dde88f0f83b9/scratchpad
export DISPLAY=:99
log() { echo "[$(date +%T)] $*"; }

echtklick() {   # x y  - gedrueckt halten, kurz warten, loslassen
  xdotool mousemove "$1" "$2"; sleep 0.4
  xdotool mousedown 1;        sleep 0.35
  xdotool mouseup 1;          sleep 0.4
}

dialog_ok() {   # "Define Nickname" mit OK bestaetigen (Escape waere "Leave")
  for i in 1 2 3 4 5 6 7 8; do
    d=$(xdotool search --name "Define Nickname" 2>/dev/null | head -1)
    if [ -n "$d" ]; then
      xdotool windowactivate "$d" 2>/dev/null; sleep 1
      xdotool key --window "$d" Return
      log "Spitzname mit OK bestaetigt"; sleep 5; return 0
    fi
    l=$(xdotool search --name "^Leave?$" 2>/dev/null | head -1)
    if [ -n "$l" ]; then
      xdotool windowactivate "$l" 2>/dev/null; sleep 1
      xdotool key --window "$l" Escape
      log "Leave abgelehnt"; sleep 2
    fi
    sleep 2
  done
  return 1
}

# --- Umgebung ---
pkill -9 -x CS3.EXE 2>/dev/null; pkill -9 -x gdb 2>/dev/null
pkill -9 -x Xephyr 2>/dev/null; pkill -9 -x metacity 2>/dev/null
p=$(pgrep -f "emutest 4144" | head -1); [ -n "$p" ] && kill -9 "$p" 2>/dev/null
sleep 3
DISPLAY=:0 nohup Xephyr :99 -screen 1024x768 -ac -br -reset >/dev/null 2>&1 &
sleep 4
DISPLAY=:99 nohup metacity >/dev/null 2>&1 &
sleep 3
rm -f "$W/wire.log" "$W/cb.log" "$W/patch.log" "$W/BEWEIS.png"
: > "$W/cb_inject.txt"
cd "/home/dh/CoimpuServe Emulator/tools/emutest"
CIS_WIRE=1 CB_INJECT="$W/cb_inject.txt" CB_ECHO=NONE nohup ./bin/Debug/net8.0/emutest 4144 > "$W/wire.log" 2>&1 &
sleep 3
log "Umgebung bereit"

# --- Client + Nav-Patch ---
cp /home/dh/CServe/CIS.INI.bak /home/dh/CServe/CIS.INI
sed -i 's/^HMIMaxTime=.*/HMIMaxTime=900/; s/^HMITimeout=.*/HMITimeout=900/' /home/dh/CServe/CIS.INI
python3 -c "
import re
p='/home/dh/CServe/CS3/CS3.ini'; d=open(p,encoding='latin1').read()
open(p,'w',encoding='latin1').write(re.sub(r'(?m)^Active=.*\$','Active=CIS Connection',d,count=1))"
cd /home/dh/CServe/CS3
DISPLAY=:99 WINEPREFIX=$HOME/.wine WINEDEBUG=-all nohup wine CS3.EXE >/dev/null 2>&1 &
for i in $(seq 1 60); do
  pgrep -x CS3.EXE >/dev/null && break
  sleep 1
done
log "Client laeuft (pid $(pgrep -x CS3.EXE | head -1))"
sleep 40           # Anmeldung abwarten

setsid nohup python3 "$W/patch_fenster.py" >/dev/null 2>&1 </dev/null &
sleep 12
grep -qa "PATCH AKTIV" "$W/patch.log" && log "Nav-Patch aktiv" || log "Nav-Patch FEHLT"

mw=$(xdotool search --name "^CompuServe" | head -1)
xdotool windowmove "$mw" 0 0; sleep 2
echtklick 389 18            # Titelleiste -> Fokus
echtklick 571 405           # Chat-Globus (Inhaltsflaeche - funktioniert zuverlaessig)
log "Globus geklickt"
sleep 50
log "CB-Dienst: $(grep -ac 'Dienst geoeffnet' "$W/wire.log")"

# --- Seitenleiste "Chat" mit echtem Klick ---
xdotool windowmove "$mw" 0 0; sleep 2
# Beim Oeffnen liegt eine Ankuendigung ueber dem Desktop - mit Return weg.
xdotool key Return; sleep 3
xdotool key Return; sleep 3
echtklick 389 18            # Titelleiste -> Fokus
echtklick 68 207            # Seitenleiste "Chat"
sleep 10
dialog_ok
sleep 8
echtklick 68 207            # noch einmal, falls die Ansicht erst jetzt laedt
sleep 10
xwd -root -silent | xwdtopnm 2>/dev/null | pnmtopng 2>/dev/null > "$W/b_raeume.png"
log "nach Seitenleiste"

# --- Raum waehlen und betreten ---
echtklick 250 260           # Zeile "Allgemein"
echtklick 192 155           # "Participate"
sleep 5
dialog_ok
sleep 8
log "Beitritt: $(grep -ac 'betreten' "$W/wire.log")"
xwd -root -silent | xwdtopnm 2>/dev/null | pnmtopng 2>/dev/null > "$W/b_join.png"

# --- Die rekonstruierte Chatzeile einspeisen ---
python3 - <<'PY'
import sys
sys.path.insert(0,"/tmp/claude-1000/-home-dh-CoimpuServe-Emulator/59f599b7-e09a-41e3-a81b-dde88f0f83b9/scratchpad")
from inject import cstr, schreibe
def chatzeile(kanal, raum, absender, text, sel=1):
    kopf=(kanal & 0x7FF) | (0x1F << 11)
    return (bytes([1]) + kopf.to_bytes(2,"little") + bytes([raum, sel])
            + cstr(absender) + cstr(text))
schreibe([(0xF5, chatzeile(256, 1, "EmuNick",  "Hallo aus dem Emulator!")),
          (0xF5, chatzeile(256, 1, "RetroFan", "Zweite Zeile zum Beweis"))])
PY
log "Zeilen eingespeist"
sleep 14

# --- Aufnahme ---
cw=$(xdotool search --name "Chat - " | head -1)
if [ -n "$cw" ]; then
  xdotool windowmove "$mw" 0 470
  xdotool windowmove "$cw" 20 20
  xdotool windowactivate "$cw"
  log "Raumfenster gefunden"
else
  log "KEIN Raumfenster"
fi
sleep 5
xwd -root -silent | xwdtopnm 2>/dev/null | pnmtopng 2>/dev/null > "$W/BEWEIS.png"
log "Aufnahme: $(stat -c%s "$W/BEWEIS.png" 2>/dev/null)"
log "Mitschrift:"; tail -2 /home/dh/CServe/Support/Allgemei.txt 2>/dev/null | tr -d '\r'
