# Haengt gdb an den LAUFENDEN Client, setzt den Nav-Patch (Department 8)
# und loest sich nach 150 Sekunden sauber wieder ab. In diesem Zeitfenster
# klickt man den Chat-Globus - die Navigation wird dann zum Chat-Desktop.
import os, time, pty, subprocess, select, threading, sys

W = "/tmp/claude-1000/-home-dh-CoimpuServe-Emulator/59f599b7-e09a-41e3-a81b-dde88f0f83b9/scratchpad"
env = dict(os.environ, DISPLAY=":99", WINEPREFIX=os.path.expanduser("~/.wine"), WINEDEBUG="-all")

r = subprocess.run(["pgrep", "-x", "CS3.EXE"], capture_output=True, text=True)
if not r.stdout.strip():
    print("kein Client"); sys.exit(1)
zielpid = r.stdout.split()[0]

log = open(W + "/patch.log", "ab", buffering=0)
pid, fd = pty.fork()
if pid == 0:
    os.execvpe("gdb", ["gdb", "-q", "-p", zielpid], env)

def pump():
    while True:
        try:
            rr, _, _ = select.select([fd], [], [], 1)
            if rr:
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
log.write(b"\n### PATCH AKTIV - jetzt klicken ###\n")

time.sleep(150)

os.write(fd, b"\x03"); time.sleep(3)
g("delete"); g("detach"); g("quit")
time.sleep(3)
log.write(b"\n### PATCH ABGELOEST ###\n")
