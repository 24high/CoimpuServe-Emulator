# Woran ich als naechstes arbeiten wollte

Kurzfassung fuer den Wiedereinstieg. Der ausfuehrliche Protokollstand steht
in [HMI-PROTOKOLL.md](HMI-PROTOKOLL.md) und [SECURE-LOGIN.md](SECURE-LOGIN.md).

## Stand

Der Emulator funktioniert. WinCIM 3.0.2 meldet sich an, geht online und
zeigt navigierbare Seiten und Artikeltexte, die aus `HmiContent.cs`
kommen. Anmeldung, Terminalaushandlung, CIS B Plus und die HMI-Schicht
sind vollstaendig nachgebaut und gegen den echten Client geprueft.

**Die elektronische Post laeuft** (28.08.2026). Ueber Mail Centre ->
Get Mail fragt der Client `HOM:MAILHMI` an und bekommt einen echten
Posteingang: eine Liste mit einem Eintrag je Nachricht (Betreff und
Absender), jede Nachricht per Doppelklick als lesbarer Artikel mit
Kopf (Von/Datum/Betreff) und Rumpf. Live gegen WinCIM geprueft - siehe
[POST.md](POST.md). Der Bestand steht in `HmiContent.cs`
(`BuildMailbox`/`BuildMailPages`); wer echte Post anbinden will, ersetzt
`BuildMailbox`.

**Die Foren laufen** (29.08.2026). Der Klick auf "Forums &
Communities" fragt schlicht `CIS:FORUMS` an (Strom 1, Typ 0x24) - wie
die Post also eine gewoehnliche HMI-Seite, kein Formular. Der Emulator
liefert eine navigierbare Struktur: Forenuebersicht -> Forum
(Nachrichtenbrett, Bibliothek, Info) -> Beitragsliste -> Beitrag als
Artikel. Live gegen WinCIM geprueft. Inhalt in `HmiContent.cs`
(`BuildForums`/`BuildForumPages`).

**Die Dienstsuche ("Find") ist teilweise umgesetzt.** Korrektur zur
frueheren Annahme: das "Services Search"-Fenster ist **kein** Formular,
sondern ein nativer MFC-Dialog in `CS3.EXE` (Eingabefeld, Ergebnisliste,
SEARCH-Knopf, per winedbg belegt). Beim Absenden schickt er eine
gewoehnliche HMI-Nachricht **Strom 1, Typ 0x22** (`<Byte art> <Text>`).
Der Emulator liest sie (Byte + Text). Eine Ergebnisseite (0x27) als
Antwort ist aber **widerlegt**: ein Haltepunkt auf dem Seiten-Leser des
Clients (`0x1276b0cd`) wird bei einer normalen Seite getroffen, bei der
Suchantwort nicht - der Client verarbeitet ein 0x27 hier also gar nicht.
Der Emulator dekodiert den Request daher nur noch und antwortet (vorerst)
nicht. Das richtige Antwortformat ist offen. Naeheres in
[SUCHE.md](SUCHE.md). Das FORMCB-Formularsystem (846 KB) betrifft die
**Foren-interne** Suche (Member/Message/Library), nicht diese
Dienstsuche.

Offen sind noch: Post **senden** und **verfassen** (native Postfenster,
eigener Weg, nicht HMI), die **Dienstsuche** (FORMCB-Formulare), **News**
(`NEWS.DLL`), **Dateiuebertragung** (Forenbibliotheken) und die
**Formularschicht** allgemein. Alles was der Client als ausfuellbares
Formular zeigt, haengt an FORMCB - das zu zerlegen oeffnet mehrere
Funktionen auf einmal.

## Die Postweiche ist gemessen (28.08.2026)

Beide Fragen sind am laufenden Client mit `winedbg` beantwortet.

### Ergebnis in einem Satz

`[conn+0x9c]` ist **1**, nicht 2. Gesetzt wird es beim Programmstart aus
`[Infoplex] Use-IPX-For-Mail` in **`C:\CServe\CS3\CS3.ini`** - nicht in
`CIS.INI`. Ohne diesen Eintrag laeuft die Post als **ganz normale
HMI-Seite** `HOM:MAILHMI` ueber Strom 1, Typ `0x24`.

### Was gemessen wurde

`0x12025f00` (**nicht** `0x12025f06` - dort beginnt nur der
SEH-Rahmen; der Prolog `mov eax, fs:[0]` liegt sechs Byte davor, und
genau deshalb schien die Funktion referenzlos zu sein):

```
Haltepunkt 0x12025f00 trifft beim Programmstart, ecx = 0x01b73ea4
Aufrufkette: WinMain -> InitInstance -> cs3+0x4f6f -> cs3+0x1e1e0
             -> cs3+0x1209e (ord 2688) -> cs3cor+0x26961 -> hier
[ecx+0x12c] -> "C:\CServe\CS3\CS3.INI"      <- die Profildatei
[ecx+0x48]  -> "CONNECT.SCR"
ord676 liefert 1 (Datei gelesen), a = 0, b = 0
=> [ecx+0x9c] = 1
```

`0x12008ee0` beim Druck auf **Get Mail** im Mail Centre:

```
EAX = 0x00000001  ->  al = 1
ECX = 0x01b73ea4  ->  dasselbe Objekt wie oben
Aufruf aus einer MFC-Befehlsleitung (WM_COMMAND 0x3e81)
```

Das Objekt, dessen `+0x9c` gesetzt wird, **ist** das `conn`-Objekt der
Weiche - beide Haltepunkte sehen `0x01b73ea4`.

### Gegenprobe

Mit

```ini
[Infoplex]
Use-IPX-For-Mail=1
Enabled=1
```

in `C:\CServe\CS3\CS3.ini` liest `ord676` a = 1, b = 1, setzt
`[conn+0x9c] = 2`, und `0x12008ee0` sieht ohne jeden Eingriff `al = 2`.
Die Weiche springt dann nach `0x1204e2b0`.

### Der Infoplex-Zweig fuehrt nicht ans Netz

`0x1204e2b0` oeffnet zwei Fenster - "Connection : CIS Connection" und
"Required Connection Information" mit zwei Eingabefeldern (das zweite
mit `ES_PASSWORD`) - und bleibt dort stehen. Auf die Leitung geht nichts.
Die Texte dazu stehen in `CCTN240C.DLL`:

```
Please enter your Infoplex address
Please enter the Infoplex PPN's password
Please enter your individual Infoplex password
```

Es fehlen also die Infoplex-Felder des Verbindungsprofils (die Offsets
`0x13c`, `0x165`, `0x17f`, `0xa00`, `0xa29`, `0xa62`, die `ord 434`
liest). Der Zweig ist ein zweiter, eigener Zugang - kein Rueckfall auf
HMI. Fuer den Emulator ist `[conn+0x9c] = 1` also der richtige und
einzig gangbare Zustand; die `[Infoplex]`-Zeilen wurden nach der
Gegenprobe wieder entfernt.

### Was der Client tatsaechlich schickt

Ohne `[Infoplex]`, Klick auf Mail Centre -> Get Mail, frisch offline:

```
HMI < Strom 1 Typ 0x24  48 4F 4D 3A 4D 41 49 4C 48 4D 49 00   "HOM:MAILHMI"
HMI > Seite CIS:MAIL (2 Eintraege)
HMI < Strom 1 Typ 0x34  "CIS:MAIL" 0F 03
```

Die Post ist damit eine gewoehnliche Seitenanfrage. Der naechste Schritt
ist keine weitere Messung mehr, sondern Inhalt: `HOM:MAILHMI` mit einer
echten Nachrichtenliste beantworten und die Eintraege auf Artikeltexte
zeigen lassen.

## Wie man am laufenden Client misst

`kernel.yama.ptrace_scope` stand auf 1 und liess sich ohne Passwort
nicht senken - **noetig war es nicht**: `winedbg` haengt sich trotzdem an
(Wine setzt `PR_SET_PTRACER`). Drei Dinge muss man wissen:

* **`winedbg` braucht ein Terminal.** Ueber eine Pipe nimmt es zwar
  Befehle an, gibt aber nichts zurueck, und Zeilen muessen mit `\r`
  enden. Mit `script -q -f -c winedbg protokoll.txt < steuerfifo` laeuft
  es sauber; `printf '\003' > steuerfifo` ist Strg-C und haelt den
  Client an.
* **Nicht auf dem Bildschirm des Benutzers arbeiten.** `Xephyr :99
  -screen 1152x864 -ac` gibt einen eigenen Bildschirm; darin
  `DISPLAY=:99 wine CS3.EXE`, dazu `DISPLAY=:99 marco` als
  Fensterverwaltung (ohne sie zeichnen sich Dialoge gar nicht erst).
  Bild holen mit `DISPLAY=:99 xwd -root`, klicken mit
  `DISPLAY=:99 xdotool`.
* **Von Hand starten, nicht anhaengen**, wenn man `0x12025f00` sehen
  will - die Funktion laeuft in `InitInstance`, lange bevor man sich
  anhaengen kann. `winedbg 'C:\CServe\CS3\CS3.EXE'` haelt vor dem
  Programmstart an.
* `set *(int*)ADRESSE = WERT` funktioniert in `winedbg` **nicht**
  (stillschweigend wirkungslos). Register lassen sich mit
  `set $eax = 2` aendern, Speicher nur ueber die Anwendung selbst.

## Umgebung

Emulator starten:

```bash
cd "/home/dh/CoimpuServe Emulator/tools/emutest"
cp ../../bin/Debug/users.dat .
dotnet run 4144
```

Client starten:

```bash
cd /home/dh/CServe/CS3 && WINEDEBUG=-all wine "C:\CServe\CS3\CS3.EXE"
```

Benutzer `1234`, Passwort `test123`. In `CS3.ini` zeigt `HostIPAddress`
auf `127.0.0.1`, Port 4144.

Mit `CIS_WIRE=1` schreibt die B+-Schicht jedes Byte mit.

## Fallstricke, die schon Zeit gekostet haben

* **Kein linearer Durchlauf ueber `.text`.** Der Dekoder laeuft nach dem
  ersten Fehltritt aus dem Takt und liefert stillschweigend Unsinn.
  Immer funktionsweise ab einem Prolog dekodieren (`pe.py func`).
* **Nicht blind auf Bildschirmkoordinaten klicken.** Der Benutzer arbeitet
  am selben Rechner; Klicks landen sonst in seinen Fenstern. Vor jedem
  Klick die Fensterlage mit `wmctrl -lG` pruefen.
* **Leere Pflichttexte lassen WinCIM abstuerzen** - `0x127692a1` liefert
  bei Laenge 0 einen Nullzeiger.
* **Die erste HMI-Antwort nach dem B+-Aufbau wird verschluckt**, deshalb
  schickt der Emulator sie zweimal.

## Werkzeuge

* `tools/pe.py` - die DLLs lesen (disasm, func, exports, imports, xrefs, calls)
* `tools/emutest/` - kopfloser Testlauf
* `tools-hostprobe.py`, `tools-bplus.py` - Python-Probehost aus der
  Rekonstruktionsphase, gut zum schnellen Ausprobieren einzelner
  Nachrichtentypen
