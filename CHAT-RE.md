# Chat / CB-Simulator: RE des Subsystems (Stand 06.09.2026)

Ziel: den "Seitentyp fuer Chat" finden und implementieren. Ergebnis der
statischen Analyse: **Chat ist kein HMI-Seitentyp**, sondern ein eigenes
Formular-/View-Subsystem (`FORMCB.DLL`), das ueber den CCTN-Transport
laeuft. Diese Datei haelt die vollstaendige Spur; die Zusammenfassung
steht in `HMI-PROTOKOLL.md` Abschnitt 8 + 9.

## Ausgangsbeobachtung

Im Emulator ist ein Chat-Raum ein Menue-Eintrag, dessen Unterseite als
Artikel geliefert wird:

```
HMI < Strom 1 Typ 0x25  CIS:CHAT 02        (Eintrag 2 waehlen)
HMI > CIS:CHAT/1 (Artikelkopf, 172 Zeichen)
HMI < Strom 1 Typ 0x29 ... CIS:CHAT/1 ...  (Text anfordern)
HMI > Textstueck 172/172,  Typ 0x2A Ende
```

Der Client rendert Text. Kein Chat-Fenster, kein neuer Lookup, keine
async-Nachricht. Die Chat-View wird nie instanziiert.

## Die Form-DLL-Architektur (CS3COR)

CS3COR laedt beim Start eine feste Liste dynamischer Form-DLLs. Belege
(Strings @ `CS3COR 0x12093F00..0x12093F70`):

```
0x12093F08  "FORMCB,GENERL,NEWS,TERMIN,DLGPP,WINCIMR"
0x12093F30  "DynLibs"        0x12093F3C ".DLL"
0x12093F44  "Register"       0x12093F54 "%s_IFs"   0x12093F5C "%s_IFs%d"
```

Ablauf je DLL: `LoadLibrary`, `GetProcAddress("Register")`, dann das
Symbol `<NAME>_IFs`, das eine **kommagetrennte Liste von View-/Interface-
Namen** liefert. FORMCBs Liste (String in FORMCB.DLL):

```
IChWelcTVC,IChChatTVC,IChLearnTVC
```

`FORMCB.DLL` (846 KB) importiert `cctN240C.dll` (Transport), `CS3COR.DLL`
und `GTBN240C.dll`. Exporte: `Register`, `ord 1` (@0x124C09A0),
`RegisterWindowMessageA`.

## Chat-Klassen in FORMCB (Strings)

```
CChatDesktopFrame  CChChatTVC  CDSKChatViews  CChatFrame
CRoomsFrame  CRoomsView  CRoomsLearnView
CWhosHere  CWhosHereFrame  CWhosHereView
CChatView  CMChatView  CGChatView        (Einzel/Multi/Gruppe)
CChatEnterText
CWhoIsHereView  CWhoIsHereMRoomView  CWhoIsHereObserveView  CWhoIsHereGroupView
Praeferenzen: Nickname, ShowNicknameDlg, RecordChats,
              KeepPrivateChatsTogether, IgnoreInvitationForPrivateChats,
              IgnoreInvitationForGroup,  "Chat Preferences"
```

## Die View-Registry (Name -> Factory)

Registry-Objekt: `theApp[+0x15C]` (Map bei `+8`).

- **Eintragen:** `fn1200EC10(registry, name)` ruft `MFC42!Ord_4188`
  (Map-Insert). Aufgerufen von den Init-Thunks
  `CS3COR 0x12061020, 0x12061050, 0x12061080, ... 0x120612F0`
  (je Thunk ein View-Name, gepusht als `Mem[table_slot]`).
- **Nachschlagen:** `fn1200F6E0(registry, name, ...)` liefert die Factory
  und cacht sie in Globals `0x12094808 .. 0x12094874` - je View ein
  Lazy-Getter (viele Aufrufstellen in `CS3COR_text_0001/0002.c`).

Namens-Zeigertabelle: Basis `CS3COR 0x12093F74`, Index 0 -> `"CIMUnknown"`
(@0x12094130). Chat-Slots und Zielstrings:

```
slot 0x1209404C -> 0x12094478  IChChatTVC
slot 0x12094050 -> 0x12094484  IChChatRoomsTV
slot 0x12094054 -> 0x12094494  IChChatWhoTV
slot 0x12094058 -> 0x120944A4  IChChatInvitationsTV
slot 0x1209405C -> 0x120944BC  IChChatFriendsTV
```

Analog registriert `GENERL` die Forum-Conference-Views (`IFoConfTVC`,
`IFoConfRoomsTV`, `IFoConfWhoTV`, ...), `NEWS` die `INw...`-Views.

## Der asynchrone Empfaenger (`CCTN 0x12765886`, Ord 154)

Verteilt host-initiierte Nachrichten nach Typbyte `[conn+0x23]`
(Sprungtabelle Index `typ-2`, gueltig fuer Typen 2..0x1F). Volle Tabelle
siehe `HMI-PROTOKOLL.md` Abschnitt 8. Relevante Handler:

```
typ 0x08 -> 0x12766C13   bidirektionale Aushandlung (dekodiert)
typ 0x14 -> 0x12769AF3 -> {3,4,5} -> 0x12765C76 / 0x12765EA1
            (strukturierte Datennachricht - Chat-Kandidat)
typ 0x04 -> liest Byte, Notify 0x0503 (Chat-Kandidat)
```

Viele Typen werden als `SendMessageA(appHwnd, WM_USER, 0x050x, lParam)`
an die Anwendung durchgereicht (Notify-Codes 0x0501..0x0504). Die
Chat-View (CChatView) waere Empfaenger dieser Notifies, sobald sie offen
ist.

## Warum das die gleiche Klasse Problem ist wie Postversand

Wie beim Postversand ist die reiche Funktion an ein **Subsystem**
gebunden, das der generische HMI-Verkehr nicht anstoesst:

- Postversand: ID->Handler-Registry bleibt leer, weil das
  Internet-/Protokoll-Handler-Subsystem nie initialisiert
  (`IE300W95.DLL` nie geladen). Siehe `MAILSEND-RE.md`.
- Chat: die `IChChatTVC`-View wird nie instanziiert, weil keine
  Host-Antwort das GTV-Form-Framework triggert.

**Unterschied zugunsten von Chat:** `FORMCB` steht in der
DynLibs-**Startladeliste**, nicht im on-demand-Zweig. FORMCB ist also
wahrscheinlich geladen (zu bestaetigen), waehrend das Mail-Internet-
Subsystem schlaeft.

## Offene Punkte (scharf umrissen)

1. **GTV-Form-Wire-Format.** Welche 0x27-Seiten- bzw. GTBN-Struktur
   bringt das Framework dazu, `fn1200F6E0(registry, "IChChatTVC")`
   aufzurufen und `CChatFrame` zu oeffnen. Der 0x27-Parser
   `CCTN 0x1276ABC9` liest: Flags-Byte `[+0]` (Bits 0x01/0x02/0x04/0x08),
   Varint, Dword, Pane-Zahl `[+21]`, bei Multi-Pane ein Wort `[+26]`
   (Bits 0x01/0x04/0x08/0x100), einen Namen `[+37]` und das
   Item-Array (32-Byte-Eintraege, Flags 0x07/0x08/0x10/0x20/0x40). Welche
   Kombination "Form" statt "Menue" bedeutet, ist noch nicht isoliert.
2. **Chat-Nachrichtentyp.** async-Typ 0x14 vs 0x04 verifizieren; Feld-
   format der Chat-Zeile (Absender/Handle/Text) und das Sende-Format aus
   `CChatEnterText`.
3. **Feasibility-Check.** Haltepunkt auf FORMCB `ord 1` / `Register` und
   auf `fn1200F6E0` mit Name `IChChatTVC`, um zu sehen, ob und wann die
   Chat-Factory ueberhaupt gezogen wird.

## Bewertung

Der "Seitentyp fuer Chat" ist damit **identifiziert**: es gibt keinen -
Chat laeuft ueber das FORMCB-GTV-Form-Subsystem, nicht ueber die
HMI-Seitentypen 2-9. Eine Implementierung erfordert (a) Rekonstruktion
des GTV-Form-Formats, um die Chat-View zu oeffnen, und (b) das live
CB-Protokoll ueber die async-CCTN-Nachrichten. Beides ist ein
substanzielles Stueck Arbeit vergleichbar mit einem eigenen
CB-Simulator-Server; ohne echten Host-Mitschnitt schwer zu validieren.

## Feasibility-Check am laufenden Client (06.09.2026)

Client (3.0.1) unter wine-9.0 auf Xephyr :99 gestartet, gegen den
Emulator (127.0.0.1:4144). Modul-Ladung live in `/proc/<pid>/maps`
verfolgt.

**Ergebnis - FORMCB wird nie geladen:**

| Zeitpunkt | FORMCB/GENERL/NEWS/TERMIN/DLGPP | geladen sind |
|---|---|---|
| direkt nach Start (Connect-Screen) | nicht | CCTN, CS3COR, GTBN240C, WINCIMR |
| nach Login + Auto-Navigation CIS:CHAT | nicht | (unveraendert) |
| nach Doppelklick "Raum: Allgemein" | nicht | (unveraendert) |

Die DynLibs-Liste (`FORMCB,GENERL,NEWS,TERMIN,DLGPP,WINCIMR`) wird also
**nicht eager beim Start** geladen. Der Lader ist ein statischer
Initialisierer (`CS3COR 0x12060590`): er baut zwei CStrings - Modulliste
`@0x12093F08` und Sektionsname `"DynLibs" @0x12093F30` - und legt sie in
einem Manager-Global `0x12098478` ab (`call 0x1200B860`). Geladen wird
**on-demand**, wenn eine Form aus einem dieser Module angefordert wird.

**Live-Wire beim Chat-Eintritt (unveraendert Menue/Artikel):**

```
HMI < 0x24 "CIS:CHAT"          -> Seite CIS:CHAT (5 Eintraege, Menue)
HMI < 0x34 "CIS:CHAT" 0F 06    -> 0 Eintraege     (Item-Sondierung wie Mail)
HMI < 0x25 "CIS:CHAT" 02       -> Eintrag 2 -> CIS:CHAT/1
HMI > Artikelkopf CIS:CHAT/1 (172 Zeichen)
HMI < 0x29 ...                 -> Text, 0x2A Ende
```

Der Client rendert die Raumliste als Baum und den Raum als Artikel. Kein
`FORMCB`, kein Chat-Fenster, kein neuer Lookup.

### Bewertung der Machbarkeit

- **Ladbarkeit (A):** Alle Abhaengigkeiten von FORMCB sind erfuellbar
  (cctN240C, CS3COR, GTBN240C bereits geladen; MFC42/MSVCRT/COMCTL32/
  SH31W32 vom Client genutzt). GTBN240C - das generische Form-Framework -
  ist geladen. FORMCB ist also **sehr wahrscheinlich ladbar**; anders als
  beim Postversand (dort fehlt das nie geladene IE300W95/Internet-
  Subsystem). Nicht per Breakpoint bestaetigt, aber gut begruendet.
- **Trigger (B) - der eigentliche Blocker:** Es fehlt die Host-Antwort,
  die das Framework dazu bringt, eine FORMCB-Form (IChChatTVC) anzufordern
  und damit den DynLibs-Manager `0x12098478` das Modul laden zu lassen.
  Der Emulator liefert nur Menue (pageType 2) + Artikel; beides triggert
  keine Form.

### Naechster konkreter Schritt (experimentell, Loop steht bereit)

Live-Setup laeuft (Client + Emulator + Xephyr :99 + Maps-Beobachtung).
Damit ist ein enger Trial-Loop moeglich: **Emulator-Antwort fuer CIS:CHAT
variieren -> Seite im Client neu laden -> `/proc/maps` auf FORMCB
pruefen.** Kandidaten fuer die Form-Kennung: der pageType-Weg
(CCTN 0x1276ABC9 -> CS3COR-Switch 0x12017C89) muss != 2 werden, bzw. ein
Item/GID muss auf eine GTBN-Form zeigen. Dazu zuerst per gdb den aktuellen
pageType der CIS:CHAT-Antwort ablesen (bp CS3COR 0x12017C89) und dann
gezielt auf einen Form-Typ hindrehen.

## Dynamische Messung: pageType-Switch + View-Instanziierung (06.09.2026)

Client unter gdb (wine-9.0, PTY-Treiber `scratchpad/gdbdrive.py`), CS3COR
laedt an Preferred Base **0x12000000** -> Reko-Adressen = Runtime.

### Welche Views instanziiert werden (bp `fn1200F6E0`/`fn1200EC10`)

Bei kompletter Chat-Navigation (Login + CIS:CHAT + Raum) ruft der Client
die Named-View-Registry **nur** fuer:

```
F6E0 IDapProtocol      (Distributed-Auth beim Login)
F6E0 IBrDesktop        (Browser-Desktop; Backtrace:
                        fn1200F6E0 <- 0x12008FFC <- 0x1200FF3E <- MFC42-Pump)
```

**IChChatTVC wird nie angefragt.** Der Seiten-Content (mein Menue) wird
als generischer Baum gerendert, **ohne** Registry-Lookup. Nur *benannte
Forms* (Chat/Conference) laufen ueber die Registry - und mein Menue nennt
keine.

### Der pageType-Switch (CS3COR `fn120177B0`)

```
pageType = CCTN ord245 (0x1276AB69)   ; abgeleitet vom Antwort-Nachrichtentyp
movsx eax,ax; sub eax,2; cmp eax,7; ja default
jmp [eax*4 + 0x12017FA8]               ; 8 Faelle, pageType 2..9
```

Sprungtabelle 0x12017FA8:

| pageType | Handler | Wirkung |
|---|---|---|
| 2 | 0x12017CDE | **Menue** -> `fn1201B2B0` (mein CIS:CHAT landet hier) |
| 3 | 0x12017CFB | [ctrl+0x24] |
| 4 | 0x12017D42 | [ctrl+0x24] + [+0x10] (normale Seite) |
| 5 | 0x12017D9E | [ctrl+0x24] + [+0x10] |
| 6 | 0x12017DFD | [ctrl+0x24] + **[ctrl+0x4C]** -> `fn120177B0` **rekursiv** (Redirect/Container) |
| 7 | 0x12017E9B | [ctrl+0x24] + [+0x10] |
| 8 | 0x12017C90 | default |
| 9 | 0x12017F16 | [ctrl+0x24] + **[ctrl+0x58]** (Sonderfall) |

Der pageType kommt aus dem **Antwort-Nachrichtentyp** (vgl.
`HMI-PROTOKOLL.md` §4-Tabelle): 0x27->4, 0x28->5, **0x2D->6**,
**0x2E->7**, 0x39->9, 0x09->2, 0x01->3, 0x0B->8. Mein Emulator sendet nur
0x27 (Menue/Seite) und 0x28 (Artikel).

### Lead: die ungenutzten Nachrichtentypen 0x2D / 0x2E

pageType 6 (Typ 0x2D) ist ein **Redirect/Container** (laedt rekursiv eine
Sub-Seite ueber `[ctrl+0x4C]`), pageType 7/9 (0x2E/0x39) sind eigene
Zweige. Keiner ist *offensichtlich* "Form", aber es sind die einzigen
Seiten-Typen, die der Emulator noch nie erzeugt hat. Der Form-/Chat-View
wird tiefer im Content-Controller (`[ctrl+0x24]`) anhand des Seiten-
Inhalts gewaehlt - ein Beispiel-Chat-Seite fehlt, um das direkt zu
beobachten.

### Konkreter naechster Test (Trial-Loop)

Emulator-Antwort auf die Chat-(Sub-)Seite testweise als **0x2D / 0x2E /
0x39** statt 0x27/0x28 senden (Format aus CCTN-Parsern 0x1276AE66 /
0x1276AF07 / 0x1276AFB0 rekonstruieren) und live pruefen, ob FORMCB laedt
bzw. `fn1200F6E0("IChChatTVC")` feuert. Messaufbau steht
(`gdbdrive.py`, Maps-Beobachtung).

## Definitives Ergebnis: kein Seiten-*Typ* triggert Chat (06.09.2026)

Nach vollstaendiger Decodierung der ungenutzten Typen und des
Menue-Builders steht fest:

- **0x2D-Parser (pageType 6):** liest 5 kleine Zahlenfelder
  (Varint/Byte -> [obj+0x2e..0x3b]), Redirect/Container. Keine Form.
- **0x2E-Parser (pageType 7):** liest Zahlenfelder -> [obj+0x3f..0x51].
  Layout/Frame-Parameter. Keine Form.
- **0x39 (pageType 9):** Textliste. Keine Form.
- **Menue-Builder `fn1201B2B0` (pageType 2, wo mein CIS:CHAT landet):**
  verzweigt auf ein Sub-Typ-Byte `[page+4]` (0..11) und dann auf `esi`
  (0..9). ALLE Zweige rufen generische Controller-Vtable-Methoden
  (`[ctrl+0x24]`, `[+0x10]`, `[+0]`) - keiner nennt eine Form.

**Schlussfolgerung:** Es gibt keinen HMI-Nachrichten-/Seitentyp, der eine
Chat-Form oeffnet. Die Form-Auswahl (IChChatTVC) passiert **noch tiefer
im Content-Controller** (CS3.EXE-View-Klassen, Vtable-Methode `[+0x24]`),
gesteuert durch **Seiteninhalt** (GID/Template/Item-Attribute), den der
echte CompuServe-Host in eine Chat-Seite legte.

### Warum das ohne echten Mitschnitt nicht bounded loesbar ist

- Der Trigger ist kein Byte, das man setzt, sondern eine ganze
  Seiten-Content-Struktur (GTV-Form), die eine der `ICh*`-Views benennt.
- Diese Struktur ist in FORMCBs `Register` + den CS3.EXE-View-Controllern
  kodiert (nicht dekompiliert) und lag im **Host-Content** von CompuServe.
- CompuServe ist tot -> **kein Referenz-Mitschnitt** einer echten
  Chat-Seite zur Validierung verfuegbar.

Machbar bleibt es (FORMCB ist ladbar), aber es ist eine mehrtaegige
Rekonstruktion (Decompile FORMCB.Register + CS3.EXE-View-Controller +
GTV-Form-Wire-Format), im Ergebnis aequivalent zu einem eigenen
CB-Simulator-Server - ohne Validierungsquelle.

### Pragmatische Alternative (im Rahmen des Renderbaren)

Statt der nativen CB-View einen "Chat-artigen" Modus mit dem bauen, was
der Client generisch rendert: z.B. eine Raum-Seite, die der Client
periodisch neu holt (0x24-Reload) und der Emulator mit wachsendem
Transkript beantwortet - ein Live-Feed. Zwei-Wege-Eingabe braucht eine
Eingabe-faehige Standard-HMI-Seite (Prompt/Compose), noch zu pruefen.

## Native Rekonstruktion - Roadmap + Fundament (06.09.2026)

Nutzer-Entscheid: volle RE bis IChChatTVC/CChatFrame aufgeht. Aufbau:

### Werkzeug-Fundament
- **reko-Dekompilate** vorhanden: CS3COR (0x12000000), CCTN240C
  (0x12740000), CS3.EXE (0x400000) - unter `scratchpad/reko*/`.
- **FORMCB** (Base 0x12490000) wird per **Ghidra-headless** dekompiliert
  (frisches Projekt `scratchpad/ghproj`, Skript `FormcbDump.java`,
  Log `scratchpad/ghidra_formcb.log`). Register + Descriptor-ctor.
- **Live-Loop** steht: `scratchpad/gdbdrive.py` (gdb-PTY), Maps-Beobachtung,
  Emulator laeuft auf 4144.

### Verifizierte Struktur (Ausgangslage)
- Content-View laeuft **nicht** ueber die Named-Registry `fn1200F6E0`
  (nur IDapProtocol/IBrDesktop tun das). IBrDesktop (CS3COR-View,
  String @0x120945e8, Slot 0x120940a4) ist der Desktop-Host; sein
  Seiten-Handler entscheidet generischer Baum vs. benannte Form.
- **FORMCB.Register (0x124C09A0)**: einziger Export. Baut Modul-Descriptor
  (Global 0x125490D8, 0x90 Byte, ctor 0x124C0AD0 mit Member-Maps
  +4/+0x38/+0x6C, vtable 0x1252171C), registriert Views via 0x124C0160.
- FORMCB nutzt **102 cctN240C-Funktionen** (Chat-Transport, IAT ab
  0x1254C5CC) - Basis fuers Chat-Sende/Empfangs-Protokoll.

### Roadmap (Reihenfolge)
1. **[A] Form oeffnen** (hoechste Prio):
   a. FORMCB.Register/Descriptor dekompilieren -> wie werden IChWelcTVC/
      IChChatTVC/IChLearnTVC registriert, mit welcher Seiten-Kennung.
   b. IBrDesktop-Seiten-Handler (CS3COR) -> welches Seitenfeld/GID laesst
      ihn `fn1200F6E0("IChChatTVC")` rufen bzw. FORMCB laden.
   c. GTV-Form-Wire-Format rekonstruieren, Emulator sendet es, Live-Test:
      laedt FORMCB / geht CChatFrame auf (Maps + Fensterliste).
2. **[B] Chat-Protokoll**: FORMCBs 102 CCTN-Aufrufe auf StartMessage/
   Feld-Writer/async-Reader abbilden -> Format der Chat-Zeile (senden aus
   CChatEnterText, empfangen ueber async-Typ) -> Emulator-Echo.

### Naechster Schritt
Ghidra-FORMCB-Dekompilat aus `scratchpad/ghidra_formcb.log` lesen
(Register/ctor/0x124C0160), dann Schritt [A.a].

## Drei Trigger-Hypothesen definitiv ausgeschlossen (06.09.2026)

Systematisch geprueft, welche Stellschraube den Client eine Chat-Form
oeffnen laesst - alle negativ:

1. **Nachrichten-/Seitentyp** (0x2D/0x2E/0x39 = pageType 6/7/9): decodiert
   als Redirect/Layout/Textliste. Keine Form.
2. **Named-View-Registry** (`fn1200F6E0`/`fn1200EC10`): ALLE Aufrufer
   nutzen **hartkodierte** Namen. CS3.EXE ruft get-or-create genau 1x
   (`0x46B27E`, Name `IPrefInfoPlex`), lookup 7x (feste, aus CS3COR
   importierte Namen). GTBN240C importiert CS3COR gar nicht. Es gibt
   **keinen** Aufrufer mit seiten-abgeleitetem Namen -> Content-/Chat-Views
   laufen nicht ueber diese Registry.
3. **Item-art-Byte** (`HmiItem.Kind`): untere 3 Bits = Symbol/Icon, Bit
   0x40 = Ziel folgt. Nur Darstellung, kein Form-Trigger.

### Praezisierung: Chat sind FRAMES, kein eingebetteter View

Die Klassen sind `CChatDesktopFrame`, `CChatFrame`, `CRoomsFrame`,
`CWhosHereFrame` - **eigene Fenster** (MFC-Frames), nicht Content-Views im
IBrDesktop. Chat wird also durch **Oeffnen eines Frames** ausgeloest, nicht
durch Seiten-Rendering. Der Ausloeser ist damit sehr wahrscheinlich das
**native CB-Protokoll** selbst: Der Client tritt einem Raum bei (eigene
Nachricht), der Host oeffnet eine Chat-Sitzung (async-Nachricht 0x02-0x1C
-> WM_USER 0x0501-0x0504), und FORMCB oeffnet daraufhin den Frame.

### Konsequenz fuer die Rekonstruktion

Der Weg fuehrt zwingend ueber **FORMCBs eigene Nachrichten-Verarbeitung**:
- Wie FORMCB die async-WM_USER-Notifies (0x0501-0x0504) verarbeitet.
- Welche Client->Host-Nachricht "Raum betreten" ist (FORMCBs CCTN-Sends).
- Welche Host->Client-Nachricht CChatDesktopFrame oeffnet.
Das ist die native CB-Protokoll-Rekonstruktion aus FORMCB (846 KB) -
Dekompilat wird gebaut.
