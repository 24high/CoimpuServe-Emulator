# Treibt WinCIM durch den CB-Chat und protokolliert Haltepunkte.
# Aufnahme per xwd -root: fensterweise bleiben die Inhaltsflaechen schwarz.
import os, time, pty, subprocess, select, threading, sys, re, shutil

W = "/tmp/claude-1000/-home-dh-CoimpuServe-Emulator/59f599b7-e09a-41e3-a81b-dde88f0f83b9/scratchpad"
env = dict(os.environ, DISPLAY=":99", WINEPREFIX=os.path.expanduser("~/.wine"), WINEDEBUG="-all")

# Der Client speichert beim Beenden Verbindungsprofil und Passwort. Blindes
# Tippen kann beides zerstoeren (Profil "SysOp" zeigt auf gateway.compuserve.com,
# ein ueberschriebenes Passwort laesst die Anmeldung scheitern). Vor jedem Lauf
# den bekannten guten Stand herstellen.
if os.path.exists("/home/dh/CServe/CIS.INI.bak"):
    shutil.copyfile("/home/dh/CServe/CIS.INI.bak", "/home/dh/CServe/CIS.INI")
_ini = "/home/dh/CServe/CS3/CS3.ini"
_d = open(_ini, encoding="latin1").read()
open(_ini, "w", encoding="latin1").write(
    re.sub(r"(?m)^Active=.*$", "Active=CIS Connection", _d, count=1))

# Ohne Fenstermanager zeichnet wine die Fenster nicht neu - Aufnahmen
# werden schwarz, und Fenster lassen sich nicht aktivieren.
if subprocess.run(["pgrep","-x","metacity"],capture_output=True).returncode != 0:
    subprocess.Popen(["metacity","--display=:99"], env=env,
                     stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    time.sleep(4)

log = open(W + "/cb.log", "ab", buffering=0)

# wine ist ein Startskript - gdb kann es nicht direkt ausfuehren. Also den
# Client normal starten und den Debugger anschliessend anhaengen.
subprocess.Popen(["wine", "CS3.EXE"], cwd="/home/dh/CServe/CS3", env=env,
                 stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
zielpid = None
for _ in range(60):
    time.sleep(1)
    r = subprocess.run(["pgrep", "-x", "CS3.EXE"], capture_output=True, text=True)
    if r.stdout.strip():
        zielpid = r.stdout.split()[0]
        break
if not zielpid:
    log.write(b"### CLIENT NICHT GESTARTET ###\n"); sys.exit(1)
log.write(("### Client-PID %s ###\n" % zielpid).encode())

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

def s(cmd):
    os.write(fd, (cmd + "\n").encode()); time.sleep(0.35)

def mark(t):
    log.write(("\n### %s ###\n" % t).encode())

def shot(n):
    subprocess.run("DISPLAY=:99 xwd -root -silent | xwdtopnm 2>/dev/null | "
                   "pnmtopng 2>/dev/null > %s/%s" % (W, n), shell=True, env=env)

def click(x, y):
    subprocess.run(["xdotool", "mousemove", str(x), str(y), "click", "1"], env=env)

def key(*ks):
    subprocess.run(["xdotool", "key"] + list(ks), env=env)

def typ(t):
    subprocess.run(["xdotool", "type", "--delay", "60", t], env=env)

time.sleep(3)
s("set pagination off"); s("set confirm off")
s("handle SIGSEGV nostop noprint pass")
# Department-Code auf 8 (Chat) setzen, bevor das Nav-Frame gebaut wird.
# Der Low-Level-Patch auf 0x404AE0 crasht (Navigator-Zustand fehlt);
# auf Nav-Ebene oeffnet der Chat-Desktop sauber und FORMCB wird geladen.
s("break *0x403caf")
s("commands"); s("silent")
s("set *(int*)($ebp+0xc) = 8")
s('printf ">>> NAV-PATCH: Department 8\\n"')
s("continue"); s("end")
s("continue")

# --- Anmeldung und Hauptmenue ---
time.sleep(26)
mark("hauptmenue"); shot("c0_desktop.png")
# Ueber das Page-Feld navigieren statt auf Bildkoordinaten zu klicken -
# der Nav-Patch macht aus jeder Navigation ohnehin Department 8.
click(165, 73); time.sleep(1)
key("ctrl+a"); typ("CIS:CHAT"); time.sleep(1)
key("Return")
mark("navigation ausgeloest")

# --- Verbindung + Chat-Desktop ---
time.sleep(34)
mark("chat-desktop offen")

# Der Nav-Patch hat seine Arbeit getan. Haltepunkte loesen und den
# Debugger **abloesen** - solange gdb haengt, steht der Client bei jedem
# Halt und zeichnet die Fenster nicht neu (Aufnahmen werden schwarz).
os.write(fd, b"\x03"); time.sleep(3)
# Grundwahrheit: welche Raumkennung schickt der Client beim Beitritt?
# 0x12775bd1 ist der Kennungs-Schreiber; zweites Argument zeigt auf die
# 8-Byte-Struktur.
s("break *0x124bfc2e")
s("commands"); s("silent")
s('printf ">>> LISTE-EINFUEGEN 0x124bfc2e\\n"')
s("continue"); s("end")
s("break *0x124e512a")
s("commands"); s("silent")
s('printf ">>> LISTE-EINFUEGEN 0x124e512a\\n"')
s("continue"); s("end")
s("break *0x124eb1eb")
s("commands"); s("silent")
s('printf ">>> LISTE-EINFUEGEN 0x124eb1eb\\n"')
s("continue"); s("end")
s("break *0x124f11e6")
s("commands"); s("silent")
s('printf ">>> LISTE-EINFUEGEN 0x124f11e6\\n"')
s("continue"); s("end")
s("break *0x124f5064")
s("commands"); s("silent")
s('printf ">>> LISTE-EINFUEGEN 0x124f5064\\n"')
s("continue"); s("end")
s("break *0x124f54aa")
s("commands"); s("silent")
s('printf ">>> LISTE-EINFUEGEN 0x124f54aa\\n"')
s("continue"); s("end")
s("break *0x124f598c")
s("commands"); s("silent")
s('printf ">>> LISTE-EINFUEGEN 0x124f598c\\n"')
s("continue"); s("end")
s("break *0x1251b620")
s("commands"); s("silent")
s('printf ">>> LISTE-EINFUEGEN 0x1251b620\\n"')
s("continue"); s("end")
s("break *0x12508d28")
s("commands"); s("silent")
s('printf ">>> LISTE-EINFUEGEN 0x12508d28\\n"')
s("continue"); s("end")

# Untertyp 0x0C: Tor-Ergebnis und ob der virtuelle Aufruf erfolgt
s("break *0x124c2fc9")
s("commands"); s("silent")
s('printf ">>> UC-TOR eax=%p schluessel7=%02x kopf7=%02x\\n", $eax,'
  ' *(unsigned char*)($esi+0x13), *(unsigned char*)($esi+0x1b)')
s("continue"); s("end")
s("break *0x124c2fd2")
s("commands"); s("silent")
s('printf ">>> UC-ANSICHT obj=%p vtbl8=%p BEDINGUNG[obj+8]=%p\\n", $edi, *(int*)(*(int*)$edi + 8), *(int*)($edi + 8)')
s("continue"); s("end")
s("break *0x124c2fd7")
s("commands"); s("silent")
s('printf ">>> UC-WEITER text=%s\\n", *(char**)($esi+0x22)')
s("continue"); s("end")

# Zeilen-Handler (Untertyp 2): Ergebnis der Mitglieds-Suche
s("break *0x1249696b")
s("commands"); s("silent")
s('printf ">>> U2-MITGLIEDSUCHE eax=%p\\n", $eax')
s("continue"); s("end")

# Teilnehmer-Handler: welche Kennungen bekommt das Objekt wirklich?
s("break *0x124991d1")
s("commands"); s("silent")
s('printf ">>> MITGLIED raum=%02x%02x%02x%02x%02x%02x%02x%02x knoten=%02x%02x%02x%02x%02x%02x%02x%02x\\n",'
  ' *(unsigned char*)($edi+0x14), *(unsigned char*)($edi+0x15), *(unsigned char*)($edi+0x16), *(unsigned char*)($edi+0x17),'
  ' *(unsigned char*)($edi+0x18), *(unsigned char*)($edi+0x19), *(unsigned char*)($edi+0x1a), *(unsigned char*)($edi+0x1b),'
  ' *(unsigned char*)($edi+0x0c), *(unsigned char*)($edi+0x0d), *(unsigned char*)($edi+0x0e), *(unsigned char*)($edi+0x0f),'
  ' *(unsigned char*)($edi+0x10), *(unsigned char*)($edi+0x11), *(unsigned char*)($edi+0x12), *(unsigned char*)($edi+0x13)')
s("continue"); s("end")
s("break *0x12775bd1")
s("commands"); s("silent")
s('printf ">>> RAUMKENNUNG %02x %02x %02x %02x %02x %02x %02x %02x\\n",'
  ' *(unsigned char*)(*(int*)($esp+8)+0), *(unsigned char*)(*(int*)($esp+8)+1),'
  ' *(unsigned char*)(*(int*)($esp+8)+2), *(unsigned char*)(*(int*)($esp+8)+3),'
  ' *(unsigned char*)(*(int*)($esp+8)+4), *(unsigned char*)(*(int*)($esp+8)+5),'
  ' *(unsigned char*)(*(int*)($esp+8)+6), *(unsigned char*)(*(int*)($esp+8)+7)')
s("continue"); s("end")
s("continue")
time.sleep(3)
mark("kennungs-haltepunkt scharf")

# --- Chat-Desktop ist offen: in der Seitenleiste auf "Chat" ---
shot("c0b_desktop.png")
# Beim Oeffnen liegt ein modaler Dialog ueber dem Desktop und schluckt
# Klicks - erst wegdruecken.
# Der Dialog erscheint zeitversetzt - mehrfach versuchen, bis er weg ist.
for _ in range(5):
    key("Return"); time.sleep(2)
    key("Escape"); time.sleep(2)
shot("c0c_nachdialog.png")
click(68, 225)
mark("seitenleiste Chat")
time.sleep(18)
mark("raumliste offen"); shot("c1_rooms.png")

# --- Raum betreten ---
# Raum auswaehlen und "Participate" druecken - verlaesslicher als Tastatur,
# weil der Fokus nach dem Oeffnen nicht immer in der Liste liegt.
# Die Schritte sind nicht immer beim ersten Mal erfolgreich (Fokus,
# nachgeladene Ansicht) - deshalb zweimal versuchen.
for _ in range(3):
    click(68, 225)                 # Seitenleiste "Chat"
    time.sleep(6)
    click(250, 260)                # Zeile "Allgemein"
    time.sleep(1)
    click(197, 162)                # Knopf "Participate"
    time.sleep(8)
time.sleep(16)
mark("raum betreten"); shot("c2_join.png")

# --- Zeile tippen und abschicken ---
# Mitschrift einschalten: Hauptfenster wegschieben, dann im Raumfenster
# den Reiter "Record Text" druecken. Danach landet jede dargestellte Zeile
# in C:\CServe\Support\<Raum>.txt.
subprocess.run("DISPLAY=:99 xdotool search --name '^CompuServe' | head -1 | "
               "xargs -r -I{} xdotool windowmove {} 0 430", shell=True, env=env)
time.sleep(2)
click(168, 76)                     # Reiter "Record Text" - genau EINMAL
time.sleep(4)
mark("mitschrift an"); shot("c4_mitschrift.png")
time.sleep(75)                     # der Emulator schickt nach 95 s

typ("Hallo aus dem Emulator")
time.sleep(2)
mark("tippe Zeile"); shot("c5_typed.png")
key("Return")
mark("Zeile abgeschickt")
time.sleep(6)

# Vor der Aufnahme alle Haltepunkte loesen und den Client frei laufen
# lassen - sonst steht er pausiert und zeichnet das Fenster nicht neu.
os.write(fd, b"\x03"); time.sleep(2)
s("delete"); s("continue")
time.sleep(10)
shot("c6_sent.png")

# Das Raumfenster liegt unter dem Hauptfenster - das Hauptfenster
# wegschieben, statt zu versuchen, das Raumfenster zu heben.
subprocess.run("DISPLAY=:99 xdotool search --name '^CompuServe' | head -1 | "
               "xargs -r -I{} xdotool windowmove {} 0 430", shell=True, env=env)
time.sleep(3)
shot("c7_raum.png")

# Reiter "Who's Here" oeffnen - dort stehen die Teilnehmer mit Namen
click(82, 76)
time.sleep(3)
shot("c8_whoshere.png")

os.write(fd, b"\x03"); time.sleep(2)
s("echo === DONE ===")
time.sleep(2)
mark("DONE")
