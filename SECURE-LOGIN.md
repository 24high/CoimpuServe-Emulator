# CompuServe Secure Login Protocol (SLP)

Rekonstruiert aus `CCTN240C.DLL` (WinCIM 3.0.2, 01.10.1996, PE32, Imagebase
`0x12740000`) und den Original-Skripten `Scripts/CSERVE.SCR` und
`Scripts/SECLOG.SCR`.

Alle Formeln wurden verifiziert, indem die DLL geladen und ihre internen
Routinen mit Testwerten aufgerufen wurden. `CisSecureLogin.SelfTest()` prueft
die C#-Implementierung gegen genau diese Vektoren.

## Warum es vorher nicht ging

`C:\CServe\CS3\failure.log` (hier: `/home/dh/CServe/CS3/failure.log`) zeigt den fehlgeschlagenen Versuch: Der Emulator schickte

```
RA:\r\n8DMhcnkR8iA=.\r\n
```

also acht Zufallsbytes in normalem Base64. Der Client antwortete mit seinem
RB-Block und danach mit einem einzelnen `0x03` (ETX). Laut `SECLOG.SCR` bedeutet
das genau eines:

```
encode HostChallenge, %MicroChallenge, %Password, %UserResponse;
if %UserResponse <> "" goto Send_Micro_Response;
send "^C";                              <-- hier war der Client
define %SecFailTemp = "Incorrect User ID or password";
```

Der `encode`-Befehl schlug fehl, weil der Base64-Decoder der DLL
(`0x1275627e`) hinter den Nutzdaten ein **Pruefsummenbyte** erwartet und mit
Fehlercode 3 abbricht, wenn es fehlt oder nicht passt. Die alte HostChallenge
hatte keins.

## Bausteine

### Pruefsumme (`0x12755e2f`)

16-Bit-Einerkomplementsumme (Internet-Checksum) ueber die Nutzdaten, auf 16 und
dann auf 8 Bit gefaltet, zum Schluss invertiert:

```
sum = 0
solange n > 1:  sum += data[i] | (data[i+1] << 8);  i += 2;  n -= 2
falls n > 0:    sum += data[i]
solange sum & 0xFFFF0000:  sum = (sum >> 16) + (sum & 0xFFFF)
solange sum & 0xFFFFFF00:  sum = (sum & 0xFF) + (sum >> 8)
ergebnis = (byte)~sum
```

### Base64-Variante (Encoder `0x12755f05`, Decoder `0x1275627e`)

* Standardalphabet `A-Za-z0-9+/`, Auffuellen mit `=`.
* Kodiert wird **`data || checksum(data)`**, also ein Byte mehr als uebergeben.
* Zeilenumbruch nach je **76** Zeichen, Trennzeichen ist ein **einzelnes CR**
  (0x0D, kein LF), kein CR am Ende.
* Der Decoder ueberliest Leerraum und `.`; `=` und `.` beenden die Nutzdaten.
* Der Decoder verlangt: Anzahl der Base64-Zeichen (inklusive `=`) ist groesser
  als 0, hoechstens 1000 und durch 4 teilbar. Sonst Fehlercode 2.
* Das letzte dekodierte Byte ist die Pruefsumme und wird geprueft.
  Sonst Fehlercode 3.

### Passwortschluessel

```
K = MD5( UTF-16BE( kleingeschriebenes Passwort ) )
```

WinCIM legt jedes Zeichen als `0x00, tolower(c)` ab. Deshalb ist die
Gross-/Kleinschreibung des Passworts egal.

Das Skript uebergibt `%Password` uebrigens eingerahmt in je zwei `0xFF`-Bytes
(gesetzt in `0x1274c0f5` per `sprintf("%s%s%s", "\xFF\xFF", pw, "\xFF\xFF")`);
`encode`/`approve` schneiden vorne und hinten je zwei Zeichen wieder ab.

### Antworten

Mit `Z` = 48 Nullbytes, `H` = dekodierte HostChallenge, `M` = dekodierte
MicroChallenge:

| Wert | Formel | Wo berechnet |
|---|---|---|
| UserResponse | `Base64( MD5( K ‖ Z ‖ H ‖ M ‖ K ) )` | `encode`, `0x1274ca95` |
| HostResponse | `Base64( MD5( K ‖ Z ‖ M ‖ H ‖ K ) )` | `approve`, `0x1274cf6a` |
| SessionKey   | `MD5( K ‖ Z ‖ H ‖ K ‖ M )` | `approve`, abgelegt in `conn+0xACD` |

Man beachte die vertauschte Reihenfolge von `H` und `M` zwischen User- und
HostResponse.

## Ablauf auf der Leitung

```
Host   -> "\r\nCONNECT 9600\r\n\r\nHost Name: "
Client -> "CISAGREE\r"
Host   -> "\r\nUser ID: "
Client -> "+1234/INT:60 /secure:1\r"        (ohne "+" und ohne /secure:1,
                                             wenn DisableSecureLogin=ON)
Host   -> "RA:\r\n" <HostChallenge>  ".\r\n"
Client -> "RB:\r\n" <MicroChallenge> ".\r\n"
Client -> "UR:\r\n" <UserResponse>   ".\r\n"
Host   -> "HR:\r\n" <HostResponse>   ".\r\n"      bei Erfolg
Host   -> "No."                                   bei Ablehnung
Host   -> ... Text, der "CompuServe" enthaelt ... (beendet CSERVE.SCR
                                                   mit %Success)
```

Die MicroChallenge des Clients ist `0x40..0x200` Bytes lang
(`0x12755b10`: `srand(time(NULL))`, dann `rand() % 0x201`, wiederholt bis
der Wert mindestens `0x40` ist). Der Emulator waehlt fuer seine HostChallenge
denselben Bereich.

## Nicht-sichere Anmeldung

`0x12751092` setzt `%MicroChallenge` auf einen leeren String, wenn der
Connector-Typ `WINSOCK` ist **und** das Flag `DisableSecureLogin` gesetzt ist.
`CSERVE.SCR` schaltet dann auf Klartextanmeldung um:

```ini
[Primary Network (CIS Connection)]
DisableSecureLogin=ON
```

Der Emulator beherrscht beide Wege.

## Passwoerter in CIS.INI

Nur der Vollstaendigkeit halber: die Passwoerter in `CIS.INI` sind 24 Byte
lang und mit dem 17 Zeichen langen Schluessel `F}G!m{6~c[u>:o]w+`
verschleiert - jedes Schluesselbyte wird vor dem XOR mit `0x80` verodert.
Das ist eine reine Ablage-Verschleierung und hat mit dem Login-Protokoll
nichts zu tun.

## Referenzvektoren

```
Passwort        Test123
K               70ab737140a38266c9d3bfc2aae504ae
HostChallenge   96 Byte, host[i] = i*3+1
MicroChallenge  130 Byte, micro[i] = 255-i*5
UserResponse    Np0kkHKUf23uvI403FLnxDk=
HostResponse    oGVMq5T24l/3+UTs2i1QiS8=
SessionKey      558f952f71fc3db2abf12abcbe2f0300
```

## Relevante Adressen in CCTN240C.DLL

| Adresse | Funktion |
|---|---|
| `0x1274ca95` | Skriptbefehl `encode` |
| `0x1274cf6a` | Skriptbefehl `approve` (zweites Argument: Puffer fuer den SessionKey) |
| `0x1274c0f5` | Setzt `%Password` (rahmt den Wert in `0xFF 0xFF` ein) |
| `0x12750bba` | Legt die Skriptvariablen an |
| `0x12751092` | Erzeugt `%MicroChallenge`, beruecksichtigt `DisableSecureLogin` |
| `0x12755b10` | Zufallspuffer `0x40..0x200` Byte |
| `0x12755bf8` | Puffer aus Bytes erzeugen |
| `0x12755c9e` | Puffer verketten |
| `0x12755d89` | Puffer anlegen (nullinitialisiert) |
| `0x12755e2f` | Pruefsumme |
| `0x12755f05` | Base64 kodieren (zweites Argument: Zeilenbreite, `0x4C`) |
| `0x1275627e` | Base64 dekodieren |
| `0x12756867` | MD5 ueber einen Puffer |
| `0x127568c2` / `0x1275690a` / `0x12756a21` / `0x12756ac7` | MD5 Init / Update / Final / Transform |

## Nach der Anmeldung: Terminal-Identifikation und HMI

Nachdem `CSERVE.SCR` mit `%Success` endet, wartet WinCIM darauf, dass der
**Host** die HMI-Sitzung eroeffnet - der Client sendet von sich aus nichts.
Am echten Client gemessen (WinCIM 3.0.2 unter wine):

| Host sendet | Client antwortet |
|---|---|
| `ESC I` (`1B 49`) | `#WinCIM:3.0.1:WN6,PB,DT,CA,GF,GJ,GP,GJP,GI188780438,+,MS,AP,PB,LA1,CH1,CO0,+4657` `CR` |
| `ENQ` (`05`) | `DLE + + DLE 0` (`10 2B 2B 10 30`) |
| `ESC [ >` | nichts |
| `!`, `ACK`, `DLE B`, Bannertext | nichts |

Die Zahl am Ende der Kennung ist die **16-Bit-Summe aller Bytes davor**, das
abschliessende `+` eingeschlossen (hier 76 Byte, Summe 4657). `CSERVE.SCR`
faengt `ESC I` im Label `Logon_Wait` ab und antwortet mit
`sendi %ESCIResponse`; die Kennung wird in `0x12752e60` zusammengebaut, die
Kurzform `;HMI*PC3` (`0x1278f534`) dient als Rueckfallwert.

Bleibt die HMI-Sitzung aus, zeigt WinCIM dauerhaft den Dialog
**"Connected to CompuServe"** und sendet nach Ablauf von `HMIMaxTime`
(`CIS.INI`, hier 120 s) das Kommando `/LOG` und legt auf. Der Emulator
quittiert das und schliesst die Verbindung sauber.

## Terminal-Aushandlung (geloest)

Nach der Anmeldung laeuft in `CCTN240C.DLL` ein Zustandsautomat
(`0x12753681`), der auf drei Sequenzen des Hosts wartet:

| Empfangen | Reaktion | Folgezustand |
|---|---|---|
| `ESC I` | sendet `%ESCIResponse` | wieder warten |
| `ENQ` (`05`) | sendet `DLE + + DLE 0` | wieder warten |
| `ESC [ >` | liest Parameter (`0x12753be0`) | siehe unten |

Der Parameterleser nach `ESC [ >` akzeptiert Ziffern, `;` als Trenner und
schliesst mit `q` (genau ein Parameter) oder `p` (hoechstens zwei) ab.

### `ESC [ > 0 q` - Betriebsarten abfragen

Der Client antwortet mit seiner Liste unterstuetzter Betriebsarten, jeweils
dezimal und komma-getrennt. WinCIM 3.0.2 meldet:

```
#1,2,3,6,8,10<CR>
```

### `ESC [ > n ; n p` - Betriebsart waehlen

Beide Parameter muessen gleich sein, `n` muss aus der gemeldeten Liste
stammen (geprueft in `0x12753011`). Der Client antwortet mit seinen
Sitzungsparametern:

```
#3,2,1,4,2,0;614<CR>
```

Die Zahl hinter dem `;` ist die 16-Bit-Bytesumme alles davor, das `;`
eingeschlossen (hier 614). Aufgebaut wird die Zeile in `0x12765510` mit
`sprintf("#%d,%d,%d,%d,%d,%d")`, dahinter `;` und `"%u\r"`.

### Abschluss

Der Client wartet dann auf ein einzelnes Byte (`0x12765698`):

| Byte | Bedeutung |
|---|---|
| `ACK` (`06`) | HMI-Sitzung wird aufgebaut, Aushandlung **erfolgreich** |
| `NAK` (`15`) | von vorn |
| `ESC [ >` | erneut Parameter lesen |
| alles andere | wird ignoriert |

Nach dem ACK schaltet der Client auf HMI um (`conn+0x2f = 2`,
Sitzungszustand `0x500`) und der Verbindungsdialog wechselt von
"Connected to CompuServe" auf "Logging onto CompuServe . . .".

## Transportschicht danach: CIS B+

Im HMI-Modus spricht der Client **CIS B Plus**. Nachgewiesen am laufenden
Client:

* `ENQ` wird weiterhin mit `DLE + + DLE 0` beantwortet.
* Ein absichtlich fehlerhaftes Paket `DLE 'B' '0' ETX 00` wird mit **`NAK`**
  (`0x15`) quittiert - der Paketparser laeuft also.

Im Parser (`0x12780136`) ist zu sehen: die Sequenznummer wird gegen
`(letzte + 1) mod 10` geprueft; stimmt sie nicht und ist der Pakettyp nicht
`'F'` (Failure), folgt `NAK` und bei Wiederholung zusaetzlich `0x1E`.
`0x1277ed24(conn, byte)` ist die Sendefunktion fuer Einzelbytes.

### Paketformat (verifiziert)

Aufgebaut in `0x1277f58d`, Nutzdaten in `0x12780571`:

```
DLE  'B'  ('0'+sequenz)  <nutzdaten, gequotet>  ETX  <pruefsumme, gequotet>
```

* `DLE`, `'B'`, die Sequenzziffer und `ETX` gehen **ungequotet** auf die Leitung.
* Sequenz laeuft 0..9; der Empfaenger verlangt `(letzte + 1) mod 10`
  (geprueft in `0x12780136`).
* Quittung des Empfaengers: `DLE ('0'+sequenz)`, Ablehnung: `NAK` (`0x15`),
  bei Wiederholung zusaetzlich `0x1E`.

### Quoting (`0x12780621`)

| Bereich | Kodierung | zweites Byte |
|---|---|---|
| `0x00`..`0x1F` | `DLE` `(c + 0x40)` | `0x40`..`0x5F` |
| `0x80`..`0x9F` | `DLE` `(c - 0x20)` | `0x60`..`0x7F` |
| sonst | unveraendert | - |

Die beiden Zielbereiche ueberschneiden sich nicht, der Empfaenger rechnet
also eindeutig zurueck: `0x40..0x5F` minus `0x40`, `0x60..0x7F` plus `0x20`.
Wer hier `+0x40` in beide Richtungen annimmt, verrechnet sich bei
Pruefsummen im Bereich `0x80..0x9F` - die Pakete werden dann mit `NAK`
abgelehnt.

### Pruefsumme

Drei Verfahren, ausgewaehlt ueber `conn+0x7c`, Tabelle bei `0x12790c30`
(je 16 Byte: Update-Funktion, Ausgabe-Funktion, Startwert, Restwert):

| Ebene | Verfahren | Start | Ausgabe |
|---|---|---|---|
| 0 | CIS-B Rotationssumme (`0x1277ea95`) | `0x0000` | ein Byte |
| 1 | CRC-16-CCITT, MSB-first, Polynom `0x1021` | `0xFFFF` | High-, dann Low-Byte |
| 2 | CRC-16/X.25, reflektiert, Polynom `0x8408`, XorOut `0xFFFF` | `0xFFFF` | Low-, dann High-Byte |

WinCIM 3.0.2 arbeitet auf **Ebene 0**:

```
v = 0
fuer jedes byte b:
    v = v * 2
    falls v & 0xFF00:  v = (v & 0xFF) + 1
    v = v + b
    falls v & 0xFF00:  v = (v & 0xFF) + 1
pruefsumme = v & 0xFF
```

Gerechnet wird ueber die **Sequenzziffer**, dann die **ungequoteten**
Nutzdaten, dann `ETX`. `DLE`, `'B'` und die Pruefsumme selbst gehen nicht ein.

### Sitzungsstart und Parameteraustausch (verifiziert)

```
Host   -> ENQ (0x05)
Client -> DLE '+' '+' DLE '0'
```

Wichtig: das abschliessende `DLE '0'` ist bereits eine **Quittung fuer
Sequenz 0**. Das erste Paket des Hosts muss deshalb **Sequenz 1** tragen.

```
Host   -> DLE 'B' '1' '+' ETX <pruefsumme>      Nutzdaten: nur "+"
Client -> DLE '1'                               Quittung
Client -> DLE 'B' '2' '+' <17 Byte> ETX <chk>   Parameterblock
Host   -> DLE '2'                               Quittung
```

Der Parameterblock des Clients (WinCIM 3.0.2):

```
2B 04 04 00 02 03 01 14 00 D4 02 00 00 00 00 02 00 01
```

### Der Parameterblock

Ausgewertet in `0x1277e349`, aufgerufen aus dem Typ-Dispatcher `0x1277e009`.
Der Block wird auf 18 Byte mit Nullen aufgefuellt. Bekannte Felder
(Index 0 ist das Typbyte `'+'`):

| Index | Bedeutung |
|---|---|
| 3 | maximale Paketgroesse in 128-Byte-Einheiten; wirksam wird `(wert << 7) + 1` |
| 4 | Pruefsummenebene, auf 0..2 begrenzt |
| 6 | Flag, setzt Bit 2 in `conn+0xa9` |
| 15 | auf 0..2 begrenzt, geht nach `conn+0xbf` |

**Wichtig:** Vor dem Austausch ist die Paketgroesse sehr klein - Nutzdaten
ab etwa acht Byte werden mit `NAK` abgelehnt. Der `'+'`-Block des Hosts muss
also **kurz** sein. Fuenf Byte genuegen:

```
2B 04 04 02 00        '+', ?, ?, Paketgroesse 2 (=257 Byte), Ebene 0
```

Der Client uebernimmt den Wert und spiegelt ihn in seiner Antwort
(Index 3 wechselt von `00` auf `02`). Danach werden auch lange Pakete
quittiert.

### Pakettypen

Am echten Client durchprobiert. Ungueltige Typen beantwortet er mit einem
`'F'`-Paket, dessen Nutzdaten den Fehlertext im Klartext enthalten:

```
F E Unexpected packet type
```

| Typ | Ergebnis |
|---|---|
| `'+'` | Parameterblock |
| `'F'` | Fehlermeldung, zweites Byte ist die Fehlerart (`'E'`), dahinter Klartext |
| `'M'` | **akzeptiert** - HMI-Daten, weitere Pakete folgen |
| `'L'` | **akzeptiert** - HMI-Daten, letztes Paket einer Nachricht |
| `'T'`, `'N'`, `'D'`, `'I'`, `'R'`, `'C'` | "Unexpected packet type" |

`'T'` wird nur im Dateitransfer-Kontext akzeptiert (`0x127808d8` prueft
`'T'` gefolgt von `'D'` oder `'U'`).

### Der Typ-Verteiler

`0x1277e009` in CCTN240C.DLL, exakt:

```
typ = nutzdaten[0]
typ == 0x2B ('+')            -> Parameterblock anwenden
typ <  0x4C ('L')            -> "Unexpected packet type"
typ <= 0x4E ('N')            -> Datenpaket: Typbyte wird abgeschnitten,
                                der Rest geht an die HMI-Schicht
typ == 0x54 ('T')            -> nur zulaessig, wenn nutzdaten[1] == 'C'
typ == 0x7A ('z')            -> Sonderfall
sonst                        -> "Unexpected packet type"
```

Bei einem unzulaessigen Typ setzt `0x1277dbd1` den Fehlercode `0x403` und
schickt ein `'F'`-Paket zurueck. Empfaengt der Client selbst ein `'F'`-Paket,
liest er ab Byte 1 den Fehlertext.

### Fehlercodes des Protokolls

Aus der Stringtabelle von CCTN240C.DLL (in der 16-Bit-Schwester
`cid/CCT240C.DLL` stehen dieselben Texte im Klartext):

| ID | Text |
|---|---|
| `0x301` | HMI error |
| `0x302` | CAP not supported |
| `0x303` | Host did not initiate protocol |
| `0x401` | Protocol timeout |
| `0x402` | Transfer cancelled |
| `0x403` | Unexpected packet type |
| `0x404` | Protocol error |
| `0x406` | Receive buffer full |
| `0x407` | Empty error packet from remote |
| `0x408` | Protocol out of sequence |
| `0x40a` | Bad packet type |
| `0x412` | Unknown B Protocol error |

### Spuren zur Anwendungsschicht

* CS3COR.DLL enthaelt die Klassennamen `CReq`, `CCIMConnectRequest`,
  `CCIMMenuRequest`, `CBatchReq`, `CBatchReqCollection` - der Client baut
  also Anfrageobjekte und verschickt sie ueber `'M'`/`'L'`-Pakete.
* Seitenadressen haben die Form `CIS:COMMON`, `HOM:MAILHMI`, `ADMHMI`,
  `NEWHMI`; Protokollpraefixe sind `X-CSIHMI`, `X-CSIDAP`, `X-CSIFAP`,
  `X-CSINSP`, `X-CSIRTC`, `X-CSIEMP`.
* Fehlt eine Seite, meldet der Client `<<NOPAGE-HMI>>`.
* Der Client kann selbst mitschreiben: CS3COR.DLL legt bei gesetztem
  Bit 31 der Flags in `settings+0x28` eine Datei `COMMSESn.LOG` an
  (`0x1204fc30`), CCTN240C.DLL kennt zusaetzlich `cctdebug.log`.
  CS3.EXE hat einen zugehoerigen, im Menue nicht sichtbaren
  "Debug..."-Dialog.

### Segmentierung der HMI-Nachricht (geloest)

`0x12781e5c` (Export-Ordinal 115) zerlegt eine HMI-Nachricht in Pakete:

```
chunk = maxPaketgroesse (conn+0x6c) - 1
solange noch Daten offen:
    wenn rest > chunk:  typbyte = 'M'  (0x4D), chunk Bytes anhaengen
    sonst:              typbyte = 'L'  (0x4C), rest Bytes anhaengen
```

Hinter dem Typbyte stehen also **reine Nutzdaten ohne weiteren Kopf** - die
Nachricht ist einfach die Verkettung aller Paketinhalte. `'L'` markiert das
letzte Stueck. Die Nachricht selbst wird erst in CS3COR.DLL ausgewertet.

Weitere Export-Ordinale von CCTN240C.DLL: 115 = Nachricht segmentiert
senden, 140 = HMI lesen (`0x1277ddf4`), 221 = HMI schreiben (`0x1277d81a`).

### Mitschnitt im Client aktivieren

CS3.EXE liest bei `0x42e820` zwei Schalter aus dem INI-Abschnitt `[Debug]`
von `CS3.ini` und legt sie als Bits in den Verbindungs-Flags ab:

```ini
[Debug]
TurnOnLights=1     ; Bit 14
SerialLog=1        ; Bit 31 -> schreibt COMMSESn.LOG
```

Mit `SerialLog=1` legt CS3COR.DLL (`0x1204fc30`) im Programmverzeichnis eine
Datei `COMMSES0.LOG` an. Sie enthaelt denselben Mitschnitt wie
`failure.log`, aber fuer jede Sitzung - also den kompletten Bytestrom aus
Sicht des Clients. Sehr nuetzlich zum Gegenpruefen, sie dekodiert die
HMI-Nachrichten aber nicht.

## Die HMI-Nachricht

### Aufbau

Eine HMI-Nachricht beginnt mit **zwei Bytes** (`0x1276848c`):

```
<stream> <typ> <nutzfelder...>
```

* `stream` landet beim Empfaenger in `conn+0x22`, `typ` in `conn+0x23`.
* Felder werden mit `0x127684dc` (Byte), `0x12768522` (Wort, little endian)
  und `0x12768612` (String) angehaengt; gelesen wird mit `0x12769141` (Byte),
  `0x12769209` (Wort) und `0x127692a1` (String).
* **Strings sind NUL-terminiert.**
* Verschickt wird die fertige Nachricht mit `0x1276878f`, das sie ueber
  `0x12781e5c` in `'M'`/`'L'`-Pakete zerlegt.

Antworten auf eine Anfrage tragen `typ + 1`: der Client schickt
`01 20 <flags> <string>` und wartet auf `01 21 ...`.

### Typen, die der Client verarbeitet

Zwei Verteiler, je nach Zustand:

* `0x12768a42` - waehrend der Client auf eine Antwort wartet.
* `0x12765886` (Export-Ordinal **154**) - der asynchrone Empfang. Die
  Anwendung ruft ihn dauernd auf; er liest eine Nachricht und verteilt sie.

Asynchron behandelt werden die Typen `0x02`..`0x08`, `0x0b`, `0x13`, `0x14`,
`0x16`, `0x1c`. Jeder Handler schickt eine Fensternachricht `WM_USER (0x400)`
an die Anwendung:

| Typ | Meldung an die Anwendung | Bedeutung |
|---|---|---|
| `0x02` | `0x511` | Daten mit String, siehe unten |
| `0x03` | `0x502`, Parameter 1 | HMI-Sitzung beendet |
| `0x04` | `0x503` | Byte |
| `0x05` | `0x502`, Parameter 3 | |
| `0x07` | `0x502`, Parameter 2 | Sitzung beendet |
| `0x08` | `0x510` | Subcode, Client antwortet ggf. selbst |
| `0x0b` | `0x502`, Parameter 0 | |
| `0x0c` | `0x509` | Echo, Client antwortet und baut HMI neu auf |
| `0x10` | `0x505` | |
| `0x1c` | `0x504` | |

Bekannte Nutzfelder:

```
Typ 0x02:  <stream> 02 <byte> <byte> <NUL-String>
Typ 0x08:  <stream> 08 <subcode 1..0x0B>
```

### Wer treibt die Sitzung

Mit einem gdb-Breakpoint auf `0x1276848c` (Nachricht beginnen) und
`0x1276878f` (absenden) laesst sich nachweisen: **der Client baut von sich
aus keine einzige HMI-Nachricht.** Er ruft nur den asynchronen Empfang
(Ordinal 154) in einer Schleife auf - im Test 469 Aufrufe waehrend einer
Sitzung - und wartet darauf, dass der Host etwas schickt. Die HMI-Sitzung
selbst wird einmalig durch `0x1277d3c4` aufgebaut.

Alle bisher gesendeten Nachrichtentypen werden auf Transportebene sauber
quittiert und laufen durch die Verteiler, loesen beim Client aber keine
sichtbare Reaktion aus. Der Verbindungsdialog bleibt bei
"Connected to CompuServe" stehen.

### Wo es konkret klemmt (gemessen)

Der Weg einer Host-Nachricht in den Client, mit gdb Schritt fuer Schritt
nachgemessen:

| Stufe | Funktion | Ergebnis |
|---|---|---|
| B+-Paket empfangen und quittieren | `0x1277ec5c` | funktioniert |
| Paket an die HMI-Schicht | `0x1278222c` | **funktioniert** - der Parser sieht `'L'` (0x4C) und `'+'` (0x2B) |
| Nachricht abholen | `0x12768804` | **bricht sofort ab** |
| Verteilen | `0x12765886` (Ordinal 154) | wird nie erreicht |

`0x12768804` prueft als Erstes:

```
if (conn+0x206c == 0) { conn+4 = 0x505; return 0; }
```

Gemessen wurde `conn+0x206c == 0` bei **allen** 327 Aufrufen, Status
durchgehend `0x505`. Der Zeiger auf die HMI-Sitzung ist also null, obwohl
die Terminal-Aushandlung erfolgreich war - und genau deshalb erreicht keine
einzige Nachricht den Verteiler.

Gesetzt wird `conn+0x206c` an genau einer Stelle im Anmeldepfad
(`0x127656ec`), naemlich mit dem Rueckgabewert von `0x1277d3c4` im
ACK-Zweig der Terminal-Aushandlung. Dieselbe Stelle prueft direkt danach,
ob der Wert null ist, und meldet sonst Fehler 4 - die Aushandlung war aber
erfolgreich. Ausserdem setzen die Nachrichtentypen `0x03`, `0x07` und `0x0c`
den Zeiger auf null (Sitzung beenden).

### Der Schluessel: Byte 6 im Parameterblock

`conn+0x206c` wird von `0x1277d3c4` (HmiInit) gesetzt. Diese Funktion
enthaelt eine Warteschleife bei `0x1277d666`:

```
solange:
    wenn (B+Flags conn+0xa7 >> 2) & 1:  fertig, return 1
    wenn Zeitgeber abgelaufen:          return 0
    weiter lesen
```

Bit 2 in `conn+0xa7` wird beim Anwenden des `'+'`-Parameterblocks gesetzt
(`0x1277e534`), und zwar nur wenn **`data[6] != 0`** ist. Ein zu kurzer
Block wird auf 18 Byte mit Nullen aufgefuellt - dann bleibt das Bit aus,
HmiInit laeuft in die Zeitueberschreitung und die HMI-Sitzung kommt nie
zustande.

Damit lautet der Parameterblock des Hosts mindestens:

```
2B 04 04 02 00 00 01
 |  |  |  |  |  |  +-- data[6] != 0 : schaltet die HMI-Sitzung frei
 |  |  |  |  |  +----- data[5]
 |  |  |  |  +-------- data[4] : Pruefsummenebene (0)
 |  |  |  +----------- data[3] : max. Paketgroesse in 128er-Einheiten (2 = 257 Byte)
 |  |  +-------------- data[2]
 |  +----------------- data[1]
 +-------------------- Typ '+'
```

### Ergebnis: WinCIM geht online

Mit diesem Block laeuft der Client durch:

```
Host   -> ENQ
Client -> DLE + + DLE 0
Host   -> Paket seq 1: '+' 04 04 02 00 00 01
Client -> Quittung, dann eigener Parameterblock (seq 2)
Host   -> Quittung
Host   -> Paket seq 3: 'L' + HMI-Nachricht
Client -> Quittung, dann eigene HMI-Nachricht  <stream 3> <typ 0x0F>
Client -> spaeter                              <stream 1> <typ 0x0B>
```

Sichtbar am Client:

* Der Verbindungsdialog **schliesst sich**.
* Der Online-Zaehler in der Statusleiste **laeuft**.
* Die Statuszeile zeigt **"Accessing service.  Please wait..."**.

WinCIM haelt sich also fuer vollstaendig verbunden und fordert einen Dienst
an. Damit ist die gesamte Kette vom Anmelden bis zur offenen HMI-Sitzung
durchgaengig nachgebaut.

### Anfrage und Quittung auf HMI-Ebene

Der Client schickt nach dem Online-Gehen von sich aus:

```
<stream 3> 0x0F        gleich nach dem Verbinden
<stream 1> 0x0B        etwa 60 s spaeter (Lebenszeichen)
```

Gebaut werden sie von Export-Ordinal 166 (`0x12765f9e`, Typ `0x0F`) und
163 (`0x12765ea1`, Typ `0x0B`). `0x12765f9e` wartet anschliessend auf eine
Antwort und akzeptiert (`0x12766001`):

| Antwort | Wirkung |
|---|---|
| `<stream> 0x01 <0x0F>` | Erfolg |
| `<stream> 0x07` | Sitzung beenden |
| alles andere | Fehler |

Damit ist das allgemeine Muster klar: **Typ `0x01` ist die Quittung und
traegt als naechstes Byte den quittierten Typ.** Der Probe-Host beantwortet
jede eingehende HMI-Nachricht `<stream> <typ>` automatisch mit
`<stream> 0x01 <typ>` - beide Anfragen des Clients werden so angenommen.

### Der Befehlsraum

Die Stroeme entsprechen den Betriebsarten aus der Terminal-Aushandlung
(WinCIM meldet `1,2,3,6,8,10`). Jeder Strom hat einen eigenen Typraum;
in CCTN240C finden sich rund 150 Stellen, die Nachrichten bauen, zum
Beispiel:

| Strom | Typen (Auswahl) |
|---|---|
| 1 | `0x20` (mit Flags und String), `0x24`, `0x25`, `0x26`, `0x2f`, `0x34`, `0x3f`, `0x40`, `0x42` |
| 2 | `0x20`, `0x21`, `0x23`, `0x25`, `0x27`, `0x28`, `0x29`, `0x2b`, `0x2e`, `0x30`, `0x31` |
| 3 | `0x20`, `0x24`, `0x26`, `0x27`, `0x2c`, `0x35`, `0x37`, `0x39`, `0x3c`, `0x3e`, `0x44`..`0x93` |
| 6 | `0x20`, `0x22`, `0x23`, `0x25`, `0x27`, `0x28`, `0x2a`, `0x2e`, `0x2f`, `0x30`, `0x32`, `0x34`, `0x36` |
| 8, 0xa, 0xb | eigene Bereiche |

### Was der Inhalt betrifft, ist noch offen

Nach den Quittungen bleibt der Client bei
"Accessing service.  Please wait..." stehen - online, Zaehler laeuft, aber
ohne Inhalt. Versuche mit `<1> 0x32`, `<3> 0x20`, `<3> 0x24` und `<3> 0x26`
aendern daran nichts.

Was dabei ueber den Empfang hoher Typen (>= 0x20) bekannt ist
(`0x12765b52`):

* Passt der Strom zu `conn+0x36` und ist der Typ einer aus
  `0xF5, 0xEC, 0xF0, 0xDE, 0xDC, 0xDA, 0xD7`, wird ein Rueckruf an
  `conn+0x2090` ausgeloest.
* `<1> 0x32` meldet der Anwendung `WM_USER 0x50F` - einer der Codes, die
  der CS3COR-Verteiler tatsaechlich behandelt.
* Alles andere wird mit `conn+0x2a = 1` zurueckgestellt und beim naechsten
  ausdruecklichen Lesen zugestellt.

Zur Laufzeit gemessen, waehrend der Client bei "Accessing service" steht:

```
conn+0x206c = 1     HMI-Sitzung offen
conn+0x36   = 0     kein Stromfilter gesetzt
conn+0x2090 = NULL  kein Rueckruf registriert
conn+0x2a   = 0     nichts zurueckgestellt
```

Der Rueckruf-Pfad fuer die Typen `0xF5, 0xEC, 0xF0, 0xDE, 0xDC, 0xDA, 0xD7`
ist also gar nicht scharf - die Anwendung hat ihn nie eingerichtet.

Erfolglos ausprobiert wurden bei **offener** Sitzung auf Strom 3 die Typen
`0x02` (mit String), `0x04`, `0x08`, `0x0c`, `0x13`, `0x14`, `0x16`, `0x1c`
sowie `<1> 0x32` - der Client reagiert auf keinen davon sichtbar.

### Woher die Wartemeldung kommt

"Accessing service.  Please wait..." ist String 1416 (`0x588`) in
**WINCIMR.DLL**. Angezeigt wird sie von CS3.EXE `0x406896`; dieselbe
Funktion setzt ein Wartekennzeichen `[obj+0x298] = 1`. Zurueckgesetzt wird
es in `0x4069a0`, das zusaetzlich die Statuszeile leert.

**Naechster Ansatzpunkt:** rueckwaerts von `0x4069a0` - wer ruft es auf,
und welche HMI-Nachricht loest das aus. Damit liesse sich die Anfrage
identifizieren, auf die der Client wartet, statt den Typraum zu raten.
## Werkzeuge im Projekt

* `tools-bplus.py` - baut und prueft CIS-B+-Pakete (alle drei
  Pruefsummenebenen, korrektes Quoting).
* `tools-hostprobe.py` - vollstaendiger Probe-Host: Anmeldung per SLP,
  Terminal-Aushandlung, B+-Transport mit Quittungen, HMI-Nachrichten senden
  und empfangene im Klartext ausgeben.
