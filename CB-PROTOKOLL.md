# Natives CB-Simulator-Chat-Protokoll (rekonstruiert aus FORMCB.DLL)

Rekonstruiert 06.09.2026 per Multi-Agent-Analyse von `FORMCB.DLL`
(Base 0x12490000) + `CCTN240C.DLL` (0x12740000), mit adversarialer
Verifikation gegen das Binary. Vertrauensgrade sind markiert.
Ergaenzt [[CHAT-RE]] (dort: warum es kein Seitentyp ist).

## Transportschicht (BEWIESEN)

Jeder Anwendungs-Frame: `[u8 strom][u8 typ][felder...]`

- **Client -> Host:** strom **immer 0x03**. `StartMessage(conn,0x03,typ)`
  @0x1276848C, Puffer conn+0x1048 (Zaehler conn+0x42, Cap 0x1000),
  `Flush` @0x1276878F.
- **Host -> Client:** async-Empfaenger 0x12765886 verteilt nach Typbyte
  **conn+0x23** (gueltig 2..0x1C), zweistufige Tabelle (0x12765B32 /
  0x12765AFE), liefert per `SendMessageA(conn.hwnd, WM_USER=0x400,
  wParam, lParam)` an die App.

### Feld-Primitive (LE, BEWIESEN)
| Feld | Writer | Reader |
|---|---|---|
| u8 | 0x127684DC | 0x12769141 |
| u16 | 0x12768522 | - |
| u24 | 0x127685CC | - |
| u32 | 0x12768551 | - |
| varint7 (7 Bit/Byte, Fortsetzung 0x80) | 0x1276857E | 0x127692A1* |
| text | 0x12768612 | 0x127692A1 |

**Text auf der Leitung = NUL-terminiert, KEIN Laengen-Praefix.**
(*Korrektur frueherer Notizen: 0x127692A1 liest eine C-Zeichenkette bzw.
Varint je Kontext; 0x12769141 liest ein Byte.)

## Empfang (Host -> Client)

### TYPE 0x14 - Chat-/Raum-Inhalt (BEWIESEN als Carrier; Tag-Semantik offen)
Handler 0x12769AF3, Parser 0x12769BF5:
```
record := N(u8)  dann N x { tag(u8)  strA(cstr)  strB(cstr) }
```
Gespeichert als 12-Byte-Structs (block[0]=N; Eintrag i @ block+1+i*12:
+0 tag(dword), +4 strA*, +8 strB*). Ausgeliefert:
`SendMessageA(hwnd, 0x400, wParam=0x513, lParam=&recordPtr)`.
**Offen:** welcher `tag` = Chat-Textzeile vs. Nickname/Who's-Here. Der
Konsument von wParam 0x513 liegt in **CS3.EXE** (0x47B849 / Tabelle
0x48A868), nicht in FORMCB.

### TYPE 0x45 - Raumliste / Who's-Here (BEWIESEN)
```
[0x45][u16 colmask][...stringlist...][varint7 recCount][rec x recCount]
```
Jeder rec = 54 Byte, Felder per colmask: status u8 (immer, zuerst) ·
Bit0-3 -> u16-Spalten · Bit4 -> varint7 · Bit6 -> DOS-Datum u16 + Zeit u16
· Bit8-11 -> Text-Spalten (**erster Text = Handle**) · Bit13 -> u16.
App-Split: wParam **0x0502 = Who's-Here**, **0x0503 = Raeume**.

### TYPE 0x89 - alternativer Einzeilen-Carrier (GERING)
fn127713B5, ein Textfeld, wParam 0x050B (Daten)/0x050C (Ende)/0x050D.
Falls das die Chat-Zeile ist, steckt der Absender im Text
(CB-Konvention `(node,handle) text`).

### Zustands-Events (ohne Payload)
Typen 3/5/7/0x0B -> wParam 0x0502 (Link-Status); Typ 4 -> 0x0503;
Typ 0x1C -> 0x0504. Typ 0x08 -> Aushandlung (0x12766C13, s. SECURE-LOGIN).

## Senden (Client -> Host)

### TYPE 0x8C - Chat-Zeile/Compose (MITTEL; evtl. Mail-Composer)
Sender ChatTVC 0x124D4030; Builder ord332 0x127710D4, Finalizer ord333
0x1277115B:
```
[0x03][0x8C] u8(M+0xDC) u32(M+0xE8 Laenge) u8(M+0xF8) u8(=0x02)
             text(M+0x50) text(M+0x78) text(M+0xB4) text(M+0xC8)
```
Ueberlange Rümpfe streamen als Fortsetzung (ord334 0x127711D6, <=2000 B):
`[0x03][0x04][0x8C][chunk]...` dann `[0x03][0x05][0x8C]` (Ende).
**Vorbehalt:** M sieht nach Composer/Mail-Post-Objekt aus, nicht nach
Einzeilen-Chatpuffer - Kandidat, nicht bewiesen.

### Vollstaendige Client-TYPE-Karte (aus Wrappern)
0x20, 0x24, 0x2E(text), 0x35(u24), 0x39(u16), 0x3C(u24,u16),
0x3E(text+reply), 0x44(u8,u16), 0x45(table), 0x47, 0x48, 0x63,
0x85(u16,u16), 0x89(u16,u8,u24,u16), 0x8C(chat/post), 0x8D(u16),
0x04/0x05(continuation).

### Join-Raum (GERING - Kandidaten)
Bester Fit **TYPE 0x3E** (ord315 0x1276FF6A): sendet 1 Text, liest varint
zurueck ("Raumname -> zugewiesene id"). Alternativen: 0x35(u24),
0x3C(u24,u16), 0x2E(text), 0x30/0x3A. Request-ids 0x1DA1..0x1DA4/0x1D5B
(Bedeutung ungeklaert).

## Fenster oeffnen (Phase A) - die verbleibende Luecke

**BEWIESEN:** Das Chat-Top-Fenster **CChatDesktopFrame** (String
0x12546688, CRuntimeClass 0x12520808, Groesse 0x248, vtable 0x12520828)
wird per MFC-Factory 0x124B93F0 erzeugt (kein direkter Aufrufer -
erreichbar nur als Funktionszeiger `[0x12520044]` im Klassen-Descriptor
0x12520040, publiziert an CS3COR-Global **0x125490D4** durch Lazy-Init
0x124975D0). Der Ctor 0x124B92F0 kettet an **CS3COR ord_465** (dort
entsteht das HWND) mit Ressourcen-IDs 0xBD6/0xBB8/0xBC6/0xBC2/0xBC5 und
Descriptor 0x125492D0. Beim DLL-Load bindet Static-Ctor 0x124D4420 den
Descriptor 0x125492D0 an den Container-Namen **`CDSKContainers`**
(0x12546678) mit View-Liste **`IChWelcTVC,IChChatTVC,IChLearnTVC`**
(0x12546654). Der Chat-Bereich = mittlerer Token `IChChatTVC` -> Klasse
**CChChatTVC** (RC 0x125209A0, DYNCREATE 0x124B9CF0).

**OFFEN (groesste Luecke):** Welches native-CB-Ereignis CS3COR dazu
bringt, zur CB-Abteilung zu navigieren und `CDSKContainers` zu
instanziieren. Das ist eine **CS3COR+CCTN**-Sache, nicht in FORMCB
sichtbar. Naechster Schritt: CS3COR-Navigations-/Container-Dispatch
analysieren (Global 0x125490D4 / Name `CDSKContainers`), bzw. den
CS3.EXE-Konsumenten 0x47B849 fuer den 0x14-Tag.

## Emulator-Plan

- **Phase A (Fenster oeffnen):** blockiert - CS3COR-Trigger noch zu finden.
- **Phase B (Raum fuellen):** Host schickt TYPE 0x45 (Raumliste/Who's-Here,
  colmask Bit8 = Handle-Textspalte) + TYPE 0x14 (Chat-Zeile:
  `0x14 01 <tag> "Nick"0x00 "text"0x00`, Tag live brute-forcen).
- **Phase C (Echo):** Client-TYPE 0x8C (+0x04/0x05) parsen, Text
  extrahieren, per TYPE 0x14 zurueckspiegeln.
- **Phase D (Join):** Client-TYPE 0x3E `"Raum"0x00` erwarten, varint-id
  antworten.

## Verifikationsergebnis

6 Kernaussagen adversarial bestaetigt (Frame-Klasse, Factory, Descriptor,
CDSKContainers-Bindung). 2 ueberzogene Interpretationen widerlegt: (a)
`CDSKWelcomeViews`+`%s,%s,%s`-DYNCREATE (falsche Template-Paarung; real
Welcome->`%s`, Chat->`%s,%s,%s` unter Key `CDSKChatViews`); (b) "CS3COR
liest FORMCBs Tabelle bei View-Aktivierung" (Richtung unbewiesen).

## DURCHBRUCH: Chat-Fenster oeffnet live (06.09.2026)

Der Trigger ist gefunden UND live bewiesen: **Department-Code 8**.

### Trigger-Kette (BEWIESEN, statisch + live)
```
Navigations-Methode CS3.EXE 0x403C16(this, arg1, code=arg2 @[ebp+0xc])
  -> baut Nav-Frame, speichert code @[frame+0x14]
  -> ruft SwitchToDepartment(code)  = CS3.EXE 0x404AE0 (stdcall(code), ret 4)
       code==3 -> GetForumDesktop (ord_735)
       code==6 -> GetNewsDesktop  (ord_744)
       code==8 -> GetChatDesktop  (CS3COR ord_725 @0x1202F490, singleton 0x1209481C)
  -> IChDesktop -> Container 'CDSKContainers' (Views IChWelcTVC/IChChatTVC/IChLearnTVC)
  -> CChatDesktopFrame ctor 0x124B92F0 -> CS3COR ord_465 (0x1201EFC0) erzeugt das HWND
```
Bei normaler Navigation ruft der Client 0x404AE0 mit **code=1** (Home/Browser,
faellt durch). Fuer Chat muss code **8** sein.

### Live-Experimente (gdb, wine-9.0)
1. **Low-Level-Patch** `0x404AE0 [esp+4]=8`: GetChatDesktop + ord_465 feuern,
   dann **SIGSEGV in FORMCB 0x124BB870** - die Chat-View ruft dort
   `GetNavigator (ord_741)` und findet den Navigator-Zustand nicht aufgebaut
   (der Low-Level-Patch umging das Nav-Frame-Setup).
2. **Nav-Level-Patch** `0x403CAF: [ebp+0xc]=8` (setzt den Department-Code, bevor
   das Nav-Frame gebaut wird): **KEIN Crash** - der native **"Chat Desktop"
   oeffnet sauber** mit den drei Views in der Seitenleiste
   (Welcome=IChWelcTVC, Chat=IChChatTVC, Learn About=IChLearnTVC, Leave Chat),
   eigenem "Chat"-Menue und lila Chat-Theme. FORMCB wird dabei on-demand geladen.
   Screenshot: scratchpad/cd1_desktop.png / cd2_room.png.

Der schwarze Kasten im Content-Bereich = der noch **unbespielte Chat-View**
(kein CB-Protokoll angebunden). Der Frame selbst rendert korrekt.

### Was fuer die EMULATOR-Umsetzung (ohne gdb) noch fehlt
1. **Legitimer Department-8-Trigger:** woher der Aufrufer von 0x403C16 den Code
   bezieht (arg2). 0x403C16 hat keine direkten/vtable-Aufrufer im Byte-Scan -
   wird indirekt erreicht. Der Code kommt letztlich aus der Navigation/GID/Seite,
   die der Host liefert. Zu finden: welche Host-Nachricht/Seite den Client den
   Code 8 in die Navigation legen laesst (vs. 1 fuer Home).
2. **CB-Protokoll anbinden:** sobald der Desktop offen ist, erwartet der Chat-View
   die CB/FAP-Daten (TYPE 0x14 / 0x45, s.o.) und die Protokoll-Objekte
   (ICbProtocol 0x12094820 / IRtcProtocol 0x12094828 / IFapProtocol 0x12094840).

**Kernbefund:** Die native Chat-UI ist im Client voll funktionsfaehig und
oeffnet sich, sobald der Department-Code 8 gesetzt wird. Der Emulator muss (a)
den Client dazu bringen, Code 8 zu navigieren, und (b) das CB-Wire-Protokoll
sprechen.

## Der legitime Trigger: X-CSIRTC-GID (07.09.2026, verifiziert)

Dritter Workflow (adversarial verifiziert): Der Department-Code 8 ist
**kein Wire-Byte**, sondern ein **abgeleitetes Attribut einer GID/Link**.

### GID-Format (BEWIESEN)
Ein Link/GID ist ein String **`X-CSI<service>:<adresse>`**. Der Parser
CS3COR **0x12007226** prueft das Praefix `"X-CSI"` (0x120955F8), sucht den
Doppelpunkt `:` (0x3A), splittet und matcht den Schema-Teil per strcmp
(0x1209CFC0) gegen die Schema-Tabelle **0x12095570** (8 Eintraege):
```
X-CSIDAP, X-CSIFAP, X-CSINSP, X-CSIRTC, X-CSIEMP, X-CSIHMI, X-CSICDROM, X-CSILOCAL
```
**`X-CSIRTC`** (0x120955BC) = Real-Time Conferencing = **Chat**. Der
GID-Ctor 0x12012CA0 setzt daraus das **Department-Byte [GID+9] = 8**
(6=News, andere=Home). Beleg: der resolver 0x1205CB00 liest `[GID+9]`,
`cmp 8 (Chat) / cmp 6 (News)`.

### Trigger-Kette (BEWIESEN)
```
Host liefert Seiten-/Link-Inhalt mit GID  X-CSIRTC:<addr>
  -> Client-Parser 0x12007226 / GID-Ctor 0x12012CA0: Department-Byte [GID+9]=8
  -> lokales Nav-Kommando WM_COMMAND id 0x3F6 (Klick auf Nav-Item / "Go")
       Handler 0x442240 -> 0x471320 -> 0x4712A0
  -> SendMessageA(frameHwnd=[app+0xC4], msg 0x521, wParam=dept-byte=8, lParam=struct)
  -> CS3.EXE msgmap 0x48A868: 0x521 -> 0x453BD0 (cmp di,8=Chat)
       -> ord_4378 (0x1205CA90) -> ord_731 getter -> service->vtbl+4(8)
  -> SwitchToDepartment-Selektor 0x404AE0 (8 -> ord_725 GetChatDesktop)
  -> IChDesktop -> CChatDesktopFrame -> ord_465 -> Chat-Desktop  [LIVE bewiesen]
```
Analog: Foren teilen sich den Weg (WM_COMMAND 0x3F6), nur mit
Department-Byte 3 (Forum) / 6 (News). Alle drei durch dieselbe UI-Route.

### Wichtige Korrekturen (adversarial)
- **CCTN sendet 0x521/0x518 NICHT** als Department-Switch (die dword-
  Treffer lagen in Instruktions-Displacements). Der Async-Kanal liefert
  nur Content/State (0x502/0x503/0x504/0x513). Der Department-Switch ist
  eine **lokale UI-Aktion** auf eine GID aus **Seiten-/Form-Inhalt**.
- Kein `push 8`/Literal 8 im Code - der Wert ist immer **Daten** aus der GID.

### Was der Emulator liefern muss (naechster Schritt)
Das Chat-Navigationsziel muss als **GID mit Schema `X-CSIRTC`** ankommen
(nicht `CIS:CHAT` - Schema "CIS" ist kein X-CSI). Offen (Byte-Ebene):
**wo genau im 0x27-Seiten-/Nav-Wire die GID mit ihrem Schema steht** (im
Seiten-Namen, im Item-Ziel, oder in einem eigenen GID-Feld). Sobald das
gepinnt ist: Emulator liefert eine Chat-Seite/Item mit `X-CSIRTC:...`,
der Client oeffnet den Chat-Desktop selbst (ohne gdb).

### Was UI-seitig 0x3F6 ausloest
WM_COMMAND 0x3F6 = ein Menue/Toolbar/"Go"-Kommando bzw. Nav-Item-Klick.
Zu bestaetigen, welches konkrete Element (und ob Host-Content es direkt
ausloesen kann), damit der Emulator es synthetisieren oder anstossen kann.

## Navigations-Modell: woher die GID kommt (07.09.2026, live)

Live gemessen (gdb + Emulator-Experimente), wie die X-CSIRTC-GID an den
Client kommt - mit einer wichtigen Korrektur:

- **Der Client parst das ANGEFORDERTE Navigations-Ziel als GID, NICHT die
  Antwort.** Der GID-Parser 0x12007226 feuert in der HMI-Transaktion
  (`0x120177B0`, Ruecksprung 0x12018172) mit dem String, den der Client
  navigiert - beim Chat-Klick `"CIS:CHAT"` (Schema "CIS" -> Home).
- **Experiment (widerlegt):** Emulator liefert die Chat-Seite mit
  Wire-Namen `"X-CSIRTC:CHAT"` (env CHAT_GID). Ergebnis: der Client parst
  weiter `"CIS:CHAT"` (sein Request-Ziel), Department bleibt Home, FORMCB
  laedt nicht. Der **Antwort-Seitenname ist NICHT der Hebel** (zurueckgebaut).
- **Der Hebel ist das Navigations-ZIEL**, das der Client anfordert. GO-Woerter/
  Links werden ueber Ziele aufgeloest, die ein Schema tragen koennen:
  `config.ini [GoPages]` zeigt `Internet=http://www.compuserve.co.uk` -
  ein schema-basiertes Ziel. Analog wuerde ein Ziel `X-CSIRTC:<addr>` das
  Chat-Department oeffnen.
- Der Verbindungsschirm-"Chat"-Button navigiert fest zu `CIS:CHAT`
  (client-seitig). `config.ini` fuehrt die Interface-Registrierung
  (`FORMCB_IFS2=IChDesktop,IChWelcTVC,IChChatTVC,...,ICbProtocol`;
  `FORMCB_IFS4=...,IRtcProtocol,IPrefCBSimulator`) und `[GoPages]`.

### Damit ist der Emulator-Weg klar umrissen (letzter Meter)
Der Emulator muss den Client dazu bringen, ein **Ziel mit X-CSIRTC-Schema
zu NAVIGIEREN** (nicht nur als Antwort-Name zu liefern). Kandidaten,
Byte-Ebene noch zu pinnen/testen:
1. Ein Seiten-Item mit **explizitem Wire-Ziel** (Item-Flag 0x40 + Ziel
   `X-CSIRTC:...`), das der Client beim Aktivieren per Namen anfordert
   (statt 0x25-Index). Zu verifizieren, ob 0x40-Ziel eine Namens-Navigation
   ausloest.
2. Ein **Host-Redirect** auf die Navigation zu `CIS:CHAT` (Seitentyp 6 /
   0x2D war ein Redirect/Container), Ziel `X-CSIRTC:...`.
3. `[GoPages]`-Eintrag `<wort>=X-CSIRTC:<addr>` (client-config, beweist den
   Mechanismus; UI-Navigation ueber den "Go..."-Dialog).

**Bewiesen bleibt:** Department 8 oeffnet den nativen Chat-Desktop (live),
und Department 8 = X-CSIRTC-Schema einer navigierten GID. Offen ist nur
die genaue Wire-Zustellung, die den Client ein X-CSIRTC-Ziel navigieren
laesst.

## Emulator-Trigger funktioniert: GID-Link-Item (07.09.2026, live)

**Der Emulator kann den Chat-Service-Zugriff jetzt selbst ausloesen -
ohne gdb.** Neuer Emulator-Baustein (env-gated `CHAT_GIDITEM`,
`HmiContent.AddGid`): ein Seiten-Item mit **Item-Art-Bit 0x40 + Wire-Ziel
`X-CSIRTC:1`**.

Live-Test (CIS:CHAT mit dem GID-Item als 6. Eintrag, Doppelklick):
- Der Client selektiert das Item und zeigt **"Accessing service. Please
  wait..."** in der Statusleiste. Er erkennt also das **X-CSIRTC-Schema**
  und startet den **Chat-Service-Zugriff** - allein aus emulator-
  geliefertem Seiteninhalt.
- Anders als ein normales Menue-Item (0x25-Select -> Sub-Seite) loest das
  0x40-Ziel eine **Service-Navigation** aus.

**Aber: es bleibt haengen** - kein FORMCB-Load, kein Chat-Desktop. Der
Client wartet auf den **CB/RTC-Service-Handshake**, den der Emulator noch
nicht spricht. Ueber die bestehende HMI-Verbindung kam nach dem Klick
keine neue Anfrage (Wire endet nach dem 0x34-Items-Probe) - der Client
haengt im "Accessing service"-Zustand.

### Unterschied zum gdb-Beweis
Der gdb-Patch (Department 8 direkt) oeffnete den Chat-Desktop komplett,
weil er die Service-Zugriffs-/Verbindungsphase **uebersprang**. Der
GID-Item-Weg ist der **legitime** Weg und geht durch diese Phase - die
der Emulator nun abschliessen muss.

### Letzter Baustein
Herausfinden, was der Client im "Accessing service"-Zustand erwartet
(neue Verbindung? bestimmte Host-Nachricht auf der HMI-Verbindung? RTC-
Protokoll-Aufbau?), und das emulator-seitig beantworten. Dann geht der
Chat-Desktop **ohne gdb** auf, und danach greift das CB-Wire-Protokoll
(TYPE 0x14 / 0x45) fuer den Inhalt.

**Stand: der Chat-Trigger ist emulator-seitig scharf** (GID-Link mit
X-CSIRTC-Schema). Es fehlt der Service-Verbindungs-Handshake.

## "Accessing service"-Stall: eine tiefere Sub-Schicht (07.09.2026)

Live untersucht, worauf der Client im "Accessing service"-Zustand wartet:
- **GID-Resolver 0x1205CB00 und Department-Selektor 0x404AE0 feuern NICHT**
  waehrend des Stalls (Breakpoints blieben stumm). Der Stall liegt also
  **vor** der GID-Aufloesung/dem Department-Switch.
- **Kein neuer Wire-Verkehr** ueber die HMI-Verbindung nach dem GID-Klick
  (endet nach dem 0x34-Items-Probe), **keine zweite TCP-Verbindung**.
- Beide Client-Threads haengen in einem Syscall (wine-Stub 0xf7fc81ec,
  kein Unwind).

Fazit: der "Accessing service"-Zustand ist eine **lokale/opake Phase**
ohne beobachtbaren Wire-Verkehr - der Client wartet vermutlich auf eine
**host-initiierte Service-Oeffnung** oder auf eine bei Login **nicht
deklarierte RTC-Protokoll-Faehigkeit**.

### Wahrscheinlichste verbleibende Bausteine
1. **Protokoll-/Service-Deklaration beim Sitzungsaufbau.** Der 0x21-
   OpenReply hat optionale Zusatzbloecke (Bit 0x200 = Service-Deskriptoren,
   frueher fuer Mail exploriert). Moeglich, dass der Host darin die
   verfuegbaren Protokolle/Services (inkl. RTC/CB) deklarieren muss, damit
   der Client den X-CSIRTC-Service ueberhaupt "accessen" kann.
2. **Host-initiierte Service-Oeffnung** nach dem GID-Klick (eine async-
   Nachricht, die die Navigation zum Chat-Department anstoesst), statt dass
   der Client von sich aus etwas sendet.

Beides ist die naechste Untersuchungsrichtung. Der emulator-seitige
**Trigger** (GID-Link mit X-CSIRTC) steht; der **Service-Verbindungs-
Handshake** ist die tiefere, noch offene Schicht.

## 0x21-Service-Deskriptoren geprueft (07.09.2026) - kein sicherer Hebel

Format bestaetigt (Parser 0x1276A447, Bit 0x200): `Varint n, n x {Byte,
StrA(cstr), StrB(cstr), StrC(cstr)}`, gespeichert als 13-Byte-Eintraege
@ [conn+0x24]=Anzahl / [conn+0x26]=Array.

**Aber:** Der einzige gefundene Nutzer der 13-Byte-Eintraege (imul 0xd)
ausser dem Parser ist **0x1276A7B1 - der Destruktor** (gibt die Strings
frei). Ein **semantischer Konsument** (der aus den Deskriptoren
Service-/Protokoll-Verfuegbarkeit ableitet) ist in CCTN nicht auffindbar;
er laege in CS3COR/CS3.EXE ueber einen CCTN-Getter, nicht lokalisiert.
Byte/StrA/StrB/StrC-Semantik damit **unbelegt**.

Konsequenz: einen RTC-Deskriptor **blind** zu senden ist riskant
(falsches Format -> Login bricht, Fehlercode 0x500 im Parser-Fehlerzweig)
und spekulativ. Zudem zeigte der "Accessing service"-Stall **keine**
Deskriptor-Konsultation (kein Wire, keine Verbindung). Der Service-
Deskriptor-Weg ist also **nicht der belegte Hebel** fuer den Stall.

### Richtiges naechstes Werkzeug fuer den Stall
Der "Accessing service"-Zustand ist wire-still und lokal. Ihn aufzuklaeren
braucht einen **WINEDEBUG-Relay/Trace** (+loaddll,+winsock,+sync,ggf.
+relay gefiltert) waehrend des GID-Klicks: sichtbar machen, welche
API-Aufrufe/Waits/DLL-Loads der Client in diesem Zustand macht (Socket?
Sync-Objekt? Timeout? DLL-Load?). Erst das zeigt, worauf er wartet -
statt weiter zu raten.

## WINEDEBUG-Trace des "Accessing service"-Zustands (07.09.2026)

Client mit `WINEDEBUG=+loaddll,+winsock`, GID-Item geklickt, Trace ab
Klick ausgewertet:
- **Kein DLL-Load** (FORMCB laedt NICHT), **kein neuer Socket/connect**.
- Der Client sendet einen internen **Broadcast msg 0x60D** an eine
  Fensterliste (`CS3.EXE 0x405400`: Schleife ueber [0x4B0BF0]+4-Kette,
  `SendMessageA([elem+0x20], 0x60D, 0, 0)`). Generische Controls
  (HEADER/LISTVIEW) melden "unknown msg 060d" - es ist eine
  App-Registered-Message ("Department/Ansicht geaendert"-Notify).
- Danach **pollt der Client nur die HMI-Socket** (`WS2_recv_base` status
  0xC00000A3 = wuerde blockieren) und **sendet NICHTS** auf die Leitung.

**Kernbefund:** Im "Accessing service"-Zustand wartet der Client auf
**host-initiierte Daten**, ohne selbst eine Anfrage zu senden - und der
GID-Resolver/Dept-Selektor feuert dabei nicht. Es ist also ein
Host-Push-Service-Modell (oder eine blockierte Vorbedingung), bei dem der
Emulator von sich aus die Service-/RTC-Daten liefern muesste - aber es
gibt keine beobachtbare Client-Anfrage, an der man das Format ableiten
koennte.

### Bewertung / Grenze
Die Chat-Kette ist bis zum Fenster bewiesen und der Trigger emulator-
seitig scharf. Der **Service-Verbindungs-Handshake** danach ist eine
opake Host-Push-Schicht ohne Client-Anfrage im Trace. Ihn ohne echten
CompuServe-Mitschnitt zu rekonstruieren, hiesse zu erraten, welche
host-initiierte Nachricht der Client im "Accessing"-Zustand erwartet -
das ist der Punkt, an dem die statische/dynamische RE ohne Referenz an
ihre Grenze kommt. Naechster (grosser) Ansatz waere, den Service-Access-
Codepfad in CS3.EXE (Broadcast 0x60D-Ausloeser + was den recv-Poll
beendet) tief zu dekompilieren.

## Service-Access-Zustandsautomat vollstaendig kartiert (07.09.2026)

Workflow (5 bestaetigt, 0 widerlegt) - die ganze Kette giditem-Klick -> Chat-Desktop:
```
[1] giditem-Klick (art 0x40)   CS3.EXE 0x407360: record d mit target[d+0xc]!=0
       UND service-flag[d+0x1c]!=0  -> GetController(ord_741)->vtbl[0x24] Navigate
[2] Navigate   CS3.EXE 0x406A70: target am ':' splitten, Schema in Nav-Registry
       (ord_730/4329) suchen. **X-CSIRTC ist dort NICHT registriert** -> Fallback
       0x406BE8:  (a) 0x60D-Broadcast (0x405400)
                  (b) CReqGo-View anlegen/aktivieren (vtable 0x489ad8)
                  (c) SetAccessingStatus 0x406890: busy[conn+0x298]=1,
                      Status = WINCIMR-id 0x588 "Accessing service. Please wait..."
                  (d) Navigation wird in [frame+0x128] GEQUEUET, nicht ausgefuehrt
[3] 0x60D = WM_USER+0x20D (fix, kein RegisterWindowMessage): synchrone Repaints,
       KEIN Socket-Zugriff -> NICHT die blockierende Bedingung
[4] recv-Poll  CCTN 0x12745BC1: gated auf FD_READ [conn+0x92C]. Keine Host-Bytes
       -> WSAEWOULDBLOCK -> +5000ms re-poll. Client sendet NICHTS. == der Stall
[5] ERWARTET: host-gepushter Frame auf der BESTEHENDEN HMI/CCTN-Socket. Ankunft
       -> FD_READ (msg 0x5F4 event 1 -> conn+0x92C=1) -> recv -> HMI-Parser
       markiert die CReqGo-Queue-Entry                              [CANDIDATE]
[6] Queue-Entry-State -> 2 (ord_2081 0x1200ea10) -> CReqGo idx6 0x4069e0 sieht
       cmp al,2 -> SendMessage 0x222 -> ClearAccessingStatus 0x4069a0 -> Queue drainen
[7] msg 0x60E -> CS3.EXE 0x453E00 -> GetNavigator->vtbl+0x14(gid) -> GID-Resolver
       CS3COR 0x1205CB00 loest X-CSIRTC (Schema idx 3) auf -> dept
[8] CS3COR 0x1205CA4E: SendMessage(frame, 0x518, wParam=8) -> msgmap 0x453BD0
       -> Department 8 -> Chat-Desktop                              [PROVEN, LIVE]
```

### Der exakte Gate + die Grenze
Der Client wartet NICHT aufs Senden - er hat die Nav lokal gequeuet und pollt
recv. Der Stall besteht, weil die **CReqGo-Queue-Entry nie State 2** erreicht;
das schreibt nur der HMI/CS3COR-Empfangspfad, und der laeuft nur, wenn Host-Bytes
ankommen (FD_READ). **Die erwartete Bedingung = host-initiierte Bytes auf der
offenen Socket**, die der HMI-Parser als RTC-"service ready"/GID-Nav akzeptiert.

**Die exakten Frame-Bytes sind statisch NICHT bestimmbar** (feste Schlussfolgerung,
kein Aufwandsmangel): Navigator-Singleton [0x1209482c] und IRtc/ICb/IFapProtocol
(0x12094828/20/40, alle im Ruhezustand 0) sind MFC-Runtime-name->class-Singletons
(Factory 0x1200f6e0); ihre Vtables (+0x14 navigate, +0x6C FAP-recv, ready-Gates)
sind an keine Code-Adresse statisch gebunden. Der Frame-Typ-Decode liegt in der
HMI-Schicht (GTBN240C/CS3COR) ueber dem Transport, per Immediate-Xref nicht
erreichbar. -> **Ohne echten CompuServe-Mitschnitt bleibt der eine Frame offen.**

### Bewiesener Tail (validiert die Kette, gdb):
- `SendMessageA(frameHwnd=[app+0xC4], 0x518, wParam=8, 0)` -> Dept 8, ODER
- msg `0x60E` (0x453E00) mit `&CString("X-CSIRTC:1")` -> GID-Resolver -> 0x518 -> Dept 8.

Damit ist der native Chat vollstaendig entschluesselt bis auf die Bytes EINES
host-initiierten Frames (RTC-service-open), der eine lebende Gegenstelle zur
Ableitung braeuchte.

## Brute-Force-Versuch des Handshake-Frames (07.09.2026) - erschoepft

Harness gebaut (env CHAT_BRUTE, temporaerer Push-Hook in der HMI-Schleife,
inzwischen zurueckgebaut): Emulator pusht host-initiierte HMI-Frames ueber
die bestehende B+-Verbindung, waehrend der Client in "Accessing service"
haengt. Oracle = FORMCB-Load in /proc/maps (Chat-Desktop-Erfolgssignal).

**Ergebnis: kein Treffer.** Zwei Sweeps:
- 25 Frames in einer Sitzung: nur der ERSTE wurde ge-ACKt (page X-CSIRTC:1,
  kein Effekt); danach nimmt der Client keinen weiteren Host-Frame sauber an
  (B+-Fluss/Zustand).
- Deshalb 9 Top-Kandidaten **je in frischer Sitzung** (garantiert zugestellt,
  Client durchweg alive): page X-CSIRTC:1 / :CHAT / (bare), article, 0x2D-
  Redirect (2 Varianten), 0x14-Record, async 0x04 / 0x14. **Alle FORMCB=nein.**

**Schlussfolgerung (belegt):** Der erwartete Frame liegt **nicht im
aufzaehlbaren HMI-Nachrichtenraum**. Konsistent mit dem statischen Befund,
dass die Zustellung ueber das Runtime-name->class-Objekt **IRtcProtocol**
laeuft: der awaited Frame ist ein **RTC-Sub-Protokoll-Frame**, dessen Format
genau der statisch nicht bestimmbare Teil ist. Blindes Braten ueber HMI-Typen
trifft ihn nicht; einen gueltigen RTC-Frame zu erzeugen setzt sein Format
voraus (= die offene Luecke). **Ohne echten CompuServe-Mitschnitt ist der
Frame nicht ableitbar - Brute-Force inklusive.**

Damit ist die Grenze endgueltig belegt: alles bis zum "Accessing service"
ist emulator-seitig scharf; der eine RTC-service-open-Frame braucht eine
lebende Gegenstelle. Push-Hook wurde zurueckgebaut (Emulator sauber);
`HmiContent.AddGid` + env `CHAT_GIDITEM` (GID-Link-Item) bleiben als
dokumentiertes, standardmaessig ausgeschaltetes Werkzeug.

## DURCHBRUCH: RTC/CB-Protokoll-Vtables lokalisiert (07.09.2026)

Die bisher unueberwindbare Huerde war, dass `IRtcProtocol`/`ICbProtocol`
**Runtime-name->class-Singletons** sind - ihre Vtables waren keiner
Code-Adresse statisch zuzuordnen. Geloest per **Laufzeit-Dump**:
Chat-Desktop mit dem bewaehrten Nav-Patch (Dept 8) geoeffnet, dann die
Singleton-Globals ausgelesen.

```
IRtcProtocol   Global 0x12094828 -> Objekt 0x125490D0 -> vtable **0x125201D0**
ICbProtocol    Global 0x12094820 -> Objekt 0x12548F0C -> vtable **0x12520360**
IFapProtocol   Global 0x12094840 -> NULL (nicht instanziiert)
Navigator      Global 0x1209482C -> 0x004ADAA0 (CS3.EXE)
ChatDesktop    Global 0x1209481C -> 0x125490D4
```

**Beide Vtables liegen in FORMCBs `.rdata` und sind damit statisch
lesbar** - es fehlte nur die Zuordnung Interface->Vtable, die der
Laufzeit-Dump liefert. Damit ist die gesamte RTC/CB-Implementierung
adressiert:

IRtcProtocol (vtable 0x125201D0, 27 Slots; 0x1251Exxx = Adjustor-Thunks):
```
+04 0x124C0E70  +08 0x124A5920  +0C 0x124A5AB0  +14 0x124D6A30  +1C 0x124A5800
+20 0x124D6A50  +24 0x124D6AB0  +28 0x124D6B70  +2C 0x124D6C30  +30 0x124D6CB0
+34 0x124D6CF0  +38 0x124D6D30  +3C 0x124D6E10  +40 0x124BACA0  +44 0x124D6ED0
+48 0x124D6F90  +4C 0x124D6FE0  +50 0x124D7010  +54 0x124D7080  +58 0x124D70B0
+5C 0x124D7140  +60 0x124C08A0  +64 0x124BFE00  +68 0x124D6A80   (+6C NULL = Ende)
```
Auffaellig: **zusammenhaengender Methodenblock 0x124D6A30-0x124D7140**
(~15 Funktionen) = die RTC-Protokoll-Implementierung.

ICbProtocol (vtable 0x12520360):
```
+04 0x124B9830  +08 0x124B9AF0  +0C 0x124B9B30  +14 0x124B9B50  +18 0x1249BCF0
+1C 0x1249BD20  +20 0x124D4AD0  +24 0x124D4AF0  +28 0x124B9BA0  +2C 0x124B9BB0
+38 0x124D8AE0  +40 0x124D8B00  +50 0x1251DEE0  +58 0x1251DEC0  +68 0x124AEC40
```

**Bedeutung:** Der "statisch nicht bestimmbar"-Befund ist damit
ueberholt. Die Methoden, die RTC-Frames bauen und parsen, haben jetzt
konkrete Adressen und koennen dekompiliert werden - daraus faellt das
Wire-Format direkt heraus, ohne lebenden Host.

## GEFUNDEN UND IMPLEMENTIERT: der CB-Handshake auf Strom 8 (07.09.2026)

Der gesuchte "Wireframe" ist gefunden - nicht durch Raten, sondern indem der
**Client selbst als Referenz** benutzt wurde: Chat-Desktop per Nav-Patch
(Dept 8) oeffnen, dann spricht WinCIM von sich aus das CB-Protokoll auf
**Strom 8** (nicht Strom 1 - deshalb lief der fruehere Brute-Sweep ins Leere).

**Live mitgeschnittene Client-Frames (Strom 8):**
```
0x20                                 Dienst oeffnen
0xE6  01 00 00 "" "127.0.0.1"        Version 1 + zwei Texte
0xE9  80        0xE7  80             zwei Schalter (ohne Antwort)
0xF9  FF 27 00 7F                    (ohne Antwort)
0xEF                                 Liste anfordern
0xF1  32 18                          (ohne Antwort)
0xE9  00        0xE7  00             Schalter zuruecksetzen
```

**Die Wartebedingungen** wurden live am Haltepunkt `wait_match` (CCTN
0x12768A42) ausgelesen - das ergab die Antwort-Typen direkt:
```
WAIT strom=1 anfrage=0x25 erwartet=0x27     (HMI, bekannt)
WAIT strom=8 anfrage=0x20 erwartet=0x21     CB: Dienst oeffnen
WAIT strom=8 anfrage=0xE6 erwartet=0xE5     CB: Version
WAIT strom=8 anfrage=0xEF erwartet=0xEE     CB: Liste
```
Bemerkenswert: bei den hohen CB-Typen ist die Antwort **N-1**, nicht N+1.

### Die drei Antwortformate (aus CCTN dekompiliert, alle implementiert)

**0x20 -> 0x21** (Parser CCTN ord_420 ab 0x1276C837):
```
RB b0 | RB merkmale (Bit 0x04) | RB b2 | RS text1 | RS text2
```
**0xE6 -> 0xE5** (Parser 0x12775C4D ab 0x12775D17): die vom Client
gemeldete Version (conn+0x2083) entscheidet das Format. Bei **Version 1**
(die WinCIM sendet) liest er genau **zwei Bytes** und ist fertig
(Sprung 0x12775D84 -> 0x12775DF1); ab Version 2 waeren es Woerter und
weitere Felder.
**0xEF -> 0xEE** (Parser ab 0x12773340): bei Version 1 ein **Byte Anzahl**;
ist es 0, ist die Liste leer. Sonst je Eintrag (Schrittweite 0x1D):
```
RW nummer | RS name
```
(Der Unterleser 0x12775A6A liest bei Version 1 nichts - er nullt nur Felder.)

### Emulator: umgesetzt und live bewiesen
`Cb`-Klasse in HmiProtocol.cs + Strom-8-Weiche in CIS3Session.cs
(vor den HMI-Typen, sonst kollidiert 0x20 mit "Sitzung oeffnen").
`HmiContent.ChatRooms` liefert die Raumliste.

**Beweis:** Nach dem Handshake zeigt WinCIMs Adressleiste **"CIS CB
Simulator"** - genau der Text aus der 0x21-Antwort des Emulators. Der
Client akzeptiert Dienst, Version und Raumliste (3 Raeume) ohne weitere
Wartebedingung.

### Offen (naechster Schritt)
Nach der Raumliste sendet der Client 0xF1/0xE9/0xE7 und wird still - der
Raum-Beitritt (Typ 0xFE -> Antwort 0xFD) und die Chat-Zeilen sind noch
nicht angebunden. Die Formate dafuer liegen bereits vor (Join 0xFE/0xFD
aus FORMCB 0x124B8650 -> CCTN ord_383; Zeilen ueber die unaufgeforderten
Typen 0xD7/0xDA/0xDC/0xDE/0xEC/0xF0/0xF5).

## Raum-Beitritt: implementiert, Ausloesung offen (07.09.2026)

`Cb.JoinReply` ist umgesetzt: auf Client-`0xFE <kanal>` antwortet der
Emulator `0xFD <status=0> <merkmale=0>` (Merkmale-Bit 0x08 waere
Fehlschlag). Format aus CCTN ord_383 (0x12773684), Lesereihenfolge ab
0x1277370e, Kanal-Schreiber 0x12775bd1 - bei Protokollstufe 1 genau ein
Byte Kanal.

**Noch nicht ausgeloest:** Der Client muss `0xFE` senden, und das tut er
erst, wenn im Chat-Desktop ein Raum geoeffnet wird (FORMCB
`IRtcProtocol` vt+0x24 = 0x124D6AB0 `OpenRoom(kanal)` ->
0x124BD020 -> Kommando 0x124BD260 mode 1 -> 0x124B8650 -> CCTN ord_383).
Die UI-Automatisierung dafuer schlaegt hier fehl: die Seitenleiste
("Chat"/"Learn About") und das Chat-Menue reagieren unter Xephyr nicht auf
synthetische Klicks (weder fensterrelativ noch nach windowactivate mit
absoluten Koordinaten) - die Ansicht bleibt auf "Welcome". Das ist ein
Automatisierungs-, kein Protokollproblem.

**Zwei Wege weiter:**
1. Den Client von Hand bedienen (echter Bildschirm statt Xephyr) und im
   Chat-Desktop einen Raum oeffnen - der Emulator antwortet dann bereits
   korrekt mit 0xFD.
2. Den Beitritt per gdb ausloesen: `IRtcProtocol` liegt zur Laufzeit unter
   0x12094828, Methode vt+0x24 = 0x124D6AB0 ist `OpenRoom(char kanal)`
   (__thiscall, ecx = Objekt).

Danach fehlen noch die Chat-Zeilen: sie kommen als **unaufgeforderte**
Host-Nachrichten (Typen 0xD7/0xDA/0xDC/0xDE/0xEC/0xF0/0xF5 auf dem
registrierten Strom), die CCTN als Anwendungsmeldung wParam 0x507
weiterreicht.

## RAUM BETRETEN: funktioniert (07.09.2026)

Die Kette ist jetzt vollstaendig ueber den Emulator gelaufen:

```
[22:24:20] HMI < Strom 8 Typ 0xFE 01     Client: Raum 1 betreten
[22:24:20] CB  > Raum 1 betreten         Emulator: 0xFD status=0 merkmale=0
```

Der Client kannte **Raum 1** aus der Raumliste, die der Emulator zuvor mit
`0xEE` geliefert hatte ("Allgemein"). Der Join-Frame kam exakt wie
rekonstruiert: **ein Byte Kanalnummer** (Protokollstufe 1), und die
Antwort wurde ohne Wiederholung oder Fehler angenommen.

### Wie der Raum-Beitritt ausgeloest wird (UI-Automatisierung)
Wichtig fuer weitere Tests - in dieser wine/Xephyr-Umgebung gilt:
* **Mausklicks erreichen die App nach dem Oeffnen des Chat-Desktops
  NICHT** (weder fensterrelativ noch nach windowactivate).
* **Tastatur funktioniert**, aber nur nach einem vorherigen Mausklick in
  die Menueleiste und mit `xdotool windowfocus` vor jeder Taste.
* Die Menue-Eintraege sind unsichtbar (schwarz gerendert), aber die
  **Statusleiste zeigt den Hilfetext des markierten Eintrags** - damit
  laesst sich das Menue blind kartieren.

Das **Chat-Menue** (Alt+C) hat acht Eintraege:
```
1 Prevents invitations from appearing on your screen
2 Shows the list of members currently here      (Who's Here)
3 Shows the list of rooms                        <- Raumliste
4 Displays your list of prohibited members
5 Lets you change your nickname
6 Lets you keep track of who's coming and going
7 Exits this area
8 Displays the Chat area announcements
```
Ablauf: `Alt+C`, 3x `Down`, `Enter` -> Raumliste oeffnet sich (eigenes
Fenster). Danach **nicht mehr fokussieren** (sonst stiehlt das
Hauptfenster die Tastatur), sondern direkt `Down`, `Enter` -> der Client
sendet `0xFE <kanal>`.

Treiber: scratchpad/gdb_join2.py (aus der bewaehrten Sonde abgeleitet).

### Noch offen: die Chat-Zeilen
Nach dem Beitritt fehlt der eigentliche Nachrichtenverkehr. Kandidaten
stehen fest: unaufgeforderte Host-Typen 0xD7/0xDA/0xDC/0xDE/0xEC/0xF0/0xF5
(CCTN reicht sie als wParam 0x507 an die App), sowie fuer das Senden
0xE8 (Nickname, belegt) und der Compose-Weg 0x8C. Das Who's-Here-Fenster
(Menue-Eintrag 2) ist der naechste einfache Test, weil es eine
Host-Liste erwartet.

**Anmerkung zur Darstellung:** Die Chat-Fenster rendern in dieser
wine-Umgebung schwarz (dasselbe Artefakt wie beim Inhaltsbereich des
Chat-Desktops). Der Protokollverkehr ist davon unberuehrt.

## VOLLSTAENDIG: Chat-Zeile kommt beim Client an (07.09.2026)

Der letzte Baustein sitzt. Nach dem Raum-Beitritt schiebt der Emulator
eine Chat-Zeile nach - der Client **empfaengt, parst und quittiert** sie:

```
[23:29:14] HMI < Strom 8 Typ 0xFE 01     Client: Raum 1 betreten
[23:29:14] CB  > Raum 1 betreten          Emulator: 0xFD 00 00
[23:29:14] CB  > Chat-Zeile (art=0)       Emulator: 0x14 (Rauminhalt)
[23:29:32] HMI < Strom 8 Typ 0x01 14      Client: Quittung, echo Typ 0x14
```
Zusaetzlich per Haltepunkt belegt: der CCTN-Parser **0x12769af3** (Typ
0x14) feuerte - der Client hat den Satz also wirklich zerlegt, nicht nur
das Paket verworfen. Die Quittung `0x01 <angefragter Typ>` entspricht
exakt der aus CCTN dekompilierten allgemeinen Form.

### Rauminhalt (Typ 0x14) - Format
```
[strom 8][0x14] RB anzahl | je Eintrag: RB art | RS text1 | RS text2
```
Parser CCTN 0x12769af3 / 0x12769bf5; der Client legt 12-Byte-Saetze an
und reicht sie als Anwendungsmeldung wParam 0x513 weiter.
Welche `art` eine Chat-Zeile von einem Who's-Here-Eintrag unterscheidet,
ist noch nicht belegt - im Emulator ueber `CB_CHATTAG` einstellbar
(getestet mit art=0, wird angenommen und quittiert).

### Wichtige Beobachtung: der Client fragt Rauminhalte NICHT ab
Who's-Here (Chat-Menue 2) und Ankuendigungen (8) erzeugen **keinen**
Verkehr - sie zeigen nur, was schon da ist. Rauminhalte, Teilnehmerlisten
und Chat-Zeilen muss der **Host von sich aus schicken**. Genau dafuer ist
Typ 0x14 der Traeger.

### Stand des CB-Simulators im Emulator
```
Client 0x20  -> Host 0x21   Dienst oeffnen        umgesetzt
Client 0xE6  -> Host 0xE5   Version/Adresse       umgesetzt
Client 0xEF  -> Host 0xEE   Raumliste             umgesetzt (HmiContent.ChatRooms)
Client 0xFE  -> Host 0xFD   Raum betreten         umgesetzt
Host   0x14  -> Client 0x01 Rauminhalt/Chat-Zeile umgesetzt (env CB_CHATTAG)
```
Damit laeuft der native CB-Simulator vom Verbindungsaufbau bis zur
angezeigten Chat-Zeile ueber den Emulator.

### Was noch offen ist
* Die Bedeutung von `art` (Chat-Zeile vs. Teilnehmer vs. Systemmeldung) -
  durch Durchprobieren von CB_CHATTAG und Beobachten der Views zu klaeren.
* Der **Rueckweg**: was der Client sendet, wenn der Nutzer eine Zeile
  tippt (Kandidat 0x8C-Compose, belegt ist bisher nur 0xE8 = Nickname).
* Darstellung: die Chat-Fenster rendern in dieser wine-Umgebung schwarz;
  zur optischen Kontrolle braeuchte es eine andere wine-Version oder den
  echten Bildschirm.

## CHAT LAEUFT IM KREIS (08.09.2026)

Der Rueckweg ist gefunden und angebunden - der Chat ist damit
Ende-zu-Ende funktionsfaehig:

```
[04:09:53] HMI < Strom 8 Typ 0xF6 01 00 "Hallo aus dem Emulator" 00
[04:09:53] CB  < Raum 1: "Hallo aus dem Emulator"      Emulator parst
[04:09:53] CB  > Zeile zurueckgespiegelt                Echo als 0x14
           (Haltepunkt CCTN 0x12769af3 feuert erneut -> Client parst das Echo)
```

### Zeile sagen (Typ 0xF6, Client -> Host)
```
[strom 8][0xF6] RB kanal | RB merkmale | RS text
```
Sender CCTN **0x127738f6**: StartMessage(0xF6), dann derselbe
Kanal-Schreiber wie beim Beitritt (**0x12775bd1** - bei Protokollstufe 1
genau ein Byte), dann ein Merkmalsbyte (Bit 0x80 aus Argument 4, ab
Stufe 2 zusaetzlich Bit 0x04), dann der Text, dann Flush.
**Der Sender wartet auf nichts** (`ret 0x14` direkt nach Flush) - der Host
muss die Zeile von sich aus als Rauminhalt (0x14) zurueckspiegeln, sonst
sieht der Absender sie nie. Genau das macht der Emulator jetzt.

### Der CB-Simulator im Emulator - vollstaendig
```
Client 0x20 -> Host 0x21    Dienst oeffnen
Client 0xE6 -> Host 0xE5    Version/Adresse
Client 0xEF -> Host 0xEE    Raumliste        (HmiContent.ChatRooms)
Client 0xFE -> Host 0xFD    Raum betreten
Client 0xF6 -> Host 0x14    Zeile sagen -> zurueckgespiegelt
Host   0x14 -> Client 0x01  Rauminhalt/Chat-Zeile (quittiert)
```

### Fallstricke der Testumgebung (wichtig fuer Wiederholungen)
* **CS3.ini `[Active Session]`**: blindes Tippen im Chat-Fenster kann in
  einen Verbindungsdialog geraten und das Profil auf `SysOp` umstellen -
  dieses zeigt auf `gateway.compuserve.com` (leere IP), der Client
  verbindet dann nie mehr. Vor jedem Lauf pruefen, dass dort
  `Active=CIS Connection` steht (Sicherung: CS3.ini.bak).
* Die Chat-Fenster rendern unter wine schwarz - Verifikation laeuft ueber
  Wire-Log und Haltepunkte, nicht optisch.

## Der Weg der eingehenden Raum-Nachrichten (0xF5) - komplett kartiert

Der Fehlversuch mit Typ 0x14 hat gezeigt: **0x14 ist NICHT die Chat-Zeile.**
Es oeffnet einen modalen Dialog *"The following account information was
just received"* (Konto-/Abrechnungsmeldung) - die Zeile landet dort in
einer Item/Description-Tabelle statt im Chat.

Der richtige Weg ist **0xF5**, und der Zustellpfad ist jetzt vollstaendig:

```
CCTN empfaengt unaufgeforderten Frame (Typ 0xD7..0xF5)
  -> ruft den von FORMCB registrierten Callback [conn+0x2090]
       Setter  = CCTN ord_1087 (0x127674c0)
       Aufruf  = 0x12765bfc     (Fallback ohne Callback: WM_USER 0x507)
  -> FORMCB-Callback **0x12493ba0**: schlaegt das Sitzungsobjekt in einer
     Hash-Tabelle (Global 0x125460d0) anhand des conn-Zeigers nach und ruft
  -> FORMCB-Verteiler **0x12493910**: Sprungtabelle ueber `typ - 0xD7`
     (Indexbytes 0x12493afc, Ziele 0x12493adc). Nur sieben Typen sind belegt:
        0xD7 -> 0x124c2610   0xDA -> 0x124c25e0   0xDC -> 0x124c25a0
        0xDE -> 0x124c2560   0xEC -> 0x124c2440   0xF0 -> 0x124a1e90
        **0xF5 -> inline 0x12493990** (der einzige mit eigenem Parser)
```

### Aufbau von 0xF5 (aus CCTN ord_386, 0x12773b34)
```
[strom 8][0xF5] RB anzahl
   je Eintrag (Satzbreite 0x2a):
      RW kopf     Bit 0..10 = Kanal, Bit 11..15 = Untertyp
      dann untertyp-abhaengige Felder
```
Bei Protokollstufe 1 liefert `0x127758fa` den Kopf als **eine** 16-Bit-Zahl
(die unteren 11 Bit gehen als Kanal an 0x127758cb); ab Stufe 2 kaeme eine
eigene Raumkennung davor.

Gueltige Untertypen (Tabelle 0x127743ad -> 0x12774375): **0, 2..0x0C, 0x1F**.
Feldlisten (Stufe 1) so weit gelesen:
```
0     drei Zeichenketten            (0x12773c3b)
2     Raumkennung(leer) + 1 Text    (0x12773ca9)
3     1 Text                        (0x12773cc7)
4     1 Byte                        (0x12773ce2)
5     Raumkennung(leer) + 1 Byte    (0x12773d00)
6     Raumkennung(leer) + 0x1d-Satz (0x12773d89)
```

### Stand der Erprobung
Mit Haltepunkt auf dem Verteiler **0x12493910 belegt: die vom Emulator
geschickten 0xF5-Frames kommen an und werden verteilt** (zwei Frames ->
zwei Treffer). Der Zustellpfad ist also offen und das Rahmenformat wird
akzeptiert. Untertypen 0, 2 und 3 erschienen aber noch nicht im
Chat-Fenster - welcher Untertyp (bzw. welcher Zustand, das Fenster meldet
"0 People") eine sichtbare Zeile erzeugt, ist noch zu ermitteln.

### Sichtbarkeit geloest: Root-Aufnahme statt Fensteraufnahme
Die schwarzen Flaechen waren ein **Aufnahme-Artefakt**: `xwd -id <fenster>`
erfasst die Inhaltsflaechen nicht, `xwd -root` schon. Damit ist das
Chat-Fenster jetzt sichtbar - Reiter "Who's Here"/"Record Text", Spalten
"From | Text received | 0 People" und unten ein **Send**-Feld.

### Zwei Fallstricke der Testumgebung (beide behoben)
* Die Systemplatte lief voll (Root-Dateisystem) - der Client konnte dann
  nicht mehr verbinden und Bash-Aufrufe schlugen fehl.
* Blindes Tippen im Chat-Fenster kann in Dialoge geraten und **CS3.ini
  `[Active Session]`** auf `SysOp` stellen *und* das **gespeicherte
  Passwort in CIS.INI ueberschreiben** - danach scheitert die Anmeldung
  ("UserResponse stimmt nicht"). Der Treiber stellt daher vor jedem Lauf
  `Active=CIS Connection` her und spielt `CIS.INI.bak` zurueck.

## Die beiden Untertyp-Tabellen von 0xF5 (vollstaendig)

Eingehende Raum-Nachrichten laufen durch **zwei** Tabellen: CCTN zerlegt
den Satz, FORMCB entscheidet, was damit geschieht.

### 1. CCTN ord_386 (0x12773b34) - Feldformat je Untertyp
Indextabelle 0x127743ad, Sprungziele 0x12774375. Bei Protokollstufe 1
liest `0x12775a6a` ("Raumkennung") **nichts**:
```
Untertyp  Handler       Felder (Stufe 1)
  0x00    0x12773c3b    drei Zeichenketten
  0x02    0x12773ca9    eine Zeichenkette
  0x03    0x12773cc7    eine Zeichenkette
  0x04    0x12773ce2    ein Byte
  0x05    0x12773d00    ein Byte
  0x06    0x12773d89    Satz von 0x1d Byte
  0x07    0x12773ece    (keine)
  0x08    0x12773eec    eine Zeichenkette
  0x09    0x12773f20    ein Byte
  0x0A    0x1277407f    ein Byte
  0x0B    0x127740b6    ein Byte
  0x0C    0x127740ed    eine Zeichenkette
  0x1F    0x12774121    ein Byte
  sonst   verworfen
```

### 2. FORMCB 0x12493910 - Aktion je Untertyp
Indextabelle 0x12493b5c, Sprungziele 0x12493b1c; jeder Zweig ruft
`methode(this=Sitzungsobjekt, satz)`:
```
0x00 -> 0x12499180     0x01 -> 0x1249a510     0x02 -> 0x12496880
0x03 -> 0x12499dd0     0x04 -> 0x124c2750     0x05 -> 0x124c2870
0x06 -> 0x124c29f0     0x07 -> 0x124c2c60     0x08 -> 0x124c2e90
0x09..0x0D, 0x1F -> weitere Zweige ab 0x12493a4a
0x0E..0x1E -> verworfen
```

### Erprobung: Zustellung ja, Anzeige nein
Mit Haltepunkt auf dem Verteiler ist belegt, dass **jeder** vom Emulator
geschickte 0xF5-Frame ankommt und verteilt wird (sechs Frames -> sechs
Treffer). Ausprobiert wurden die text-tragenden Untertypen **0, 2, 3, 8,
0x0C** - einzeln und in der Reihenfolge "erst Untertyp 0 (drei Texte) als
Teilnehmer, dann Textzeile" - **keiner erzeugt eine sichtbare Zeile**; das
Chat-Fenster meldet weiterhin "0 People".

Damit ist die Vermutung "die unteren 11 Bit des Kopfes sind die
Knotennummer des Sprechers" **nicht bestaetigt** (aber auch nicht
widerlegt - moeglich ist, dass der Teilnehmer-Satz weitere Felder braucht
oder ueber einen anderen Typ kommt).

### Naechster Schritt (statt weiterem Ausprobieren)
Die FORMCB-Handler oben dekompilieren - allen voran **0x12499180**
(Untertyp 0) und **0x12496880 / 0x12499dd0** (Untertypen 2 und 3). Dort
steht, welche Felder erwartet werden und unter welcher Bedingung ein
Eintrag in die Teilnehmerliste bzw. eine Zeile in die Ansicht wandert.
Erst danach wieder testen - jeder Versuch kostet rund zweieinhalb Minuten,
und Raten hat den Suchraum nicht verkleinert.

## Die Kanal-Kodierung: der Grund, warum Zeilen verworfen wurden

Der Untertyp-2-Handler (FORMCB **0x12496880**) schlaegt zuerst einen Raum
nach und **kehrt sofort zurueck, wenn nichts gefunden wird** - genau so
verschwanden die Zeilen lautlos:
```
0x12492d60(this)      -> Sammlung bei **Sitzung+0xD4** (nicht die Raumliste!)
0x12494ce0(satz+0x14) -> Schluessel aus der Raumkennung des Satzes
0x12494c30(sammlung)  -> Suche; Ergebnis NULL -> ret
```

### Die Ursache (aus dem Code gerechnet, nicht geraten)
Beide Richtungen kodieren den Kanal **verschieden**:
* **Beitritt (Client -> Host)**, Schreiber 0x12775bd1: bei Protokollstufe 1
  genau **ein Byte**, und zwar aus `raumkennung+7`.
* **Eingehende Frames (Host -> Client)**, 0x127758cb: die unteren 11 Bit
  des Kopfes werden als **Wort nach `raumkennung+6`** geodert.

Ein Kanal 1 landet damit als Byte an **+6** statt an **+7** - die Suche
kann nicht treffen. Der Host muss den Kanal also **um acht Bit verschoben**
schicken: `kanal * 256`.

### Belegt
Mit `kanal * 256` **und** einem vorangestellten Teilnehmer-Satz
(Untertyp 0, FORMCB 0x12499180 legt ein 0x50-Byte-Personenobjekt aus der
Raumkennung und den drei Zeichenketten an) liefert die Suche zum ersten
Mal ein Objekt:
```
vorher:  U2-SUCHE ergebnis=(nil)
nachher: U2-SUCHE ergebnis=0x3211574
```
Der Handler laeuft also jetzt durch - die Zeile erscheint aber noch nicht
im Fenster ("0 People" bleibt). Es fehlt der letzte Schritt: dass der Satz
in die sichtbare Ansicht wandert.

### Sichtbar bestaetigt: die Raumliste
Der Root-Screenshot zeigt WinCIMs Raumfenster, gefuellt aus der
0xEE-Antwort des Emulators: **"3 Rooms"**, Spalten *Room* und *Members
Present*, Eintraege *Allgemein / Retro-Computing / Technik* (alphabetisch
sortiert) und die Schaltflaechen **Participate** und **Observe**.

### Naechster Schritt
Weiterlesen im Untertyp-2-Handler **ab 0x124968f2** (nach der geglueckten
Suche) - dort steht, was mit dem gefundenen Raum geschieht und welche
Bedingung den Text in die Ansicht bringt. Zusaetzlich pruefen, warum die
Teilnehmerzahl 0 bleibt (Untertyp 0 legt das Objekt an, meldet es aber
offenbar nicht an der Ansicht an).

## Untertyp 0 = Teilnehmer, und die Kanal-Kodierung (08.09.2026)

Zwei Befunde, beide live belegt:

### 1. Der Kanal muss um acht Bit verschoben werden
Beim **Beitritt** schreibt der Client die Kanalnummer als **ein Byte** an
`roomid+7` (Schreiber CCTN 0x12775bd1, Protokollstufe 1). Bei **eingehenden**
Frames legt CCTN die unteren 11 Bit des Kopfes dagegen als **Wort** an
`roomid+6` ab (0x127758cb: `word[struct+6] |= wert`). Ein Kanal 1 landet
damit auf Byte +6 statt +7 - die Raumsuche im Client scheitert.

**Richtig ist `kanal = raumnummer * 256`.** Damit steht die Nummer auf
Byte +7 und passt zur Beitritts-Kodierung.

### 2. Untertyp 0 legt einen Teilnehmer an
FORMCB 0x12499180 belegt 0x50 Byte, uebernimmt die Raumkennung
(`satz+0x14..0x1a`), zwei Felder aus `satz+0x0e/+0x10` und den Satz mit den
drei Zeichenketten (`satz+0x26`). Live-Beleg: nach einem 0xF5-Frame mit
Untertyp 0 und verschobenem Kanal zeigt das Raumfenster
**"Total members present: 1"** (vorher 0).

### 3. Der Beitritt ist vollstaendig
Haltepunkte belegen beides:
* `0x124b8789` feuert - der Client setzt sein Kennzeichen `[0x114] = 1`
  ("ich nehme teil"), der Beitritt gilt also als abgeschlossen.
* Die Raumsuche im Untertyp-2-Handler (`0x124968d6`) liefert jetzt einen
  **Treffer** (vorher NULL) und der Handler laeuft durch (`0x12496995`
  liefert 0, kein Abbruch).

Es entsteht ein eigenes Fenster **"Chat - Allgemein"**. Was noch fehlt, ist
die sichtbare Textzeile darin.

## Der Testaufbau - vollstaendig dokumentiert

Nach einem Verlust des Arbeitsverzeichnisses musste der Treiber neu gebaut
werden; damit das nicht wieder Zeit kostet, hier die Punkte, die nicht
offensichtlich sind (Treiber liegt jetzt unter `tools/cb_treiber.py`):

1. **gdb kann `wine` nicht starten** - `/usr/bin/wine` ist ein Startskript
   ("not in executable format"). Also den Client normal starten und den
   Debugger mit `gdb -p <pid>` **anhaengen**.
2. **Der Chat-Desktop oeffnet nur ueber den Nav-Patch**
   `break *0x403caf` + `set *(int*)($ebp+0xc) = 8` (Department 8). Der
   emulator-seitige GID-Weg (`CHAT_GIDITEM=X-CSIRTC:1`, sechster Eintrag
   "Nativer Chat (X-CSIRTC)" auf CIS:CHAT) wird zwar erkannt, bleibt aber
   im "Accessing service"-Zustand haengen - siehe oben.
3. **Ohne den Patch ist CIS:CHAT eine gewoehnliche Menueseite** (fuenf
   Eintraege) - kein CB-Dienst, kein Stream 8.
4. **Beim Oeffnen liegt ein modaler Dialog ueber dem Desktop** und schluckt
   alle Klicks; erst `Return`/`Escape`, dann die Seitenleiste bedienen.
5. **Seitenleiste "Chat"** liegt bei (68, 195); der Chat-Globus auf dem
   Hauptmenue bei (575, 397).
6. **Aufnahmen nur mit `xwd -root`** - fensterweise bleiben Inhaltsflaechen
   schwarz. Popup-Menues erfasst allerdings auch der Root-Schuss nicht.
7. Nach dem Lauf steht der Client im ptrace-Stop und zeichnet nicht mehr;
   fuer weitere Aufnahmen den Prozess neu starten.

## Der Fenstermanager war das eigentliche Aufnahmeproblem (08.09.2026)

Auf dem Xephyr lief **kein Fenstermanager**. Folge: wine zeichnete Fenster
nach Ueberdeckung nicht neu, `xdotool windowactivate` scheiterte
("windowmanager claims not to support _NET_ACTIVE_WINDOW"), und jede
Aufnahme nach dem Oeffnen des Raumfensters wurde schwarz (8 kB statt
50-60 kB). Das hat die ganze Sitzung lang die Sichtpruefung verfaelscht -
die "schwarzen Flaechen" waren also **zwei** verschiedene Ursachen:
fensterweise Aufnahme (`xwd -id`) *und* der fehlende Fenstermanager.

**Abhilfe:** `metacity --display=:99` vor dem Client starten. Danach sind
alle Aufnahmen vollstaendig. Achtung: die Titelleiste verschiebt alle
Klickkoordinaten um rund 30 Pixel nach unten.

**Verlaesslicher als Bildkoordinaten** ist die Navigation ueber das
Page-Feld: hineinklicken (165, 73), `CIS:CHAT` tippen, Return - der
Nav-Patch macht daraus ohnehin Department 8.

### Das Raumfenster, endlich sichtbar
Fenster **"Chat - Allgemein"** (X-Fenster, 492x316, liegt unter dem
Hauptfenster - zum Ansehen das Hauptfenster wegschieben):
* Reiter **"Who's Here"** und **"Record Text"**
* Spalten **"From | Text received | 0 People"**
* unten ein **"Send"**-Knopf mit Eingabefeld

### Zwei Zaehler, zwei Ergebnisse
Nach einem Teilnehmer-Satz (Untertyp 0, Kanal 1*256) zeigt die
Raumuebersicht **"Total members present: 1"**, die Spalte "Members
Present" der Zeile *Allgemein* aber weiterhin **0**, und das Raumfenster
meldet **"0 People"**. Der Teilnehmer haengt also an einer Raumkennung,
die zu keinem der gelisteten Raeume passt - die Kennung der Raeume aus
der Liste (0xEE) ist bei Protokollstufe 1 offenbar anders belegt als die,
die der Beitritt erzeugt. Das ist der naechste konkrete Ansatzpunkt.

## Was der Reihenversuch ergeben hat (08.09.2026, zweite Haelfte)

### Grundwahrheit: die Raumkennung
Haltepunkt auf dem Kennungs-Schreiber **CCTN 0x12775bd1** beim Beitritt:
```
>>> RAUMKENNUNG 00 00 00 00 00 00 00 01
```
Die 8-Byte-Kennung des betretenen Raums traegt die Raumnummer in **Byte 7**,
alles andere ist null. Fuer **eingehende** Frames schreibt CCTN die unteren
11 Bit des Kopfes als **Wort an Offset 6** (0x127758cb) - also byte6/byte7.
Damit ist bewiesen: `kanal = raumnummer * 256` erzeugt exakt
`00 00 00 00 00 00 00 01`. **Die Kennung stimmt** - daran liegt es nicht.

### Untertyp 0 legt Teilnehmer an, aber nicht im Raum
Jeder 0xF5-Frame mit Untertyp 0 erhoeht **"Total members present"** (mit
neun Frames: 9, mit dreien: 3). Die Spalte **"Members Present"** der
einzelnen Raeume bleibt aber **0**, und das Raumfenster meldet
**"0 People"**. Die Teilnehmer landen also in einer globalen Liste, nicht
in der Mitgliederliste des Raums. Auch mit vollstaendig belegten
Zeichenketten (Member-ID, Nickname, drittes Feld) aendert sich das nicht.

Das Fenster **"Who's Here in <Raum>"** (Spalten Nickname / Member ID)
meldet **"The Who's Here list is not available."** - und schickt dabei
**keine** Anfrage ueber die Leitung. Die Liste wird also vom Host
geschoben, nicht abgeholt.

### Die Byte-Untertypen schalten den Raum-Modus
Nach 0xF5-Frames mit den Untertypen **4, 5, 9, 0x0A, 0x0B, 0x1F**
(Byte-Nutzlast) schreibt der Client von sich aus ins Eingabefeld:
> *"The floor is closed. To submit a question, click the Ask button."*

Das gilt fuer Wert 0 **und** Wert 1. Diese Untertypen versetzen den Raum
also in einen **moderierten Modus** (Auditorium/Konferenz mit Rederecht) -
fuer einen gewoehnlichen Chatraum sind sie der falsche Weg.

### Was als Zeilen-Traeger ausscheidet
Ausprobiert und **ohne sichtbare Wirkung** (jeweils mit korrekter
Raumkennung, geprueft ueber Bildschirm *und* Mitschrift-Datei):
* 0xF5 Untertypen **2, 3, 8, 0x0C** (je eine Zeichenkette) mit den
  Kennungen 0, 1 und 256
* 0xF5 Untertyp **0** (drei Zeichenketten)
* Typ **0x14** - erzeugt stattdessen den Konto-Dialog
Statisch ausgeschlossen: **0xEC** liest bei Stufe 1 nur ein Wort
(Kopf, kein Text; CCTN ord_393 -> 0x127759b2), **0xF0** nur zwei Bytes
(ord_405 @0x12775493).

### Ein verlaesslicher Pruefpunkt: die Mitschrift
Der Reiter **"Record Text"** im Raumfenster schreibt jede dargestellte
Zeile nach `C:\CServe\Support\<Raum>.txt` (unter Linux
`/home/dh/CServe/Support/`). Das ist deutlich verlaesslicher als eine
Bildschirmaufnahme - die Datei enthaelt bisher nur die Kopfzeilen
("Begin logging"), keine einzige Zeile.

### Wo es jetzt haengt
Die Kennung stimmt, der Beitritt ist vollstaendig (`[0x114]=1`), die
Raumsuche im Zeilen-Handler trifft, der Handler laeuft durch - und
trotzdem erscheint nichts. Der wahrscheinlichste verbleibende Grund: bei
**Protokollstufe 1** uebertraegt CCTN die **Mitglieds-Kennung** (die
8 Byte bei `satz+0x0C..0x13`) gar nicht - sie bleibt null. Ohne
Absender-Kennung kann der Client eine Zeile keinem Mitglied des Raums
zuordnen und verwirft sie stillschweigend. Der Client meldet in 0xE6
selbst Version **1**; ob er zu Stufe 2 zu bewegen ist (und was der Host
dafuer in der 0xE5-Antwort liefern muss), ist die naechste Frage.

### Weitere ausgeschlossene Wege
* **Protokollstufe erhoehen:** Der Client uebergibt die Version als Argument
  an den 0xE6-Sender (CCTN 0x12775c4d) - sie kommt also aus FORMCB, nicht
  vom Host. Mit gesetztem Merkmalsbit in der Dienst-Antwort 0x21
  (env `CB_OPENFLAGS=4`) meldet er weiterhin `0xE6 01`. Stufe 1 ist in
  diesem WinCIM-Stand offenbar fest.
* **Teilnehmerliste als ein Frame mit mehreren Eintraegen:** Der Rahmen
  beginnt zwar mit `RB anzahl`, aber ein Frame mit drei Untertyp-0-
  Eintraegen erhoeht "Total members present" nur um **1** (drei einzelne
  Frames erhoehen um 3). Die Mehrfach-Kodierung stimmt so also nicht - die
  Eintraege nach dem ersten werden verworfen.

## Zwei echte Protokollfehler gefunden (08.09.2026, Brute Force)

### 1. Die Raumkennung ist bei Stufe 1 EIN BYTE IM PAYLOAD
`0x12775a6a` - der Leser, den viele 0xF5-Untertypen fuer die Raumkennung
aufrufen - nullt bei Protokollstufe < 2 zwar die Bytes 0..6, faellt dann
aber **immer** nach 0x12775ae0 durch und liest dort **ein Byte von der
Leitung** (`0x12769141`) nach **`kennung+7`**:
```
12775ae0  push [ebp+8] ; call 0x12769141   <- liest ein Byte
12775aeb  mov byte ptr [ecx + 7], al
```
Dieses Byte hatte ich nie mitgeschickt. **Beweis am lebenden Objekt:** ein
Untertyp-6-Frame mit dem Namen `"ZIELRAUM"` erschien im Client als
**`IELRAUM`** - der Parser hatte das `Z` als Raumnummer verschluckt.
Ebenso wurde aus `"U6K0"` ein `6K0`. Mit korrekt vorangestelltem Raumbyte
erscheinen die Namen vollstaendig (`RB-U8-K256`).

**Richtiges Format** fuer die Untertypen 2, 5, 6, 7, 8, 9, 0x0A, 0x0B,
0x0C und 0x1F:
```
[strom 8][0xF5] RB anzahl | RW kopf | RB raumnummer | <felder>
```
Die Untertypen 0, 3 und 4 rufen den Leser **nicht** auf - dort entfaellt
das Byte.

### 2. Was die Untertypen tatsaechlich tun
Live beobachtet (Raumliste des Clients aendert sich sichtbar):
* **Untertyp 6** - legt einen **Raum** an; der Text ist der Raumname.
* **Untertyp 8** - **benennt einen Raum um**: ein Frame mit Raumbyte 1
  ersetzte den Namen von "Allgemein" durch den mitgeschickten Text (auch
  der Fenstertitel wurde zu "Chat - RB-U8-K256").
* **Untertyp 0** - legt einen **Teilnehmer** an: "Total members present"
  steigt pro Frame. Er landet aber in keiner Raum-Mitgliederliste; CCTN
  schreibt fuer diesen Untertyp die zweite Kennung (`rec+0x0D`) gar nicht,
  sie bleibt uninitialisiert.
* **4, 5, 9, 0x0A, 0x0B, 0x1F** - schalten den Raum in einen moderierten
  Modus ("The floor is closed...").

### 3. Ein Einspeisungskanal statt staendiger Neustarts
Der Emulator kennt jetzt `CB_INJECT=<datei>`: er liest Zeilen der Form
`<typ-hex> <nutzlast-hex>` und schickt sie in die **laufende** Sitzung
(`CIS3Session`, Hintergrundschleife). Damit lassen sich Varianten in
Sekunden durchprobieren, statt fuer jede Variante Client und Sitzung neu
aufzubauen. Hilfsskript: `tools/cb_einspeisung.py`.
Eine Sitzung haelt rund **sechs Minuten**, dann trennt der Client - in
dieser Zeit sind ueber hundert Frames pruefbar.

### 4. Was damit ausgeschlossen ist
Mit korrigierter Grammatik durchprobiert: **alle 32 Untertypen**, jeweils
mit und ohne Raumbyte, mit den Kopfwerten 0 und 256, zweimal (128 Frames)
bei laufender Mitschrift. **Keine einzige Zeile** erscheint im Bereich
"Text received" oder in der Mitschrift-Datei. Ebenso ohne Wirkung: die
Typen 0xD7/0xDA/0xDC/0xDE/0xEC/0xF0/0x45 mit drei Nutzlastformen.

Der Text-Weg ist damit **nicht** in dieser Frame-Familie - oder er
verlangt einen Zustand, den der Emulator noch nicht herstellt (am
wahrscheinlichsten: einen Teilnehmer, der wirklich im Raum haengt; ohne
Absender verwirft der Client die Zeile).

## Was die 0xF5-Untertypen wirklich bedeuten (durch Ausprobieren + Disassembler)

Mit dem Einspeisungskanal liessen sich die Untertypen einzeln ausloesen und
ihre Wirkung am laufenden Client ablesen. Zusammen mit den FORMCB-Handlern
ergibt sich:

| Untertyp | Nutzlast (Stufe 1)        | FORMCB      | Wirkung                                   |
|----------|---------------------------|-------------|-------------------------------------------|
| 0        | 3 Zeichenketten           | 0x12499180  | Teilnehmer anlegen (global gezaehlt)      |
| 2        | RB raum + 1 Zeichenkette  | 0x12496880  | Teilnehmer **aus dem Raum entfernen**     |
| 3        | 1 Zeichenkette            | 0x12499dd0  | Text am Raum setzen (0x1249a240: `raum->text = s`) |
| 4        | 1 Byte                    | 0x124c2750  | Raum-Modus                                |
| 5        | RB raum + 1 Byte          | 0x124c2870  | Raum-Modus ("floor is closed")            |
| 6        | RB raum + 1 Zeichenkette  | 0x124c29f0  | **Raum anlegen** (Text = Raumname)        |
| 7        | RB raum                   | 0x124c2c60  | -                                         |
| 8        | RB raum + 1 Zeichenkette  | 0x124c2e90  | **Raum umbenennen**                       |
| 9/A/B/1F | RB raum + 1 Byte          | ...         | Raum-Modus                                |
| 0x0C     | RB raum + 1 Zeichenkette  | 0x124c2f80  | -                                         |

**Beweise am lebenden Client:** Untertyp 6 erzeugte neue Zeilen in der
Raumliste, Untertyp 8 ersetzte den Namen von "Allgemein" (auch der
Fenstertitel wurde zu "Chat - RB-U8-K256"), Untertyp 0 erhoehte "Total
members present" pro Frame.

### Der Zeilen-Weg ist damit erschoepfend ausgeschlossen
Die Frames erreichen den Client korrekt - per Haltepunkt belegt:
```
>>> MITGLIED raum=0000000000000001 knoten=0000000000000000
>>> U2-MITGLIEDSUCHE eax=0x1        (Mitglied GEFUNDEN)
>>> U2-LAEUFT-DURCH                 (Handler laeuft bis zum Ende)
```
Raumkennung, Mitgliedssuche und Ablauf stimmen also - der Handler von
Untertyp 2 **entfernt** aber am Ende einen Eintrag aus einem Feld
(memmove bei 0x12496a4d, Zaehler `[mgr+0x4c]` wird dekrementiert). Er ist
kein Zeilen-Traeger.

Damit ist keiner der 32 Untertypen von 0xF5 und keiner der Typen
0xD7/0xDA/0xDC/0xDE/0xEC/0xF0 die Chat-Zeile. Der Text muss auf einem
anderen Weg kommen - moeglicherweise gar nicht ueber die Familie der
unaufgeforderten Nachrichten, die FORMCB in 0x12493910 verteilt.

### Offene Faehrte
Untertyp 0 legt den Teilnehmer mit **Knoten 0** an, weil CCTN fuer diesen
Untertyp die zweite Kennung gar nicht liest. Ein Teilnehmer, der wirklich
in der Mitgliederliste eines Raums haengt, ist bisher nicht erzeugbar -
"Members Present" bleibt bei allen Raeumen 0, waehrend "Total members
present" mitzaehlt. Wer Mitglieder **in** einen Raum aufnimmt, ist noch
nicht gefunden (Untertyp 2 nimmt sie heraus - das Gegenstueck fehlt).

## Untertyp 3 ist das Gegenstueck zu Untertyp 2 (08.09.2026)

Gesucht wurde, wer Eintraege **hinzufuegt** (Untertyp 2 entfernt sie). Im
Code gibt es genau fuenf Stellen, die den Zaehler `[sammlung+0x4c]`
erhoehen; die einzige im CB-Bereich ist **0x1249A0C3**, und die umgebende
Funktion ist **0x12499DD0** - der Handler von **Untertyp 3**, aufgerufen
aus dem Verteiler bei 0x12493A08.

```
1249a0b7  call [0x1254c4ac]      ; memmove - Platz schaffen
1249a0c3  inc dword ptr [ecx+0x4c] ; Zaehler erhoehen
1249a0d2  mov [ebx+eax*4], edx     ; Zeiger eintragen
```
Untertyp 3 setzt vorher ueber 0x1249A240 den Text (`objekt->text = s`).
Beide arbeiten auf der Sammlung `sitzung+0xD4` (Feld `+0x44`, Anzahl
`+0x4c`) - das ist die **Raumliste**, nicht die Mitgliederliste.

### Der Weg der Teilnehmer
Untertyp 0 haengt sein Objekt ueber **0x124987E0** in dieselbe Sammlung;
der Schluessel dafuer entsteht in **0x124990A0** aus den Feldern
`mitglied+0x0C..0x12`. Der Zaehler `sammlung+0x10` landet als "Total
members present" in der Anzeige - er steigt zuverlaessig pro Frame.
Die Spalte "Members Present" der einzelnen Raeume bleibt trotzdem 0, auch
nach erzwungener Auffrischung der Liste (Umbenennung ueber Untertyp 8).

### Unbeantwortete Client-Nachrichten
Der Client schickt auf Strom 8 ausserdem, ohne dass der Emulator antwortet:
```
0xE9 80 | 0xE7 80 | 0xF9 FF 27 00 7F | 0xF1 32 18 | 0xE9 00 | 0xE7 00
```
Ein Versuch, `0xF1 32 18` nach dem N-1-Muster mit `0xF0 32 18` zu
beantworten (CCTN ord_405 liest dort genau zwei Bytes), aendert nichts an
der Anzeige - die Teilnehmer zaehlen weiter nur global.

## Untertyp 0x0C traegt den Text - mit Ghidra bewiesen (08.09.2026)

FORMCB.DLL wurde ins Ghidra-Projekt importiert und headless dekompiliert.
Der Handler von **Untertyp 0x0C** (0x124C2F80) sieht so aus:

```c
undefined4 __thiscall FUN_124c2f80(void *this, int satz)
{
  FUN_12496710(&schluessel, (undefined2 *)(satz + 0xc));   // Schluessel aus satz+0x0C
  raum = FUN_12496340(*(int *)this);                        // Raum suchen (Tor!)
  if (raum != NULL) {
    ansicht = *(int **)((int)this + 4);
    FUN_124b8950(raum);
    CString::CString(&text, *(char **)(satz + 0x22));       // TEXT aus satz+0x22
    FUN_12494ce0(&schluessel2, (undefined2 *)(satz + 0x14)); // Kopf-Raumkennung
    (**(code **)(*ansicht + 8))();                           // virtueller Aufruf
  }
  return 1;
}
```

Das ist genau die Form einer Chat-Zeile: **Mitglieds-Kennung + Raum +
Text**, uebergeben an eine Ansicht. Der Torwaechter `FUN_12496340` sucht
den Raum in der Sammlung **`doc+0x7C`** anhand des Schluessels aus
`satz+0x0C` - und dieser Schluessel kommt bei Stufe 1 aus dem
**Raumbyte der Nutzlast**.

### Live belegt: das Tor geht auf und der Text kommt an
Mit Haltepunkten auf 0x124C2FC9 (Tor-Ergebnis) und 0x124C2FD7:
```
>>> UC-TOR eax=0x3112c24 schluessel7=01 kopf7=01
>>> UC-WEITER text=UCTEST-r1-k256          <- Text korrekt gelesen!
>>> UC-TOR eax=(nil)     schluessel7=00 kopf7=01   (Raumbyte 0 -> Tor zu)
```
Mit **Raumbyte = 1** (der betretene Raum) findet der Handler den Raum,
liest die Zeichenkette korrekt und erreicht den virtuellen Aufruf. Das
Rahmenformat ist damit **richtig**:
```
[strom 8][0xF5] RB 1 | RW (raum<<8 | 0x0C<<11) | RB raumnummer | RS text
```

### Was noch fehlt
Der virtuelle Aufruf `(*(this+4))->vtbl[8]` erreicht offenbar nicht die
Ansicht "Text received" des offenen Raumfensters - dort bleibt es leer,
und auch "Who's Here" fuellt sich nicht. Zu klaeren ist, **welches Objekt
`this+4` ist** und was sein achter vtable-Eintrag tut; vermutlich muss
eine bestimmte Ansicht die aktuelle sein, oder es fehlt ein
vorbereitender Zustand (Mitglied im Raum).

Damit ist der Zeilen-Traeger **identifiziert** (Untertyp 0x0C) und das
Rahmenformat verifiziert - der letzte Schritt ist die Ansicht.

### Ghidra headless mit FORMCB
```
cp /home/dh/CServe.gpr /home/dh/CServe.rep <kopie>/   # GUI haelt Lock aufs Original
analyzeHeadless <kopie> CServe -import /home/dh/CServe/CS3/FORMCB.DLL -overwrite
analyzeHeadless <kopie> CServe -process FORMCB.DLL -noanalysis \
    -scriptPath <dir> -postScript <Skript>.java
```
Die Java-Skripte liegen unter `tools/ghidra/`.

## Der Weg der Chat-Zeile bis zur Anzeige - vollstaendig (08.09.2026)

Mit Ghidra (FORMCB importiert) und Haltepunkten ist die Kette jetzt
lueckenlos:

```
0xF5, Untertyp 0x0C
  -> FORMCB 0x124C2F80
       Schluessel aus satz+0x0C  (bei Stufe 1 = das Raumbyte der Nutzlast)
       Raum suchen: FUN_12496340 -> Lookup in doc+0x7C        [Tor]
       Text lesen aus satz+0x22
       virtueller Aufruf (*(this+4))->vtbl[8]
  -> FORMCB 0x124DBF90   (vtable 0x12521720, Eintrag +8)
       if (this->[8] != 0) {
           ... Hinweis-Objekt bauen (FUN_124dbeb0) ...
           CString::operator=(hinweis.text, <der Text>);
           Ordinal_3770(0, 3, &hinweis);   // MFC CDocument::UpdateAllViews(
                                           //   NULL, lHint=3, pHint=&hinweis)
       }
```

**Die Zeile wird also als MFC-Dokumenthinweis mit `lHint = 3` an alle
Ansichten des Dokuments verteilt.**

### Live gemessen
```
>>> UC-TOR     eax=0x3112c24  schluessel7=01 kopf7=01     Tor offen
>>> UC-ANSICHT obj=0x3113fb4  vtbl8=0x124dbf90  BEDINGUNG[obj+8]=0x3112e9c
>>> UC-WEITER  text=Hallo Welt
```
Alle drei Bedingungen sind erfuellt: der Raum wird gefunden, das
Anzeige-Objekt existiert, seine Bedingung `[obj+8]` ist ungleich null, und
der Text wird korrekt gelesen. Die Verteilung an die Ansichten laeuft also.

### Der verbleibende Verdacht
Trotzdem bleibt der Bereich "Text received" des offenen Raumfensters leer.
Da `UpdateAllViews` nur die Ansichten **dieses einen Dokuments** benach-
richtigt, liegt der Verdacht nahe, dass das Raumfenster zu einem
**anderen Dokument** gehoert (WinCIM legt pro Raum ein eigenes Dokument
an) - die Zeile landet dann im Sitzungsdokument statt im Raumdokument.

Naechster Schritt: pruefen, welchem Dokument die offene Chat-Ansicht
gehoert (Haltepunkt auf dem `Ordinal_3770`-Aufruf und Vergleich der
Dokumentzeiger), und welcher Weg das Raumdokument erreicht.

## Die Benachrichtigungs-Schnittstelle des CB-Dokuments (08.09.2026)

Alle 0xF5-Untertypen enden in **einer** Schnittstelle: dem Objekt
`handler_this + 4` mit der vtable **0x12521720** (rund 40 Methoden,
0x124DBCF0..0x124DD770). Jede Methode baut ein Hinweis-Objekt
(Klasse `PTR_LAB_12522358`) und ruft

```c
Ordinal_3770(0, <code>, &hinweis);   // MFC CDocument::UpdateAllViews
```

Gemessene Zuordnung:
```
Untertyp 0x0C -> vtbl+0x08 -> 0x124DBF90 -> code 3     (Text!)
Untertyp 7    -> vtbl+0x78, danach vtbl+0x08
Untertyp 6    -> vtbl+0x74                              (Raum anlegen)
Untertyp 8    -> vtbl+0x7C -> 0x124DD520 -> code 0x19   (Umbenennen)
Untertyp 0x0A -> vtbl+0x9C und +0xA0
Untertyp 0,2,3 -> kein virtueller Aufruf (direkte Sammlungs-Arbeit)
```
Die Codes der Familie liegen zwischen 3 und 0x24; Umbenennen (0x19) und
Raum anlegen wirken sichtbar, **Code 3 (die Textzeile) nicht**.

### Untertyp 7 entfernt einen Raum
Ein Frame `Untertyp 7, Raumbyte 1` liess **"Allgemein" aus der Raumliste
verschwinden**. Untertyp 7 ist also "Raum entfernen" - und ruft danach
denselben vtable-Eintrag +8 wie die Textzeile.

### Erste Reaktion der Textansicht
Nach diesem Frame erschien im Bereich "Text received" erstmals ein Balken
**"Resume Scrolling"** - die Textansicht reagiert also durchaus auf die
Benachrichtigungen. Nach dem Anklicken (Bildlauf fortsetzen) blieb der
Bereich aber leer: es war keine Zeile gepuffert.

### Bewertung
Die Zustellkette ist damit vollstaendig verstanden und bis zur
MFC-Ansichtsbenachrichtigung verifiziert. Dass Code 3 nichts darstellt,
waehrend andere Codes derselben Schnittstelle wirken, spricht dafuer, dass
die Textansicht die Zeile **verwirft** - am wahrscheinlichsten, weil ihr
der Absender fehlt (kein Mitglied im Raum, "0 People"). Der Knoten liegt
also weiterhin bei der Mitgliederliste, nicht beim Nachrichtenformat.

## Warum kein Teilnehmer in einem Raum landet (08.09.2026)

`FUN_124987E0(sammlung, &mitglied)` - die Einfuegefunktion aus dem
Untertyp-0-Handler - dekompiliert:

```c
FUN_124990a0(*param_1, schluessel);        // Schluessel aus mitglied+0x0C..0x12
FUN_12493270(&kopie, schluessel);
gefunden = FUN_12494c30(sammlung);          // Nachschlagen
if (gefunden == NULL) {                     // nur wenn NICHT vorhanden:
    if (FUN_12493680(mitglied) == 0) {
        if (sammlung[0x58] != 0 && FUN_124940f0(mitglied) == 0) goto raus;
        ... in das Feld sammlung+0x44 einfuegen, Zaehler +0x4c erhoehen ...
    }
}
```

Das Feld `sammlung+0x44` haelt also **Raeume und Mitglieder gemeinsam**;
die Anzeige filtert. Der Schluessel eines Mitglieds kommt aus
`mitglied+0x0C..0x12` - und diese Felder speist CCTN bei Untertyp 0
**gar nicht** (der Untertyp ruft den Kennungs-Leser 0x12775a6a nicht auf).
Der Satz wird mit `malloc` geholt, nicht genullt; gemessen war er 0:

```
>>> MITGLIED raum=0000000000000001 knoten=0000000000000000
```

**Bei Protokollstufe 1 hat ein per Untertyp 0 gemeldeter Teilnehmer also
strukturbedingt immer die Knotenkennung 0.** Alle solchen Teilnehmer
kollidieren damit auf demselben Schluessel - der erste wird eingefuegt,
jeder weitere findet sich beim Nachschlagen selbst und wird verworfen.
Das deckt sich mit der Beobachtung, dass "Total members present" zwar
steigt, die Raeume aber leer bleiben.

Damit ist die Ursache benannt: **Untertyp 0 kann bei Stufe 1 keinen
Teilnehmer mit eigener Knotenkennung anlegen.** Gesucht ist der Untertyp
(oder Nachrichtentyp), der einen Teilnehmer **mit** Knotenkennung meldet -
also einen, der den Leser 0x12775a6a fuer `rec+0x0D` aufruft *und* einen
Namen traegt. Nach der Feldliste kaeme dafuer nur Untertyp 6 in Frage -
der aber legt nachweislich einen Raum an.

### Untertyp 6 ist ein "Eintrag anlegen/aktualisieren" nach Payload-Byte
Drei Frames mit Untertyp 6 und verschiedenen Kombinationen zeigten:
* Payload-Byte **5** -> neuer Eintrag namens `NICK-k0-b5` in der Liste
* Payload-Byte **1** -> trifft den bestehenden Raum 1 ("Allgemein")
* die Kopf-Kennung (0 oder 256) aendert daran nichts

Der Schluessel ist also **allein das Payload-Byte**. Raeume und Mitglieder
liegen im selben Feld `sammlung+0x44` und werden in der Liste nur durch
unterschiedliche Symbole unterschieden.

Damit ist auch klar, warum Untertyp 0 nichts in einen Raum bringt: sein
Schluessel (`mitglied+0x0C..0x12`) wird bei Stufe 1 nicht von der Leitung
gespeist, waehrend Untertyp 6 den Schluessel aus dem Payload-Byte bekommt.
Ein Teilnehmer **mit** eigener Kennung ist ueber die bekannten Untertypen
bei Protokollstufe 1 nicht meldbar.

## Protokollstufe 2 ist mit diesem Client unerreichbar (08.09.2026)

Die Versionsnummer, die der Client mit 0xE6 meldet, kommt aus FORMCB und
wird bei **0x124A3D4F** gebildet:

```
xor cl, cl
mov eax, [ebp+8]
test eax, eax
je  weiter
mov cl, 1            ; cl = (argument != 0) ? 1 : 0
weiter:
push 0
push ecx             ; <- die Version
push <conn>
call ord_418         ; CCTN 0x12775c4d, der 0xE6-Sender
```

Die Version ist also **immer 0 oder 1** - nie 2. Damit ist belegt:

* Der Host kann den Client **nicht** zu Stufe 2 bewegen (weder ueber die
  Dienst-Antwort 0x21 noch sonstwie - die Zahl entsteht clientseitig).
* Bei Stufe 1 uebertraegt CCTN die Mitglieds-Kennung grundsaetzlich nicht.
* Ein Teilnehmer mit eigener Knotenkennung ist damit **strukturell nicht
  meldbar**, solange nur die bekannten Untertypen benutzt werden.

### Sprecher-Eintrag als Tor: bestaetigt, aber ohne Anzeige
Ein Untertyp-6-Frame mit Payload-Byte 7 legt den Eintrag "TESTNICK" an;
eine darauf folgende Zeile (Untertyp 0x0C, Payload-Byte 7) findet ihn:
```
>>> UC-TOR eax=0x311144c schluessel7=07 kopf7=01
>>> UC-WEITER text=Hallo aus dem Emulator!
```
Das Tor nimmt also **jeden** Eintrag mit passender Kennung an - der
Eintrag landet aber in der Raumliste (als Raum), nicht als Teilnehmer, und
die Textansicht zeigt weiterhin nichts.

**Hinweis zur Fehlersuche:** der Balken "Resume Scrolling" im Textbereich
erscheint nach einem *Klick in den Bereich* (Bildlauf anhalten), nicht bei
eintreffendem Text - er ist kein Anzeichen fuer eine empfangene Zeile.

## Die Anzeige-Bedingung gefunden: OnUpdate der Chat-Ansicht (08.09.2026)

Gesucht wurde die Funktion, die die Hinweis-Codes auswertet. Sie liess sich
finden, indem man Code nach Vergleichen **sowohl gegen 0x19 als auch gegen
3** absucht - genau ein Treffer: **FUN_124A7635**. Das ist die `OnUpdate`
der Chat-Ansicht, ein Switch ueber den Hinweis-Code:

```c
case 8:
case 10:                                   // 0x0A
  if (ansicht[0x634] == 1 || ansicht[0x634] == 3) {
      if (FUN_124b8950(ansicht[0x638]) == hinweis[+8]) {   // Raum muss passen
          FUN_124e7300(ansicht[0x62c], hinweis[+0x30]);    // <-- Zeile eintragen
      }
  }
  break;
case 9:
  if (ansicht[0x634] == 2)
      FUN_124e7300(ansicht[0x62c], hinweis[+0x30]);
  break;
case 0x0C: case 0x0F: case 0x12:  FUN_124bc6d0(...)          // Neuzeichnen
case 0x14:  ... Statuszeile des CChatFrame setzen ...
case 0x19:  FUN_124bc5b0(...)                                 // Umbenennen
case 0x1E: case 0x20: ...
```

**Behandelt werden 5, 6, 8, 9, 0x0A, 0x0C, 0x0F, 0x12, 0x14, 0x19, 0x1E,
0x20, 0x3EB - Code 3 kommt NICHT vor.** Der Untertyp 0x0C (der als
einziger einen Wire-Text traegt) erzeugt aber genau Code 3 und wird darum
von der Ansicht verworfen. Das erklaert endgueltig, warum die Zeile nie
erschien.

### Wer die anzeigenden Codes erzeugt
```
Code 8    <- vtbl+0x24 (0x124DC930) <- FUN_124C343B <- Handler von Untertyp 0x0B
Code 9    <- vtbl+0x28 (0x124DCA40)
Code 0x0A <- vtbl+0x14 (0x124DC3D0) <- u.a. Typ 0xDC (0x124C25D2) und 0xDE
```
Beide Benachrichtigungen haben die Signatur `(raum, text)`:
`param_2 -> hinweis+8` (der Raum), `param_3 -> hinweis+0x30` (der Text).

**Der Text kommt dabei nicht von der Leitung**, sondern wird im Client
erzeugt: bei Typ 0xDC ueber `FUN_124C17F0(raum)`, das aus dem Raumzustand
(`raum+0x1c`, `raum+0x28`) und zwei Ressourcen-Zeichenketten eine Zeile
formatiert - also Meldungen der Art "X hat den Raum betreten".

### Konsequenz fuer den Emulator
Die anzeigenden Ereignisse (0x0B, 0xDC, 0xDE) tragen **keinen freien
Text**. Ein frei waehlbarer Chat-Text ist im 0xF5-Untertyp 0x0C zwar
uebertragbar, wird aber von dieser Ansicht nicht dargestellt. Entweder
* gibt es einen weiteren Nachrichtentyp, der Code 8/9/0x0A **mit
  Wire-Text** ausloest (Kandidaten: die noch nicht zugeordneten Aufrufer
  0x124BE6A6 und 0x124CF110 fuer Code 8), oder
* die Chat-Zeile lief bei CompuServe ueber einen ganz anderen Weg.

Ausserdem beobachtet: ein korrekt gebautes Untertyp-0x0B-Frame
(`RB raum | RB wert`) **schliesst das Raumfenster** - der Untertyp wirkt
also auf die Mitgliedschaft im Raum.

## DER ZEILEN-TRAEGER: 0xF5-Untertyp 0x1F (08.09.2026, Ghidra + Live)

Die belegte Annahme "Untertyp 0x0C ist der einzige Traeger freien Textes"
war **falsch**. Der echte Weg ist **Untertyp 0x1F mit Sekundaerselektor 1**.

### Wire-Format (Protokollstufe 1), aus CCTN 0x12774121 gelesen
```
[strom 8][0xF5]
   RB anzahl        = 1
   RW kopf          = kanal | (0x1F << 11)
   RB raum          = Raumnummer      (0x12775a6a -> kennung+7)
   RB sel           = Selektor-Byte   (0x12769141):
                        Bit 0-1 -> Sekundaerselektor (record-Kopf Bit 5-6)
                                   1 = code 8 (Participate/CMChatView)
                                   2 = code 9 (Group/CGChatView)
                        Bit 3-6 -> Builder-Wahl (record+5): 0 = FUN_124c9d30
                        Bit 7   -> Kopf-Flag 0x100
   RS text          -> record+0x22    (der freie Anzeigetext, 0x127692a1)
```
Beleg fuer die Textablage: `mov [ecx+edx+0x23], eax` @0x12774205 - das ist
FORMCB `record+0x22` (Satz beginnt bei base+1).

### Verteilung in FORMCB
```
0x12493A7C:  (kopf & 0x60) >> 5  ->  Sprungtabelle 0x12493b7c
   0 -> 0x124c31c0 (code 7)
   1 -> 0x124c33c0 (code 8)   <-- Chat-Zeile
   2 -> 0x124c3530 (code 9)
   3 -> 0x124c3660
0x124c33c0 -> 0x124c343b:
   Raumsuche FUN_12496340; record+0x22 != 0 -> Freitext-Zweig 0x124c34df
   -> FUN_124c36a0 baut das Zeilenobjekt aus record+0x22
   -> vtbl+0x24 (FUN_124DC930) -> Ordinal_3770(0, 8, &hinweis)
   -> OnUpdate FUN_124A7635 case 8 -> FUN_124e7300 -> FUN_124e7940 (Renderer)
```

### Live belegt (Haltepunkte, echte Sitzung, Raum 1 betreten)
```
>>> F5-0x1F secondary=1
>>> C8-HANDLER record=0x3132921 textptr=0x3132524   (Text kam an)
>>> C8-RAUM eax=0x3112c24                            (Raum gefunden)
>>> C8-FREITEXT-ZWEIG erreicht                       (kein Roster-Fallback)
>>> ANZEIGE FUN_124e7300
>>> KLASSIFIKATION idx=1 fall=0                      (Anzeige-Fall)
>>> RENDER FUN_124e7940                              (Renderer betreten)
```
Die Kette laeuft also **vollstaendig bis in den Renderer**. Der Bereich
"Text received" bleibt dennoch leer und die Mitschrift bekommt keine
Zeile - auch ohne Debugger und nach echtem Repaint.

### Anzeige-Gate (endgueltig geklaert)
`view[0x634]` ist **die Fensterklasse**, einmalig gesetzt in FUN_124bc360
@0x124bc36d ueber FUN_124bce60 (CObject::IsKindOf):
* 1 = **CMChatView** (Participate)  <- unser Fall, erfuellt case 8/0x0A
* 2 = CGChatView (Group)            <- nur case 9
* 3 = CObserveView (Observe)
Der Raumabgleich `FUN_124b8950(view[0x638]) == hinweis[+8]` ist
host-steuerbar. **Das Gate ist offen** - es ist nicht der Blocker.

### Verbleibend
Der Renderer FUN_124e7940 ist ownerdrawn und schluesselt Zeilen ueber eine
Hash-Tabelle nach Absender (`this[0x3c]`/`this[0x3d]`). Da das Raumfenster
"0 People" meldet, fehlt vermutlich der Absender-Satz, den der Renderer
zum Eintragen braucht. Der Selektor-Sweep (12 Varianten von `sel`) und ein
vorgeschalteter Teilnehmer-Frame (Untertyp 0) aenderten daran nichts.

## Der Spitzname-Dialog "Define Nickname" (09.09.2026)

Beim Betreten eines Raums ("Participate") oeffnet WinCIM ein **eigenes
Fenster "Define Nickname"**:

> "Welcome to CompuServe Chat, where you can communicate with people all
> over the world. Type the nickname you want to use. You can use the one
> supplied or change it to one that identifies your personality or mood."
> [Eingabefeld, vorbelegt mit **CB**]  [ ] Always use this nickname
> [ OK ] [ Leave ] [ Help ]

**Wichtig fuer die Automatisierung:** Der bisherige Treiber drueckte in
der Dialog-Schleife `Return` **und** `Escape`. Escape entspricht hier
**"Leave"** und bricht den Beitritt ab - deshalb war ein Teil der Laeufe
ergebnislos. Richtig ist ausschliesslich `Return` (Standardknopf **OK**),
gezielt an das Fenster "Define Nickname" gesendet:

```python
wid = xdotool search --name 'Define Nickname'
xdotool windowactivate <wid>; xdotool key --window <wid> Return
```
Der Treiber (tools/cb_treiber.py) macht das jetzt so.

Die Hilfe zu diesem Dialog ("Define Nickname Window") sagt ausserdem:
*"The text box records the name by which other people will know you during
your Chat session. If you do not currently have a nickname, this will be
blank."* - der Spitzname ist also die Identitaet des eigenen Teilnehmers
in der Sitzung.

## Der Renderer FUN_124e7940 - Aufbau (09.09.2026)

Aufruf aus FUN_124e7300, Fall 0:
```
FUN_124e7940(view, param_1=str2, param_2=str1, param_3=idx, param_4=CString by value)
   str1 = FUN_124c9510(store, &out, idx)   -> Kopie des Slot-Objekts (dessen
                                              erstes Element der Zeilentext ist)
   str2 = FUN_124c9630(store, &out, idx)
   idx  = der Wert, den FUN_124c9d30 beim Einhaengen zurueckgab
```
Ablauf im Renderer:
```
zeilen = (*(vtbl+0x1c))(str1, dc, breite, schrift, 0, 0)   @0x124e7c3f
   breite = [ebp-0x5c] - [view+0xbc] - [ebp-0x64] - 5
   zeilen != 0 -> Zeilenbereich eintragen ([eintrag+4], +8, +0xc)
eintrag[0x20] = Laenge von str1        @0x124e7ca4
eintrag[0x10] = param_4                @0x124e7caf
ergebnis = FUN_124e8b10(view, eintrag, idx)   @0x124e7cb5
   ergebnis == 0 -> Eintrag wird per (vtbl+4) zerstoert  @0x124e7cc9
```
`FUN_124e8b10` ist ein Hash-Einfuegen ueber `idx` in die Tabelle
`view+0xf0`/`view+0xf4` mit Kette `view+0xac..0xb4`; es liefert **1**
(0x124e8cae) und nur bei fehlgeschlagener Speicheranforderung **0**
(0x124e8cca). Das Einfuegen ist also praktisch immer erfolgreich.

Damit bleibt als einzige Erklaerung fuer die leere Anzeige, dass
`zeilen == 0` herauskommt - also entweder der Text leer ist oder die
berechnete Breite <= 0. Die entsprechenden Haltepunkte stehen im Treiber
(`ZEILENZAHL` @0x124e7c42, `EINFUEGEN` @0x124e7cba).

## GELOEST: die Chat-Zeile braucht ZWEI Zeichenketten (09.09.2026)

Der lange gesuchte Fehler ist gefunden. Der 0x1F-Parser liest bei
Protokollstufe 1 **zwei** Zeichenketten, nicht eine:

```
CCTN 0x12774121 (Untertyp 0x1F, Stufe 1):
  0x12774132  0x12775a6a  -> RB raum        (kennung+7)
  0x1277413d  0x12769141  -> RB sel         (Bit0-1 Sekundaerselektor,
                                             Bit3-6 Builder, Bit7 Kopfflag)
  0x127741f6  0x127692a1  -> RS  ...  mov [ecx+edx+0x23], eax  = record+0x22
  0x1277433a  0x127692a1  -> RS  ...  mov [ecx+edx+0x27], eax  = record+0x26
```

Welche davon angezeigt wird, entscheidet der Zeilen-Bauer
**FUN_124c9d30** (aus FUN_124c36a0 aufgerufen):

```c
CString::operator=(slot + 4, param_2);   // param_2 = record+0x22
CString::operator=(slot,     param_3);   // param_3 = record+0x26
*(slot + 0x28) = 0;                      // -> Anzeige-Fall 0
```

Und **FUN_124c9510**, aus dem der Renderer seinen Anzeigetext holt,
kopiert aus **slot+0**:

```c
pCVar2 = *(CString **)(store[8] + idx * 4);   // Slot-Objekt
CString::CString(param_1, pCVar2);            // kopiert slot+0
```

Damit ist die Kette geschlossen: **`record+0x26` ist der angezeigte Text,
`record+0x22` die Spalte "From"**. Alle frueheren Versuche schickten nur
*eine* Zeichenkette; `record+0x26` blieb leer, `slot+0` war leer, die
Zeilenzahl aus `(vtbl+0x1c)` wurde 0 - und es erschien nichts, obwohl der
Renderer nachweislich lief.

### Das vollstaendige Frame
```
[strom 8][0xF5]
   RB 1                       Anzahl Eintraege
   RW kanal | (0x1F << 11)    Kopf
   RB raum                    Raumnummer (der betretene Raum)
   RB 1                       Sekundaerselektor 1 -> code 8 (Participate),
                              Builder 0, keine Zusatzfelder
   RS absender                -> record+0x22, Spalte "From"
   RS text                    -> record+0x26, Spalte "Text received"
```

Im Emulator umgesetzt als `Cb.ChatZeile(kanal, raum, absender, text)` in
HmiProtocol.cs; CIS3Session.cs spiegelt damit jede getippte Zeile zurueck.

### Live belegte Kette (Haltepunkte, echte Sitzung)
```
>>> F5-0x1F secondary=1
>>> C8-HANDLER record=... textptr=...      (record+0x22 gesetzt)
>>> C8-RAUM eax=0x3112c24                  (Raum gefunden, Tor offen)
>>> C8-FREITEXT-ZWEIG erreicht
>>> ANZEIGE FUN_124e7300
>>> KLASSIFIKATION idx=1 fall=0            (Anzeige-Fall)
>>> RENDER FUN_124e7940                    (Renderer betreten)
```

### Zwei Messfallen, die lange in die Irre fuehrten
1. **Eingefrorener Client.** Der Treiber unterbrach den Client am Ende mit
   Ctrl-C; danach starb gdb, ohne fortzusetzen - der Prozess blieb
   **angehalten**. Alle Sichtpruefungen nach einem Lauf fanden also an
   einem eingefrorenen Fenster statt. Richtig ist `delete` + `detach` +
   `quit`, dann laeuft der Client frei weiter.
2. **Escape im Spitzname-Dialog** entspricht "Leave" und bricht den
   Beitritt ab - nur `Return` (OK) ist richtig.

## ★ BESTAETIGT: die Chat-Zeile erscheint (09.09.2026)

Am lebenden Client nachgewiesen. Der Emulator speiste ein:

```
0xF5 | RB 1 | RW 256|(0x1F<<11) | RB 1 | RB 1 | RS "EmuNick" | RS "Hallo aus dem Emulator!"
0xF5 | RB 1 | RW 256|(0x1F<<11) | RB 1 | RB 1 | RS "RetroFan"| RS "Zweite Zeile zum Beweis"
```

Im Fenster "Chat - Allgemein" erschien daraufhin:

```
From        Text received
EmuNick     Hallo aus dem Emulator!
            Zweite Zeile zum Beweis
            Willkommen im CB Simulator!
            Umlaute: Gruesse aus Muenchen
```

Bild: doc/bilder/cb-chatzeile-funktioniert.png und cb-chatzeile-mehrere.png

**Damit ist die Rekonstruktion vollstaendig und empirisch belegt.** Die
erste Zeichenkette landet in der Spalte "From", die zweite in "Text
received" - genau wie aus FUN_124c9d30 (verteilt auf slot+4 und slot+0)
und FUN_124c9510 (liest slot+0) hergeleitet.

Beobachtung: der Client gruppiert nach Absender - der Name erscheint nur
beim ersten Eintrag einer Folge desselben Absenders.

### Was fuer den Nachweis noetig war
1. Nativer Chat-Desktop ueber den Nav-Patch `0x403caf: [ebp+0xc]=8`,
   ausgeloest durch Klick auf den **Chat-Globus des Hauptmenues**
   (Seitenwege wie das Page-Feld oder die CIS:CHAT-Menueseite fuehren
   nicht dorthin, sondern zur gewoehnlichen Textseite).
2. gdb danach mit `delete` + `detach` + `quit` abloesen - sonst bleibt der
   Client eingefroren.
3. Beitritt ueber Seitenleiste "Chat" -> Raum -> "Participate", und im
   Dialog **"Define Nickname" auf OK** (Escape waere "Leave").
4. Erst dann die Zeile einspeisen.

## ★ Der Kreis ist geschlossen: Tippen -> Host -> Anzeige (09.09.2026)

Der Mensch tippte im Client eine Zeile und drueckte Return. Mitschnitt:

```
HMI < Strom 8 Typ 0xF6 01 00 "Hallo KI, wie geht es dir?" 00
CB  < Raum 1: "Hallo KI, wie geht es dir?"
CB  > Zeile zurueckgespiegelt (0x1F/code 8): 1234: Hallo KI, wie geht es dir?
```

Im Raumfenster erschien die Zeile als letzter Eintrag - siehe
doc/bilder/cb-chat-rueckweg.png. Damit funktioniert der **vollstaendige
Rundlauf**:

```
Nutzer tippt -> Client sendet 0xF6
             -> Emulator liest die Zeile (CIS3Session, TypeSay)
             -> Emulator antwortet mit 0xF5/Untertyp 0x1F (Cb.ChatZeile)
             -> FORMCB verteilt als code 8 -> OnUpdate -> FUN_124e7300
             -> Zeile steht im Bereich "Text received"
```

### Beobachtungen
* Der Client **gruppiert nach Absender**: der Name in der Spalte "From"
  erscheint nur beim ersten Eintrag einer Folge desselben Absenders.
* Als Absender schickt der Emulator die Benutzerkennung (z.B. "1234").
  Den im Dialog "Define Nickname" gewaehlten Spitznamen kennt der Host
  nicht - der Client uebertraegt ihn in der aufgezeichneten Kommunikation
  nirgends. Wer einen anderen Anzeigenamen will, setzt ihn serverseitig.
* Die frueher doppelte Protokollzeile "(0x14)" war nur ein
  Log-Ueberbleibsel; es wurde stets nur EIN Frame gesendet. Bereinigt.

## Korrektur: die Kopf-Bits sind die SPRECHER-Kennung (09.09.2026)

Beim Ausprobieren fiel auf: **antwortet ein anderer Absender, erscheint
sein Name nicht** - die Spalte "From" bleibt leer. Ursache:

`FUN_124c36a0` baut die Identitaet des Sprechers **nicht** aus dem
Namenstext, sondern aus `satz+0x14..0x1b`:
```c
local_30 = &PTR_LAB_1252053c;
local_2c = (undefined2)param_2[5];               // satz+0x14
local_2a = *(undefined2 *)((int)param_2 + 0x16);
local_28 = (undefined2)param_2[6];               // satz+0x18
local_26 = *(undefined2 *)((int)param_2 + 0x1a);
local_1c = FUN_124c9d30(param_1, (int)&local_30, &local_18, pCVar5, uVar4);
```
`satz+0x14` schreibt der Kopf-Leser `0x127758fa` aus den **unteren 11 Bit
des Kopfwortes**. `FUN_124c9d30` sucht mit dieser Identitaet ueber
`FUN_124cab50` einen vorhandenen Eintrag und gibt dessen Index zurueck -
und genau nach diesem Index gruppiert der Renderer `FUN_124e7940` (Hash
ueber `param_3`). Gleiche Kennung also = gleicher Sprecher, und der Name
wird nur beim ersten Eintrag einer Folge gezeichnet.

**Richtige Bedeutung der Felder:**
```
RW kopf   Bit 0..10  = SPRECHER-Kennung   (Identitaet, Gruppierung, "From")
          Bit 11..15 = Untertyp 0x1F
RB raum              = RAUMNUMMER         (Tor + Raumabgleich, via satz+0x0C)
RB sel               = Sekundaerselektor 1 -> code 8
RS absender          = Anzeigename        -> record+0x22
RS text              = die Zeile          -> record+0x26
```
Meine frueheren Testzeilen hatten alle denselben Kopfwert (256) - deshalb
galten sie dem Client als **ein** Sprecher, und nur die erste Zeile zeigte
einen Namen.

Im Emulator ergaenzt: `Cb.SprecherKennung(name)` bildet aus dem Namen eine
stabile 11-Bit-Kennung (0 wird vermieden); `Cb.ChatZeile` heisst der erste
Parameter jetzt `sprecher` statt `kanal`.
