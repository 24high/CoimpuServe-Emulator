# Host-Micro Interface (HMI)

Alles hier ist aus WinCIM 3.0.2 zurueckgewonnen (`CCTN240C.DLL` Basis
`0x12740000`, `CS3COR.DLL` Basis `0x12000000`) und gegen den echten Client
gegengeprueft. Die Adressen in Klammern sind die Stellen im Original, an
denen sich das jeweilige Detail nachlesen laesst.

Ergaenzt [SECURE-LOGIN.md](SECURE-LOGIN.md), das die Anmeldung beschreibt.
HMI setzt dort auf, wo die Anmeldung und die Betriebsartenaushandlung
enden.

---

## 1. Schichten

```
  TCP
   +-- Textphase        Banner, Host Name, User ID, SLP, ESC I, ESC [ > n ; n p
   +-- CIS B Plus       DLE-Rahmen, Sequenz, Pruefsumme        BPlusTransport.cs
        +-- HMI         <strom> <typ> <felder>                 HmiProtocol.cs
             +-- Inhalt Seiten und Eintraege                   HmiContent.cs
```

---

## 2. CIS B Plus

### Rahmen

```
Datenpaket   DLE 'B' <'0'+seq> <nutzdaten, ersetzt> ETX <pruefsumme, ersetzt>
Quittung     DLE <'0'+seq>
Ablehnung    NAK (0x15)
Start        ENQ (0x05)
```

### DLE-Ersetzung (`0x12780621`)

| Bereich | wird zu |
|---|---|
| `0x00`–`0x1F` | `DLE` `(b + 0x40)`, also `0x40`–`0x5F` |
| `0x80`–`0x9F` | `DLE` `(b - 0x20)`, also `0x60`–`0x7F` |

Die Zielbereiche ueberschneiden sich nicht, die Ersetzung ist eindeutig
umkehrbar. Wer beim Zurueckrechnen pauschal `-0x40` nimmt, verfaelscht
genau die Pruefsummen im Bereich `0x80`–`0x9F` und bekommt sporadische
NAKs.

Der Client selbst ersetzt sparsamer: er schickt zum Beispiel `0x0F`
unverpackt (`4C 10 43 0F 03 C2` fuer `<3> 0x0F`), verpackt aber `0x00`
bis `0x04` und `0x14`. Sein Empfaenger behandelt laut Klassentabelle bei
`0x12790be8` nur `0x03`, `0x05`, `0x10` und `0x15` besonders - dazu im
Kopf `'+'`, `';'`, `'B'` und die Ziffern. Zu viel zu ersetzen schadet
also nicht (der Emulator tut es, und alle Pakete kommen an), zu wenig
schon.

Die Pruefsumme laeuft ueber die **entpackten** Bytes plus Sequenzzeichen
und ETX, nicht ueber das, was auf der Leitung steht.

### Sequenznummern

**Die Zaehler laufen getrennt je Richtung**, 0 bis 9. Das abschliessende
`DLE 0` der ENQ-Antwort ist bereits die Quittung fuer Sequenz 0, das erste
eigene Paket traegt also die 1. Wer seinen Sendezaehler aus der zuletzt
*empfangenen* Nummer ableitet, laeuft in eine Endlosschleife aus NAKs.
Das war der Fehler, der die Sitzung monatelang bei "Accessing service.
Please wait..." stehen liess.

### Verbindungsparameter

Nach ENQ schickt der Host ein `'+'`-Paket:

```
2B 04 04 02 00 00 01
 |  |  |  |  |  |  +-- ungleich 0 gibt HMI frei
 |  |  |  |  +--+----- reserviert
 |  |  |  +----------- Pruefsummenebene (0 = CIS-B Rotationssumme)
 |  |  +-------------- Paketgroesse in 128-Byte-Einheiten
 +--+----------------- Version
```

Byte 6 ist entscheidend. Ist es 0, bleibt `HmiInit` (`0x1277d3c4`) bei
`0x1277d666` haengen, weil Bit 2 von `conn+0xa7` nie gesetzt wird - der
Client kommt nie online.

Byte 3 ist die Paketgroesse in 128-Byte-Einheiten. Der Client uebernimmt,
was der Host vorgibt, und schickt den Wert in seinem eigenen `'+'` zurueck.
Mit dem urspruenglichen Wert 2 (256 Byte) verschwinden laengere Nachrichten
spurlos: der Client quittiert das Paket auf B+-Ebene, `0x12768804` bekommt
es aber nie zu sehen. Der Emulator gibt deshalb 8 vor, also 1024 Byte.

---

## 3. HMI-Nachrichten

### Aufbau

```
'L' <strom> <typ> <felder...>
```

`'L'` ist die B+-Paketart, `strom` und `typ` landen im Client bei
`conn+0x22` und `conn+0x23` (`0x12768804`). Der Sender baut die Nachricht
mit `StartMessage(conn, strom, typ)` (`0x1276848c`), haengt Felder an und
schickt sie mit `Flush` (`0x1276878f`).

### Feldarten

| Art | Adresse | Kodierung |
|---|---|---|
| Byte | `0x12769141` | 1 Byte |
| Wort | `0x12769191` | 2 Byte, niederwertiges zuerst |
| 24 Bit | `0x12769259` | 3 Byte, niederwertiges zuerst |
| Varint | `0x12769209` | 1 Byte; ist Bit 7 gesetzt, liefert ein zweites Byte die oberen Bits: `(b2 << 7) \| (b1 & 0x7F)` |
| Text | `0x127692a1` | nullterminiert |
| Datum/Zeit | `0x127693b3` | 2 Woerter im DOS-Format: Tag/Monat/Jahr, dann Sekunde/Minute/Stunde |

> **Falle:** `0x127692a1` liefert bei Laenge 0 einen **Nullzeiger**.
> `CS3COR.DLL` haengt an Seitennamen ungeprueft ein `":"` an
> (`0x1204f507`). Ein leerer Pflichttext laesst WinCIM also abstuerzen.
> Nie leere Namen senden.

### Empfangsweiche im Client (`0x12768a42`)

* Typ `< 0x20`: Sprungtabelle bei `0x12768f37`, Index ueber `0x12768f77`.
* Typ `>= 0x20`: passt, wenn Strom **und** Typ dem entsprechen, worauf
  gerade gewartet wird (`0x12768f99`).
* Passt nichts, setzt der Client Fehler `0x504` und wertet danach den
  tatsaechlich empfangenen Typ aus.

Typ `0x01` (Quittung) ist **keine** gueltige Antwort auf eine Anfrage. Der
Client verbucht sie als Fehler `0x504`, `0x1276abc9` liefert 3, und
`CS3COR` bricht ab. Quittungen gehoeren nur zu `0x0B` und `0x0F`.

---

## 4. Nachrichtentypen

### Client an Host

| Strom | Typ | Bedeutung | erwartete Antwort |
|---|---|---|---|
| beliebig | `0x0B` | Sitzungsanfrage (ord 163) | `0x01` mit `0x0B` |
| beliebig | `0x0F` | Lebenszeichen (ord 166) | `0x01` mit `0x0F` |
| 1 | `0x20` | Sitzung oeffnen (ord 241) | `0x21` |
| 1 | `0x24` | Seite anfordern (ord 245) | `0x27`, ersatzweise `0x09` |
| 1 | `0x25` | Eintrag waehlen (ord 246) | `0x27` |
| 1 | `0x34` | Eintraege nachladen (ord 256) | `0x35` |
| 1 | `0x29` | erstes Textstueck (ord 248) | `0x04`, am Ende `0x2B` |
| 1 | `0x2A` | naechstes Textstueck (ord 248) | `0x04`, am Ende `0x2B` |
| beliebig | `0x0D` | Dienste nachschlagen (ord 168) | `0x0E` |
| 0 | `0x0A` | Fehlermeldung an den Host | - |
| 1 | `0x07` | Abmelden | - |

Die vollstaendige Liste laesst sich erzeugen, indem man alle Aufrufe von
`StartMessage` (`0x1276848c`) in `CCTN240C.DLL` sucht und die beiden
gepushten Konstanten ausliest - 190 Fundstellen, jede eine
Strom/Typ-Kombination.

### `0x21` - Antwort auf "Sitzung oeffnen" (`0x1276a447`)

```
Wort     merkmale
Datum    2 Woerter
Text     begruessung
Text     dienstname     <- darf nicht leer sein
Text     seitenname
Varint   zaehler
wenn merkmale & 0x0040:  Text, Text
wenn merkmale & 0x0080:  Varint n, dann n mal { Text, Text, Varint }
wenn merkmale & 0x0200:  Varint n, dann n mal { Byte, Text, Text, Text }
wenn merkmale & 0x1000:  Byte, Wort      (Zeitzonenversatz)
```

### `0x27` - Seitenbeschreibung (`0x1276b0cd`)

```
Byte     merkmale
Text     seitenname
24 Bit   seitennummer
Byte     anzahl eintraege
wenn merkmale & 0x01:  Text
wenn merkmale & 0x02:  Text
wenn merkmale & 0x08:  Einzelseite - dann folgt nur noch wenig
sonst:
   Varint  zaehler
   Wort    merkmale 2
   wenn merkmale2 & 0x0001:  5-Byte-Block
   wenn merkmale2 & 0x0100:  Text
   Byte    anzahl zusatzbytes, dann so viele Bytes
   Byte    reserviert
   je Eintrag:
       Byte   nummer
       Byte   art          (Bits 0-2 Symbol, Bit 6 zieht ein Ziel nach)
       Text   anzeigetext
       wenn art & 0x40:  Text ziel
   wenn merkmale2 & 0x0004:  Block
   wenn merkmale2 & 0x0008:  Block
```

### `0x35` - reine Eintragsliste (`0x1276bce5`)

```
Byte  anzahl
je Eintrag: Byte nummer | Byte art | Text anzeigetext [| Text ziel]
```

Die Anfrage `0x34` traegt `<seitenname> <byte> <varint startindex>`. Der
Startindex ist die Anzahl der bereits gelieferten Eintraege plus eins -
der Client fragt also nach dem **Rest**. Wer hier die ganze Liste noch
einmal schickt, sieht jeden Eintrag doppelt.

### Artikel: `0x28`, `0x29`, `0x2A`, `0x04`, `0x2B`

So kommt Fliesstext auf den Schirm - WinCIM oeffnet dafuer ein eigenes
Textfenster mit Bildlaufleiste:

```
Host   ->  <1> 0x28   Artikelkopf
Client <-  <1> 0x29   <seitenname> <wort> <wort hoechstlaenge>
Host   ->  <1> 0x04   <0x29> <textstueck>
Client <-  <1> 0x2A   <wort hoechstlaenge>
Host   ->  <1> 0x04   <0x2A> <textstueck>
   ... bis der Text zu Ende ist ...
Host   ->  <1> 0x2B   <merkmale>
```

Der Kopf `0x28` (gelesen ab `0x1276acc4`):

```
Text     seitenname
24 Bit   seitennummer
Byte     merkmale
Wort     reserviert
wenn merkmale & 0x04:  Text
wenn merkmale & 0x08:  Text
wenn merkmale & 0x10:  Text
wenn merkmale & 0x80:  Wort, dann je nach Bits weitere Bloecke
```

Die Anfragen baut ord 248 (`0x1276b668`): `0x29` beim ersten Stueck mit
Seitennamen und zwei Woertern, `0x2A` fuer jedes weitere nur mit der
Hoechstlaenge. WinCIM fragt 1500 Byte an; weniger zu schicken ist in
Ordnung, die Zeichenkette ist nullterminiert.

Die Antwort nimmt `0x1276b754` entgegen. Sie wartet auf **Strom 1, Typ
`0x04`**, und das erste Feld muss den Typ der Anfrage wiederholen -
`0x12768b00` vergleicht es und weist das Stueck sonst ab. Danach folgt der
Text als eine einzige nullterminierte Zeichenkette.

Ist der Text zu Ende, schickt der Host **Typ `0x2B`** mit einem
Merkmalsbyte; ist dessen Bit 0 gesetzt, folgt noch eine Zeichenkette.

> **Zeilenumbrueche:** Die Textansicht bricht nur dort um, wo die naechste
> Zeile mit einem Leerzeichen beginnt. Zeilen ohne Einzug haengt sie an die
> vorige an. Der Emulator setzt deshalb vor jede Zeile ein Leerzeichen und
> trennt mit CR LF. Nur CR reicht nicht - dann laeuft alles zusammen.

### `0x39` - Textliste (`0x1276afb0`)

```
Text  ueberschrift
Wort  anzahl zeilen
je Zeile: Text
```

**Hoechstens zwei Zeilen.** `ord251` (`0x1276ba09`) legt das Zielobjekt mit
99 Byte an, das Feld der Zeilenzeiger beginnt bei `+0x5B` - es passen genau
zwei hinein. Ab der dritten schreibt die Leseschleife bei `0x1276b023`
hinter das Objekt, und WinCIM stuerzt ab. Nachgemessen mit drei Zeilen.

Fuer laengere Texte taugt die Textliste also nicht. Der Emulator schickt
Fliesstext stattdessen als gewoehnliche Seite (`0x27`), deren Eintraege die
Textzeilen sind - die Anzahl ist dort ein Byte, und der Client legt das
Feld passend an (`((n-1) << 5) + 0x52`).

### `0x0E` - Antwort auf die Verzeichnisanfrage (`0x127661d2`)

Der Client fragt mit `0x0D` nach Dienstnamen:

```
Byte  merkmale
wenn merkmale & 0x80:  Wort
Byte  anzahl
je Name: Text
```

Beobachtet: `0x0D BF 04 00 02 "CSRV" "HRB"` - also merkmale `0xBF`, Wort 4,
zwei Namen. Die Antwort ist `0x0E` mit einem Satz je Name:

```
Byte  merkmale
wenn merkmale & 0x80:  Wort
wenn merkmale & 0x01:  Text     (und so weiter fuer 0x02, 0x04, 0x08,
                                 0x10, 0x20, 0x40 - bis zu sieben Texte)
```

Leere Saetze (ein Nullbyte je Name) genuegen. Bleibt die Antwort aus,
laeuft die Anfrage in Fehler `0x504`, und WinCIM meldet sich kurz darauf
mit `0x07` ab.

### `0x09` - Statusmeldung (`0x1276ac2a`)

```
Byte art
wenn art == 0:  Text, Byte
wenn art == 1:  Text
```

### Weitere Antworttypen von `0x1276abc9`

| empfangener Typ | Rueckgabe an CS3COR | Inhalt |
|---|---|---|
| `0x27` | 4 | Seite |
| `0x09` | 2 | Status |
| `0x01` | 3 | Fehler (Quittung wo eine Antwort hingehoert) |
| `0x0B` | 8 | - |
| `0x28` | 5 | Artikelkopf (`0x1276acc4`) |
| `0x2D` | 6 | `0x1276ae66` |
| `0x2E` | 7 | `0x1276af07` |
| `0x39` | 9 | Textliste (`0x1276afb0`) |

---

## 5. Beobachteter Ablauf

```
Host  <-  ENQ-Antwort  10 2B 2B 10 30
Host  ->  '+' seq 1    2B 04 04 02 00 00 01
Host  <-  '+' seq 2    Parameter des Clients
Host  <-  <3> 0x0F     Lebenszeichen
Host  ->  <1> 0x01 0F  Quittung
Host  ->  <1> 0x01 0F  dieselbe noch einmal (die erste verschluckt er)
Host  <-  <1> 0x0B     Sitzungsanfrage
Host  ->  <1> 0x01 0B  Quittung
Host  <-  <1> 0x20     Sitzung oeffnen
Host  ->  <1> 0x21     Begruessung, Dienstname, Seitenname
Host  <-  <1> 0x24     "CIS:CHAT"
Host  ->  <1> 0x27     Seite mit Eintraegen        <- Anzeige erscheint
Host  <-  <1> 0x34     "CIS:CHAT", Startindex 4
Host  ->  <1> 0x35     leere Liste (kein Rest)
Host  <-  <1> 0x25     "CIS:CHAT", Eintrag 3
Host  ->  <1> 0x27     Zielseite
```

### Die verschluckte Erstquittung

Der Client verwirft die **allererste** Nachricht, die der Host nach dem
B+-Aufbau schickt. Erst die zweite erreicht `0x12768804`. Gemessen mit
120 ms, 300 ms und 900 ms Pause - an der Wartezeit liegt es nicht, und
am Strom auch nicht (eine Quittung auf Strom 3 kam beim zweiten Versuch
genauso an wie eine auf Strom 1). Auf der Leitung ist nichts zu sehen:
der Client quittiert das Paket auf B+-Ebene mit `DLE <seq>`, es
erreicht die HMI-Schicht nur nicht.

Bleibt die Quittung aus, laeuft das Lebenszeichen in ord166
(`0x12765f9e`) in seine volle Frist. Die ist `conn+0x14 / 2`, und
`conn+0x14` kommt aus `HMIMaxTime` in CIS.INI (`0x12761bac`, Vorgabe
120). Bei Werkseinstellung wartet WinCIM also 60 Sekunden mit
"Accessing service. Please wait...", bevor es weitermacht. Nachgemessen:
`HMIMaxTime=20` verkuerzt die Wartezeit, `HMIMaxTime=120` verlaengert
sie entsprechend.

Der Emulator schickt die erste Quittung deshalb zweimal, 300 ms
auseinander. Genau zweimal - ueberzaehlige Quittungen sammeln die
naechsten Wartestellen ein, dann faellt das `0x20` aus und der Client
meldet sich ab. Damit steht die Seite nach knapp einer Sekunde statt
nach einer Minute.

---

## 6. Seitennamen

WinCIM kennt zwei Namensraeume. Die Schaltflaechen der Oberflaeche fragen
direkt an:

| Schaltflaeche | Seitenname |
|---|---|
| What's New | `CIS:NEWPAGE` |
| Table of Contents | `CIS:CONTENTS` |
| Chat | `CIS:CHAT` |
| Internet | die eingestellte Web-Adresse |

Das Adressfeld oben setzt `HOM:` vor das, was man eintippt - aus `MAIL`
wird `HOM:MAILHMI`, aus `FORUMS` wird `HOM:FORUMS`. Der Emulator traegt
beide Familien ein (`HmiContent.Alias`).

Unbekannte Namen bekommen eine erzeugte Ersatzseite, damit der Client nie
ins Leere laeuft.

---

## 7. Was der Emulator umsetzt

`BPlusTransport.cs` und `HmiProtocol.cs` bilden Transport und
Nachrichtenschicht vollstaendig ab. `CIS3Session.RunHmiSessionAsync`
beantwortet `0x0B`, `0x0F`, `0x20`, `0x24`, `0x25` und `0x34`; alles
uebrige bekommt eine Quittung. `HmiContent.cs` haelt den Seitenbestand -
wer echte Inhalte anbinden will, ersetzt dort `Lookup` und `Follow`.

Fliesstext liefert `HmiPage.Text` als Artikelkopf (`0x28`); die Stuecke
holt der Client danach selbst ab (`0x29`/`0x2A` -> `0x04` -> `0x2B`).
Verzeichnisanfragen (`0x0D`) bekommen leere Saetze, das Abmelden (`0x07`)
beendet die Sitzung sauber.

Die **elektronische Post** und die **Foren** sind umgesetzt - beide
laufen ueber genau diese Seitenschicht. Gemessen am laufenden Client:
`HOM:MAILHMI` und `CIS:FORUMS` sind gewoehnliche Seitenanfragen (Strom 1,
Typ 0x24), keine Formulare. Der Emulator liefert Uebersichts- und
Listenseiten als `0x27` und die einzelnen Nachrichten bzw. Beitraege als
Artikel (`0x28`). Post: [POST.md](POST.md), Inhalt in `HmiContent.cs`
(`BuildMailbox`/`BuildMailPages`). Foren: `BuildForums`/`BuildForumPages`
mit der Struktur Uebersicht -> Forum -> Nachrichtenbrett -> Beitrag.

Die **Dienstsuche ("Find")** dagegen laeuft **nicht** ueber die
Seitenschicht: der Knopf oeffnet ein leeres "Services Search"-Fenster,
das seine Oberflaeche als host-definiertes Formular ueber `FORMCB.DLL`
erwartet. Alles, was der Client als ausfuellbares Formular zeigt, haengt
an dieser Formularschicht - ein eigenes, noch nicht zerlegtes Teilsystem.

Nicht umgesetzt sind die Inhaltstypen `0x2D` und `0x2E`, das **Senden**
von Post (native Postfenster, eigener Weg), die **Formularschicht**
(FORMCB: Suche, Verfassen) sowie die Stroeme 2, 3, 6, 8, 0x0A und 0x0B
(Dateiuebertragung, Mitgliedersuche). Ihre Bauplaene stehen oben
beziehungsweise lassen sich ueber die `StartMessage`-Fundstellen
genauso herleiten.

### Strom `0x0A`: Suche und Adressbuch, nicht Post

Strom `0x0A` wird von `DLGPP.DLL` bedient - einem Zusatzmodul, das WinCIM
zur Laufzeit nachlaedt (ein einziger Export bei `0x126935e0`, von keinem
Modul statisch eingebunden). Es meldet sich bei CS3COR unter dem
Schnittstellennamen `IDppProtocol` an; die Namensliste in CS3COR
(`ord_2528`, `0x12094100`) nennt daneben `IAddressBook`,
`IInSearchMembers` und `IInSearchServices`.

Es geht dort also um die **Mitglieder- und Dienstsuche**, das ist die
Schaltflaeche "Find". Die Absender sind die Ordinals 850 bis 873 in
CCTN240C mit den Typen `0x04`, `0x26`, `0x28`, `0x2A`, `0x2C`, `0x30`,
`0x32` und `0x35`. Typ `0x26` (ord 857, `0x1277975f`) ist die
Suchanfrage: ein Zaehlbyte, dann je Kriterium ein gepacktes Byte aus
6 Bit Feldkennung und 2 Bit Art, bei Art 2 gefolgt von einer Werteliste.

### Die Post: gemessen, und sie laeuft ueber HMI

In CS3COR ist der Seitenname `HOM:MAILHMI` sondergehandelt
(`0x12008e95`, innerhalb der Seitenanfrage-Funktion `0x12008a26`):

```
wenn seitenname == "HOM:MAILHMI" und [conn+0x9c] == 2:
        Wartecursor an
        0x1204e2b0             <- Postabholung ueber Infoplex
        Wartecursor aus
        (die normale Seitenbehandlung wird uebersprungen)
```

`[conn+0x9c]` setzt `0x12025f00` - die Funktion beginnt dort, nicht bei
`0x12025f06`; das ist erst die zweite Zeile des SEH-Rahmens. Sie ist als
`ord 3333` ausgefuehrt, wird ueber `ord 2688` (`0x120268b0`) aus
`CS3.EXE` (`0x412098`) waehrend `InitInstance` gerufen und tut:

```
ord676(profildatei, &a, &b)      <- [Infoplex] Use-IPX-For-Mail, Enabled
[obj+0x9c] = 2
wenn a == 0:  [obj+0x9c] = 1
```

Die Profildatei kommt aus `[obj+0x12c]`. Am laufenden Client gelesen:
**`C:\CServe\CS3\CS3.ini`**. Nicht `CIS.INI` - deshalb blieb der
Eintrag dort wirkungslos. Ohne `[Infoplex]`-Abschnitt liest `ord676`
a = 0, b = 0, und `[conn+0x9c]` wird **1**. Am Haltepunkt `0x12008ee0`
steht dann `al = 1`, die Weiche greift nicht, und die Post laeuft als
gewoehnliche Seitenanfrage:

```
HMI < Strom 1 Typ 0x24  "HOM:MAILHMI"
HMI > Strom 1 Typ 0x27  Seite
```

Traegt man dagegen

```ini
[Infoplex]
Use-IPX-For-Mail=1
Enabled=1
```

in `CS3.ini` ein, liest `ord676` a = 1, b = 1, `[conn+0x9c]` wird 2, und
`0x12008ee0` sieht `al = 2`. Der Sprung nach `0x1204e2b0` erfolgt dann -
aber er fuehrt nicht ans Netz: WinCIM oeffnet "Connection : CIS
Connection" und "Required Connection Information" (zwei Eingabefelder,
das zweite mit `ES_PASSWORD`) und bleibt stehen. Die zugehoerigen Texte
in `CCTN240C.DLL` lauten "Please enter your Infoplex address", "Please
enter the Infoplex PPN's password" und "Please enter your individual
Infoplex password". Der Infoplex-Zweig ist ein **zweiter, eigener
Zugang** mit eigenem Verbindungsprofil (`ord 434` liest daraus die
Offsets `0x13c`, `0x165`, `0x17f`, `0xa00`, `0xa29`, `0xa62`), kein
Zusatz zur bestehenden Sitzung.

Fuer den Emulator heisst das: `[conn+0x9c] = 1` beibehalten und
`HOM:MAILHMI` wie jede andere Seite beantworten. Der Emulator liefert
dort heute `CIS:MAIL` mit zwei Eintraegen; was fehlt, ist echter
Postinhalt, nicht Protokoll.

---

## 8. Asynchrone Host-Nachrichten (`0x12765886`, CCTN Ord 154)

Neben dem synchronen Seiten-/Artikel-Verkehr (Abschnitte 3-4) empfaengt
der Client **host-initiierte** Nachrichten ueber den asynchronen
Empfaenger `0x12765886`. Er verteilt nach dem Typbyte **`[conn+0x23]`**
(Werte 2..0x1F) ueber eine Sprungtabelle (Index `typ-2`). Viele Typen
reicht er als Fensternachricht an die Anwendung weiter:

```
SendMessageA(appHwnd, WM_USER (0x0400), wParam, lParam)
```

`wParam` ist dabei ein interner Notify-Code `0x0501..0x0504`.

| Typ `[conn+0x23]` | Handler | Wirkung |
|---|---|---|
| `0x02` | `0x12766B39` + `0x12765805` | interner Zustand |
| `0x03` | - | Notify `0x0502`, lParam 1 |
| `0x04` | liest 1 Byte `[+36]` | Notify `0x0503` |
| `0x05` | - | Notify `0x0502`, lParam 3 |
| `0x06` | `0x1276891E` | - |
| `0x07` | - | Notify `0x0502`, lParam 2 |
| **`0x08`** | **`0x12766C13`** | **bidirektionale Aushandlung** (s.u.) |
| `0x0B` | - | Notify `0x0502`, lParam 0 |
| `0x13` | `0x12766B86` | - |
| **`0x14`** | **`0x12769AF3` -> 3/4/5 -> `0x12765C76` / `0x12765EA1`** | **strukturierte Datennachricht** |
| `0x16` | `0x1276994E` | - |
| `0x1C` | liest Byte `[+0xF4]`, Varint `[+0xF0]` | Notify `0x0504` |
| uebrige (`0x09`,`0x0A`,`0x0C`..`0x19`) | - | verworfen (`[+42]=1`) |

### `0x08` - Aushandlung (`0x12766C13`)

Frage-Antwort-Dialog. Der Client liest den Subcode (Byte), bildet eine
Standardantwort, fragt die Anwendung (`SendMessage` WM_USER, wParam
`0x0510`) und sendet ggf. `<strom> 0x08 <antwort>` zurueck:

```
subcode 1 -> 3   2 -> 4   3 -> 2   6 -> 1   7 -> 3
subcode 8 -> 0   9 -> 2   10 -> 2  11 -> 1  sonst -> -1
antwort < 1  ->  keine Antwort (nur interne Quittung)
```

Die Anwendung (CS3.EXE) akzeptiert nur die Antworten **1, 2, 3**.
Gemessener Sweep (Subcodes 1..0x0B) ergab genau `0x08 03`, `0x08 04`,
`0x08 02`. Details: `re/decomp-0x08-handler.c`.

> **Chat-Bezug (unbestaetigt):** Chat-Zeilen und Raum-Ereignisse muessen
> ueber einen dieser async-Typen fliessen; Typ `0x14` (strukturiert) und
> Typ `0x04` sind die Kandidaten. Der Emulator sendet bisher **keine**
> dieser Nachrichten und quittiert eingehende `0x08` nur generisch.

---

## 9. Chat / CB-Simulator - das FORMCB-Subsystem

**Kernbefund: Chat ist kein HMI-Seitentyp (kein Kind 2-9 aus Abschnitt
4).** Es ist ein eigenes, dynamisch geladenes Formular-/View-Subsystem
in **`FORMCB.DLL`** (846 KB, "FORM CB" = CB-Simulator). Deshalb zeigt
der Emulator beim Betreten eines "Raums" nur einen Artikel: er liefert
`CIS:CHAT/1` als Text (0x25 select -> 0x29/0x2A), nichts instanziiert die
Chat-View.

### Wie die Form-DLLs geladen werden

CS3COR laedt beim Start eine feste Liste dynamischer Form-DLLs
(String `FORMCB,GENERL,NEWS,TERMIN,DLGPP,WINCIMR` @ `CS3COR 0x12093F08`,
zusammen mit `DynLibs`, `Register`, `.DLL`, `%s_IFs`, `%s_IFs%d`):

```
fuer jede DLL:  LoadLibrary,  GetProcAddress("Register"),
                Symbol "<NAME>_IFs" -> kommagetrennte Liste von View-Namen
```

**`FORMCB` meldet die Views `IChWelcTVC,IChChatTVC,IChLearnTVC`**
(String in FORMCB.DLL). Die Modulliste `FORMCB..WINCIMR` steht in der
**Startladeliste** (anders als das rein on-demand geladene
`IE300W95.DLL`), FORMCB ist also im laufenden Client sehr wahrscheinlich
present - im Gegensatz zum schlafenden Internet-Subsystem beim Postversand.

### Die View-Registry (Name -> Factory)

`theApp[+0x15C]` haelt ein Registry-Objekt (Map bei `+8`):

```
Eintragen:  fn1200EC10(registry, name)  -> MFC42!Ord_4188 (Map-Insert)
            Init-Thunks CS3COR 0x12061020 .. 0x120612F0
Nachschlagen: fn1200F6E0(registry, name, ...) -> Factory,
            gecacht in Globals 0x12094808 .. 0x12094874 (je View ein Lazy-Getter)
```

Namens-Zeigertabelle: `CS3COR 0x12093F74` (Index 0 = `"CIMUnknown"`).
Chat-Views:

| View | String-Adresse |
|---|---|
| `IChChatTVC` | `0x12094478` |
| `IChChatRoomsTV` | `0x12094484` |
| `IChChatWhoTV` | `0x12094494` |
| `IChChatInvitationsTV` | `0x120944A4` |
| `IChChatFriendsTV` | `0x120944BC` |

### Klassen in FORMCB

`CChatDesktopFrame`, `CChChatTVC`, `CChatFrame`, `CRoomsFrame`,
`CRoomsView`, `CWhosHere` / `CWhosHereFrame` / `CWhosHereView`,
`CChatView` / `CMChatView` / `CGChatView` (Einzel-/Multi-/Gruppen-Chat),
`CChatEnterText`, `CWhoIsHereView` u.a. Praeferenzen: `Nickname`,
`RecordChats`, `KeepPrivateChatsTogether`,
`IgnoreInvitationForPrivateChats`. FORMCB importiert den Transport aus
`cctN240C.dll`, dazu `CS3COR.DLL` und `GTBN240C.dll` (generischer
Tree/View-Builder, Basis `0x127B0000`).

### Was noch fehlt (offener Rekonstruktionspunkt)

1. **Chat oeffnen:** Welches Host-Antwortformat bringt das
   Tree-View-Framework dazu, statt Menue/Artikel die `IChChatTVC`-View
   zu instanziieren (GTV-Form-Seite). Das GTV-Form-Wire-Format ist noch
   nicht dekodiert.
2. **Chat-Protokoll:** Welcher async-Typ (Abschnitt 8) traegt eine
   Chat-Zeile / ein Raum-Ereignis und in welchem Feldformat; wie der
   Client eine getippte Zeile sendet (`CChatEnterText`).
3. **Feasibility:** bestaetigen, dass FORMCB im laufenden Client
   tatsaechlich geladen/initialisiert ist (Haltepunkt auf FORMCB-Ord 1 /
   `Register`), analog zur Postversand-Feasibility-Frage.

Detaillierte RE-Spur: `CHAT-RE.md`.
