# Werkzeuge

## emutest - kopfloser Testlauf

Startet den Emulator ohne Oberflaeche, damit man ihn auch ohne Windows
gegen einen echten WinCIM laufen lassen kann. Braucht nur das .NET-SDK:

```bash
cd tools/emutest
dotnet run 4144
```

Der Port ist frei waehlbar. `dotnet run selftest` prueft nur die
Referenzvektoren des Secure Login Protocol und beendet sich.

Die Benutzerdatei `users.dat` sucht der Emulator im aktuellen Verzeichnis;
am einfachsten kopiert man sie aus `bin/Debug/` daneben.

Mit `CIS_WIRE=1` schreibt die B+-Schicht jedes gesendete und empfangene
Byte ins Protokoll - unentbehrlich, wenn am Rahmenformat etwas klemmt.

## tools-bplus.py, tools-hostprobe.py

Der Python-Probehost aus der Rekonstruktionsphase. `tools-bplus.py` baut
B+-Pakete, `tools-hostprobe.py` spielt einen Host und laesst sich schnell
umbauen, um einzelne Nachrichtentypen gegen den echten Client zu testen.
Beide liegen im Projektstammverzeichnis.

## pe.py - die DLLs lesen

Das Werkzeug, mit dem das HMI-Protokoll aus `CCTN240C.DLL` und
`CS3COR.DLL` zurueckgewonnen wurde. Braucht nur `capstone`.

```bash
python3 pe.py disasm /pfad/CCTN240C.DLL 0x1276848c 40
python3 pe.py func   /pfad/CCTN240C.DLL 0x1276b668
python3 pe.py exports /pfad/CCTN240C.DLL 240 260
python3 pe.py imports /pfad/CS3COR.DLL 0x1209d3c8
python3 pe.py xrefs  /pfad/CS3COR.DLL ADMHMI
python3 pe.py calls  /pfad/CCTN240C.DLL 0x1276848c
```

Der nuetzlichste Griff: `calls` auf `StartMessage` (`0x1276848c`) liefert
alle 190 Stellen, an denen der Client eine HMI-Nachricht baut - und damit
die vollstaendige Typtabelle.
