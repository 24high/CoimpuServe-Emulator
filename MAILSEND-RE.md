# Mail-Senden: RE der HMI-Transaktion (Stand 29.08.2026)

Ziel: welche Host-Antwort bewegt den Client zum Upload der Outbox-Mail,
und wie ist die Upload-Nachricht aufgebaut. Fortschritt via Ghidra-
headless-Decompile von CS3COR.DLL (Pipeline siehe unten).

## Die Mail-Dispatch-Kette (CS3COR.DLL)

- **FUN_12008a26** - Mail-Weiche. Vergleicht den Seitennamen mit
  "HOM:MAILHMI" (String @0x1209339c) und mit Sub-Namen (@0x120931d0/e0/f0).
  Verzweigt bei `*(conn+0x9c) == 2` in den **Infoplex-Pfad**
  (func_0x1204e2b0), sonst in den **HMI-Pfad** (func_0x12018130).
  Am Ende iteriert sie die Outbox-Eintraege und entfernt gesendete
  (Schleife mit strcmp + func_0x12073b92). Prueft auch "X-CSI"
  (@0x12093390) - der CompuServe-Mail-Header-Praefix.
  -> re/decomp-mail-dispatch.c

- **func_0x12018130** - duenner Wrapper um func_0x120177b0.

- **func_0x120177b0** - die generische HMI-Transaktion. Liest den
  Seiten-**Typ** (func_0x12072eba/ec0/eb4) und dispatcht per
  `switch(pageType)` auf Controller-Vtable-Methoden
  (`*(conn+0xbc)`-Vtable, Offsets +0x24/0x38/0x40/0x3c/0x48/0x4c/0x50/
  0x54/0x58). Jeder Case behandelt einen Seitentyp (Menue, Text, Formular,
  ...). Der Host bestimmt ueber den Page-Typ, welcher Case laeuft.
  -> re/decomp-hmi-transaction.c

## Der Kern-Befund

Der Client ist **host-getrieben**: Welche Aktion (inkl. Mail-Upload) er
ausfuehrt, entscheidet der **Page-Typ**, den der Host in der HMI-Antwort
liefert. Mein Emulator sendet die Mail-Seite als generische Menue-Seite;
der Client rendert sie nur und laedt nichts hoch. Der Sende-Task schickt
Typ 0x34 (`CIS:MAIL\0 0F 06`); mein Emulator antwortet 0x35 "0 Eintraege"
(als Scroll interpretiert), was den Upload nicht ausloest.

## Offen (der letzte Meter)

1. Den Page-Typ-Wert bestimmen, der den Upload-Case im switch von
   func_0x120177b0 trifft (func_0x12072eba dekodiert ihn aus der Antwort).
2. Die Controller-Vtable-Methode dieses Case dekompilieren -> Format der
   Upload-Nachricht (Empfaenger/Betreff/Rumpf).
3. Emulator: Mail-Seite mit diesem Typ senden + Upload-Nachricht annehmen.

## Ghidra-headless-Pipeline (funktioniert, wiederverwendbar)

Projekt `/home/dh/CServe` an temporaeren Ort kopieren (GUI haelt Lock),
dann `analyzeHeadless <kopie> CServe -process CS3COR.DLL -noanalysis
-scriptPath <dir> -postScript <script>.java`. WICHTIG: Ghidra 12 braucht
fuer Python **PyGhidra**; einfacher sind **Java**-GhidraScripts (Klassenname
== Dateiname, kein `enum` o.ae. als Name). Die Projekt-Analyse hat in den
Mail-Regionen keine Funktionen angelegt - im Skript per
`disassemble(addr); createFunction(addr,null)` nachziehen, dann
`DecompInterface.decompileFunction`. Funktionsanfaenge notfalls per
Prolog-Scan (`55 8B EC`) rueckwaerts (tools/pe.py-Stil).

## gdb-Sackgasse
Direktes gdb-attach an den wine-11.14-Client crasht (`amd64_create_
target_description: !is_x32`-Assertion an den WoW64-32-Bit-Threads).
Fuer dynamische RE braeuchte es winedbg-Gateway oder einen 32-bit-Client.

## Dynamische RE (wine-9.0 + gdb) - 29.08.2026 spaet

Debugger-Durchbruch: der Client laeuft auch unter dem 32-bit System-wine-9.0
(`~/.wine`, teilt sich `C:\CServe` => dieselbe Outbox-Testmail). Dort
attacht **gdb sauber** (kein WoW64-is_x32-Crash). Noetig: CIS.INI
HMITimeout/HMIMaxTime hochsetzen (z.B. 900), sonst "Protocol timed out",
weil gdb den Client am Breakpoint >60s pausiert (danach auf 60/120 zurueck).

Beobachtet (bp 0x12008a26 = Mail-Dispatch; bp 0x12017c89 = Switch
`jmp [eax*4+0x12017fa8]`, eax=pageType):
- Receive-Task (0x24 -> meine CIS:MAIL-Seite): **pageType = 2** = generische
  Menue/Listen-Seite (case 2). Kommt aus dem "merkmale"-Byte der 0x27-Seite
  (Hmi.Page erstes Byte). Deshalb nur Liste, kein Download/Upload.
- Send-Task: schickt **Typ 0x34** `CIS:MAIL\0 0F 06`, kriegt "0 items",
  bricht ab. 0x34 ist hier der Mail-Submit-Einstieg (nicht "Items nachladen");
  "0F 06" noch nicht entschluesselt.

Fragil: unter gdb crasht der Client gelegentlich (SIGSEGV Null-Call).

Naechster robuster Schritt (statisch statt fragil-dynamisch): die
CS3COR/CCTN-Funktion finden, die 0x34 fuer die Outbox SENDET, und ihre
Antwort-Verarbeitung dekompilieren (Pipeline in [[ghidra-headless-decompile]]).

## Sende-Seite entschluesselt (statisch) - 29.08.2026

**StartMessage = 0x1276848c** (`StartMessage(conn, strom, typ)`),
**Flush = 0x1276878f**. Feld-Schreiber daneben:
- 0x12768612 = Text schreiben (Seitenname)
- 0x127684dc, 0x1276857e = Byte/Wert schreiben

Die zwei Funktionen, die **Typ 0x34** senden (via `StartMessage(...,0x34)`):

- **CCTN ord 256 @ 0x1276bc6c** (Strom 1): sendet 0x34 + Text(name) +
  2 Bytes, **wartet auf 0x35**, liest dann eine **Item-Liste**:
  `Byte anzahl`, je Item `Byte nr, Byte flags(Bits 3/8/0x10/0x20/0x40),
  Text, [wenn Bit 0x40: Text ziel]`. Das ist der **"Items nachladen"-Leser**.
  GENAU das rief der Send-Task (`CIS:MAIL 0F 06` = name + 0x0F + from 6).
  Mein "0 items" -> leere Liste -> Abbruch. (Entspricht meinem
  Hmi.Items/TypeGetItems-Handler - Format stimmt, nur der Inhalt fehlt.)
- **CCTN ord 368 @ 0x1277b3ef** (Strom **6**): sendet 0x34 + 1 Feld,
  wartet 0x35. Separater Stream-6-Weg (evtl. der eigentliche Upload-Kanal).
-> re/decomp-0x34-sender.c

### Erkenntnis
Der automatische Send-Task laedt NICHT ueber die Compose-UI hoch, sondern
per Protokoll: er navigiert CIS:MAIL und macht `0x34` get-items. Die
Item-**Flags** (Bits 3/8/0x10/0x20/0x40) markieren offenbar Eigenschaften
(u.a. evtl. "hier hochladen"/"ausstehende Post"). Meine 5 Beispiel-Items
tragen diese Flags nicht -> der Client findet keine Sende-Affordanz.

### Was fuer echtes Mail-Senden noch fehlt (praezise)
1. Die korrekte **CIS:MAIL-Mail-Service-Seite**: Item-Typen/Flags, die den
   Client die Post laden UND die Outbox hochladen lassen (nicht das
   generische Menue pageType 2).
2. Der **Stream-6-0x34-Weg** (ord 368) - vermutlich der Upload-Kanal;
   Aufrufer + Feldformat noch zu dekompilieren (Ordinal-Thunk-Chase in
   CS3COR steht aus).
Das ist eine **Rekonstruktion des CIS:MAIL-Mail-Service-Protokolls** -
substanziell, und ohne echten Host-Mitschnitt schwer zu validieren.

## Live-Experiment: Abbruch-Bedingung gefunden + umgangen - 29.08.2026

Der Send-Task-Aufrufer von get-items liegt in **CS3.EXE @ 0x4184c0**
(Rueckadresse 0x41853d, dyn. per gdb ermittelt). Statisch (pe.py)
entschluesselt:

    0x418533  push [esi+0xcc]; push 0xF; push [esi+0xc4]; push edi
    0x418538  call 0x47f6fe        ; get-items (Import-Thunk -> CS3COR -> CCTN ord256)
    0x41853d  mov ebx,eax          ; ebx = Ergebnis
    0x418541  je 0x4185c0          ; wenn null -> Abbruch
    0x41855f  mov cl,[ebx]         ; cl = ITEM-COUNT (erstes Byte)
    0x418561  test cl,cl; je 0x4185c0   ; ** count==0 -> ABBRUCH **
    0x418570  call 0x4183e0        ; Per-Item-Prozessor (baut Objektliste [edi+0x90])
    0x418575  cmp [ebx],0xF; jae ...    ; count<0xF -> "fertig" ([esi+0xd0]=1)

Also: `0xF` (=15) und der Index `[esi+0xcc]` (startet bei 6) sind die
Request-Bytes `0F 06`. Und **count==0 in der 0x35-Antwort bricht den
Send-Task sofort ab** (CS3.EXE 0x418561). Der Per-Item-Prozessor 0x4183e0
liest je Item 8 Dwords (num, 5 Flag-Bits, Text, Ziel) - **exakt mein
Item-Format**.

**Experiment (MAIL_EXP=1):** get-items liefert 5 Items statt 0
(CIS3Session.cs, env-gated). Ergebnis: Der Client **bricht nicht mehr
sofort ab** - er verarbeitet die Items und **haelt die Verbindung offen**
(vorher: sofortiger 0x07-Logoff). ABER: der Upload-Sender (ord368,
Strom 6, 0x1277b3ef) feuert weiterhin NICHT, und der Task endet in
"Unable to process". Die generischen 5 Menue-Items reichen nicht.

### Fazit des Experiments
Die erste Abbruch-Bedingung (count==0) ist gefunden und umgangen - das
aendert das Client-Verhalten nachweisbar. Der Upload braucht aber Items
mit der richtigen **Mail-Service-Semantik** (Flags/Inhalt, die eine echte
Outbox-Sende-Affordanz darstellen). Welche das sind, laesst sich ohne
echten CompuServe-Host-Mitschnitt nicht sicher bestimmen; generische
Items fuehren zu "Unable to process". -> re/decomp-cs3exe-sendtask.c

## Weitere Struktur-Funde (ohne Host-Mitschnitt)

- Der Aufrufer der Item-Fetch-Funktion 0x4184c0 ist **0x418f56/0x418fd0**:
  ein generischer **Listen-Lader** (holt bis zu 10 Seiten Items,
  `ebp=0xa`, fuellt eine UI-Liste per LB-Message 0x1004). Also die
  UI-Fuellung, nicht der Upload.
- **CMailOutbasketDoc**: CRuntimeClass @0x489ca8, Ctor 0x451110,
  **Vtable 0x4899b0**, Objektgroesse 0xf4. COutbasketView @0x48cad0.
  Die Vtable ist groesstenteils MFC-Standard (0x48xxxx-Thunks).
- **X-CSI** (@0x12093390) wird nur an 0x12008ce4 referenziert - das ist
  Seitennamen-**Parsing** in der Mail-Weiche (prueft Praefix "X-CSI" und
  fehlendes "/"), kein Upload-Pfad.
- Der **Item-Objekt-Konstruktor 0x417420** speichert num/Flags/Texte und
  vergleicht den Zielstring gegen **"GO:"** (@0x4a7d54) - die
  Navigations-Konvention fuer Item-Ziele.

Damit ist klar: der Upload haengt an der **Semantik der get-items-Antwort**
(Flags + Zielstring-Konvention), nicht an einer separaten Sende-Funktion,
die man einfach anspringen koennte.

## Paging-Protokoll vollstaendig verifiziert (Experimente 1-3)

Der 0x34-Weg des Send-Tasks ist **reines Listen-Paging** und jetzt
komplett vermessen (MAIL_EXP-Experimente, gdb-Breakpoints auf
CS3.EXE 0x41855f / 0x41857a / 0x4185c0):

    Request : 0x34 <name> 0x0F <from>      (0x0F = Seitengroesse 15)
    Antwort : 0x35 <count> <items...>

    count == 0     -> ABBRUCH        (CS3.EXE 0x418561)
    count <  0x0F  -> Liste zu Ende  (0x418575 -> done-Flag 0x41857a)
    count == 0x0F  -> weiterpagen    (naechster Request ab from+15)

Empirisch bestaetigt (MAIL_EXP=2): der Client paged sauber weiter
6 -> 21 -> 36 -> 51 ... jeweils 15 Items. Mit MAIL_EXP=3 (15, dann 3)
laeuft die Liste **fehlerfrei zu Ende** - kein Fehler-Setzer feuert.

### Wichtigster Befund
Mit korrektem Paging laeuft der Send-Task **komplett fehlerfrei durch**
(Instrumentierung ALLER `[esi+0xd0]=1`-Setzer: 0x412ce7, 0x4153f3,
0x41596e, 0x41857a, 0x4185c0, 0x4249c9, 0x447092, 0x455088, 0x455100 -
es feuert nur der harmlose Konstruktor 0x4153f3 und das normale
Listenende 0x41857a). Trotzdem meldet der Task "Unable to process".

**Das Scheitern passiert also NICHT im Paging-Pfad**, sondern eine Ebene
hoeher in der Task-Verwaltung, die bewertet, ob die Aufgabe erfuellt ist.
Der Meldungstext ist String-Ressource **ID 1251 (0x4E3)** in WINCIMR.DLL;
die ID wird in CS3.EXE nicht als Konstante geladen (berechnet, ueber eine
Status-/Fehlercode-Tabelle), daher fuehrt der direkte Xref-Weg nicht zum
Setzer.

### Naechster Ansatzpunkt
Die Task-Verwaltung finden, die den Status je Pending-Item setzt
(Progress-Spalte "Unable to process"): entweder ueber die
Fehlercode-Tabelle, die ID 1251 erzeugt, oder ueber die
Outbasket-/To-Do-Klasse (CMailOutbasketDoc Vtable 0x4899b0), die den
Task-Status je Eintrag fuehrt. Der Upload wird erst ausgeloest, wenn
diese Ebene die Mail-Liste als gueltiges Mail-Verzeichnis akzeptiert.

## DURCHBRUCH: die Fehlerkette komplett zurueckverfolgt (29.08.2026)

"Unable to process" ist String-Ressource **ID 1251** (WINCIMR.DLL). Die
Status-Enum steht daneben: 1250 Completed, 1251 Unable to process,
1273 Stopped. Gesetzt werden sie vom **Status-Setter CS3.EXE 0x478840**
(Sprungtabelle 0x4788e8): state 2 -> Completed, 3 -> Unable, 4 -> Stopped.

Der **Erfolgstest** steht in CS3.EXE **0x478aa0**:

    ecx = [ergebnis+0xc]        ; Fehlercode
    if (ecx == 0) SetStatus(2)  ; Completed
    else          SetStatus(3)  ; Unable to process

Gemessen (gdb): **errcode = 6** fuer beide Mail-Tasks.

Fehler 6 entsteht in der Mail-Weiche **CS3COR 0x12009000** (von zwei
moeglichen Stellen ist es diese; 0x12008fdf feuert nicht): der Vtable-
Aufruf `[ebx+0x18]` liefert 0. Gemessene Ziele dieses Aufrufs:

    0x453480  -> 0   ** Mail-SENDEN-Task **
    0x41eb40  -> 0   ** Mail-EMPFANGEN-Task **
    0x418d30  -> 1   ok
    0x418fd0  -> 1   ok  (Listen-Paging)

### Der Sende-Task (CS3.EXE 0x453480) - er findet die Post!
Er legt ein **CMailOutbasketDoc** an (Vtable 0x4899b0) und iteriert die
Ausgangs-Warteschlange. Gemessen mit der Testmail im Outbasket:

    chk1/chk2 ok, chk3 = Objekt ok
    chk4 = 1     <- erste Mail gefunden (die Testmail!)
    chk5 = 0     -> verarbeitet sie
    chk4 = 0     <- keine weitere
    -> Exit, aber return 0 (Fehler)

Die Post wird also **korrekt gefunden und iteriert**. Der Fehler kommt aus
dem Uebertragungsaufruf **CS3.EXE 0x423db0** (in der Schleife bei
0x4535b5), der 0 zurueckgibt.

### Die Wurzel: ein leerer Verbindungs-Katalog
In 0x423db0 scheitert gleich die erste Vorbedingung:

    0x423deb  call 0x410b00(1)      ; Verbindung/Objekt mit ID 1 suchen
    0x423df3  test eax,eax; je      ; == 0  -> sofort return 0

`0x410b00` -> `0x40aa20`: durchsucht eine Sammlung nach einem Eintrag mit
`[eintrag+0x18] == key`. **Gemessen: key=1, count=0, array=NULL** - die
Sammlung ist **komplett leer**. Die Sammlung liegt konstant bei einer
App-Instanz (ueber CS3.EXE 0x4086f0 geholt), Vtable **0x48ca48**
(Basket-/Korb-Klasse, RTTI-Nachbar "CBasketHint").

**Damit ist die Ursache exakt benannt:** Der Postversand braucht ein
registriertes Verbindungs-/Sitzungsobjekt mit ID 1. In der
Emulator-Sitzung wird dieses Objekt **nie angelegt**, deshalb bricht die
Uebertragung ab, bevor auch nur ein Byte Post auf den Draht geht - und
deshalb sah man nie Upload-Verkehr.

### Was NICHT die Ursache ist (ausgeschlossen durch Messung)
- Das Item-Paging (0x34/0x35) - laeuft nach dem Fix fehlerfrei durch.
- Der Session-Open-**0x200-Block** (Dienst-Deskriptoren): probeweise
  gesendet (Format aus dem Parser 0x1276a447 dekodiert), der Client nimmt
  ihn an, aber die Sammlung bleibt leer. Experiment zurueckgebaut.
- Typ 0x0B (Sitzungsanfrage/Lebenszeichen): wird korrekt quittiert.

### Naechster Schritt
Finden, was Eintraege in diese Sammlung (Vtable 0x48ca48, Array +8,
Zaehler +0xc) einfuegt - also die "Add"-Methode der Korb-Klasse und ihren
Aufrufer. Dann steht fest, welcher Host-Schritt das Verbindungsobjekt mit
ID 1 erzeugt. Hilfreich: Watchpoint auf den Zaehler (+0xc) waehrend einer
vollstaendigen Sitzung; die Sammlung liegt zur Laufzeit ueber
CS3.EXE 0x4086f0 erreichbar (Breakpoint auf 0x40aa20, ecx = Sammlung).

## Die Sammlung wird nie gefuellt - Ursache eingekreist (29.08.2026)

Die Klasse hinter der leeren Sammlung ist verstanden:

    Objekt = { vtable(+0)=0x48ca48, CObArray m_items(+4) }
             m_pData = [+8], m_nSize = [+0xc]
    Konstruktor CS3.EXE 0x42c520 setzt vier Callbacks:
       [+0x18]=0x410ac0  [+0x1c]=0x462c40  [+0x20]=0x425be0  [+0x24]=0x462c60
       [+0x28]=1   (Waechter: alle Callbacks gueltig)

Die **Anlege-Funktion** ist der Callback `[coll+0x20]` = **0x425be0**:
sie erzeugt ein Objekt (0x425d50), prueft `[coll+0x28]` und haengt es per
CObArray::Add (Thunk 0x48046c, Aufrufstelle 0x425c9d) an die Sammlung.
Der Waechter ist erfuellt ([+0x28]==1).

**GEMESSEN (gdb): 0x425be0 wird waehrend der ganzen Sitzung NIE aufgerufen.**
Nur der Uebertragungsversuch (0x423db0) laeuft. Es wird also nie ein
Verbindungs-/Sitzungsobjekt angelegt - deshalb ist die Sammlung leer und
der Lookup(1) scheitert.

### Wo die Seitenart wirklich herkommt
Der `switch(pageType)` in CS3COR 0x12017c89 bekommt seinen Wert aus
CCTN ord245 (0x1276ab69) -> **0x1276abc9**. Diese Funktion wartet mit
`func_0x12768a42(conn, 1, <angefragter typ>, 0x27)` auf eine 0x27-Antwort
und liefert je nach Ergebnis die Seitenart zurueck:
**0, 2, 3, 4, 5, 6, 7, 8, 9**. Im Fehlerzweig entscheidet `[conn+0x23]`
(der **Strom** der empfangenen Nachricht): Strom 1 -> 3, Strom 9 -> 2,
Strom 0x0B -> 8 usw.

**Wichtig, empirisch belegt:** Das "merkmale"-Byte der 0x27-Seite hat
*keinen* Einfluss auf die Seitenart - mit 0x00 und mit 0x08 gemessen,
beide Male pageType=2. (Experiment zurueckgebaut.) Die Seitenart haengt am
**Nachrichtentyp/Strom der Antwort**, nicht am Seiteninhalt.

### Damit ist der naechste Schritt scharf umrissen
Der Emulator muesste auf die Mail-Seitenanfrage so antworten, dass
0x1276abc9 eine andere Seitenart als 2 liefert (Kandidaten 4,5,6,7,9) -
dann laeuft im Client ein anderer switch-Zweig, der (Hypothese) das
Mail-Sitzungsobjekt ueber den Callback 0x425be0 anlegt und in die
Sammlung eintraegt. Erst dann kann Lookup(1) gelingen und die
Uebertragung 0x423db0 ueberhaupt starten.

Pruefbar mit genau zwei Haltepunkten:
  0x12017c89  -> pageType (soll != 2 werden)
  0x425be0    -> Anlege-Callback (soll feuern)

## Weitere Hypothesen sauber widerlegt (29.08.2026, spaet)

Alle mit gdb am laufenden Client gemessen:

1. **Vordergrund-Sitzung zuerst.** Vermutung: "Verbindung 1" entsteht,
   wenn schon eine normale (Vordergrund-)Sitzung online ist, und der
   Sende-Task sie dann findet. Test: erst per Page-Feld CIS:TOP online
   gehen, DANN Send/Retrieve ausloesen. Ergebnis: **LOOKUP key=1 count=0**
   - die Sammlung bleibt auch dann leer. Widerlegt.

2. **Alle Aufrufstellen des Create-Callbacks** ([reg+0x20], 18 Stellen in
   CS3.EXE) instrumentiert. Waehrend einer kompletten Sitzung feuert
   **nur 0x43bad7**, und dessen Ziel ist 0x43bed0 - ein anderes Objekt.
   Der Anlege-Callback der Registry (0x425be0) wird von **keiner** Stelle
   angesteuert.

3. **Der Wait auf die Seitenantwort gelingt.** Gemessen an CCTN
   0x1276abe9: `WAIT-RESULT=1, typ=0x27, status=0` - der Client empfaengt
   und parst meine Seite korrekt (Parser 0x1276b0cd laeuft). Das
   Seitenformat ist also nicht das Problem.

### Was die Registry ist (praezisiert)
Die Eintraege werden von der Fabrik **0x425d50** erzeugt:
`vtable=0x48ca4c, [obj+0x18] = -1 (ID), [obj+4] = 0 (Nutzobjekt)`.
`0x410b00(key)` sucht den Eintrag mit `[obj+0x18]==key` und liefert
**`[obj+4]`** - also eine **ID -> Objekt-Registry**. Der Postversand
verlangt daraus das Objekt zu **ID 1**.

### Offene Frage (unveraendert scharf)
Wer traegt ID 1 in diese Registry ein? Der Weg dorthin fuehrt ueber den
Aufrufer des Callbacks `[coll+0x20]` - der in der Emulator-Sitzung nie
erreicht wird. Kandidat fuer den Ausloeser: die host-initiierte
Nachricht **Typ 0x08** (Subcode 1..0x0B), die CCTN als Anwendungsmeldung
**0x510** weiterreicht ("Client antwortet ggf. selbst", siehe
SECURE-LOGIN.md). Der Emulator sendet nie ein 0x08. Naechster Versuch
waere, dem Client 0x08 mit verschiedenen Subcodes zu schicken und dabei
0x425be0 (Anlege-Callback) und die Registry-Zaehler zu beobachten.

4. **Host-initiierte 0x08-Nachricht.** Der Emulator schickte nach der
   Sitzungsantwort `<strom 1> 0x08 <subcode 1>` (der Weg, den CCTN als
   Anwendungsmeldung 0x510 weiterreicht). Ergebnis: Registry bleibt leer,
   Anlege-Callback feuert nicht. Mit Subcode 1 widerlegt; die uebrigen
   Subcodes (2..0x0B) sind ungeprueft. Experiment zurueckgebaut.

### Stand der Eingrenzung
Der Postversand scheitert **deterministisch und reproduzierbar** an genau
einer Stelle: `0x410b00(1)` findet nichts, weil die ID->Objekt-Registry
leer bleibt. Ausgeschlossen sind: Seitenformat/-typ (Wait gelingt,
Parser laeuft), merkmale-Byte, Session-Open-Zusatzbloecke (0x200),
Vordergrund-Sitzung, Item-Paging und 0x08/Subcode 1. Der Anlege-Callback
0x425be0 wird in der gesamten Sitzung von keiner der 18 in Frage
kommenden Aufrufstellen erreicht.

## Neuer Winkel: der Registrar ist identifiziert (30.08.2026)

Die Kette, die die ID->Objekt-Registry fuellen wuerde, ist jetzt komplett
benannt (Korrektur zur frueheren Annahme):

    [coll+0x20] = 0x425be0  ist NUR ein Thunk -> 0x4247c0
                             (ein Nachrichten-Handler, NICHT der Registrar)

    Create+Add-Funktion   = CS3.EXE **0x425c00**
      erzeugt Eintrag (Fabrik 0x425d50: vtable 0x48ca4c, ID[+0x18]=-1),
      prueft [coll+0x28] und haengt per CObArray::Add (0x48046c) an.
      **Genau ein Aufrufer: 0x41d41b**

    Registrar             = CS3.EXE **0x41d360** (Prolog 0x41d366)
      allokiert 0x20 Byte, ruft Konstruktor 0x422620, meldet das Objekt
      bei theApp (0x4aa920 -> 0x422750) an und ruft dann 0x425c00.
      Er wird **nicht direkt** aufgerufen: sein Zeiger steht in einer
      Funktionstabelle bei **0x493294** (Tabellenbasis 0x493290), auf die
      ein globaler Zeiger **0x4ad7b8** zeigt (gesetzt bei 0x4041bf,
      eingehaengt in ein Tabellen-Array bei 0x4adb10/0x4adb14). Also ein
      COM/MFC-artiger Interface-Dispatch.

**GEMESSEN:** Weder 0x41d360 (Registrar) noch 0x425c00 (Create+Add)
feuern waehrend einer kompletten Sitzung - auch nicht bei Navigation oder
Send/Retrieve. Nur die Lookups laufen (immer count=0).

## Brechstange: 0x08-Subcodes 1..0x0B durchgefegt

Der Emulator schickte nach dem Sitzungsaufbau nacheinander
`<strom 1> 0x08 <subcode>` fuer alle Subcodes 1..0x0B.

**Ergebnis - und das ist neu:** Der Client **antwortet von sich aus** mit
eigenen 0x08-Nachrichten:

    Host -> 0x08 01 .. 0x08 0B   (11 Stueck)
    Client -> 0x08 03
    Client -> 0x08 04
    Client -> 0x08 02

Also genau drei Antworten (Subcodes 3, 4, 2). Damit ist belegt, dass
**Typ 0x08 eine bidirektionale Aushandlung** ist ("Client antwortet ggf.
selbst", SECURE-LOGIN.md). Der Emulator quittiert die Client-0x08 bisher
nur generisch mit 0x01 - was der Client dann erwartet, ist unbekannt.

Registrar/Create+Add feuerten dabei weiterhin nicht; die Sitzung endete
mit einem CS3-Meldungsfenster. **Der 0x08-Dialog ist damit die erste
neue, ungenutzte Protokollspur seit langem** und der aussichtsreichste
naechste Ansatzpunkt: herausfinden, was der Host auf `0x08 02/03/04`
antworten muss (Parser in CCTN: asynchroner Empfang Ordinal 154,
0x12765886, Handler fuer Typ 0x08 -> Anwendungsmeldung 0x510).

## Typ 0x08 vollstaendig dekodiert (30.08.2026)

Der asynchrone Empfaenger (CCTN Ordinal 154, 0x12765886) verteilt nach
`[conn+0x23]` (Typ). `case 8` ruft **0x12766c13** - und das ist ein
**Frage-Antwort-Dialog** zwischen Host und Client:

    1. Client liest den Subcode (Byte).
    2. Er bildet eine Standardantwort:
         subcode 1 -> 3      subcode 2 -> 4      subcode 3 -> 2
         subcode 6 -> 1      subcode 7 -> 3      subcode 8 -> 0
         subcode 9 -> 2      subcode 10 -> 2     subcode 11 -> 1
         sonst      -> -1
    3. Er fragt die Anwendung: SendMessageA(hwnd, WM_USER(0x400),
       **0x510**, &{subcode, antwort}) - die App darf die Antwort aendern.
    4. Ist die Antwort < 1  -> keine Antwort (nur interne Quittung,
                                func_0x12765cf0(conn, strom, 8, 0, 0))
       sonst                -> **sendet `<strom> 0x08 <antwort>` zurueck**
                                (StartMessage 0x1276848c, Byte, Flush)

-> re/decomp-0x08-handler.c, re/decomp-async-receiver.c

### Messung deckt sich exakt
Der Sweep (Subcodes 1..0x0B) ergab genau drei Client-Antworten:
`0x08 03`, `0x08 04`, `0x08 02` - also die Standardantworten fuer die
Subcodes 1, 2 und 3. Fuer 6,7,9,10,11 haette es ebenfalls Antworten
gegeben (1,3,2,2,1), sie blieben aus: **die Anwendung setzt dort aktiv
eine Antwort <= 1**. CS3.EXE behandelt 0x510 also und entscheidet je
Subcode. Akzeptiert werden nur **1, 2, 3**.

### Bewertung
Damit ist Typ 0x08 als Protokollbaustein verstanden und im Emulator
nutzbar (der Emulator quittiert Client-0x08 bisher nur generisch mit
0x01 - richtig waere, den Dialog zu fuehren). **Ein Bezug zum
Registrar/zur leeren ID-Registry ist damit aber nicht gezeigt**: weder
0x41d360 noch 0x425c00 feuerten waehrend des Sweeps.

## KORREKTUR: der "Registrar" gehoert zur URL-Protokoll-Verwaltung (30.08.2026)

Die Herkunft von 0x41d360 ist jetzt aufgeklaert - und sie widerlegt meine
frueherere Deutung ("Verbindungs-/Sitzungsobjekt").

Kette: CS3.EXE implementiert ein **Callback-Interface, dessen IIDs aus
CS3COR.DLL importiert werden** (IAT 0x4b00c0..cc -> CS3COR Ordinals 2530,
2532, 2533, 2559). Die Vtable liegt bei **0x493290**:

    +0x00  0x0047fe6c   (Thunk)
    +0x04  0x0041d360   <- der "Registrar"
    +0x08  0x0041d480
    +0x0c  0x0041d5b0
    +0x10  0x0047ffce
    +0x14  0x0044ecc0

CS3COR holt das Interface ueber einen Lazy-Getter (0x12019aa0, Cache
0x12094878) und ruft die Methoden in Wrappern. **Die dort uebergebenen
Strings sind: 'http', 'ftp', 'news'** (0x12092b60/68/6c, 0x12092ab4,
0x12093de0).

=> Das Interface verwaltet **URL-/Protokoll-Handler** (Browser-Anbindung),
nicht Mail-Sitzungen. Die Registry, die dem Postversand fehlt, ist also
eine **ID -> Protokoll-Handler**-Tabelle, und der Versand verlangt daraus
den Handler mit **ID 1**.

**GEMESSEN:** Keine einzige Methode dieses Interfaces feuert waehrend
einer kompletten Sitzung (alle sechs Slots mit Haltepunkten belegt) - das
ganze Callback-Interface ist im Emulator-Betrieb **komplett inaktiv**.

### Was das bedeutet
Meine bisherige Lesart ("dem Client fehlt ein Verbindungsobjekt") war zu
eng. Richtiger: **dem Client fehlt ein registrierter Protokoll-Handler
(ID 1)**, und die gesamte Handler-Registrierung laeuft in dieser Sitzung
nie an. Ob ID 1 der native CompuServe-Mailweg ist, ist plausibel, aber
weiterhin unbewiesen.

Damit ist auch klar, warum alle bisherigen Protokoll-Experimente (0x200,
merkmale, 0x08, Paging, Vordergrund-Sitzung) nichts bewirkt haben: Der
fehlende Schritt liegt **nicht in der HMI-Sitzung**, sondern in der
Initialisierung der Protokoll-Handler auf Client-Seite.

## Client-Umgebung geprueft - Subsystem ist komplett schlafend (30.08.2026)

Die Klasse, die die Protokoll-Handler verwaltet, ist identifiziert:
Objektgroesse **0x98**, Vtable **0x12075348**, Destruktor **0x12048380**
(er meldet 'http'/'ftp'/'news' ueber das CS3.EXE-Callback-Interface ab),
Konstruktor-Kandidaten 0x1203acb6 / 0x12033af6.

Die Namen stammen aus **CIS.INI, Abschnitt `[External Applications]`**:

    http=c:\windows\system32\winebrowser.exe
    ftp=...  news=...  gopher=...  file=...

**GEMESSEN mit Haltepunkten auf Konstruktor, Destruktor, Registrar und
Add-Funktion: keiner davon feuert** - weder beim Start, noch beim
Verbinden, noch beim Send/Retrieve. Das Handler-Subsystem wird in diesem
Client-Lauf **nie instanziiert**.

Ergaenzend: im wine-Prefix gibt es **keinerlei CompuServe-Registry-
Eintraege** (weder in system.reg noch user.reg) - die Installation wurde
nur per Dateikopie hergestellt.

### Ehrliche Bewertung dieser Spur
Der Zusammenhang "Postversand braucht Handler mit ID 1" ist **nicht
bewiesen**. Fakt ist nur:
  * Der Versand fragt `0x410b00(1)` -> Sammlung aus `0x4086f0()`.
  * Dieselbe Sammlung wird (soweit statisch auffindbar) ausschliesslich
    vom Protokoll-Handler-Registrar befuellt.
  * Dieses Subsystem laeuft nie an.
Moeglich bleibt, dass `Lookup(1)` logisch etwas anderes meint und nur
denselben Container benutzt - dann waere diese ganze Spur ein Irrweg.

**Empfehlung:** Bevor hier weiter investiert wird, sollte geprueft
werden, ob ein *vollstaendig installierter* WinCIM (mit Registry-
Eintraegen und initialisiertem Internet-Subsystem) das Subsystem
hochfaehrt. Ohne diese Referenz ist nicht entscheidbar, ob der
Emulator etwas schuldig bleibt oder die Client-Installation unvollstaendig
ist.

## Installations-/Umgebungsspur: Ergebnis (30.08.2026)

**Kein Setup vorhanden.** In `/home/dh/CServe` liegt nur `uninst.exe` und
das InstallShield-Protokoll `CS3/DeIsL1.isu` (13 KB, komprimiert - die
enthaltenen Registry-Eintraege liessen sich daraus nicht auslesen).
Die Installation hier ist eine reine Dateikopie; im wine-Prefix existiert
**kein einziger CompuServe-Registry-Eintrag**.

**Entscheidende Beobachtung - geladene Module des laufenden Clients:**

    CS3.EXE, CS3COR.DLL, CCTN240C.DLL, WINCIMR.DLL, GTBN240C.DLL,
    CSIRAS.DLL, PICN13.DLL, SH31W32.DLL, WBIN/FCFOLD32.DLL

**IE300W95.DLL und NEWS.DLL sind vorhanden, werden aber NIE geladen.**
Das Internet-/Browser-Subsystem laeuft also gar nicht an - passend dazu
wird die Protokoll-Handler-Klasse (Vtable 0x12075348) nie konstruiert und
die ID->Objekt-Registry bleibt leer.

Ein Klick auf den "Internet"-Knopf im Hauptmenue loeste weder das Laden
der DLL noch die Konstruktion der Klasse aus.

### Gesamtbild
Die Kette ist konsistent:

    Internet-Subsystem wird nie initialisiert (IE300W95.DLL nie geladen)
      -> Protokoll-Handler-Klasse nie konstruiert
      -> Registrar (CS3.EXE 0x41d360) nie gerufen
      -> ID->Objekt-Registry bleibt leer (count=0)
      -> Postversand: Lookup(1) scheitert -> 0x423db0 return 0
      -> Fehler 6 -> "Unable to process"

**Aber weiterhin unbewiesen:** dass der Postversand wirklich einen
Eintrag aus *dieser* Registry braucht (der Container koennte von mehreren
Subsystemen geteilt werden). Solange das nicht geklaert ist, bleibt offen,
ob eine vollstaendige Installation den Versand tatsaechlich freischalten
wuerde.

## Referenz-Installation aufgesetzt (30.08.2026 / fable-Session)

Von archive.org (`CompuServe304`, "3.0.4 ISP Disc") das rohe CD-BIN
geladen (369.732.048 B), per Eigen-Konverter 2352->2048 in ein ISO
gewandelt (Label COMPUSERVE), mit fuseiso gemountet. Enthaelt einen
vollstaendigen InstallShield-Setup: CSI/Win32/SETUP.EXE plus u.a.
MSIE302.LIB, IE30_16.LIB (das IE-Subsystem), RPA.LIB (Distributed
Authentication), DUN.LIB.

Installation ("Express") in ein FRISCHES Prefix (scratch/wref, getrennt
von ~/.wine) durchlaufen. Ergebnis:

* **35 CompuServe-Registry-Eintraege** werden angelegt (27 user.reg,
  8 system.reg) - im alten `~/.wine`-Prefix waren es NULL. Darunter:
  `Software\CompuServe\CompuServe\3.0.4`, `Virtual Key\3.0`,
  `RPA\Realms\compuserve.com`, `SecurityProtocols\Distributed
  Authentication`, AppEvents-Sounds (New Mail, Host Message, ...),
  NNTP_Server=news.compuserve.com.

**Erster Vergleichsbefund:** Auch der frisch installierte 3.0.4-Client
laedt beim Start **kein IE300W95.DLL / WININET / SHDOCVW** - identisch zu
unserem 3.0.1. Das Internet-Subsystem wird also NICHT beim Start geladen,
sondern erst on-demand. Das entlastet die These "Emulator schuld an
fehlender Modul-Ladung" teilweise: die Modul-Ladung haengt gar nicht am
Emulator-Verhalten beim Start.

Naechster Schritt: Mit der 3.0.4-Referenz messen, ob/wann die
Protokoll-Handler-Registry gefuellt wird und ob der Postversand dort
funktioniert - dann Abgleich mit unserer 3.0.1.
