# Vollstaendiger Ende-zu-Ende-Nachweis der rekonstruierten CB-Chatzeile.
#
# Ablauf in EINEM Prozess:
#   1. WinCIM starten, gdb anhaengen, Nav-Patch (Department 8) setzen
#   2. Chat-Globus klicken  -> nativer Chat-Desktop (Patch muss dabei aktiv sein)
#   3. gdb SAUBER abloesen (detach) - sonst bleibt der Client eingefroren
#   4. Seitenleiste "Chat" -> Raum waehlen -> "Participate"
#   5. Dialog "Define Nickname" mit Return (OK) bestaetigen  [Escape waere "Leave"!]
#   6. Chatzeile einspeisen (0xF5 / Untertyp 0x1F / sel=1 / ZWEI Zeichenketten)
#   7. Aufnahme des Raumfensters
import os, time, pty, subprocess, select, threading, sys, re, shutil

W = "/tmp/claude-1000/-home-dh-CoimpuServe-Emulator/59f599b7-e09a-41e3-a81b-dde88f0f83b9/scratchpad"
env = dict(os.environ, DISPLAY=":99", WINEPREFIX=os.path.expanduser("~/.wine"), WINEDEBUG="-all")

if os.path.exists("/home/dh/CServe/CIS.INI.bak"):
    shutil.copyfile("/home/dh/CServe/CIS.INI.bak", "/home/dh/CServe/CIS.INI")
_ini = "/home/dh/CServe/CS3/CS3.ini"
_d = open(_ini, encoding="latin1").read()
open(_ini, "w", encoding="latin1").write(
    re.sub(r"(?m)^Active=.*$", "Active=CIS Connection", _d, count=1))

log = open(W + "/cb.log", "ab", buffering=0)
def mark(t):
    log.write(("\n### %s ###\n" % t).encode())

def sh(cmd):
    return subprocess.run(cmd, shell=True, capture_output=True, text=True, env=env).stdout.strip()

def klick(x, y):
    subprocess.run(["xdotool", "mousemove", str(x), str(y), "click", "1"], env=env)

def fenster(name):
    t = sh("DISPLAY=:99 xdotool search --name '%s'" % name)
    return t.split("\n")[0] if t else ""

def fenster_y(wid):
    g = subprocess.run(["xdotool", "getwindowgeometry", "--shell", wid],
                       capture_output=True, text=True, env=env).stdout
    for z in g.split("\n"):
        if z.startswith("Y="):
            return int(z[2:])
    return 0

# --- 1. Client starten und gdb anhaengen ---
subprocess.Popen(["wine", "CS3.EXE"], cwd="/home/dh/CServe/CS3", env=env,
                 stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
zielpid = None
for _ in range(60):
    time.sleep(1)
    r = subprocess.run(["pgrep", "-x", "CS3.EXE"], capture_output=True, text=True)
    if r.stdout.strip():
        zielpid = r.stdout.split()[0]; break
if not zielpid:
    mark("CLIENT NICHT GESTARTET"); sys.exit(1)
mark("Client-PID %s" % zielpid)

pid, fd = pty.fork()
if pid == 0:
    os.execvpe("gdb", ["gdb", "-q", "-p", zielpid], env)

def pump():
    while True:
        try:
            r, _, _ = select.select([fd], [], [], 1)
            if r:
                d = os.read(fd, 65536)
                if not d: break
                log.write(d)
        except OSError:
            break
threading.Thread(target=pump, daemon=True).start()

def g(cmd):
    os.write(fd, (cmd + "\n").encode()); time.sleep(0.35)

time.sleep(3)
g("set pagination off"); g("set confirm off")
g("handle SIGSEGV nostop noprint pass")
g("break *0x403caf")
g("commands"); g("silent")
g("set *(int*)($ebp+0xc) = 8")
g('printf ">>> NAV-PATCH: Department 8\\n"')
g("continue"); g("end")
g("continue")

# --- 2. Anmeldung abwarten, dann Chat-Globus (Patch noch aktiv) ---
time.sleep(42)
mark("hauptmenue")
wid = fenster("^CompuServe")
oy = fenster_y(wid) if wid else 0
if wid:
    subprocess.run(["xdotool", "windowactivate", wid], env=env); time.sleep(1)
klick(389, oy + 23)          # Titelleiste -> Fokus
time.sleep(1)
klick(571, oy + 410)         # "Chat"-Globus
mark("chat-globus geklickt")

time.sleep(48)
mark("chat-desktop offen")

# --- 3. gdb sauber abloesen, damit der Client frei laeuft ---
os.write(fd, b"\x03"); time.sleep(3)
g("delete"); g("detach"); g("quit")
time.sleep(4)
mark("gdb abgeloest")

# --- 4./5. Raum betreten, Spitzname bestaetigen ---
wid = fenster("^CompuServe")
oy = fenster_y(wid) if wid else 0
if wid:
    subprocess.run(["xdotool", "windowactivate", wid], env=env); time.sleep(1)
klick(389, oy + 23); time.sleep(1)
for versuch in range(3):
    klick(65, oy + 207)            # Seitenleiste "Chat"
    time.sleep(8)
    klick(250, oy + 50)            # Raumzeile (relativ)
    time.sleep(1)
    klick(192, oy - 55)            # "Participate"
    time.sleep(4)
    # Spitzname-Dialog
    for _ in range(6):
        d = fenster("Define Nickname")
        if d:
            subprocess.run(["xdotool", "windowactivate", d], env=env); time.sleep(1)
            subprocess.run(["xdotool", "key", "--window", d, "Return"], env=env)
            mark("spitzname mit OK bestaetigt"); time.sleep(4); break
        l = fenster("^Leave?$")
        if l:
            subprocess.run(["xdotool", "windowactivate", l], env=env); time.sleep(1)
            subprocess.run(["xdotool", "key", "--window", l, "Escape"], env=env)
            mark("Leave abgelehnt"); time.sleep(2)
        time.sleep(2)
    time.sleep(6)
    if fenster("Chat - "):
        mark("raumfenster offen"); break
mark("beitritt versucht")

# --- 6. Die rekonstruierte Chatzeile einspeisen ---
def cstr(t): return t.encode("latin1") + b"\x00"
def chatzeile(kanal, raum, absender, text, sel=1):
    kopf = (kanal & 0x7FF) | (0x1F << 11)
    return (bytes([1]) + kopf.to_bytes(2, "little") + bytes([raum, sel])
            + cstr(absender) + cstr(text))

with open(W + "/cb_inject.txt", "a") as f:
    for nr in (1, 2):
        roh = chatzeile(256, 1, "EmuNick", "Hallo aus dem Emulator %d!" % nr)
        f.write("F5 %s\n" % roh.hex())
mark("chatzeile eingespeist")
time.sleep(12)

# --- 7. Aufnahme ---
mw = fenster("^CompuServe")
if mw:
    subprocess.run(["xdotool", "windowmove", mw, "0", "460"], env=env)
cw = fenster("Chat - ")
if cw:
    subprocess.run(["xdotool", "windowmove", cw, "20", "20"], env=env)
    subprocess.run(["xdotool", "windowactivate", cw], env=env)
time.sleep(4)
subprocess.run("DISPLAY=:99 xwd -root -silent | xwdtopnm 2>/dev/null | "
               "pnmtopng 2>/dev/null > %s/BEWEIS.png" % W, shell=True, env=env)
mark("aufnahme fertig")
