# Dienstsuche ("Find")

**GELOEST (29.08.2026).** Die Dienstsuche funktioniert vollstaendig und
ist sichtbar gegen WinCIM 3.0.2 (unter wine-11.14) verifiziert: Suchbegriff
eingeben -> Trefferliste (Service + Location) -> Treffer anklicken ->
Navigation zum Dienst.

**Der entscheidende Fund:** Die Antwort ist **Typ 0x23**, nicht 0x22. Der
Client sendet die Anfrage als 0x22 und **wartet auf eine Antwort vom Typ
0x23** (Empfangsweiche `0x12768a42`, Vergleich bei `0x12768b11`:
`[conn+0x23] == erwarteter Typ 0x23`). Eine 0x22-Antwort wird nie gematcht -
das erklaert alle frueheren "0 Items". Das Format selbst (aus Parser
`0x1276a9a3`) war von Anfang an richtig:

```
Strom 1, Typ 0x23:
  Byte  merkmale:  Bits 0-6 = Anzahl Treffer, Bit 7 = Flag (0)
  Anzahl mal:
      Text  (Dienstname/Titel)
      Text  (Ziel/Seitenname, erscheint als "Location")
```

Die Anzahl muss so klein bleiben, dass die Antwort in ein B+-Paket passt
(der Emulator begrenzt auf 12 Treffer). Umgesetzt in `HmiContent.FindServices`
und `Hmi.SearchReply` (Typ `Hmi.TypeFindReply` = 0x23).

**Wie es gefunden wurde:** Mit `ptrace_scope=0` konnte sich **gdb** stabil
an den wine-Prozess haengen (winedbg war zu instabil). Am Wait `0x12768a42`
zeigte sich `eax=0` (kein Match), und der Vergleich bei `0x12768b11`
verlangte Typ 0x23. Der Rest war ein Zweizeiler.

Die Untersuchung, die dorthin fuehrte, steht unten.

## Was gemessen ist

Der Knopf "Find" (Werkzeugleiste oder Seitenleiste) oeffnet den nativen
Dialog **"Services Search"** - ein MFC-Fenster in `CS3.EXE`
(`CServiceSearchDoc`/`CServiceSearchView`/`CServiceSearchTabView`), kein
host-geliefertes Formular. Der Dialog hat ein Eingabefeld (`Edit`), eine
Ergebnisliste (`SysListView32`) und einen `SEARCH`-Knopf; die Struktur
wurde am laufenden Client mit `winedbg` (`info wnd`) bestaetigt.

Beim Absenden schickt der Client eine gewoehnliche HMI-Nachricht:

```
Strom 1, Typ 0x22:   <Byte art> <Text suchbegriff>
```

Beobachtet fuer die Eingabe "WEATHER":

```
4C 01 22 14 57 45 41 54 48 45 52 00
         |  |
         |  +-- "WEATHER\0"
         +-- art = 0x14
```

`art = 0x14` (20) ist die Suchart/-kategorie (Dienstsuche). Der Emulator
liest Byte + Text und antwortet mit einer Seite (`0x27`), deren Eintraege
die Treffer sind (`CIS3Session` Fall `Hmi.TypeFind`, `HmiContent.FindResults`).

## Was verifiziert ist - und was widerlegt

* **Verifiziert (Request):** Die Nachricht kommt genau so an - Strom 1,
  Typ 0x22, Byte 0x14, dann der nullterminierte Suchbegriff. Mehrfaches
  Suchen schickt sauber wieder ein 0x22; der Emulator bringt den Client
  nicht aus dem Takt.
* **Widerlegt (Antwort = Seite 0x27):** Eine Seite ist **nicht** das
  richtige Antwortformat. Gemessen mit einem Haltepunkt auf dem
  Seiten-Leser des Clients (`0x1276b0cd`, der 0x27-Parser):

  * Bei einer **normalen** Seitennavigation (What's New -> `0x27`) wird
    der Haltepunkt **getroffen**.
  * Bei der **Suchantwort** (unser `0x27` auf das 0x22) wird er **nicht
    getroffen**.

  Der Client leitet ein `0x27` in diesem Zusammenhang also gar nicht an
  den Seiten-Leser weiter - er verwirft es still (kein Fehler 0x504,
  aber auch keine Verarbeitung). Die frueher gesendete Ergebnisseite war
  damit eine unbestaetigte Annahme, die die Messung widerlegt hat.

Der Emulator dekodiert den Request deshalb weiterhin und protokolliert
ihn, sendet aber **keine** (falsche) Antwort mehr.

## Offen

* **Das richtige Antwortformat bestimmen.** Der Client wartet nach dem
  0x22 auf einen bestimmten Antworttyp (steht in `conn+0x23`). Den am
  laufenden Client auszulesen scheiterte bisher an der Debugger-Handhabung
  (Thread-Wechsel, langer Keepalive-Takt). Ein statischer Weg: den
  0x22-Sender in `CS3.EXE`/`CCTN240C` finden und sehen, welchen
  Antworttyp er als erwartet einträgt. Kandidaten aus dem
  Antwort-Dispatcher `0x1276abc9`: 0x09 (Status), 0x28 (Artikelkopf),
  0x2D, 0x2E, 0x39 - `0x27` ist ausgeschlossen.
* **Sichtbarkeit:** Der Dialog rendert unter wine 9.0 blank (auch ohne
  uxtheme/comctl32). Die Steuerelemente existieren (per winedbg belegt).
  Zur visuellen Bestaetigung braeuchte es ein anderes wine oder echtes
  Windows.
* Die "Start Internet search"- und "GO"-Knoepfe desselben Dialogs
  (`SRCHINET`, `GO`) sind noch nicht beobachtet.

## Vertiefung: das Sende-/Warte-Muster (statisch)

Alle Such-Sender in `CCTN240C.DLL` folgen demselben Muster - Nachricht
bauen (`StartMessage` 0x1276848c), senden (`Flush` 0x1276878f), dann
**synchron auf die Antwort warten** (`0x12768a42`, die Empfangsweiche,
mit dem erwarteten Typ als Argument):

```
0x1276c918  (Strom-8-Sender):  0x22 senden -> auf 0x22 warten (0x1276c959)
0x1277a4ac  (Strom-6-Sender):  0x22 senden -> auf 0x22 warten
```

Daraus schien zu folgen: die Antwort auf 0x22 ist wieder **Typ 0x22**,
und der Leser `0x1276c959` liest daraus einen Text (`0x127692a1` bei
`0x1276c992`).

**Gegenprobe am laufenden Client hat das aber widerlegt:** Ein
Haltepunkt auf `0x1276c959` **und** auf dem Text-Leser `0x1276c992` wird
bei einer echten Suche aus dem "Services Search"-Dialog **nicht
getroffen** (der Haltepunkt-Mechanismus funktioniert - beim Seiten-Leser
0x1276b0cd feuert er). Diese CCTN-Sender sind also **nicht** der Pfad des
Dialogs; es sind die Foren-internen Suchen (Member/Message, Stroeme 6/8).

Der Pfad der **Dienstsuche** (Strom 1, Typ 0x22) sitzt in `CS3.EXE`
(`CServiceSearchView`) und benutzt einen eigenen Antwort-Handler, der
noch nicht lokalisiert ist. Eine testweise 0x22-Antwort (mit Text) nimmt
der Client zwar **ohne Fehler** an, aber ohne dass sich bestaetigen
laesst, dass sie verarbeitet wird - der zugehoerige Leser wurde nicht
gefunden, und der Dialog rendert blank.

### RE des Dienstsuche-Pfads (CS3.EXE)

Der Sende-/Antwortpfad der Dienstsuche wurde am laufenden Client
zurueckverfolgt (bedingter Haltepunkt auf `StartMessage` bei type==0x22,
Backtrace):

```
CS3.EXE  0x43f060   baut und sendet die Suche, verarbeitet die Antwort
   +-- ord_2148 (CS3COR)   Nachricht beginnen (Strom 1, Typ 0x22)
   +-- 0x1276a8e5          art-Byte 0x14 anhaengen
   +-- 0x1276ba3b          Suchbegriff (Text) anhaengen
   +-- ord_3442 (CS3COR)   senden (Flush)
   +-- ab 0x43f124         Antwort verarbeiten
CS3COR   0x12008a26   (die Seitenanfrage-Funktion; Suche und normale
                       Seiten teilen sie sich, ueber ein polymorphes
                       Handler-Objekt - deshalb kein Seiten-Leser 0x27)
```

**Verifiziert:** Die Antwort ist **Typ 0x22** und wird von `0x43f060`
verarbeitet - ein Haltepunkt auf `0x43f124` (Beginn der
Antwortverarbeitung) wird getroffen, wenn der Emulator eine 0x22-Antwort
schickt. Der widerlegte `0x27`-Pfad wird hier gar nicht erst betreten.

**Noch offen - die Feldstruktur der 0x22-Antwort:** Eine Antwort mit nur
einem Text-Feld reicht **nicht**: der Parser liest das erste Feld und
**blockiert dann** auf weitere B+-Daten. Die Antwort hat also mehrere
Felder. Welche genau, liess sich bisher nicht sauber bestimmen:

* Statisch ist `0x43f060` schwer zu lesen (MFC, CString-Konstruktoren/
  Destruktoren wie `0x12743bfa` mischen sich unter die Feldzugriffe).
* Empirisch fehlt die Rueckmeldung: der Dialog rendert unter wine blank,
  die einzige Erfolgskontrolle ist "Parser laeuft durch vs. blockiert"
  am Debugger.

**Naechster Schritt (klar umrissen):** Iterativ die 0x22-Antwort
wachsen lassen und je Versuch einen Haltepunkt auf das `ret` von
`0x43f060` setzen - laeuft der Parser durch, ist das Feld passend; sonst
das naechste Feld ergaenzen. So laesst sich die Struktur Feld fuer Feld
einkreisen, wie beim Rest des Protokolls.

### Messung der 0x22-Antwort (Feldstruktur)

Der Parser `0x43f060` liest die 0x22-Antwort. Sein Erfolgspfad endet bei
`0x43f1d4` (`mov eax, 1`), das `ret` bei `0x43f1e9` - beides taugt als
Orakel am Debugger. Am laufenden Client gemessen (Emulator sendet eine
konfigurierbare 0x22-Nutzlast):

* **Die Antwort beginnt mit einem Byte.** Der erste Feld-Leser nach dem
  Senden ist der Byte-Leser `0x12769141`, nicht der Text-Leser. Eine
  Antwort, die mit Text beginnt, laesst den Parser blockieren.
* **Byte1 = 0** fuehrt ueber einen Nicht-Erfolgs-Zweig zum `ret`
  (`0x43f1d4` wird nicht getroffen) - vermutlich "keine Treffer" oder
  ein Fehlercode.
* Eine Antwort aus zwei Bytes plus Fuellbytes liess den Parser sauber in
  die Nachrichtenschleife zuruecckehren (kein Blockieren), aber der
  Erfolgspfad `0x43f1d4` wurde mit den probierten kurzen Nutzlasten nicht
  zuverlaessig erreicht.

Die **vollstaendige** Feldstruktur (welche Bytes/Woerter/Texte in welcher
Reihenfolge, wie die Trefferliste kodiert ist) blieb offen. Zwei Gruende:

1. **Keine Sichtkontrolle.** Der Dialog rendert unter wine 9.0 blank.
   Das einzige Orakel ist "Parser laeuft durch / blockiert / Erfolgspfad"
   am Debugger - das sagt nichts darueber, ob die Trefferliste *richtig*
   gefuellt wird. Selbst ein sauber geparster Reply liesse sich hier
   nicht als *korrekt* bestaetigen.
2. **Messrauschen.** Ein blockierter Parse laesst den Client in einem
   Zwischenzustand, der die naechste Messung verfaelscht; die
   Feld-Leser feuern zudem fuer jeden Nachrichtentyp, nicht nur fuer die
   Suche.

**Fazit:** Der Request ist vollstaendig verifiziert, der Antworttyp
(0x22), der Parser (`0x43f060`) und das erste Feld (Byte) ebenso. Die
restliche Feldstruktur braucht einen Client, der den Dialog **sichtbar**
rendert - dann liesse sie sich Feld fuer Feld einkreisen und die
Trefferanzeige tatsaechlich verifizieren. Unter wine 9.0 ist an dieser
Stelle eine harte Grenze erreicht.

### Sichtbare Iteration unter wine-11.14 (29.08.2026)

Mit dem gerenderten Suchdialog (siehe [RENDERING-WINE11.md](RENDERING-WINE11.md))
liess sich das Antwortformat endlich *sehen* statt nur erraten. Ergebnis
vieler Versuche, jeweils gegen die sichtbare Ergebnisliste geprueft:

* **Das erste Byte ist KEINE Anzahl.** Die Werte 0x00, 0x01, 0x05 und
  0x20 als erstes Byte ergeben alle "No items were found" - **ohne
  Absturz**. Waere es eine Anzahl, haette 0x20 (=32) den Parser 32 Items
  aus leeren Daten lesen lassen und ihn zum Absturz gebracht. Tut es
  nicht.
* **Bit 7 (0x80) des ersten Bytes loest Item-Lesen aus.** Ein erstes
  Byte mit gesetztem Bit 7 bringt den Parser zum **Absturz** (er liest
  eine Item-Struktur, die meine Testdaten nicht korrekt fuellen). Ohne
  Bit 7 liest er keine Items.
* Getestete Formate - alle 0 Treffer: `Anzahl + {Text,Text}`,
  `+{Text,Text,Byte}`, `+{Byte,Text,Text}`, `+{Text,Text,3Byte}`,
  Wort-Anzahl, fuehrende Kopfbytes, Text-Liste mit Terminator. Keines
  fuellt die Liste.

**Der Item-Record ist 12 Byte** `{String, String, Wert}` (aus dem
Konstruktor CS3.EXE `0x43f210` abgeleitet: zwei CStrings + ein Wert).
Der Parser `[ebx]` bei `0x43f124` fuellt sie und gibt die Anzahl zurueck
- aber sein exaktes Wireformat ist noch offen.

**Blocker:** Der `[ebx]`-Parser liess sich nicht auslesen. Das winedbg
des lutris-wine-11.14 ist beim Anhaengen/Fortsetzen instabil und bringt
den Client jedes Mal zum Absturz, bevor der Haltepunkt bei einer echten
Suche greift. Ein stabilerer Debugger-Zugang (oder ein Patch, der den
Absturz-Handler abfaengt) ist noetig, um `*(ebx)` zu lesen und die
Parser-Methode zu disassemblieren.

### Parser identifiziert (29.08.2026, wine-9.0-winedbg)

Wichtige Fortschritte mit einem stabilen Debugger-Zugang:

* **winedbg-9.0-Attach funktioniert** (das lutris-winedbg-11.14 crasht,
  aber das System-winedbg-9.0 haengt sich stabil an). Der Suchdialog
  rendert unter wine 9.0 zwar blank, aber der SEARCH-Knopf ist der
  **Default-Button** - also feuert **Enter** die Suche, auch blind.
* **Der Parser ist `0x1276a9a3` in CCTN240C** - per Live-Backtrace und
  Eintritts-Haltepunkt bestaetigt (Byte-Leser <- `0x1276a9c3` <-
  `0x43f0d6`). Aufgerufen aus der CS3.EXE-Suchfunktion `0x43f060` ueber
  die Sende-/Parse-Funktion `0x1276a8e5` (die das 0x22 sendet und den
  Reply parst). Der `[ebx]`-Aufruf bei `0x43f124` ist dagegen ein
  No-Op-Stub (`0x43b1f0` = `ret 8`).
* **Struktur von `0x1276a9a3` dekodiert:**
  ```
  Byte merkmale:  Bit 7 (0x80) = Flag, Bits 0-6 = Anzahl
  wenn Anzahl != 0:  Puffer (Anzahl-1)*12 + 14 Byte allokieren
  Schleife index = 0 .. Anzahl-1:
      wenn Flag:  Byte
      Text        -> Item+6
      Text        -> Item+2
      wenn Flag:  Byte -> Item+0xa
  ```

**Ungeloest - die Contradiction:** Nach dem Code muesste `Anzahl=1`
(merkmale=0x01) genau 1 Item lesen (2 Texte). Gemessen liest der Parser
aber nach dem merkmale-Byte **keine** Texte mehr und der Client zeigt
"0 Items". Weder `Anzahl=N` noch `N+1` fuellen die Liste. Warum die
Schleife nicht laeuft, liess sich nicht klaeren: die winedbg-Sitzung
wurde beim Setzen mehrerer Haltepunkte und wiederholtem Fortsetzen
zunehmend unzuverlaessig (Befehle werden nur im gestoppten Zustand
verarbeitet, Treffer wurden verschluckt).

**Konkreter naechster Schritt:** Am Parser-Eintritt `0x1276a9a3` den
empfangenen Reply-Puffer (ueber das conn-Argument) auslesen und Schritt
fuer Schritt durch die Schleife gehen - mit `ptrace_scope=0` und **gdb**
statt winedbg (gdb ist blockiert, solange ptrace_scope=1; ein
`sudo sysctl -w kernel.yama.ptrace_scope=0` schaltet es frei). Dann ist
sichtbar, welchen Wert der Parser als Anzahl liest und wo die Schleife
aussteigt.

### Stand der Antwort-Hypothesen

| Antworttyp | Ergebnis |
|---|---|
| `0x27` (Seite) | **widerlegt** - Seiten-Leser 0x1276b0cd wird nicht getroffen |
| `0x22` (Text)  | **unbestaetigt** - kein Fehler, aber CCTN-Leser 0x1276c959 nicht getroffen; Dialog blank |

Der naechste Ansatz ist der Antwort-Handler in **`CS3.EXE`**: die
`SEARCH`-Behandlung in `CServiceSearchView` finden und sehen, welche
CS3COR-Funktion sie zum Senden/Empfangen aufruft.

## Diagnosehilfe im Emulator

Beim Nachmessen half, den Client bewusst warten zu lassen: der frühere
Umschalter `CIS_NOFIND=1` liess die 0x22-Antwort aus. Er ist wieder
entfernt, weil der Emulator jetzt ohnehin nicht mehr auf 0x22 antwortet.
Wer den erwarteten Typ misst, laesst den Client nach dem 0x22 warten und
liest `conn+0x22`/`conn+0x23` (Strom/Typ der erwarteten Antwort).
